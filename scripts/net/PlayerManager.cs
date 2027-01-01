using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Godot.Collections;
using gpnt.scripts.player;

namespace gpnt.scripts.net {
    public partial class PlayerManager: Node {
        public enum PlayerChange {
            Username,
            Customization,
            Ready,
            Slot
        }
        
        private const double PING_INTERVAL = 0.5;
        
        public System.Collections.Generic.Dictionary<long, PlayerData> Players { get; private set; } = new();
        public PlayerData LocalPlayer => Multiplayer.MultiplayerPeer == null ? null : Players.GetValueOrDefault(Multiplayer.GetUniqueId());
        public PlayerData HostPlayer => Players.GetValueOrDefault(1);
        
        private double _pingTimer;
        public bool HasInitialPlayerList { get; private set; }
        private readonly HashSet<long> _pendingSetup = [];
        
        public event Action<PlayerData> PlayerConnected;
        public event Action<PlayerData> PlayerDisconnected;
        public event Action<PlayerData, PlayerChange> PlayerChanged;
        public event Action PlayersInitialized;
        public event Action PlayersCleared;
        public event Action PingUpdated;
        
        public override void _Process(double delta) {
            if (Multiplayer.MultiplayerPeer == null) return;
            
            _pingTimer += delta;
            if (_pingTimer < PING_INTERVAL) return;
            
            _pingTimer = 0;
            PingUpdated?.Invoke();
        }
        
        public void CreateHostPlayer() {
            Players.Clear();
            _pendingSetup.Clear();
            _pingTimer = 0;
            
            Players[1] = CreatePlayer(1, 1);
            HasInitialPlayerList = true;
            PlayersInitialized?.Invoke();
        }
        
        public void AddPlayer(long peerId) {
            if (!Multiplayer.IsServer() || Players.ContainsKey(peerId)) return;
            
            int slot = 1;
            while (Players.Values.Any(player => player.Slot == slot)) slot++;
            
            long[] others = [.. Players.Keys.Where(p => p != Multiplayer.GetUniqueId())];
            PlayerData player = CreatePlayer(peerId, slot);
            Players[peerId] = player;
            _pendingSetup.Add(peerId);
            
            Gpnt.Logger.Log($"added player: {peerId} slot {slot}");
            
            foreach (long otherId in others) RpcId(otherId, MethodName.ReceivePlayerConnected, player.Serialize());
            PlayerConnected?.Invoke(player);
        }
        
        [Rpc(MultiplayerApi.RpcMode.Authority)]
        private void ReceivePlayerConnected(Dictionary data) {
            PlayerData player = PlayerData.Deserialize(data);
            if (!Players.TryAdd(player.PeerId, player)) return;
            
            PlayerConnected?.Invoke(player);
        }
        
        private static PlayerData CreatePlayer(long peerId, int slot) {
            return new PlayerData {
                PeerId = peerId,
                Slot = slot,
                Username = $"Player{slot}",
                InLobby = true,
                Color = PlayerData.GetDefaultColor(slot),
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

        public void RemovePlayer(long peerId) {
            if (!Players.Remove(peerId, out PlayerData player)) return;
            _pendingSetup.Remove(peerId);
            
            Gpnt.Logger.Log($"player gonerd: {peerId} ({player.Username}, slot {player.Slot})");
            PlayerDisconnected?.Invoke(player);
            
            if (!Multiplayer.IsServer()) return;
            
            Rpc(MethodName.ReceivePlayerDisconnected, peerId);
            Rpc(MethodName.NotifyPlayerLeft, player.Username);
            
            foreach (PlayerData other in Players.Values.Where(other => other.Slot > player.Slot)) {
                other.Slot--;
                Gpnt.Logger.Log($"scooting {other.Username} to slot {other.Slot}");
                
                Rpc(MethodName.ReceivePlayerSlotChanged, other.PeerId, other.Slot);
                PlayerChanged?.Invoke(other, PlayerChange.Slot);
            }
        }
        
        [Rpc(MultiplayerApi.RpcMode.Authority)]
        private void ReceivePlayerDisconnected(long peerId) {
            if (!Players.Remove(peerId, out PlayerData player)) return;
            
            PlayerDisconnected?.Invoke(player);
        }

        [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true)]
        private void NotifyPlayerLeft(string username) {
            Gpnt.Notify($"{username} has left the lobby", 8000);
        }

        public void ClearPlayers() {
            Players.Clear();
            HasInitialPlayerList = false;
            _pendingSetup.Clear();
            _pingTimer = 0;
            PlayersCleared?.Invoke();
        }

        public void KickPlayer(long peerId) {
            if (!Multiplayer.IsServer() || peerId == 1 || !Players.ContainsKey(peerId)) return;
            
            Gpnt.Logger.Log($"making {peerId} walk thee plank");
            
            RpcId(peerId, MethodName.ReceiveKick);
            Multiplayer.MultiplayerPeer.DisconnectPeer((int) peerId);
        }
        
        [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
        private void ReceiveKick() {
            Gpnt.MultiplayerManager.SetDisconnectReason(MultiplayerManager.DisconnectReason.Kicked);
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

        public void SendInitialPlayerList(long peerId) {
            if (!Multiplayer.IsServer() || !Players.ContainsKey(peerId)) return;

            RpcId(peerId, MethodName.ReceiveInitialPlayerList, PlayerData.SerializeAll(Players.Values));
        }

        [Rpc(MultiplayerApi.RpcMode.Authority)]
        private void ReceiveInitialPlayerList(Array<Dictionary> list) {
            Players = PlayerData.DeserializeAll(list).ToDictionary(player => player.PeerId);
            HasInitialPlayerList = true;
            PlayersInitialized?.Invoke();
        }

        [Rpc(MultiplayerApi.RpcMode.Authority)]
        private void ReceivePlayerSlotChanged(long peerId, int slot) {
            if (!Players.TryGetValue(peerId, out PlayerData player)) return;
            if (player.Slot == slot) return;

            player.Slot = slot;
            PlayerChanged?.Invoke(player, PlayerChange.Slot);
        }

        public void SetUsername(string username) {
            // todo: reject same name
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
            
            player.Username = username;
            username = player.Username;
            
            string basename = username;
            int dupe = 1;
            
            while (Players.Any(e => e.Key != peerId && e.Value.Username == username)) {
                dupe++;
                string suffix = $" {dupe}";
                int maxLength = 32 - suffix.Length;
                username = basename[..Math.Min(basename.Length, maxLength)] + suffix;
            }
            
            player.Username = username;
            
            Rpc(MethodName.ReceiveUsername, peerId, username);
            PlayerChanged?.Invoke(player, PlayerChange.Username);

            if (_pendingSetup.Remove(peerId)) Rpc(MethodName.NotifyPlayerJoined, player.Username, player.PeerId);
        }
        
        [Rpc(MultiplayerApi.RpcMode.Authority)]
        private void ReceiveUsername(long peerId, string username) {
            if (!Players.TryGetValue(peerId, out PlayerData player)) return;
            
            player.Username = username;
            PlayerChanged?.Invoke(player, PlayerChange.Username);
        }

        [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true)]
        private void NotifyPlayerJoined(string username, long peerId) {
            if (LocalPlayer?.PeerId != peerId) Gpnt.Notify($"{username} has entered the lobby", 8000);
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

            Rpc(MethodName.ReceiveCustomization, peerId, ids, color);
            PlayerChanged?.Invoke(player, PlayerChange.Customization);
        }

        [Rpc(MultiplayerApi.RpcMode.Authority)]
        private void ReceiveCustomization(long peerId, Array<int> ids, Color color) {
            if (!Players.TryGetValue(peerId, out PlayerData player)) return;
            if (ids is not { Count: 3 }) return;

            player.AccessoryIds = ids;
            player.Color = color;
            PlayerChanged?.Invoke(player, PlayerChange.Customization);
        }

        public void ApplyReadyState(long peerId, bool ready) {
            if (!Multiplayer.IsServer()) return;
            if (!Players.TryGetValue(peerId, out PlayerData player) || player.IsReady == ready) return;

            player.IsReady = ready;
            Rpc(MethodName.ReceiveReadyState, peerId, ready);
            PlayerChanged?.Invoke(player, PlayerChange.Ready);
        }

        [Rpc(MultiplayerApi.RpcMode.Authority)]
        private void ReceiveReadyState(long peerId, bool ready) {
            if (!Players.TryGetValue(peerId, out PlayerData player) || player.IsReady == ready) return;

            player.IsReady = ready;
            PlayerChanged?.Invoke(player, PlayerChange.Ready);
        }
    }
}

