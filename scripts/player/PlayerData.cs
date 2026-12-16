using Godot;
using Godot.Collections;

namespace gpnt.scripts.player {
    public class PlayerData {
        public enum AccessorySlot {
            Hat = 0,
            Face = 1,
            Body = 2
        }
        
        public long PeerId { get; init; }
        public int Slot { get; set; }
        public string Username { get; set; }
        public Array<int> AccessoryIds { get; set; } = [0, 0, 0];
        public Color Color { get; set; } = Colors.White;
        public bool InLobby { get; set; }
        public bool IsReady { get; set; }

        public Dictionary Serialize() {
            return new Dictionary {
                { "peer_id", PeerId },
                { "slot", Slot },
                { "username", Username },
                { "accessory_ids", AccessoryIds },
                { "color", Color },
                { "in_lobby", InLobby },
                { "ready", IsReady }
            };
        }

        public static PlayerData Deserialize(Dictionary data) {
            return new PlayerData {
                PeerId = (long) data["peer_id"],
                Slot = (int) data["slot"],
                Username = (string) data["username"],
                AccessoryIds = (Array<int>) data["accessory_ids"],
                Color = (Color) data["color"],
                InLobby = (bool) data["in_lobby"],
                IsReady = (bool) data["ready"]
            };
        }

        public void Update(Dictionary data) {
            Slot = (int) data["slot"];
            Username = (string) data["username"];
            AccessoryIds = (Array<int>) data["accessory_ids"];
            Color = (Color) data["color"];
            InLobby = (bool) data["in_lobby"];
            IsReady = (bool) data["ready"];
        }
        
        public int GetAccessory(AccessorySlot slot) {
            return AccessoryIds[(int) slot];
        }

        public void SetAccessory(AccessorySlot slot, int accessoryId) {
            AccessoryIds[(int) slot] = accessoryId;
        }
    }
}
