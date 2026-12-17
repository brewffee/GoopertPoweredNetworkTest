using Godot;
using Godot.Collections;

namespace gpnt.scripts.player {
    public class PlayerData {
        public static class Accessory {
            public enum Slot {
                Hat,
                Face,
                Body
            }

            public const int MAX_HATS = 2;
            public const int MAX_FACES = 2;
            public const int MAX_BODIES = 2;

            public static Array<int> Randomize() {
                return [
                    GD.RandRange(0, MAX_HATS - 1),
                    GD.RandRange(0, MAX_FACES - 1),
                    GD.RandRange(0, MAX_BODIES - 1)
                ];
            }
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
        
        public int GetAccessory(Accessory.Slot slot) {
            return AccessoryIds[(int) slot];
        }

        public void SetAccessory(Accessory.Slot slot, int accessoryId) {
            AccessoryIds[(int) slot] = accessoryId;
        }
    }
}
