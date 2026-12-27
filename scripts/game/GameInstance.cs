using Godot;
using gpnt.scripts.net;

namespace gpnt.scripts.game {
    public partial class GameInstance: Node2D {
        private GameManager _gm;
        private AudioManager _am;
        
        public override void _Ready() {
            _gm = GetTree().Root.GetNode<GameManager>("GameManager");
            _am = GetTree().Root.GetNode<AudioManager>("AudioManager");
            
            _am.StopAllSounds();
            _am.StopMusic();
            
            _gm.NotifyGameLoaded(this);
        }

        public void StartGame() { // todo: abstract
            debug.Logger.Log("it's time to blow this popscicle stand");
        }
    }
}