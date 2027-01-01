using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using gpnt.scripts;
using gpnt.scripts.net;
using gpnt.scripts.ui;

using Logger = gpnt.scripts.debug.Logger;
using Direction = gpnt.scripts.ui.TransitionScreen.Direction;

namespace gpnt {
    
    [GlobalClass]
    public partial class Gpnt: SceneTree {
        public static Logger Logger { get; } = new();
        
        private static NotificationManager NotificationManager => GetAutoload<NotificationManager>("NotificationManager");
        
        public static AudioManager AudioManager => GetAutoload<AudioManager>("AudioManager");
        public static MultiplayerManager MultiplayerManager => GetAutoload<MultiplayerManager>("MultiplayerManager");
        public static PlayerManager PlayerManager => GetAutoload<PlayerManager>("PlayerManager");
        public static LobbyManager LobbyManager => GetAutoload<LobbyManager>("LobbyManager");
        public static GameManager GameManager => GetAutoload<GameManager>("GameManager");
        
        public static Settings Settings => GetAutoload<Settings>("Settings");

        public static Cursor Cursor => GetAutoload<Cursor>("Cursor");
        
        public const string MENU_SCENE = "res://scenes/menu.tscn";
        public const string LOBBY_SCENE = "res://scenes/lobby.tscn";
        
        private const string TRANSITION_SCENE = "res://ui/screens/transition.tscn";

        public static readonly Color MENU_COLOR = new(0.77f, 0.51f, 0.33f);
        public static readonly Color LOBBY_COLOR = new(0.52f, 0.57f, 0.72f);

        public static readonly string BUILD = Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown";
        public static readonly string PLATFORM = OS.GetName().ToLower();
        public static readonly string RELEASE = OS.IsDebugBuild() ? "debug" : "release";
        public static readonly string ARCH = OS.HasFeature("64") ? "x64" : OS.HasFeature("32") ? "x86" : "unknown-arch";

        public static bool Fucking { get; set; }
        public static bool Frozen { get; set; }
        
        private static Gpnt Instance => (Gpnt) Engine.GetMainLoop();
        
        private static readonly HashSet<string> _pendingTransitions = [];

        public override void _Initialize() { 
            Logger.Log($"running release: {(OS.IsDebugBuild() ? "debug" : "release")}");
            Logger.Log("we up we up!");
        }

        public static void Freeze() {
            Frozen = !Frozen;
            Logger.Log($"freeze called, {Frozen}");
            Instance.Paused = Frozen;
            Instance.SetMultiplayerPollEnabled(!Frozen);
        }

        private static T GetAutoload<T>(string name) where T : Node {
            return Instance.Root.GetNode<T>(name);
        }

        public static string GetReleaseString() => $"{BUILD} {PLATFORM}-{RELEASE}-{ARCH}";
        public static async Task<Error> TransitionToScene(string scenePath, Action onFinish = null, Direction dir = Direction.Left) {
            if (Instance.CurrentScene?.SceneFilePath == scenePath || !_pendingTransitions.Add(scenePath)) {
                Logger.Log("already there bucko");
                return Error.AlreadyInUse;
            }
            
            TransitionScreen screen = GD.Load<PackedScene>(TRANSITION_SCENE).Instantiate<TransitionScreen>();
            Instance.Root.AddChild(screen);
            
            try {
                return await screen.ChangeScene(scenePath, onFinish, dir);
            } finally {
                if (IsInstanceValid(screen)) screen.QueueFree();
                _pendingTransitions.Remove(scenePath);
            }
        }

        public static void Notify(/*todo: type*/ string message, int duration = 3000, Action onClick = null) {
            NotificationManager.Notify(message, duration, onClick);
        }

        public static void NotifySong(string song) {
            NotificationManager.NotifySong(song);
        }
    }
}
