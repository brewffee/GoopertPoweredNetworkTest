using Godot;

namespace gpnt.scripts.player {
    public partial class Player: Node {
        public long PeerId { get; set; }
        public int Slot { get; set; }
        public string Username { get; set; }
        public int AccessoryId { get; set; } = 0;
        public Color AccessoryColor { get; set; } = Colors.White;
        public bool InLobby { get; set; }
        public bool IsReady { get; set; }
    }
}