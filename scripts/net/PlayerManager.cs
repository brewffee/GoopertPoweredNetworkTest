using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Godot.Collections;
using gpnt.scripts.player;

namespace gpnt.scripts.net {
    public partial class PlayerManager: Node {
        private const double PING_INTERVAL = 0.5;
        
        public System.Collections.Generic.Dictionary<long, PlayerData> Players { get; } = new();
        public PlayerData LocalPlayer => Multiplayer.MultiplayerPeer == null ? null : Players.GetValueOrDefault(Multiplayer.GetUniqueId());
        public PlayerData HostPlayer => Players.GetValueOrDefault(1);
        
        private double _pingTimer;
        private bool _receivedInitialPlayerList;
        private readonly HashSet<long> _pendingSetup = [];
        
        public event Action<long> PlayerConnected;
        public event Action<long> PlayerDisconnected;
        public event Action PlayersChanged;
        public event Action PingUpdated;
        
        public override void _Process(double delta) {
            if (Multiplayer.MultiplayerPeer == null) return;
            
            _pingTimer += delta;
            if (_pingTimer < PING_INTERVAL) return;
            
            _pingTimer = 0;
            PingUpdated?.Invoke();
        }
        
        public void CreateHostPlayer() {
            Players[1] = CreatePlayer(1, 1);
            PlayersChanged?.Invoke();
        }
        
        public void AddPlayer(long peerId) {
            if (!Multiplayer.IsServer() || Players.ContainsKey(peerId)) return;
            
            int slot = 1;
            while (Players.Values.Any(player => player.Slot == slot)) slot++;
            
            Players[peerId] = CreatePlayer(peerId, slot);
            _pendingSetup.Add(peerId);
            
            Gpnt.Logger.Log($"player joined lobby: {peerId} slot {slot}");
            PlayerConnected?.Invoke(peerId);
            PlayersChanged?.Invoke();
        }
        
        private static PlayerData CreatePlayer(long peerId, int slot) {
            return new PlayerData {
                PeerId = peerId,
                Slot = slot,
                Username = $"Player{slot}",
                InLobby = true,
                Color = GetDefaultColor(slot),
                AccessoryIds = PlayerData.Accessory.Randomize()
            };
        }

        public PlayerData[] GetPlayersBySlot() {
            PlayerData[] players = new PlayerData[Gpnt.LobbyManager.RoomSize];
            
            foreach (PlayerData player in Players.Values.Where(player => player.Slot > 0 && player.Slot <= players.Length)) {
                players[player.Slot - 1] = player;
            }
            
            return players;
        }

        public void RemovePlayer(long peerId, bool notifyChange = true) {
            if (!Players.Remove(peerId, out PlayerData player)) return;
            _pendingSetup.Remove(peerId);
            
            Gpnt.Logger.Log($"player gonerd: {peerId} ({player.Username}, slot {player.Slot})");
            
            if (Multiplayer.IsServer()) {
                Rpc(MethodName.NotifyPlayerLeft, player.Username);
                
                foreach (PlayerData other in Players.Values.Where(other => other.Slot > player.Slot)) {
                    other.Slot--;
                    Gpnt.Logger.Log($"scooting {other.Username} to slot {other.Slot}");
                }
            }

            PlayerDisconnected?.Invoke(peerId);
            
            if (notifyChange) {
                PlayersChanged?.Invoke();
            }
        }

        [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true)]
        private void NotifyPlayerLeft(string username) {
            Gpnt.Notify($"{username} has left the lobby", 8000);
        }

        public void ClearPlayers(bool notifyChange = true) {
            Players.Clear();
            _receivedInitialPlayerList = false;
            _pendingSetup.Clear();
            _pingTimer = 0;
            
            if (notifyChange) {
                PlayersChanged?.Invoke();
            }
        }

        public void KickPlayer(long peerId) {
            if (!Multiplayer.IsServer() || peerId == 1 || !Players.ContainsKey(peerId)) return;
            
            Gpnt.Logger.Log($"making {peerId} walk thee plank");
            Multiplayer.MultiplayerPeer.DisconnectPeer((int) peerId);
        }

        public int GetPlayerPing(long peerId) {
            if (Multiplayer.MultiplayerPeer is not ENetMultiplayerPeer enet) return -1;
            
            if (Multiplayer.IsServer()) {
                if (!Players.ContainsKey(peerId)) return -1;
            } else {
                if (peerId != Multiplayer.GetUniqueId()) return -1;
                peerId = 1;
            }
            
            ENetPacketPeer peer = enet.GetPeer((int) peerId);
            
            if (peer == null || !peer.IsActive()) return -1;
            
            return (int) peer.GetStatistic(
                ENetPacketPeer.PeerStatistic.LastRoundTripTime
            );
        }

        public void BroadcastPlayerList() {
            if (!Multiplayer.IsServer()) return;
            Rpc(MethodName.ReceivePlayerList, SerializePlayers());
        }

        private Array<Dictionary> SerializePlayers() {
            Array<Dictionary> list = [];
            
            foreach (PlayerData player in Players.Values) {
                list.Add(player.Serialize());
            }
            
            return list;
        }
        
        [Rpc(MultiplayerApi.RpcMode.Authority)]
        private void ReceivePlayerList(Array<Dictionary> list) {
            HashSet<long> receivedPlayers = [];
            
            foreach (Dictionary data in list) {
                long peerId = (long) data["peer_id"];
                receivedPlayers.Add(peerId);
                
                if (Players.TryGetValue(peerId, out PlayerData existing)) {
                    existing.Update(data);
                } else {
                    Players[peerId] = PlayerData.Deserialize(data);

                    if (!_receivedInitialPlayerList) continue;
                    Gpnt.Logger.Log($"player joined lobby: {peerId}");
                    PlayerConnected?.Invoke(peerId);
                }
            }
            
            foreach (long peerId in Players.Keys.Where(id => !receivedPlayers.Contains(id)).ToArray()) {
                RemovePlayer(peerId, false);
            }
            
            _receivedInitialPlayerList = true;
            PlayersChanged?.Invoke();
        }

        public void SetUsername(string username) {
            if (LocalPlayer == null) return;
            username = username.Trim();
            if (username.Length > 32) username = username[..32];
            
            if (Multiplayer.IsServer()) {
                ApplyUsername(Multiplayer.GetUniqueId(), username);
            } else {
                RpcId(1, MethodName.RequestUsername, username);
            }
        }

        [Rpc(MultiplayerApi.RpcMode.AnyPeer)]
        private void RequestUsername(string username) {
            if (!Multiplayer.IsServer()) return;
            
            long senderId = Multiplayer.GetRemoteSenderId();
            if (!Players.ContainsKey(senderId)) return;
            
            ApplyUsername(senderId, username);
        }

        private void ApplyUsername(long peerId, string username) {
            if (!Players.TryGetValue(peerId, out PlayerData player)) return;
            username = username.Trim();
            if (string.IsNullOrEmpty(username)) username = $"Player{player.Slot}";
            username = username[..Math.Min(username.Length, 32)];
            
            string basename = username;
            int dupe = 1;
            
            while (Players.Any(e => e.Key != peerId && e.Value.Username == username)) {
                dupe++;
                string suffix = $" {dupe}";
                int maxLength = 32 - suffix.Length;
                username = basename[..Math.Min(basename.Length, maxLength)] + suffix;
            }
            
            player.Username = username;

            if (_pendingSetup.Remove(peerId)) Rpc(MethodName.NotifyPlayerJoined, player.Username, player.PeerId);
            
            PlayersChanged?.Invoke();
            BroadcastPlayerList();
        }

        [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true)]
        private void NotifyPlayerJoined(string username, long peerId) {
            if (LocalPlayer?.PeerId != peerId) Gpnt.Notify($"{username} has entered the lobby", 8000);
        }
        
        private static Color GetDefaultColor(int slot) {
            return slot switch {
                1 => Colors.IndianRed,
                2 => Colors.RoyalBlue,
                3 => Colors.Goldenrod,
                4 => Colors.MediumSeaGreen,
                _ => Colors.White
            };
        }

        public void SetAccessory(PlayerData.Accessory.Slot slot, int accessoryId) {
            if (LocalPlayer == null || LocalPlayer.IsReady) return;
            
            Array<int> ids = [LocalPlayer.AccessoryIds[0], LocalPlayer.AccessoryIds[1], LocalPlayer.AccessoryIds[2]];
            
            ids[(int) slot] = accessoryId;
            SetCustomization(ids, LocalPlayer.Color);
        }

        public void SetAccessoryColor(Color color) {
            if (LocalPlayer == null || LocalPlayer.IsReady) return;
            
            SetCustomization(LocalPlayer.AccessoryIds, color);
        }

        public void SetCustomization(Array<int> ids, Color color) {
            if (LocalPlayer == null || LocalPlayer.IsReady) return;
            
            SubmitCustomization(ids, color);
        }

        private void SubmitCustomization(Array<int> ids, Color color) {
            if (Multiplayer.IsServer()) {
                ApplyCustomization(Multiplayer.GetUniqueId(), ids, color);
            } else {
                RpcId(1, MethodName.RequestCustomization, ids, color);
            }
        }

        [Rpc(MultiplayerApi.RpcMode.AnyPeer)]
        private void RequestCustomization(Array<int> ids, Color color) {
            if (!Multiplayer.IsServer()) return;
            
            long senderId = Multiplayer.GetRemoteSenderId();
            
            if (!Players.TryGetValue(senderId, out PlayerData player) || player.IsReady) {
                return;
            }
            
            ApplyCustomization(senderId, ids, color);
        }
        
        private void ApplyCustomization(long peerId, Array<int> ids, Color color) {
            if (!Players.TryGetValue(peerId, out PlayerData player)) return;
            
            if (ids is not { Count: 3 }) return;
            if (ids[0] < 0 || ids[0] >= PlayerData.Accessory.HATS.Length) return;  
            if (ids[1] < 0 || ids[1] >= PlayerData.Accessory.FACES.Length) return;
            if (ids[2] < 0 || ids[2] >= PlayerData.Accessory.BODIES.Length) return;
            
            player.AccessoryIds = ids;
            player.Color = color;

            PlayersChanged?.Invoke();
            BroadcastPlayerList();
        }

        public void InvokePlayersChanged() {
            PlayersChanged?.Invoke();
        }
    }
}
