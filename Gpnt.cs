using System.Threading.Tasks;
using Godot;
using gpnt.scripts;
using gpnt.scripts.net;
using gpnt.scripts.ui;

namespace gpnt {
    
    [GlobalClass]
    public partial class Gpnt: SceneTree {
        private static TransitionScreen TransitionScreen => GetAutoload<TransitionScreen>("TransitionScreen");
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

        public static readonly Color MENU_COLOR = new(0.77f, 0.51f, 0.33f);

        public static bool Fucking { get; set; }
        
        private static Gpnt Instance => (Gpnt) Engine.GetMainLoop();

        public override void _Initialize() {
            GD.Print("we up we up!");
        }
        
        private static T GetAutoload<T>(string name) where T : Node {
            return Instance.Root.GetNode<T>(name);
        }

        public static Task<Error> TransitionToScene(string scenePath) {
            return TransitionScreen.ChangeScene(scenePath);
        }

        public static void Notify(/*todo: type*/ string message, int duration = 3000) {
            NotificationManager.Notify(message, duration);
        }
    }
}
