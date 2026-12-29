# SPDX-License-Identifier: GPL-3.0-only
"""Read the Android .NET references from the exact upstream release, without executing it."""
from pathlib import Path
import hashlib, struct, sys, zipfile

SOURCE_HASH='fe0814833266800fb52927c7cfa3ccaff7da952bd77cb40f23b1251a24fb2c78'
APP='MelonLoader.Installer.App'
COMMON="assemblies/assemblies.blob"
ARCH="assemblies/assemblies.arm64_v8a.blob"

def check_source(p):
    if hashlib.sha256(Path(p).read_bytes()).hexdigest()!=SOURCE_HASH:
        raise ValueError("Use the original LemonLoader 0.6.5.1 Android installer.")

def unpack(data):
    if data[:2]==b'MZ':
        return data
    assert data[:4]==b'XALZ'
    size=struct.unpack_from('<I',data,8)[0]
    out=bytearray()
    pos=12
    def length(n):
        nonlocal pos
        if n==15:
            while True:
                x=data[pos]; pos+=1; n+=x
                if x<255: break
        return n
    while pos<len(data):
        token=data[pos]; pos+=1; n=length(token>>4)
        out.extend(data[pos:pos+n]); pos+=n
        if pos==len(data): break
        distance=struct.unpack_from('<H',data,pos)[0]; pos+=2
        n=length(token & 15)+4
        assert 0<distance<=len(out) and len(out)+n<=size
        if distance>=n:
            start=len(out)-distance
            out.extend(out[start:start+n])
        else:
            out.extend((out[-distance:]*(1+n//distance))[:n])
    assert len(out)==size and out[:2]==b'MZ'
    return bytes(out)

def getdata(blob,idx):
    offset,length=struct.unpack_from('<II',blob,20+24*idx)
    return blob[offset:offset+length]

def extract(apk,dest):
    with zipfile.ZipFile(apk) as z:
        stores=[z.read(COMMON),z.read(ARCH)]
        for line in z.read('assemblies/assemblies.manifest').decode().splitlines()[1:]:
            if not line.strip(): continue
            _,_,store,idx,name=line.split()
            if name.isascii() and name.replace('.','').replace('_','').isalnum():
                data=unpack(getdata(stores[int(store)],int(idx)))
                (Path(dest)/(name+'.dll')).write_bytes(data)

if __name__=='__main__':
    check_source(sys.argv[1])
    extract(*sys.argv[1:])
