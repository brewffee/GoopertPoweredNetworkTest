using Godot;
using Godot.Collections;

namespace gpnt.scripts.player {
    public class PlayerData {
        public long PeerId { get; init; }
        public int Slot { get; init; }
        public string Username { get; set; }
        public int AccessoryId { get; set; } = 0;
        public Color AccessoryColor { get; set; } = Colors.White;
        public bool InLobby { get; set; }
        public bool IsReady { get; set; }
        
        public Dictionary Serialize() {
            return new Dictionary {
                { "peer_id", PeerId },
                { "slot", Slot },
                { "username", Username },
                { "accessory_id", AccessoryId },
                { "accessory_color", AccessoryColor },
                { "in_lobby", InLobby },
                { "ready", IsReady }
            };
        }
        
        public static PlayerData Deserialize(Dictionary data) {
            return new PlayerData {
                PeerId = (long) data["peer_id"],
                Slot = (int) data["slot"],
                Username = (string) data["username"],
                AccessoryId = (int) data["accessory_id"],
                AccessoryColor = (Color) data["accessory_color"],
                InLobby = (bool) data["in_lobby"],
                IsReady = (bool) data["ready"]
            };
        }
        
        public void Update(Dictionary data) {
            Username = (string) data["username"];
            AccessoryId = (int) data["accessory_id"];
            AccessoryColor = (Color) data["accessory_color"];
            InLobby = (bool) data["in_lobby"];
            IsReady = (bool) data["ready"];
        }
    }
}