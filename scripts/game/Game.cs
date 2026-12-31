using Godot;

namespace gpnt.scripts.game {
    public record GameInfo(int Id, string Name, string Description, string ScenePath, int MinPlayers = 2, int MaxPlayers = 4);
    
    public abstract partial class Game: Node2D {
        public abstract GameInfo Info { get; }

        public abstract void StartGame();
        
        public override void _Ready() {
            Gpnt.AudioManager.StopAllSounds();
            Gpnt.AudioManager.StopMusic();

            Gpnt.GameManager.NotifyGameLoaded(this);
        }
    }
}