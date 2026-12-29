# SPDX-License-Identifier: GPL-3.0-only
"""Package the independent A10 build. No access to installed apps or game files."""
import hashlib, sys, struct, zipfile
from pathlib import Path
from unpack import check_source, COMMON, getdata, unpack, APP
original = "com.lavagang.melonloader.installer"
package = "local.island.a10.lemoninstallerapp"
old_label = "MelonLoader Installer"
label = "LemonLoader A10 Local"
sigfiles = {"META-INF/MELON.SF","META-INF/MELON.RSA","META-INF/MANIFEST.MF"}
assert len(original)==len(package) and len(label)==len(old_label)

def store(source):
    # The .NET 8 assembly store supports a mix of compressed and raw DLLs.
    # Use a raw PE image for our new assembly to avoid the original LZ4 buffer limit.
    signature,version,count,total,storeid=struct.unpack_from('<5I',source)
    assert (signature,version,count,storeid)==(0x41424158,1,147,0)
    pos=20+24*91
    offset,length=struct.unpack_from('<II',source,pos)
    assert unpack(getdata(source,91))==Path('work',APP+'.dll').read_bytes()
    dll=Path('work/Compat.dll').read_bytes()
    aligned=(offset+3)&~3
    blob=bytearray(source[:offset]+bytes(aligned-offset)+dll+source[offset+length:])
    struct.pack_into('<II',blob,pos,aligned,len(dll))
    for i in range(count):
        p=20+24*i
        x,n,d,dn,c,cn=struct.unpack_from('<6I',source,p)
        assert d==dn==c==cn==0
        if x>offset:
            struct.pack_into('<I',blob,p,x+len(blob)-len(source))
        assert getdata(blob,i)==(dll if i==91 else getdata(source,i))
    return bytes(blob)

def transform(path,data):
    if path==COMMON:
        return store(data)
    if path in ('AndroidManifest.xml','resources.arsc'):
        old=original.encode('utf-16le')
        assert data.count(old)==(5 if path=='AndroidManifest.xml' else 1)
        return data.replace(old,package.encode('utf-16le')).replace(old_label.encode('utf-16le'),label.encode('utf-16le'))
    if path.endswith('/libxamarin-app.so'):
        # The generated Xamarin application config stores the UTF-8 application ID.
        assert data.count(original.encode()+b'\0')==1
        return data.replace(original.encode()+b'\0',package.encode()+b'\0')
    return data

check_source('Official.apk')
extra={'assets/A10-LICENSE.txt':Path('LICENSE').read_bytes(),
       'assets/A10-NOTES.txt':Path('NOTES.txt').read_bytes()}
with zipfile.ZipFile('Official.apk') as src:
    if len(sys.argv)==1:
        with zipfile.ZipFile('work/unsigned.apk','w',allowZip64=False) as out:
            for entry in src.infolist():
                if entry.filename in sigfiles: continue
                data=transform(entry.filename,src.read(entry))
                rec=zipfile.ZipInfo(entry.filename,entry.date_time)
                rec.compress_type=entry.compress_type
                rec.external_attr=entry.external_attr
                out.writestr(rec,data)
            for name,data in extra.items():
                out.writestr(zipfile.ZipInfo(name,(2026,12,29,0,0,0)),data)
    else:
        with zipfile.ZipFile(sys.argv[1]) as out:
            assert out.testzip() is None
            assert set(out.namelist())==set(src.namelist())-sigfiles|set(extra)
            assert len(set(out.namelist()))==len(out.namelist())
            for path in out.namelist():
                assert out.read(path)==(extra[path] if path in extra else transform(path,src.read(path))),path
            Path('work/Packaged.dll').write_bytes(getdata(out.read(COMMON),91))
            print('Verified payload, assembly store, package identity, and all',len(out.namelist()),'ZIP entries')
