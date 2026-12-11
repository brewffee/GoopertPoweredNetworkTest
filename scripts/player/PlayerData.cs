using Godot;

namespace gpnt.scripts.player {
    public class PlayerData {
        public long PeerId { get; init; }
        public int Slot { get; init; }
        public string Username { get; set; }
        public int AccessoryId { get; set; } = 0;
        public Color AccessoryColor { get; set; } = Colors.White;
        public bool InLobby { get; set; }
        public bool IsReady { get; set; }
    }
}