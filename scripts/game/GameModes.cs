using System.Collections.Generic;
using System.Linq;
using gpnt.scripts.game.testgame;

namespace gpnt.scripts.game {
    public static class GameModes {
        public static readonly IReadOnlyList<GameInfo> ALL = [TestGane.GAME_INFO];
        
        public static GameInfo GetGameById(int id) {
            return ALL.FirstOrDefault(game => game.Id == id);
        }
        
        public static GameInfo First() {
            return ALL[0];
        }
    }
}