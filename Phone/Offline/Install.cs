// SPDX-License-Identifier: GPL-3.0-only
// IslandCoop 2026-12-30. One explicit, private callback per system operation.
using System;
using System.IO;
using System.Threading.Tasks;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Runtime;
using Microsoft.Maui.ApplicationModel;
using MelonLoader.Installer.Core;

namespace MelonLoader.Installer.App.Utils;

internal static partial class IslandOffline
{
    const string Operation = "local.island.coop.PACKAGE_OPERATION";
    const string InstallStatus = "android.content.pm.extra.STATUS";
    const string InstallPackage = "android.content.pm.extra.PACKAGE_NAME";
    const string Confirmation = "android.intent.extra.INTENT";
    const int MissingStatus = -999;
    const int NoPrompt = -998;
    const int WrongPackage = -997;
    const int WaitLimit = 300000;
    static readonly object packageGate = new object();
    static bool changingPackage, confirming;
    static TaskCompletionSource<int> reply;
    static string activeRequest;

    static IntentSender Receiver(Type service, string request, int code)
    {
        var context = Application.Context;
        var intent = new Intent(context, service);
        intent.PutExtra(Operation, request);
        // Android supplies status and confirmation extras. The service is
        // non-exported and explicit. Replace any abandoned request of this kind.
        var pending = PendingIntent.GetService(context, code, intent,
            PendingIntentFlags.CancelCurrent | PendingIntentFlags.Mutable);
        var sender = pending?.IntentSender;
        if (sender == null) throw new InvalidOperationException("无法创建系统安装回调  已停止");
        return sender;
    }

    static void ExpectReply(string request)
    {
        lock (packageGate)
        {
            confirming = false;
            activeRequest = request;
            reply = new TaskCompletionSource<int>();
        }
    }

    public static void PackageResult(Intent result)
    {
        lock (packageGate)
        {
            if (reply == null || reply.Task.IsCompleted || result == null) return;
            try
            {
                if (result.GetStringExtra(Operation) != activeRequest) return;
                var target = result.GetStringExtra(InstallPackage);
                if (target != null && target != Game) { reply.TrySetResult(WrongPackage); return; }
                int status = result.GetIntExtra(InstallStatus, MissingStatus);
                if (status != -1) { reply.TrySetResult(status); return; }
                if (confirming) return;
                var activity = Platform.CurrentActivity;
                var prompt = result.GetParcelableExtra(Confirmation) as Intent;
                if (prompt == null || activity == null || activity.IsFinishing || activity.IsDestroyed)
                {
                    reply.TrySetResult(NoPrompt);
                    return;
                }
                confirming = true;
                prompt.AddFlags(ActivityFlags.NewTask);
                activity.StartActivity(prompt);
            }
            catch (Exception) { reply.TrySetResult(NoPrompt); }
        }
    }

    static string ExplainStatus(int status)
    {
        if (status == 1) return "系统报告失败";
        if (status == 2) return "被系统或设备策略阻止";
        if (status == 3) return "用户取消或系统中止";
        if (status == 4) return "安装包无效";
        if (status == 5) return "与现有应用或签名冲突";
        if (status == 6) return "存储空间不足或不可用";
        if (status == 7) return "设备不兼容";
        if (status == 8) return "系统操作超时";
        if (status == NoPrompt) return "无法打开系统确认界面";
        if (status == WrongPackage) return "系统返回了其他应用的结果";
        if (status == MissingStatus) return "系统未返回操作状态";
        return "无法识别的系统结果 " + status.ToString();
    }

    static void WaitForReply(string step, int milliseconds)
    {
        Task<int> task;
        lock (packageGate) task = reply.Task;
        bool finished = task.Wait(milliseconds);
        lock (packageGate)
        {
            activeRequest = null;
            reply = null;
            confirming = false;
        }
        if (!finished) throw new InvalidOperationException(step + "等待超时  请先核对系统状态  不会自动重试");
        if (task.Result != 0) throw new InvalidOperationException(step + "已停止  " + ExplainStatus(task.Result));
    }

    // The upstream .NET bindings trimmed PackageInstaller.AbandonSession.
    // Use the public API 21 method through the existing Android JNI bindings.
    static void DiscardSession(PackageInstaller installer, int sessionId)
    {
        IntPtr type = JNIEnv.GetObjectClass(installer.Handle);
        try
        {
            var abandon = JNIEnv.GetMethodID(type, "abandonSession", "(I)V");
            if (abandon == IntPtr.Zero) throw new InvalidOperationException("系统无法清理安装会话");
            JNIEnv.CallVoidMethod(installer.Handle, abandon, new JValue[] { new JValue(sessionId) });
        }
        finally { JNIEnv.DeleteLocalRef(type); }
    }

    static void StageApks(PackageInstaller.Session session, string[] files, bool patched, int expected, string[] splits)
    {
        var names = new string[files.Length];
        for (int i = 0; i < files.Length; ++i)
        {
            using var file = File.OpenRead(files[i]);
            if (CheckArchive(file, i == 0, patched, names, i) != expected)
                throw new InvalidDataException("安装包与原版应用版本不一致  已停止");
            if (names[i] != splits[i])
                throw new InvalidDataException("安装分包标识与原版不匹配  已停止");
            file.Position = 0;
            using var output = session.OpenWrite((i + 1).ToString() + ".apk", 0, file.Length);
            file.CopyTo(output);
            output.Flush();
            session.Fsync(output);
        }
    }

    static void Note(IPatchLogger log, string message)
    {
        // A full log volume or a destroyed console cannot interrupt a staged
        // installation after the system already removed the previous app.
        try { log.Log(message); }
        catch (Exception) { }
    }

    // PatchRunner dispatches patch and restore to worker tasks. The UI thread
    // remains available for the OS confirmation and result callbacks.
    public static Task<bool> RunInstall(string package, int source, string[] paths, string backup, int status,
                                       string folder, IPatchLogger log, Type service)
    {
        if (MainThread.IsMainThread) throw new InvalidOperationException("请返回后重试  不能在界面线程等待系统确认");
        lock (packageGate)
        {
            if (changingPackage) return Task.FromResult(false);
            changingPackage = true;
        }
        bool removed = false, requested = false, done = false;
        int sessionId = -1;
        PackageInstaller installer = null;
        PackageInstaller.Session session = null;
        try
        {
            CheckSelection(package, source, null);
            var manager = Application.Context.PackageManager;
            CheckInstalled(manager, paths);
            bool patch = folder == Path.Combine(WorkRoot(), "patch_temp", Game, "output");
            if (string.IsNullOrEmpty(backup) || !patch && folder != backup)
                throw new InvalidOperationException("无法识别安装目录");
            if (!patch && status != 1)
                throw new InvalidOperationException("当前应用没有安装框架  无需还原");
            var original = status == 0 ? InDirectory(backup, paths, false) : PatchInputs(paths, status, backup);
            var files = patch ? InDirectory(folder, paths, true) : original;
            var splits = new string[original.Length];
            int version = InspectSet(original, false, true, splits);
            if (status == 1 && !File.Exists(Path.Combine(backup, BackupList)))
                log.Log("旧版应用备份没有历史校验记录  只能核对应用版本和分包信息  请确认另有完整安装包");
            CheckArm64(original);
            if (patch)
            {
                if (status == 0)
                {
                    string record = "";
                    for (int i = 0; i < paths.Length; ++i) record += CompareBackup(paths[i], original[i]);
                    BackupRecord(backup, record, false);
                }
                CheckArm64(files);
            }

            log.Log("正在将全部安装包写入系统  尚未请求卸载");
            installer = manager.PackageInstaller;
            using var parameters = new PackageInstaller.SessionParams(PackageInstallMode.FullInstall);
            parameters.SetInstallReason(PackageInstallReason.User);
            sessionId = installer.CreateSession(parameters);
            session = installer.OpenSession(sessionId);
            StageApks(session, files, patch, version, splits);

            string uninstallKey = Guid.NewGuid().ToString();
            string installKey = Guid.NewGuid().ToString();
            var uninstallResult = Receiver(service, uninstallKey, 6171);
            var installResult = Receiver(service, installKey, 6172);
            CheckInstalled(manager, paths);
            log.Log("安装包已写入  请在系统页面确认或取消卸载");
            ExpectReply(uninstallKey);
            requested = true;
            installer.Uninstall(Game, uninstallResult);
            WaitForReply("卸载", WaitLimit);
            removed = true;
            ConfirmState(manager, false);
            Note(log, "系统已确认卸载  请按提示确认安装");
            ExpectReply(installKey);
            session.Commit(installResult);
            WaitForReply("安装", WaitLimit);
            ConfirmState(manager, true);
            done = true;
            Note(log, "系统已确认安装成功");
            return Task.FromResult(true);
        }
        catch (Exception error)
        {
            Note(log, error.Message);
            if (removed) Note(log, "卸载已完成  请先核对应用状态  若游戏缺失请使用自己的原版安装包重装并恢复存档和 OBB");
            else if (requested) Note(log, "请先检查游戏是否仍在  本次不会继续安装或自动重试");
            else Note(log, "未请求卸载游戏  请检查安装权限和可用空间");
            return Task.FromResult(false);
        }
        finally
        {
            try
            {
                if (sessionId >= 0 && !done)
                {
                    try { DiscardSession(installer, sessionId); }
                    catch (Exception) { Note(log, "系统未确认清理临时安装会话"); }
                }
                try { session?.Close(); }
                catch (Exception) { Note(log, "系统未确认关闭临时安装会话"); }
            }
            finally
            {
                lock (packageGate)
                {
                    reply = null;
                    activeRequest = null;
                    changingPackage = false;
                    confirming = false;
                }
            }
        }
    }
}
