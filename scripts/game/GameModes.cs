using System.Collections.Generic;
using System.Linq;
using gpnt.scripts.game.testgame;

namespace gpnt.scripts.game {
    public static class GameModes {
       
        public static readonly IReadOnlyList<GameInfo> ALL = [TestGane.GAME_INFO,
            #if DEBUG
            new(1, "TestGame2", "do shit 2", "res://scenes/game/game.tscn", [2, 4]),
            new(2, "TestGame3", "do more cool shit", "res://scenes/game/game.tscn", [4]),
            new(3, "wont load", "game cant load", "", [2,3,4]),
            new(4, "bad count", "", "res://scenes/game/game.tscn", [0])
            #endif
        ];
        
        public static GameInfo GetGameById(int id) {
            return ALL.FirstOrDefault(game => game.Id == id);
        }
        
        public static GameInfo First() {
            return ALL[0];
        }
    }
}