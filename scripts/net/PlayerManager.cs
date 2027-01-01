using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Godot.Collections;
using gpnt.scripts.debug;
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
        public bool IsPendingSetup(long peerId) => _pendingSetup.Contains(peerId);
        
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
            
            PlayerData player = CreatePlayer(peerId, slot);
            Players[peerId] = player;
            _pendingSetup.Add(peerId);
            
            Gpnt.Logger.Log($"added player: {peerId} slot {slot}");
        }
        
        [Rpc(MultiplayerApi.RpcMode.Authority)]
        private void ReceivePlayerConnected(Dictionary data) {
            this.LogRpcReceived(MethodName.ReceivePlayerConnected, data);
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
            
            this.SendRpc(MethodName.ReceivePlayerDisconnected, peerId);
            this.SendRpc(MethodName.NotifyPlayerLeft, player.Username);
            
            foreach (PlayerData other in Players.Values.Where(other => other.Slot > player.Slot)) {
                other.Slot--;
                Gpnt.Logger.Log($"scooting {other.Username} to slot {other.Slot}");
                
                this.SendRpc(MethodName.ReceivePlayerSlotChanged, other.PeerId, other.Slot);
                PlayerChanged?.Invoke(other, PlayerChange.Slot);
            }
        }
        
        [Rpc(MultiplayerApi.RpcMode.Authority)]
        private void ReceivePlayerDisconnected(long peerId) {
            this.LogRpcReceived(MethodName.ReceivePlayerDisconnected, peerId);
            if (!Players.Remove(peerId, out PlayerData player)) return;
            
            PlayerDisconnected?.Invoke(player);
        }

        [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true)]
        private void NotifyPlayerLeft(string username) {
            this.LogRpcReceived(MethodName.NotifyPlayerLeft, username);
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
            
            this.SendRpcId(peerId, MethodName.ReceiveKick);
            Multiplayer.MultiplayerPeer.DisconnectPeer((int) peerId);
        }
        
        [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
        private void ReceiveKick() {
            this.LogRpcReceived(MethodName.ReceiveKick);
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
            
            if (!Multiplayer.GetPeers().Contains((int) peerId)) return -1;

            ENetPacketPeer peer = enet.GetPeer((int) peerId);
            if (peer == null || !peer.IsActive()) return -1;
            
            return (int) peer.GetStatistic(ENetPacketPeer.PeerStatistic.LastRoundTripTime);
        }
        
        public void SendInitialPlayerList(long peerId) {
            if (!Multiplayer.IsServer() || !Players.ContainsKey(peerId)) return;

            this.SendRpcId(peerId, MethodName.ReceiveInitialPlayerList, PlayerData.SerializeAll(Players.Values));
        }

        [Rpc(MultiplayerApi.RpcMode.Authority)]
        private void ReceiveInitialPlayerList(Array<Dictionary> list) {
            this.LogRpcReceived(MethodName.ReceiveInitialPlayerList, list);
            Players = PlayerData.DeserializeAll(list).ToDictionary(player => player.PeerId);
            HasInitialPlayerList = true;
            PlayersInitialized?.Invoke();
        }

        [Rpc(MultiplayerApi.RpcMode.Authority)]
        private void ReceivePlayerSlotChanged(long peerId, int slot) {
            this.LogRpcReceived(MethodName.ReceivePlayerSlotChanged, peerId, slot);
            if (!Players.TryGetValue(peerId, out PlayerData player)) return;
            if (player.Slot == slot) return;

            player.Slot = slot;
            PlayerChanged?.Invoke(player, PlayerChange.Slot);
        }

        public void SetUsername(string username, bool initial = false) {
            username = PlayerData.NormalizeUsername(username);
            
            if (!Multiplayer.HasMultiplayerPeer()) return;
            
            if (Multiplayer.IsServer()) {
                long peerId = Multiplayer.GetUniqueId();
                if (!Players.ContainsKey(peerId)) return;
                
                ApplyUsername(peerId, username, initial);
            } else {
                this.SendRpcId(1, MethodName.RequestUsername, username, initial);
            }
        }

        [Rpc(MultiplayerApi.RpcMode.AnyPeer)]
        private void RequestUsername(string username, bool initial) {
            this.LogRpcReceived(MethodName.RequestUsername, username, initial);
            if (!Multiplayer.IsServer()) return;
            
            long senderId = Multiplayer.GetRemoteSenderId();
            if (!Players.ContainsKey(senderId)) return;
            
            ApplyUsername(senderId, username, initial);
        }

        private void ApplyUsername(long peerId, string username, bool initial) {
            if (!Players.TryGetValue(peerId, out PlayerData player)) return;
            if (username.Length > 32) {
                Gpnt.Logger.Log($"{peerId} is looking big and round today, lets maybe not do that...");
                return;
            }

            string previous = player.Username;
            player.Username = username; // setter automatically validates username
            username = player.Username;
            
            string basename = username;
            int dupe = 1;

            // host changed own name
            if (!initial && peerId == LocalPlayer.PeerId && previous != username) {
                Gpnt.Notify($"Changed name to {Gpnt.PlayerManager.LocalPlayer.Username}");
            }
            
            while (Players.Any(e => e.Key != peerId && e.Value.Username == username)) {
                dupe++;
                string suffix = $" {dupe}";
                int maxLength = 32 - suffix.Length;
                username = basename[..Math.Min(basename.Length, maxLength)] + suffix;
            }
            
            player.Username = username;
            
            this.SendRpc(MethodName.ReceiveUsername, peerId, previous, username, initial);
            PlayerChanged?.Invoke(player, PlayerChange.Username);
            
            if (!_pendingSetup.Remove(peerId)) return;
            
            long[] others = [.. Players.Keys.Where(id => id != peerId)];
            foreach (long otherId in others) {
                RpcId(otherId, MethodName.ReceivePlayerConnected, player.Serialize());
            }

            PlayerConnected?.Invoke(player);

            Gpnt.LobbyManager.CompleteJoin(peerId);
            this.SendRpc(MethodName.NotifyPlayerJoined, player.Username, player.PeerId);
        }
        
        [Rpc(MultiplayerApi.RpcMode.Authority)]
        private void ReceiveUsername(long peerId, string previous, string username, bool initial) {
            this.LogRpcReceived(MethodName.ReceiveUsername, peerId, username, initial);
            if (!Players.TryGetValue(peerId, out PlayerData player)) return;
            
            // client changed own name
            if (!initial && peerId == LocalPlayer.PeerId && previous != username) {
                Gpnt.Notify($"Changed name to {Gpnt.PlayerManager.LocalPlayer.Username}");
            }
            
            player.Username = username;
            PlayerChanged?.Invoke(player, PlayerChange.Username);
        }

        [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true)]
        private void NotifyPlayerJoined(string username, long peerId) {
            this.LogRpcReceived(MethodName.NotifyPlayerJoined, username, peerId);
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
                this.SendRpcId(1, MethodName.RequestCustomization, ids, color);
            }
        }

        [Rpc(MultiplayerApi.RpcMode.AnyPeer)]
        private void RequestCustomization(Array<int> ids, Color color) {
            this.LogRpcReceived(MethodName.RequestCustomization, ids, color);
            if (!Multiplayer.IsServer()) return;
            
            long senderId = Multiplayer.GetRemoteSenderId();
            
            if (!Players.TryGetValue(senderId, out PlayerData player) || _pendingSetup.Contains(senderId) || player.IsReady) {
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

            this.SendRpc(MethodName.ReceiveCustomization, peerId, ids, color);
            PlayerChanged?.Invoke(player, PlayerChange.Customization);
        }

        [Rpc(MultiplayerApi.RpcMode.Authority)]
        private void ReceiveCustomization(long peerId, Array<int> ids, Color color) {
            this.LogRpcReceived(MethodName.ReceiveCustomization, peerId, ids, color);
            if (!Players.TryGetValue(peerId, out PlayerData player)) return;
            if (ids is not { Count: 3 }) return;

            player.AccessoryIds = ids;
            player.Color = color;
            PlayerChanged?.Invoke(player, PlayerChange.Customization);
        }

        public void ApplyReadyState(long peerId, bool ready) {
            if (!Multiplayer.IsServer()) return;
            if (!Players.TryGetValue(peerId, out PlayerData player) || _pendingSetup.Contains(peerId) || player.IsReady == ready) return;

            player.IsReady = ready;
            this.SendRpc(MethodName.ReceiveReadyState, peerId, ready);
            PlayerChanged?.Invoke(player, PlayerChange.Ready);
        }

        [Rpc(MultiplayerApi.RpcMode.Authority)]
        private void ReceiveReadyState(long peerId, bool ready) {
            this.LogRpcReceived(MethodName.ReceiveReadyState, peerId, ready);
            if (!Players.TryGetValue(peerId, out PlayerData player) || player.IsReady == ready) return;

            player.IsReady = ready;
            PlayerChanged?.Invoke(player, PlayerChange.Ready);
        }
    }
}

