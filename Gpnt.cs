using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using gpnt.scripts;
using gpnt.scripts.net;
using gpnt.scripts.ui;

using static gpnt.scripts.debug.Logger;

namespace gpnt {
    
    [GlobalClass]
    public partial class Gpnt: SceneTree {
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

        public static readonly string BUILD = Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown";
        public static readonly string PLATFORM = OS.GetName().ToLower();
        public static readonly string RELEASE = OS.IsDebugBuild() ? "debug" : "release";
        public static readonly string ARCH = OS.HasFeature("64") ? "x64" : OS.HasFeature("32") ? "x86" : "unknown-arch";

        public static bool Fucking { get; set; }
        
        private static Gpnt Instance => (Gpnt) Engine.GetMainLoop();
        
        private static readonly HashSet<string> _pendingTransitions = [];

        public override void _Initialize() {
            GD.Print(BUILD, PLATFORM, RELEASE, ARCH);
            GD.Print("we up we up!");
        }
        
        private static T GetAutoload<T>(string name) where T : Node {
            return Instance.Root.GetNode<T>(name);
        }

        public static string GetReleaseString() => $"{BUILD} {PLATFORM}-{RELEASE}-{ARCH}";
        public static async Task<Error> TransitionToScene(string scenePath) {
            if (Instance.CurrentScene?.SceneFilePath == scenePath || !_pendingTransitions.Add(scenePath)) {
                Log("already there bucko");
                return Godot.Error.AlreadyInUse;
            }
            
            TransitionScreen screen = GD.Load<PackedScene>(TRANSITION_SCENE).Instantiate<TransitionScreen>();
            Instance.Root.AddChild(screen);
            
            try {
                return await screen.ChangeScene(scenePath);
            } finally {
                if (IsInstanceValid(screen)) screen.QueueFree();
                _pendingTransitions.Remove(scenePath);
            }
        }

        public static void Notify(/*todo: type*/ string message, int duration = 3000, Func<bool> onClick = null) {
            NotificationManager.Notify(message, duration, onClick);
        }
    }
}
