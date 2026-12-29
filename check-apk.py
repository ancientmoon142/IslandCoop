# SPDX-License-Identifier: GPL-3.0-only
"""Read-only compatibility check for the supplied v1.05ac build. No game file is extracted."""
import sys, pathlib, zipfile, re,struct
root=pathlib.Path(__file__).resolve().parent
apk=pathlib.Path(sys.argv[1]) if len(sys.argv)>1 else pathlib.Path.home()/'csti.apk'
z=zipfile.ZipFile(apk)
assert 'lib/arm64-v8a/libil2cpp.so' in z.namelist()
g=z.read('assets/bin/Data/globalgamemanagers')
assert b'v1.05ac' in g and b'2019.4.38f1' in g
print('APK_OK arm64-v8a IL2CPP v1.05ac Unity 2019.4.38f1')
d=z.read('assets/bin/Data/Managed/Metadata/global-metadata.dat')
h=struct.unpack_from('<66I',d)
assert h[:2]==(0xfab11baf,24)
def read(n):
 s=h[6]+n
 return d[s:d.index(b'\0',s)].decode(errors='ignore')
spec={
'GameManager':('CurrentPlayerCharacter DaySettings DayTimePoints CurrentDay CurrentMiniTicks CurrentEnvironment CurrentTravelIndex PrevEnvironment CardsLoaded AllStats AllCards PerformingAction CurrentState CurrentGameState RootAction CurrentOutOfBaseAction CurrentActionCounter AnyActionBlockers CurrentWeatherCard TimeOptions CurrentEventCard DraggedCard IsInitializing EnvironmentTransition IsCatchingUp LeavingEnvironment PerformingObjectiveActions','RemoveCard/5 GiveCard/2 PerformAction/3'),
'GameLoad':('Instance Games CurrentGameDataIndex','AutoSaveGame/1'),
'GameSaveFile':('FileName SlotIndex MainData',''),
'GameSaveData':('CurrentDay CurrentDayTimePoints CurrentMiniTicks CurrentCharacter CurrentTravelIndex CurrentEnvironmentCard CurrentCardsData',''),
'CardSaveData':('CardID SlotInformation NotYetCreated',''),
'GameStates':('SELECT NIGHT PLAYINGCARD',''),
'MBSingleton`1':('Instance',''),
'DayTimeSettings':('DailyPoints MiniTicksPerTick UseMiniTicks PointToHours MiniTicksToHours',''),
'InGameStat':('StatModel CurrentBaseValue',''),
'GameStat':('BaseRatePerTick MinMaxValue',''),
'InGameCardBase':('CardModel CurrentSlotInfo CardCreationIndex Destroyed InBackground IsInventoryCard IsPinned IsBlueprintInstance BlueprintBuildPercentage MarkedAsBlueprintIngredient IsPerformingAction HasInventoryContent CurrentContainer ContainedLiquid CustomName',''),
'CardData':('CardType CardName UniqueOnBoard HasInventory IsEquipment CanContainLiquid IsTravelCard HasOnDestroyDrops SpoilageTime UsageDurability FuelCapacity Progress SpecialDurability1 SpecialDurability2 SpecialDurability3 SpecialDurability4',''),
'OptionalValue':('Active',''),
'UniqueIDScriptable':('UniqueID','GetFromID/1'),
'CardAction':('ActionName TotalDaytimeCost DaytimeCost UnmodifiedDaytimeCost MiniTicksCost IsTravellingAction DestroysReceivingCard','EnoughDaylightPoints/0 QuickRequirementsCheck/2'),
'SpecialActionSet':('Actions',''),
'LocalizedString':('LocalizationKey DefaultText LocalizedText',''),
'PlayerCharacter':('CharacterName',''),
'RemoveOption':('Standard',''),
'SlotInfo':('SlotType',''),
'SlotsTypes':('Item Base',''),
'CardTypes':('Base Item Blueprint Weather',''),
'MonoBehaviour':('','StartCoroutine/1'),
'GUI':('','Button/2'),
'Rect':('','.ctor/4'),
'Screen':('width height','')}
found=set()
for i in range(h[41]//92):
 t=struct.unpack_from('<17i8HII',d,h[40]+92*i)
 name=read(t[0])
 if name not in spec:continue
 keys=set(read(struct.unpack_from('<i',d,h[24]+j*12)[0]) for j in range(t[9],t[9]+t[19]))
 for j in range(t[10],t[10]+t[17]):
  m=struct.unpack_from('<6i4H',d,h[12]+32*j)
  assert m[1]==i
  n=read(m[0]);keys.add(n+'/'+str(m[-1]))
  if n.startswith('get_'):keys.add(n[4:])
 expect=set(' '.join(spec[name]).split())
 missing=expect-keys
 if missing:print('unavailable',name,sorted(missing))
 else:print('APK_OK',name,len(expect),'names or arities');found.add(name)
assert not set(spec)-found,set(spec)-found
ids=re.findall(r'\("([a-zA-Z0-9]+)",\s*"([a-f0-9]{32})"\)',(root/'Mod/Materials.cs').read_text())
assert len(ids)==len(set(m[1] for m in ids))==31
todo=dict(ids)
for n in [106,107,108,116,117,118,122,124]:
 b=z.read(f'assets/bin/Data/sharedassets0.assets.split{n}')
 for k,v in list(todo.items()):
  pattern=k.encode()+b'\x00'*(-len(k)%4)+struct.pack('<I',32)+v.encode()
  if pattern in b:del todo[k]
assert not todo,todo
print('APK_OK 31 unique candidate material and facility IDs')
b=z.read('assets/bin/Data/sharedassets0.assets.split130')
uid=re.search(r'Loneliness\s*=\s*"([a-f0-9]{32})"',(root/'Mod/Game.cs').read_text())[1]
start=b.index(b'Loneliness\0\0 \0\0\0'+uid.encode())
assert struct.unpack_from('<fff',b,start+252)==(0,4880,1)
print('APK_OK Loneliness ID, range, base rate')
assert b'TimeSkipOptions_Actions[0].ActionName,Rest,' in z.read('assets/bin/Data/sharedassets0.assets.split91')
print('APK_OK Rest localization key')
print('STATIC_COMPAT_PASS')
