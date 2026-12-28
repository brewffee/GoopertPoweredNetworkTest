using System.Threading.Tasks;

namespace gpnt.scripts.game.testgame {
    public partial class TestGane: Game {
        public static readonly GameInfo GAME_INFO = new(0, "TestGame", "res://scenes/game/game.tscn");
        public override GameInfo Info => GAME_INFO;

        public async override void StartGame() {
            debug.Logger.Log("i hope you like smithereens");
            await Task.Delay(3000);
            Gpnt.GameManager.NotifyGameFinished();
        }
    }
}