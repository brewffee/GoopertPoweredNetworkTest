using System.Threading.Tasks;
using Godot;

namespace gpnt.scripts.game.testgame {
    public partial class TestGane: Game {
        public static readonly GameInfo GAME_INFO = new(0, "TestGame", "do shit", "res://scenes/game/game.tscn");
        public override GameInfo Info => GAME_INFO;

        [Export] private Button _winButton;
        [Export] private Control _winTitle;

        private bool _win;
        
        public override void _Ready() {
            base._Ready();
            _winButton.Visible = false;
        }

        public override async void StartGame() {
            Gpnt.Logger.Log("i hope you like smithereens");
            
            _winButton.Disabled = false;
            _winButton.Visible = true;
            _winButton.Pressed += async () => {
                if (_win) return;
                _win = true;
                _winTitle.Visible = true;
                Gpnt.AudioManager.PlaySound("hello");

                await Task.Delay(1000);                
                Gpnt.AudioManager.PlaySound("byebye");
                Gpnt.GameManager.NotifyGameFinished();
            };
        }
    }
}