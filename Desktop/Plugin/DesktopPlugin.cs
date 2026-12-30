// SPDX-License-Identifier: GPL-3.0-only
using BepInEx;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace Island;

[BepInPlugin("io.github.ancientmoon142.islandcoop", "IslandCoop", "0.6.0.1")]
[BepInProcess("Card Survival - Tropical Island.exe")]
public sealed class DesktopPlugin : BaseUnityPlugin
{
    Session? session;
    Overlay? panel;
    InputShield? shield;
    bool resumeBackground;

    void OnEnable()
    {
        if (session != null)
            return;
        var lang = Config.Bind("Interface", "Chinese",
            Application.systemLanguage is SystemLanguage.Chinese or SystemLanguage.ChineseSimplified or SystemLanguage.ChineseTraditional,
            "Use the Chinese interface. Also switchable in game.");
        var tab = Config.Bind("Interface", "ShowButton", true, "Show a compact Co-op button while collapsed. F8 always works.");
        var store = Path.Combine(Paths.ConfigPath, "IslandCoop");
        session = new Session(new Game(), store, message => Logger.LogInfo(message));
        panel = new Overlay(session) { ShowButton = tab.Value, LanguageChanged = chinese => lang.Value = chinese };
        panel.SetLanguage(lang.Value);
        SceneManager.sceneLoaded += OnScene;
        Logger.LogInfo("IslandCoop desktop 0.6.0-rc.1   protocol " + Wire.Version + "   F8   offline");
    }

    void OnScene(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single)
            return;
        session?.Reset();
        panel?.ForgetRoom();
        Background(false);
    }

    void Background(bool online)
    {
        if (online && !Application.runInBackground)
        {
            Application.runInBackground = true;
            resumeBackground = true;
        }
        else if (!online && resumeBackground)
        {
            Application.runInBackground = false;
            resumeBackground = false;
        }
    }

    void Update()
    {
        if (session == null)
            return;
        try
        {
            session.Tick();
            Background(session.Active);
        }
        catch (Exception ex)
        {
            session.Close("Update stopped");
            Background(false);
            Logger.LogError("Co-op update: " + ex.GetBaseException().GetType().Name);
        }
    }

    void OnGUI()
    {
        if (panel == null)
            return;
        int previous = GUI.depth;
        try
        {
            GUI.depth = -1000;
            panel.Draw();
            if (Event.current.type == EventType.Repaint)
                (shield ??= new InputShield(message => Logger.LogWarning(message))).Fit(panel.Bounds);
        }
        catch (ExitGUIException) { throw; }
        catch (Exception ex)
        {
            Logger.LogError("Co-op GUI: " + ex.GetBaseException().GetType().Name);
            OnDisable();
        }
        finally { GUI.depth = previous; }
    }

    void OnApplicationQuit() => OnDisable();
    void OnDisable()
    {
        SceneManager.sceneLoaded -= OnScene;
        session?.Close("Offline");
        session = null;
        panel?.Release();
        panel = null;
        shield?.Dispose();
        shield = null;
        Background(false);
    }
}
