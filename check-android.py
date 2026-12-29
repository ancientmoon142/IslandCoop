# SPDX-License-Identifier: GPL-3.0-only
"""Offline compatibility checks for Android 10 (API 29). Only reads public packaging metadata."""
from pathlib import Path
import os,sys,subprocess,re,zipfile,hashlib,struct
base=Path(__file__).resolve().parent
def require(value,msg):
 if not value:raise RuntimeError(msg)
def out(*args):return subprocess.check_output(args,text=True,stderr=subprocess.STDOUT)
def manifest(path,package):
 text=out('aapt','dump','badging',str(path))
 require(f"package: name='{package}'" in text,package)
 m=re.search(r"^sdkVersion:'([0-9]+)'",text,re.M)
 require(m and int(m.group(1))<=29,package+' minSdk above 29')
 print('ANDROID_OK',package,'minSdk',m.group(1))
 return text
def sha(path):return hashlib.sha256(path.read_bytes()).hexdigest()
version=(base/'VERSION').read_text().strip()
game=Path(sys.argv[1]) if len(sys.argv)>1 else None
if game:
 manifest_data=manifest(game,'com.winterspringgames.survivaljourney')
 require("versionName='v1.05ac'" in manifest_data and "versionCode='133'" in manifest_data and "'arm64-v8a'" in manifest_data,'Wrong build or ABI')
 require("name='android.permission.INTERNET'" in out('aapt','dump','permissions',str(game)),'no INTERNET')
 print('ANDROID_OK sample build 133 / ARM64 / LAN permission declared')
if os.environ.get('CSTI_INSTALLER'):
 installer=Path(os.environ['CSTI_INSTALLER'])
 require(sha(installer)=='fe0814833266800fb52927c7cfa3ccaff7da952bd77cb40f23b1251a24fb2c78','installer digest')
 manifest(installer,'com.lavagang.melonloader.installer')
setup=base/f'Phone/out/IslandCoop-{version}-android.apk'
require(setup.is_file(),'Build the offline helper APK first.')
if setup.exists():
 app=manifest(setup,'local.island.coop')
 require("sdkVersion:'29'" in app and f"versionName='{version}'" in app and "targetSdkVersion:'34'" in app,'unexpected setup')
 require('uses-permission' not in out('aapt','dump','permissions',str(setup)),'unexpected permission')
 with zipfile.ZipFile(setup) as apk:
  require(set(n for n in apk.namelist() if n.startswith('assets/'))=={'assets/CSTIModLoader.dll','assets/IslandCoop.dll','assets/LICENSE.txt'},'unexpected assets')
  require(apk.read('assets/LICENSE.txt')==(base/'LICENSE').read_bytes(),'missing GPL license')
  require(not any(n.startswith('lib/') for n in apk.namelist()),'unexpected native dependency')
  require(apk.read('classes.dex')[:4]==b'dex\n','no dex')
  for name in ('IslandCoop.dll','CSTIModLoader.dll'):
   require(apk.read('assets/'+name)==(base/'Build'/name).read_bytes(),'packaged DLL mismatch')
 print('ANDROID_OK no manifest permissions / payload matches build')
runtime=base/'refs/melon_data.zip'
require(runtime.is_file(),'Run prepare.sh first')
if runtime.exists():
 require(sha(runtime)=='1c8bab9b0bf7a462f5efe03e8dc253f0f520357915641669d0910f6a9800f3a6','framework archive')
 tags=[];untagged=[]
 with zipfile.ZipFile(runtime) as zipfile1:
  for name in zipfile1.namelist():
   if not name.endswith('.so') or not name.startswith(('dotnet/','native/')):continue
   data=zipfile1.read(name)
   require(data[:6]==b'\x7fELF\x02\x01' and struct.unpack_from('<H',data,18)[0]==183,'expected AArch64 ELF '+name)
   pos=data.find(b'\x08\x00\x00\x00\x84\x00\x00\x00\x01\x00\x00\x00Android\0')
   if pos<0:untagged.append(Path(name).name);continue
   level=struct.unpack_from('<I',data,pos+20)[0]
   require(level<=29,name+' built for a later API '+str(level))
   tags.append(level)
 print('ANDROID_OK',len(tags),'framework ARM64 libraries with Android build notes, highest API',max(tags))
 if untagged:print('ANDROID_INFO no matching build note for',','.join(untagged))
print('ANDROID_STATIC_PASS / not a device launch test')
