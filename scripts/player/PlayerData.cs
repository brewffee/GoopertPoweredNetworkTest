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
            
            public static readonly string[] HATS = ["None", "Top Hat", "Little Man", "Alien"];
            public static readonly string[] FACES = ["None", "Shades", "Shutters", "Blindfold"];
            public static readonly string[] BODIES = ["None", "Tie", "Scarf", "Medal"];
            
            public static string[] GetAccessories(Slot slot) {
                return slot switch {
                    Slot.Hat => HATS,
                    Slot.Face => FACES,
                    Slot.Body => BODIES,
                    _ => []
                };
            }
            
            public static Array<int> Randomize() {
                return [
                    GD.RandRange(0, HATS.Length - 1),
                    GD.RandRange(0, FACES.Length - 1),
                    GD.RandRange(0, BODIES.Length - 1)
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
        
        public static Color GetDefaultColor(int slot) {
            return slot switch {
                1 => Colors.IndianRed,
                2 => Colors.RoyalBlue,
                3 => Colors.Goldenrod,
                4 => Colors.MediumSeaGreen,
                _ => Colors.White
            };
        }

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
