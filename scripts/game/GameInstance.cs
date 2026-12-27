using Godot;
using gpnt.scripts.net;

namespace gpnt.scripts.game {
    public partial class GameInstance: Node2D {
        public override void _Ready() {
            Gpnt.AudioManager.StopAllSounds();
            Gpnt.AudioManager.StopMusic();
            
            Gpnt.GameManager.NotifyGameLoaded(this);
        }

        public void StartGame() { // todo: abstract
            debug.Logger.Log("it's time to blow this popscicle stand");
        }
    }
}