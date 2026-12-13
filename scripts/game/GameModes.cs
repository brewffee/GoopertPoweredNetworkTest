namespace gpnt.scripts.game {
    public static class GameModes {
        public static readonly Game GameA = new(0, "Game A", "res://scenes/game/game.tscn");
        public static readonly Game GameB = new(1, "Game B", "res://scenes/game/game.tscn");
        
        public static Game GetGameById(int id) {
            return id switch {
                0 => GameA,
                1 => GameB,
                _ => null
            };
        }
    }
}
