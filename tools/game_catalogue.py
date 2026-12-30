# SPDX-License-Identifier: GPL-3.0-only
"""Read v1.05ac Unity data for a local compatibility test without writing game data."""

from functools import lru_cache
import struct

from audit import require

ROOT = "assets/bin/Data/"
PART = 1024 * 1024
MAX_OBJECT = 4 * PART
# These fields exist on managed instances but are not stored in this Unity build.
RUNTIME = {
    "CachedFilter", "CheckedNewFlag", "CheckedCompleteFlag", "ForceCompleted",
    "PresentOnBoard", "ActionCounter", "LastActionReport", "NextTextDisplay",
    "NextSoundPlay", "TextTimer", "SoundTimer", "AlertSettings", "SoundDelay", "TextDelay",
}
REFERENCE = ("UnityEngine.ScriptableObject", "UnityEngine.GameObject", "UnityEngine.MonoBehaviour",
             "UnityEngine.Component", "UnityEngine.Object", "UnityEngine.Sprite", "UnityEngine.Texture",
             "UnityEngine.AudioClip", "UnityEngine.Material", "UnityEngine.TextAsset", "UnityEngine.Transform",
             "UnityEngine.Font", "UnityEngine.UI.", "TMPro.")
LIST = "System.Collections.Generic.List`1<"


def string(data, offset):
    size = struct.unpack_from("<i", data, offset)[0]
    end = offset + 4 + size
    require(0 <= size <= 65536 and end <= len(data), "Invalid localized string length")
    return data[offset + 4:end].decode("utf-8"), (end + 3) & ~3


class Assets:
    """Read the object index and small windows of selected data from split files."""

    def __init__(self, apk):
        self.apk = apk
        self.external = {}

    @lru_cache(maxsize=6)
    def part(self, filename):
        item = self.apk.getinfo(ROOT + filename)
        require(item.file_size <= MAX_OBJECT, "Unexpected asset block size")
        return self.apk.read(item)

    def read(self, name, start, size):
        require(0 < size <= MAX_OBJECT and start >= 0, "Unsupported object size")
        if ROOT + name in self.apk.NameToInfo:
            block = self.part(name)[start:start + size]
        else:
            pieces = range(start // PART, (start + size - 1) // PART + 1)
            block = b"".join(self.part(name + ".split" + str(i)) for i in pieces)
            block = block[start % PART:start % PART + size]
        require(len(block) == size, "Incomplete split data")
        return block

    def objects(self, name):
        header = self.read(name, 0, 48)
        length, size, version, first = struct.unpack_from(">4I", header)
        require(version == 21 and first < size <= 256 * PART and header[16] == 0 and
                header[20:].startswith(b"2019.4.38f1\0"), "Unsupported Unity asset header")
        data = self.read(name, 0, length + 20)
        pos = data.index(b"\0", 20) + 1
        platform, trees, count = struct.unpack_from("<iBi", data, pos)
        pos += 9
        require(platform == 13 and trees == 0 and 0 < count < 4096, "Unexpected asset type table")
        types = []
        for _ in range(count):
            kind = struct.unpack_from("<i", data, pos)[0]
            pos += 23 + (16 if kind == 114 else 0)
            types.append(kind)
        total = struct.unpack_from("<I", data, pos)[0]
        pos += 4
        require(0 < total <= 100000, "Invalid Unity object count")
        entries = []
        for _ in range(total):
            pos = (pos + 3) & ~3
            key, offset, length, kind = struct.unpack_from("<qIIi", data, pos)
            pos += 20
            require(0 <= kind < count and first + offset + length <= size, "Invalid Unity object index")
            entries.append((key, first + offset, length, types[kind]))
        script_count = struct.unpack_from("<I", data, pos)[0]
        require(script_count <= 10000, "Unexpected script count")
        pos += 4 + 12 * script_count
        dependencies = struct.unpack_from("<I", data, pos)[0]
        pos += 4
        require(dependencies < 128, "Unexpected number of files")
        files = [name]
        for _ in range(dependencies):
            pos = data.index(b"\0", pos) + 21
            end = data.index(b"\0", pos)
            files.append(data[pos:end].decode("utf-8"))
            pos = end + 1
        self.external[name] = files
        yield from entries

    def scripts(self, all_components=False):
        name = "globalgamemanagers.assets"
        for key, offset, size, kind in self.objects(name):
            if kind != 115:
                continue
            data = self.read(name, offset, size)
            _, pos = string(data, 0)
            model, pos = string(data, pos + 20)
            _, pos = string(data, pos)
            assembly, _ = string(data, pos)
            if all_components or assembly in ("Assembly-CSharp", "Assembly-CSharp.dll"):
                yield key, model

    def definitions(self, wanted):
        scripts = dict(self.scripts())
        for pattern in ("sharedassets{}.assets", "level{}"):
            for scene in range(4):
                name = pattern.format(scene)
                for key, offset, size, kind in self.objects(name):
                    if kind != 114:
                        continue
                    head = self.read(name, offset, 28)
                    owner, source, script = struct.unpack_from("<q4xiq", head, 4)
                    model = scripts.get(script)
                    if owner == 0 and source == 1 and model in wanted:
                        yield name, key, model, self.read(name, offset, size)


def element(name):
    if name.endswith("[]"):
        return name[:-2]
    return name[len(LIST):-1] if name.startswith(LIST) and name.endswith(">") else None


class Layout:
    """Check structure sizes and project only selected fields into test objects."""

    def __init__(self, description):
        self.types = {}
        for line in description.splitlines():
            if line.startswith("#"):
                name, base, kind = line[1:].split(" ")
                fields = []
                self.types[name] = base, kind, fields
            elif line.startswith("+"):
                fields.append(line[1:].split(" "))

    @lru_cache(maxsize=4096)
    def reference(self, name):
        for _ in range(24):
            if name.startswith(REFERENCE):
                return True
            if name not in self.types:
                return False
            name = self.types[name][0]
        raise ValueError("Invalid type hierarchy")

    @lru_cache(maxsize=4096)
    def fields(self, name):
        if name not in self.types:
            return []
        base, _, fields = self.types[name]
        result = self.fields(base).copy()
        for key, kind in fields:
            if key in RUNTIME or (name == "EncounterLogMessage" and key == "Duration"):
                continue
            value = element(kind) or kind
            if value in self.types and self.types[value][1] == "other" and not self.reference(value):
                continue
            result.append((key, kind))
        return result

    @lru_cache(maxsize=4096)
    def reader(self, name):
        if name == "System.String":
            return string
        item = element(name)
        if item:
            def sequence(data, pos):
                count = struct.unpack_from("<i", data, pos)[0]
                pos += 4
                require(0 <= count <= 10000, "Invalid field count")
                read = self.reader(item)
                output = []
                for _ in range(count):
                    value, pos = read(data, pos)
                    output.append(value)
                return output, pos
            return sequence
        entry = self.types.get(name)
        if name in ("System.Int32", "System.UInt32", "System.Boolean", "System.Byte", "UnityEngine.TextAnchor") or (
                entry and entry[1] == "enum"):
            return lambda b, i: (struct.unpack_from("<i", b, i)[0], i + 4)
        if name == "System.Single":
            return lambda b, i: (struct.unpack_from("<f", b, i)[0], i + 4)
        if self.reference(name):
            return lambda b, i: (struct.unpack_from("<iq", b, i), i + 12)
        if name == "UnityEngine.Vector2":
            return lambda b, i: (struct.unpack_from("<ff", b, i), i + 8)
        if name in ("UnityEngine.Vector2Int", "System.Int64", "System.UInt64"):
            return lambda b, i: (struct.unpack_from("<ii", b, i), i + 8)
        if name in ("UnityEngine.Color", "UnityEngine.Vector4", "UnityEngine.Rect", "UnityEngine.Quaternion"):
            return lambda b, i: (None, i + 16)
        if name == "UnityEngine.Vector3":
            return lambda b, i: (None, i + 12)
        if entry and entry[1] == "value":
            return lambda b, i: self.record(b, i, name)
        raise ValueError("Unsupported field in the supplied schema")

    def record(self, data, pos, name):
        result = {}
        for key, kind in self.fields(name):
            result[key], pos = self.reader(kind)(data, pos)
        return result, pos
