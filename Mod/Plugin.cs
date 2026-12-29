// SPDX-License-Identifier: GPL-3.0-only
using System.Net;
using MelonLoader;
using Island;

public static class TideEntry
{
    static Session? state;
    static Overlay? panel;
    static bool subscribed;
    public static string Start()
    {
        if (subscribed)
            return "CSTI Coop already running";
        string? storage = null;
        try
        {
            string root = MelonLoader.Utils.MelonEnvironment.UserDataDirectory;
            if (Path.IsPathRooted(root))
                storage = Path.Combine(root, "TideMods", "IslandCoop");
        }
        catch { }
        state = new Session(new Game(), storage);
        panel = new Overlay(state);
        subscribed = true;
        try
        {
            MelonEvents.OnUpdate.Subscribe(Update);
            MelonEvents.OnGUI.Subscribe(Draw);
            MelonEvents.OnApplicationQuit.Subscribe(Stop);
        }
        catch { Stop(); throw; }
        return "CSTI_COOP_READY v0.5.0-rc.1 - multiplayer off until Host or Join";
    }
    public static string Scene(int n, string name)
    {
        state?.Reset();
        return "Coop reset for scene " + n;
    }
    static void Draw()
    {
        try
        {
            panel?.Draw();
        }
        catch (Exception e) { panel = null; state?.Close("GUI unavailable"); Log("GUI " + e.GetBaseException().GetType().Name); }
    }
    static void Update()
    {
        try
        {
            state?.Tick();
        }
        catch (Exception e) { state?.Close("Update stopped"); Log(e.GetBaseException().GetType().Name); }
    }
    public static void Stop()
    {
        state?.Close("Offline");
        state = null;
        panel = null;
        if (subscribed)
        {
            subscribed = false;
            MelonEvents.OnUpdate.Unsubscribe(Update);
            MelonEvents.OnGUI.Unsubscribe(Draw);
            MelonEvents.OnApplicationQuit.Unsubscribe(Stop);
        }
    }
    public static void Log(string s)
    {
        try
        {
            MelonLogger.Msg("[CSTI-Coop] " + s);
        }
        catch { }
    }
}
namespace Island
{
    public sealed partial class Session(Game game, string? storagePath = null)
    {
        public Game Game { get; } = game;
        Server? server;
        Peer? peer;
        long origin, deadline, nextRead, lastValid;
        Ledger ledger = new();
        float pending;
        bool effects, readInterrupted;
        string diagnostic = "";
        long nextDiagnostic;
        string? sessionKey;
        string? journalDir;
        Job job;
        public Signal Call
        {
            get; private set;
        }
        public void SignalNext()
        {
            if (Active)
            {
                Call = (Signal)(((int)Call + 1) % 7);
                nextRead = 0;
            }
        }
        public void ClearSignal()
        {
            Call = Signal.None;
            nextRead = 0;
        }
        public string EffectMessage { get; private set; } = "";
        public bool Active => server != null || peer != null;
        public bool Host => server != null;
        public int Port => server?.Port ?? 0;
        public bool Visible;
        public bool Effects => effects;
        public Job Job => job;
        public float Applied
        {
            get; private set;
        }
        public string Address { get; private set; } = "";
        public string Code => server?.Code ?? "";
        public string Identity => server?.Identity ?? "";
        public string Verification => server != null ? Transport.ShortCode(Identity) : peer?.Verification ?? "";
        public bool ConfirmHost(string shown) => peer?.Confirm(shown) == true;
        public string Message { get; private set; } = "Open a save to play";
        public Reading? Current
        {
            get; private set;
        }
        public View? Board
        {
            get; private set;
        }
        public void Close(string reason)
        {
            server?.Dispose();
            server = null;
            peer?.Dispose();
            peer = null;
            ClearCamp();
            readInterrupted = false;
            sessionKey = null;
            journalDir = null;
            Board = null;
            effects = false;
            pending = 0;
            Applied = 0;
            job = Job.Work;
            deadline = 0;
            ClearSignal();
            EffectMessage = "";
            Message = reason;
        }
        public void Reset()
        {
            Close("Open a save to play");
            Current = null;
            nextRead = 0;
            diagnostic = "";
            nextDiagnostic = 0;
        }
        public void Begin(IPAddress? ip = null, string pin = "", IPAddress? bind = null, int port = Wire.Port)
        {
            if (Active)
                return;
            var r = Game.Read(job, deadline, false);
            if (r == null || Game.Busy)
            {
                Message = Game.State;
                return;
            }
            try
            {
                origin = r.Clock;
                Current = r;
                lastValid = Room.Now;
                ledger = new();
                sessionKey = Game.SaveKey;
                if (sessionKey != null && storagePath != null)
                    journalDir = Path.Combine(storagePath, "saves", sessionKey);
                if (ip == null)
                {
                    Camp? camp = null;
                    if (journalDir != null)
                        camp = new Camp(Path.Combine(journalDir, "camp-" + Island + ".json"));
                    server = new Server(r, bind ?? IPAddress.Any, port, camp);
                    Address = bind?.ToString() ?? Wire.Address();
                    Message = "Hosting";
                    Board = server.Publish(r);
                }
                else
                {
                    peer = new Peer(r, ip, pin, port);
                    Message = "Connecting";
                }
                nextRead = 0;
            }
            catch (InvalidDataException) { Close("Check camp data"); }
            catch (Refused e) { Close(e.Message); }
            catch (System.Text.Json.JsonException) { Close("Camp data unreadable"); }
            catch (Exception e) { Close("LAN unavailable"); TideEntry.Log("LAN " + e.GetBaseException().GetType().Name); }
        }
        public void Plan(Job next, int steps)
        {
            if (Current == null || !Active)
                return;
            job = next;
            deadline = Math.Clamp(Math.Max(deadline, Current.Clock) + (long)steps * Current.Scale,
                                 Current.Clock, Current.Clock + Current.Scale * Current.Daily);
            nextRead = 0;
        }
        public void ToggleEffects()
        {
            if (!Active || Current == null)
                return;
            if (!effects && !Game.CanApply())
            {
                EffectMessage = "Stat unavailable / busy";
                return;
            }
            effects = !effects;
            pending = 0;
            nextRead = 0;
            EffectMessage = "";
        }
        public void Tick()
        {
            long now = Room.Now;
            if ((!Active && !Visible) || now < nextRead)
                return;
            nextRead = now + (Active ? 200 : 800);
            var r = Game.Read(job, deadline, effects);
            if (r != null && Active)
            {
                if (readInterrupted)
                    r = r with
                    {
                        Continuous = false
                    };
                r = Enrich(r, now);
                readInterrupted = false;
            }
            Current = r;
            if (storagePath != null && (Visible || Active))
            {
                string diagnosis = r == null ? "CSTI_GAME_WAIT " + Game.State : "CSTI_GAME_READY";
                string identity = diagnosis + "|" + Game.SaveKey;
                if (diagnostic != identity && now >= nextDiagnostic && (Game.Idle || r == null))
                {
                    nextDiagnostic = now + 1500;
                    try
                    {
                        Directory.CreateDirectory(storagePath);
                        string line = diagnosis + (r != null ? " " + Game.CheckApi(r) : "");
                        File.WriteAllText(Path.Combine(storagePath, "runtime.txt"), DateTime.Now.ToString("s") + " " + line + "\n");
                        diagnostic = identity;
                        TideEntry.Log(line);
                    }
                    catch { }
                }
            }
            if (r == null)
            {
                if (Active)
                    readInterrupted = true;
                if (Active && now - lastValid > 10000)
                    Close("Game paused - rejoin");
                return;
            }
            lastValid = now;
            if (!Active)
                return;
            try
            {
                if (sessionKey != Game.SaveKey)
                    throw new Refused("Save slot changed - rejoin");
                if (r.Clock < origin)
                    throw new Refused("Clock reversed - rejoin");
                if (server != null)
                {
                    if (Volatile.Read(ref server.Fault) is string fault)
                        throw new Refused(fault);
                    Board = server.Publish(r);
                }
                if (peer != null)
                {
                    peer.Publish(r);
                    if (peer.Worker.IsCompleted)
                    {
                        Close(peer.Status);
                        return;
                    }
                    Message = peer.Status;
                    if (Message != "Online")
                        return;
                    Board = peer.Snapshot;
                }
                if (Board == null)
                    return;
                SyncCamp(r, Board, now);
                pending += ledger.Accept(Board, r, r.Clock - origin);
                if (effects && !Game.Busy && pending > 0 && Trade?.Pending == null && Game.CanApply())
                {
                    float requested = pending;
                    pending = 0;
                    try
                    {
                        Applied += Game.Apply(requested);
                    }
                    catch (Exception) { effects = false; EffectMessage = "Bond stopped"; TideEntry.Log("Bond write disabled"); }
                }
            }
            catch (Refused e) { Close(e.Message); }
            catch (Exception e) { Close("Sync stopped"); TideEntry.Log("Sync " + e.GetBaseException().GetType().Name); }
        }
    }
}
