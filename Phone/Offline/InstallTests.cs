// SPDX-License-Identifier: GPL-3.0-only
// Exercise the packaged service, installation entry point and manifest editor
// against in-memory Android interfaces. All APKs below are synthetic ZIPs.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Microsoft.Maui.ApplicationModel;
using AssetRipper.Primitives;
using MelonLoader.Installer.Core;
using QuestPatcher.Axml;

partial class RuntimeTest
{
    const string Key = "local.island.coop.PACKAGE_OPERATION";
    const string Target = "android.content.pm.extra.PACKAGE_NAME";
    const string ServiceName = "MelonLoader.Installer.App.Platforms.Android.PackageInstallerService";
    static readonly Uri Ns = new("http://schemas.android.com/apk/res/android");

    sealed class Journal : IPatchLogger
    {
        public string Lines = "";
        public bool Full;
        public void Log(string value)
        {
            if (Full) throw new IOException("Log volume full");
            Lines += value+"\n";
            if (value.StartsWith("[ERROR]",StringComparison.Ordinal)) Console.Error.WriteLine(value);
        }
    }

    static void Sample(string path, string package=Game, string version="v1.05ac",
                       int code=133, string split=null, bool originalFlags=false)
    {
        var xml = new AxmlElement("manifest");
        xml.DeclaredNamespaces["android"] = Ns;
        xml.Attributes.Add(new("package",null,null,package));
        xml.Attributes.Add(new("versionCode",Ns,16843291,code));
        if (version != null) xml.Attributes.Add(new("versionName",Ns,16843292,version));
        if (split != null) xml.Attributes.Add(new("split",null,null,split));
        var app = new AxmlElement("application");
        xml.Children.Add(app);
        app.Attributes.Add(new("extractNativeLibs",Ns,16844010,false));
        if (originalFlags)
        {
            var mic = new AxmlElement("uses-permission");
            mic.Attributes.Add(new("name",Ns,16842755,"android.permission.RECORD_AUDIO"));
            xml.Children.Add(mic);
            app.Attributes.Add(new("debuggable",Ns,16842767,false));
        }
        using var stream = File.Create(path);
        using var archive = new ZipArchive(stream,ZipArchiveMode.Create);
        using var body = new MemoryStream();
        AxmlSaver.SaveDocument(body, xml);
        foreach (var lib in split == null ? new[]{"libil2cpp.so","libunity.so"} : Array.Empty<string>())
        {
            using var stub = archive.CreateEntry("lib/arm64-v8a/"+lib).Open();
            stub.WriteByte(1);
        }
        using var data = archive.CreateEntry("AndroidManifest.xml").Open();
        data.Write(body.ToArray());
    }

    static void TestManifest(string folder, bool originalFlags)
    {
        string path = Path.Combine(folder,"base.apk");
        Sample(path,originalFlags:originalFlags);
        var log = new Journal();
        var patcher = new Patcher(new PatchArguments { TempDirectory=folder,OutputApkDirectory=folder }, log);
        var type = typeof(Patcher).Assembly.GetType("MelonLoader.Installer.Core.PatchSteps.PatchManifest",true);
        var step = Activator.CreateInstance(type,true);
        Check((bool)type.GetMethod("Run",Flags).Invoke(step,new object[]{patcher}), "apply core to synthetic manifest");
        using var zip = ZipFile.OpenRead(path);
        using var data = zip.GetEntry("AndroidManifest.xml").Open();
        using var xml = new MemoryStream();
        data.CopyTo(xml); xml.Position=0;
        var doc = AxmlLoader.LoadDocument(xml);
        var app = doc.Children.Single(e=>e.Name=="application");
        var perms = doc.Children.Where(e=>e.Name=="uses-permission").Select(e=>e.Attributes.Single(a=>a.Name=="name").Value as string).ToList();
        Check(perms.Count(p=>p=="android.permission.RECORD_AUDIO") == (originalFlags ? 1 : 0) &&
            perms.Count(p=>p=="android.permission.INTERNET")==1 &&
            perms.Count(p=>p=="android.permission.MANAGE_EXTERNAL_STORAGE")==1 &&
            perms.Count==(originalFlags?5:4), "microphone consent preserved and no duplicate grants");
        Check(app.Attributes.Count(a=>a.Name=="debuggable")== (originalFlags?1:0) &&
            !app.Attributes.Any(a=>a.Name=="debuggable" && (bool)a.Value), "no debug flag added");
        Check((bool)app.Attributes.Single(a=>a.Name=="extractNativeLibs").Value, "single APK extracts compressed native libraries");
    }

    static void InstallTests(Assembly assembly, string root)
    {
        int before = count;
        string folder = Directory.CreateDirectory(Path.Combine(root,"synthetic")).FullName;
        TestManifest(folder,false);
        TestManifest(folder,true);
        string path = Path.Combine(folder,"base.apk");
        string other = Path.Combine(folder,"split_config.arm64_v8a.apk");
        string backup = Path.Combine(root,"AppBackups",Game);
        string copy = Path.Combine(backup,"base.apk");
        string output = Directory.CreateDirectory(Path.Combine(root,"patch_temp",Game,"output")).FullName;
        string staged = Path.Combine(output,"base.apk");
        var version = UnityVersion.Parse("2019.4.38f1");
        Sample(path);
        var original = new[]{path};
        var pair = new[]{path,other};
        var permission = assembly.GetType(Utils+"AndroidPermissionHandler",true);
        Platform.CurrentActivity=null;
        Check(!(bool)Call(permission,"CanInstallUnknownSources"),"no activity is not a grant");
        Call(permission,"TryGetInstallUnknownSources");
        Platform.CurrentActivity=new Activity();
        Check((bool)Call(permission,"CanInstallUnknownSources"),"system install check in linked app");
        var pm0 = PackageManager.Instance;
        pm0.Allowed=false;
        Check((bool)Run("BrowseReady") && !(bool)Call(permission,"HaveRequired"),"self check does not require install permission");
        Android.OS.Build.VERSION.SdkInt=Android.OS.BuildVersionCodes.R;
        Android.OS.Environment.IsExternalStorageManager=false;
        Check((bool)Run("BrowseReady"),"Android 11 listing needs no shared storage grant");
        pm0.Allowed=true;
        Check((bool)Call(permission,"HaveRequired") && Run("LocalLogRoot").ToString()==root,
              "patch and restore use app files and install permission only");
        pm0.Allowed=false;
        Android.OS.Environment.IsExternalStorageManager=true;
        Check((bool)Run("BrowseReady") && !(bool)Call(permission,"HaveRequired"),"file access cannot authorize installation");
        Android.OS.Build.VERSION.SdkInt=Android.OS.BuildVersionCodes.Q;
        pm0.Allowed=true;
        Check(Run("BackupFolder","other.package",1)==null && Run("BackupFolder",Game,2)==null,
              "backup limited to selected game from the package manager");
        Check(((string[])Run("VisibleBackups",null,"*.apk")).Length==0,"unavailable backup volume cannot crash navigation");
        var manager=PackageManager.Instance;
        manager.Game=new ApplicationInfo { PackageName=Game, PublicSourceDir=path };
        var visible=(IList<ApplicationInfo>)Run("FindTarget",manager,(PackageInfoFlags)0);
        Check(visible.Count==1 && visible[0].PackageName==Game,"only the requested game returned");
        Check(((string[])Run("GameLibraries",manager.Game)).OrderBy(x=>x).SequenceEqual(new[]{"libil2cpp.so","libunity.so"}),
              "library index without an extracted native directory");
        var finder=assembly.GetType(Utils+"UnityApplicationFinder",true);
        Check((string)Run("TargetDirectory",manager.Game)=="lib/arm64-v8a" &&
            Convert.ToInt32(Call(finder,"GetStatusFromInfo",manager.Game,null))==0,
              "original status check supports libraries kept inside the APK");
        manager.Present=false;
        Check(((IList<ApplicationInfo>)Run("FindTarget",manager,(PackageInfoFlags)0)).Count==0,
              "missing game results in empty list");
        manager.Present=true;
        Check((int)Run("CheckSet",original,false)==133,"base package identity");
        Sample(other,version:null,split:"config.arm64_v8a");
        Check((int)Run("CheckSet",pair,false)==133,"split identity and version");
        var baseLibs=(PatchArguments)Run("PatchLayout",(object)pair);
        Check(!baseLibs.IsSplit && baseLibs.LibraryApkPath=="" && baseLibs.TargetApkPath==path &&
              baseLibs.ExtraSplitApkPaths.SequenceEqual(new[]{other}), "base libraries with misleading split filename");
        Sample(other,split:"extra",code:127);
        Refuse(()=>Run("CheckSet",pair,false),typeof(InvalidDataException),"mixed split versions");
        Sample(other,package:"com.example.other");
        Refuse(()=>Run("CheckSet",new[]{other},false),typeof(InvalidDataException),"other app in backup");
        Sample(other,version:"v1.06");
        Refuse(()=>Run("CheckSet",new[]{other},false),typeof(InvalidDataException),"wrong game build");
        Sample(other);
        Refuse(()=>Run("CheckSet",pair,false),typeof(InvalidDataException),"duplicate base package");
        Refuse(()=>Run("PatchLayout",(object)pair),typeof(InvalidDataException),"ambiguous library locations");
        void Save(int status=0) => ((Task)Run("SaveOriginal",version,original,status,backup,new Journal())).GetAwaiter().GetResult();
        Save(); Save();
        Check(HashFile(path)==HashFile(copy),"verified backup can be reused");
        string receipt=Path.Combine(backup,"IslandCoop-Backup.sha256");
        Check(File.ReadAllText(receipt)==HashFile(path)+"  base.apk\n","digest recorded only after verifying original copy");
        Refuse(()=>Save(1),typeof(InvalidDataException),"mislabeled APK cannot replace original backup");
        string prior = Path.Combine(Directory.CreateDirectory(Path.Combine(folder,"old")).FullName,"base.apk");
        void Previous(int versionCode)
        {
            Sample(prior,code:versionCode);
            using var old = ZipFile.Open(prior,ZipArchiveMode.Update);
            old.CreateEntry("assets/lemon_patch_date.txt");
        }
        Previous(129);
        Refuse(()=>Run("PatchInputs",new[]{prior},1,backup),typeof(InvalidDataException),"old backup version mismatch");
        Previous(133);
        ((Task)Run("SaveOriginal",version,new[]{prior},1,backup,new Journal())).GetAwaiter().GetResult();
        Check(((string[])Run("PatchInputs",new[]{prior},1,backup)).Single()==copy && HashFile(path)==HashFile(copy),
              "framework update uses matching original and preserves it");
        Refuse(()=>Run("PatchInputs",new[]{prior},1,null),typeof(InvalidOperationException),"missing original blocks framework update");
        File.WriteAllText(copy,"keep");
        Refuse(()=>Save(),typeof(InvalidDataException),"different backup cannot be overwritten");
        Check(File.ReadAllText(copy)=="keep","pre-existing backup unchanged");
        File.Delete(copy); Save();
        File.Copy(path,staged);
        using (var apk = ZipFile.Open(staged,ZipArchiveMode.Update))
        {
            apk.CreateEntry("assets/lemon_patch_date.txt");
            apk.GetEntry("lib/arm64-v8a/libunity.so").Delete();
            apk.CreateEntryFromFile(Path.Combine(root,"unity/arm64-v8a/libunity.so"),"lib/arm64-v8a/libunity.so",CompressionLevel.NoCompression);
            apk.CreateEntryFromFile(Path.Combine(root,"lemon_data/native/libBootstrap.so"),"lib/arm64-v8a/libBootstrap.so",CompressionLevel.NoCompression);
            foreach (string name in new[]{GeneratorDir+Libraries,GeneratorDir+"Il2CppAssemblyGenerator.dll"})
                apk.CreateEntryFromFile(Path.Combine(root,"lemon_data",name),"assets/"+name);
        }
        Check((int)Run("CheckSet",new[]{staged},true)==133,"staged generator and libraries verified");
        Refuse(()=>Run("CheckSet",new[]{staged},false),typeof(InvalidDataException),"patched package cannot be restored as original");

        var dataType = assembly.GetType(Utils+"UnityApplicationFinder+Data",true);
        var installer = assembly.GetType(Utils+"APKInstaller",true);
        var service = (Service)Activator.CreateInstance(assembly.GetType(ServiceName,true),true);
        void Send(Intent value)
        {
            int stops=service.Stops;
            if ((int)service.OnStartCommand(value,0,10)!=2 || service.Stops!=stops+1)
                throw new Exception("Service did not stop");
        }
        Intent Result(string key,int? status,Java.Lang.Object prompt=null,string package=Game)
            => new Intent { Status=status,Prompt=prompt }.PutExtra(Key,key).PutExtra(Target,package);
        Send(null); Send(Result("unused",0));
        Check(service.Stops==2,"late or null callback without operation");
        void Begin() => Run("ExpectReply","active");
        void Wait(int limit=150) => Run("WaitForReply","测试",limit);
        Begin();
        Send(Result("old",0)); Send(Result("active",3)); Send(Result("active",0));
        Refuse(()=>Wait(),typeof(InvalidOperationException),"late success cannot override cancellation");
        Begin(); Send(Result("active",0,package:"com.example.other"));
        Refuse(()=>Wait(),typeof(InvalidOperationException),"wrong package callback");
        Begin(); Send(Result("active",null));
        Refuse(()=>Wait(),typeof(InvalidOperationException),"missing status fails closed");
        Begin(); Send(Result("active",-1));
        Refuse(()=>Wait(),typeof(InvalidOperationException),"missing confirmation intent");
        Begin(); Send(Result("active",-1,new Java.Lang.Object()));
        Refuse(()=>Wait(),typeof(InvalidOperationException),"wrong confirmation type");
        Begin(); Send(null); Send(Result("expired",0));
        Refuse(()=>Wait(5),typeof(InvalidOperationException),"lost callback exits on bounded wait");
        Begin(); Platform.CurrentActivity=null;
        Send(Result("active",-1,new Intent()));
        Refuse(()=>Wait(),typeof(InvalidOperationException),"missing current activity");
        Platform.CurrentActivity=new Activity();
        Begin(); Send(Result("active",-1,new Intent())); Send(Result("active",-1,new Intent()));
        Send(Result("active",0,package:null)); Wait();
        Check(PackageManager.Instance.PackageInstaller.Launches==1,"duplicate user prompt suppressed");
        Begin();
        var asyncReply=Task.Run(async()=>{await Task.Delay(20); Send(Result("active",0));});
        Wait(4000); asyncReply.GetAwaiter().GetResult();
        Check(true,"out of thread callback");

        PackageManager pm=null;
        PackageInstaller api=null;
        Journal journal=null;
        int remove=0,deploy=0;
        void Reset()
        {
            remove=deploy=0;
            journal=new Journal();
            pm=PackageManager.Instance=new();
            pm.Game.PackageName=Game;
            pm.Game.PublicSourceDir=path;
            api=pm.PackageInstaller;
            string previous=null;
            api.Dispatch=sender=>
            {
                string key=sender.Target.GetStringExtra(Key);
                bool installing=sender.Code==6172;
                if (sender.Code!=6171 && !installing || key==previous) throw new Exception("wrong callback key");
                if (installing) Send(Result(previous,3));
                previous=key;
                int status=installing?deploy:remove;
                Send(Result(key,-1,new Intent()));
                if (api.Fail=="prompt") return;
                if (status==0) pm.Present=installing;
                Send(Result(key,status));
            };
        }
        bool Execute(string dir,string[] inputs=null,bool update=false)
        {
            bool installedFramework=dir==backup || update;
            var paths=(string[])(inputs??original).Clone();
            if (installedFramework) paths[0]=prior;
            pm.Game.PublicSourceDir=paths[0];
            var data=Activator.CreateInstance(dataType,"test",Game,
                Enum.ToObject(assembly.GetType(Utils+"UnityApplicationFinder+Status"),installedFramework?1:0),
                Enum.ToObject(assembly.GetType(Utils+"UnityApplicationFinder+Source"),1),paths,new byte[]{2});
            var instance=Activator.CreateInstance(installer,data,journal);
            var task=(Task<bool>)installer.GetMethod("Install",Flags).Invoke(instance,new object[]{dir});
            bool ok=task.GetAwaiter().GetResult();
            if (ok && (api.Commits!=1 || api.Uninstalls!=1 || !pm.Present)) throw new Exception("False success");
            return ok;
        }
        Reset();
        Check(Execute(output) && api.Syncs==1 && api.Discards==0 && api.Launches==2 && api.Closes==1 &&
            HashFile(api.Outputs[0].Name)==HashFile(staged), "system service fully staged patch and verified both steps");
        Reset();
        Check(Execute(output,update:true) && HashFile(path)==HashFile(copy),"explicit framework update with original backup");
        Reset();
        Check(Execute(backup) && HashFile(api.Outputs[0].Name)==HashFile(copy),
              "system service staged original for restore");
        foreach (int status in new[]{1,2,3,4,5,6,7,8,99,-5})
        {
            Reset(); remove=status;
            Check(!Execute(backup) && api.Uninstalls==1 && api.Commits==0 && api.Discards==1 && api.Releases==1 &&
                api.Closes==1 && pm.Present && journal.Lines.Contains("不会继续"),
                "uninstall stopped once for status "+status);
            Reset(); deploy=status;
            Check(!Execute(backup) && api.Uninstalls==1 && api.Commits==1 && api.Discards==1 && api.Closes==1 &&
                !pm.Present && journal.Lines.Contains("若游戏缺失"), "install stopped once for status "+status);
        }
        foreach (string reason in new[]{"create","open","write","sync","sender","uninstall","commit","prompt"})
        {
            Reset(); api.Fail=reason;
            Check(!Execute(backup) && api.Uninstalls==(reason is "commit" or "prompt" ? 1 : 0) &&
                api.Commits==0 && api.Discards==api.Sessions && api.Releases==api.Discards &&
                api.Closes==(reason is "create" or "open" ? 0 : 1), "safe cleanup for "+reason);
        }
        Reset();
        var normal=api.Dispatch;
        api.Dispatch=sender=>{normal(sender);journal.Full=true;};
        Check(Execute(backup) && api.Closes==1,"log write failure after uninstall cannot interrupt staged install");
        Reset(); pm.Allowed=false;
        Check(!Execute(output) && api.Sessions==0 && api.Uninstalls==0,"denied install permission");
        Reset(); api.AfterSync=()=>pm.Allowed=false;
        Check(!Execute(output) && api.Uninstalls==0 && api.Discards==1,"permission revoked during staging");
        Reset(); api.AfterSync=()=>pm.Game.PublicSourceDir=other;
        Check(!Execute(output) && api.Uninstalls==0 && api.Discards==1,"source changed during staging");
        Reset(); pm.Metadata.VersionName="unsupported";
        Check(!Execute(backup) && api.Uninstalls==0,"unsupported installed game version");
        Reset(); pm.EmptyList=true;
        Check(!Execute(backup) && api.Commits==0,"empty package query cannot authorize commit");
        Reset(); pm.BrokenQuery=true;
        Check(!Execute(backup) && api.Commits==0,"package query exception cannot authorize commit");
        Reset();
        var disobeyRemoval=api.Dispatch;
        api.Dispatch=sender=>{disobeyRemoval(sender);pm.Present=true;};
        Check(!Execute(backup) && api.Uninstalls==1 && api.Commits==0 && api.Discards==1,
            "success callback with game still installed cannot authorize commit");
        Reset();
        var disobeyInstall=api.Dispatch;
        api.Dispatch=sender=>{disobeyInstall(sender);if(sender.Code==6172) pm.Present=false;};
        Check(!Execute(backup) && api.Commits==1 && journal.Lines.Contains("若游戏缺失"),
            "success callback with game missing cannot report success");
        Reset();
        var wrongVersion=api.Dispatch;
        api.Dispatch=sender=>{wrongVersion(sender);if(sender.Code==6172) pm.Metadata.VersionName="unsupported";};
        Check(!Execute(backup) && api.Commits==1 && api.Uninstalls==1,
            "success callback with another version cannot report success");
        Reset(); bool nested=true;
        api.AfterSync=()=>nested=Execute(backup);
        Check(Execute(backup) && !nested && api.Sessions==1,"overlapping install rejected");
        Reset(); MainThread.IsMainThread=true;
        Refuse(()=>Execute(backup),typeof(InvalidOperationException),"main thread never blocks on installer");
        MainThread.IsMainThread=false;
        Reset();
        Check(!Execute(folder) && api.Uninstalls==0,"wrong install directory");
        Reset(); File.Copy(path,Path.Combine(backup,"extra.apk"));
        Check(!Execute(backup) && api.Uninstalls==0,"extra APK before restore");
        File.Delete(Path.Combine(backup,"extra.apk"));
        Reset(); File.Delete(copy);
        Check(!Execute(output) && api.Uninstalls==0,"missing backup before patch");
        Save();
        Reset();
        using (var edited=ZipFile.Open(copy,ZipArchiveMode.Update)) edited.CreateEntry("assets/altered");
        Check(!Execute(backup) && api.Uninstalls==0 && api.Sessions==0 && journal.Lines.Contains("备份校验"),
              "altered backup with intact manifest cannot request removal");
        Refuse(()=>Run("PatchInputs",new[]{prior},1,backup),typeof(InvalidDataException),"modified backup cannot be used for repatch");
        File.Copy(path,copy,true);
        var savedRecord=File.ReadAllBytes(receipt);
        File.WriteAllText(receipt,"interrupted");
        Reset();
        Check(!Execute(backup) && api.Uninstalls==0,"damaged checksum record stops restore");
        Refuse(()=>Save(),typeof(InvalidDataException),"damaged record cannot be silently replaced");
        File.Delete(receipt);
        Reset();
        Check(Execute(backup) && journal.Lines.Contains("旧版应用备份") && !File.Exists(receipt),
            "matching legacy backup reports lack of historical digest");
        File.WriteAllBytes(receipt,savedRecord);
        File.Copy(staged,staged+".good");
        Reset();
        using (var edited=ZipFile.Open(staged,ZipArchiveMode.Update))
        {
            edited.GetEntry("lib/arm64-v8a/libBootstrap.so").Delete();
            edited.CreateEntry("lib/arm64-v8a/libBootstrap.so");
        }
        Check(!Execute(output) && api.Uninstalls==0 && api.Discards==1,"damaged bootstrap stops before removal");
        Reset(); File.WriteAllText(staged,"interrupted");
        Check(!Execute(output) && api.Uninstalls==0 && api.Sessions==0,"truncated package stopped before session creation");
        Reset(); Sample(other,version:null,split:"config.arm64_v8a");
        Directory.Move(backup,backup+"-base");
        ((Task)Run("SaveOriginal",version,pair,0,backup,new Journal())).GetAwaiter().GetResult();
        pm.Game.SplitPublicSourceDirs=new[]{other};
        Check(Execute(backup,pair) && api.Syncs==2 && api.Uninstalls==1,"split restore staged completely");
        string savedSplit=Path.Combine(backup,Path.GetFileName(other));
        File.Copy(other,other+".good");
        Sample(other,version:null,split:"config.other");
        Reset(); pm.Game.SplitPublicSourceDirs=new[]{other};
        Check(!Execute(backup,pair) && api.Uninstalls==0 && journal.Lines.Contains("分包标识"),
            "matching filename and version cannot hide a different installed split");
        File.Copy(other+".good",other,true);
        using(var edited=ZipFile.Open(savedSplit,ZipArchiveMode.Update)) edited.CreateEntry("assets/altered");
        Reset(); pm.Game.SplitPublicSourceDirs=new[]{other};
        Check(!Execute(backup,pair) && api.Uninstalls==0 && journal.Lines.Contains("备份校验"),
            "modified split backup cannot request removal");
        File.Copy(other,savedSplit,true);
        File.Copy(staged+".good",staged,true);
        void StageSplit(string id)
        {
            string part=Path.Combine(output,Path.GetFileName(other));
            Sample(part,version:null,split:id);
        }
        StageSplit("config.other");
        Reset(); pm.Game.SplitPublicSourceDirs=new[]{other};
        Check(!Execute(output,pair) && api.Uninstalls==0 && api.Discards==1 && journal.Lines.Contains("分包标识"),
            "output split ID substitution stops before removal");
        StageSplit("config.arm64_v8a");
        Reset(); pm.Game.SplitPublicSourceDirs=new[]{other};
        Check(Execute(output,pair) && api.Syncs==2 && api.Uninstalls==1,"matching patched split set accepted");
        Reset();
        Console.WriteLine("PACKAGE_MODEL_PASS "+(count-before)+" real installs=0");

        if (System.Environment.GetEnvironmentVariable("CSTI_TEST_PIPELINE")=="1")
        {
            // Inputs are the empty manifests and stub entries created by Sample
            // in this test only. Never use a supplied game file in this path.
            string temp = Path.GetDirectoryName(output);
            string archive = Path.Combine(temp,"melondata.zip");
            string engine = Path.Combine(temp,"unity.bin");
            Directory.Move(output,output+"-stubs");
            Directory.CreateDirectory(output);
            pm.Game.SplitPublicSourceDirs=new[]{other};
            Check(((Task<bool>)Run("Prepare",archive,engine)).GetAwaiter().GetResult(),"full fixture verified inputs");
            Check((bool)Run("PatchGame",Game,1,pair,0,backup,archive,engine,temp,output,version,journal),
                  "full application and engine pipeline using generated fixtures");
            Check(Execute(output,pair) && api.Syncs==2 && api.Uninstalls==1 && api.Commits==1 &&
                HashFile(api.Outputs[0].Name)==HashFile(staged) &&
                HashFile(api.Outputs[1].Name)==HashFile(Path.Combine(output,Path.GetFileName(other))),
                "complete signed output reaches the simulated system unchanged");
            Console.WriteLine("FULL_PIPELINE_PASS staged=2 installed=0");
            Reset();
        }
    }
}
