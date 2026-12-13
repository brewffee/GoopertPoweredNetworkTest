namespace gpnt.scripts.game {
    public class Game(int id, string name, string path) {
        public int Id { get; } = id;
        public string Name { get; } = name;
        public string ScenePath { get; } = path;
    }
}
