using System.Linq;
using Godot;

namespace gpnt.scripts.game {
    public record GameInfo(int Id, string Name, string Description, string ScenePath, int[] PreferredPlayers = null) {
        // accepted player counts for this game, [2,4] would need multiples of two to play, while [2,3,4] accepts any valid count
        public int[] PreferredPlayers { get; } = PreferredPlayers is { Length: > 0 } ? PreferredPlayers : [2, 3, 4];
        
        public string GetPlayerCountString() {
            int min = PreferredPlayers.Min();
            int max = PreferredPlayers.Max();

            return min == max ? $"{min} Players" : $"{min}-{max} Players";
        }
    }
    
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