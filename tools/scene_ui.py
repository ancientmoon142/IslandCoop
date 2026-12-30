# SPDX-License-Identifier: GPL-3.0-only
"""Check the live template dependencies in v1.05ac without extracting artwork."""

import math
import struct

from audit import require
from game_catalogue import Assets, string


def number(raw, pos):
    return struct.unpack_from("<i", raw, pos)[0]


def reference(raw, pos):
    return struct.unpack_from("<q", raw, pos + 4)[0]


def verify_menu(assets, scripts, level):
    records = {key: (offset, size, kind) for key, offset, size, kind in assets.objects(level)}

    def data(key):
        return assets.read(level, *records[key][:2])

    names, active, transforms, parents, components = {}, {}, {}, {}, {}
    for key, (offset, size, kind) in records.items():
        if kind == 1:
            raw = data(key)
            count = number(raw, 0)
            require(0 <= count <= 1024, "Unexpected game component count")
            names[key], end = string(raw, 8 + 12 * count)
            active[key] = raw[end + 2] == 1
        elif kind in (4, 224):
            raw = data(key)
            transforms[key] = reference(raw, 0)
            count = number(raw, 52)
            require(0 <= count <= len(records), "Unexpected child count")
            parents[key] = reference(raw, 56 + 12 * count)
        elif kind in (114, 223):
            raw = assets.read(level, offset, min(size, 32))
            owner = reference(raw, 0)
            cls = scripts.get(reference(raw, 16)) if kind == 114 else "Canvas"
            components.setdefault(owner, {})[cls] = key
    up = {owner: transforms.get(parents[key]) for key, owner in transforms.items()}
    children = {}
    for owner, parent in up.items():
        children.setdefault(parent, {}).setdefault(names[owner], []).append(owner)

    def child(owner, path):
        for part in path.split("/"):
            matches = children[owner].get(part, ())
            require(len(matches) == 1, "Missing or ambiguous game menu node " + part)
            owner = matches[0]
        return owner

    owners = [key for key, parts in components.items() if "OptionsMenu" in parts]
    require(len(owners) == 1, "Expected one options menu in " + level)
    root = owners[0]
    for _ in range(32):
        if not up.get(root):
            break
        root = up[root]
    require(not up.get(root) and active[root] and names[root] == "MainCanvas" and
            "Canvas" in components[root], "Options menu must belong to the main canvas")
    require(any(active.get(k) and "EventSystem" in v and "StandaloneInputModule" in v
                for k, v in components.items()), "No game input in " + level)
    body = child(owners[0], "ShadowAndPopupWithTitle")
    options = child(body, "Content/VerticalScrollView/Viewport/OptionsContent")
    button = child(options, "DefaultOptionsButton")
    layers = [child(body, part) for part in ("BookCover", "BookCover/CoverFrame", "BookCover/PageShadow",
                                            "BookCover/Page", "BookCover/Frame", "Rings", "Content/Title")]
    highlight = child(button, "InteractionImage")
    layers.extend([button, child(button, "ButtonFill"), highlight])
    for owner in layers:
        raw = data(components[owner]["Image"])
        density = struct.unpack_from("<f", raw, 116)[0]
        require(reference(raw, 72) != 0 and math.isfinite(density) and density > 0,
                "Missing UI sprite reference or invalid image scale")
    action = data(components[child(button, "ButtonObject")]["Button"])
    require(reference(action, 292) == components[highlight]["Image"], "Button highlight target changed")

    fonts = set()
    for owner in (child(body, "Content/Title/Text"), child(options, "FontSet/FontSetLabel"),
                  child(button, "ButtonText")):
        raw = data(components[owner]["TextMeshProUGUI"])
        _, pos = string(raw, 72)
        require(reference(raw, pos + 4) != 0 and reference(raw, pos + 16) != 0, "Missing original font or material")
        key, _ = string(data(components[owner]["DynamicFontText"]), 32)
        fonts.add(key)
    require(len(fonts) == 1 and all(fonts), "Title label and button no longer share a font setting")
    return len(layers)


def verify_menus(apk):
    assets = Assets(apk)
    scripts = dict(assets.scripts(all_components=True))
    layers = sum(verify_menu(assets, scripts, level) for level in ("level1", "level2"))
    print(f"ORIGINAL_UI_PASS scenes=2 images={layers} text=6 buttons=2", flush=True)
