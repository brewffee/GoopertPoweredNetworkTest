using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Godot.Collections;
using gpnt.scripts.player;

namespace gpnt.scripts.net {
    public partial class MultiplayerManager: Node {
        private const int PORT = 6767;

        public int RoomSize { get; private set; } = 2;
        
        public System.Collections.Generic.Dictionary<long, PlayerData> Players { get; } = new();
        public PlayerData LocalPlayer => Multiplayer.MultiplayerPeer == null ? null : Players.GetValueOrDefault(Multiplayer.GetUniqueId());
        public PlayerData HostPlayer => Players.GetValueOrDefault(1);
        
        public event Action Connected;
        public event Action Disconnected;
        public event Action ConnectionFailed;
        public event Action<long> PlayerConnected;
        public event Action<long> PlayerDisconnected;
        public event Action PlayersChanged;

        public override void _Ready() {
            Multiplayer.PeerConnected += OnPeerConnected;
            Multiplayer.PeerDisconnected += OnPeerDisconnected;
            Multiplayer.ConnectedToServer += OnConnectedToServer;
            Multiplayer.ConnectionFailed += OnConnectionFailed;
            Multiplayer.ServerDisconnected += OnServerDisconnected;
            
            debug.Logger.Log("megaman is ready");
        }
        
        public override void _ExitTree() {
            if (Multiplayer.MultiplayerPeer is ENetMultiplayerPeer peer) peer.Close();
            Multiplayer.MultiplayerPeer = null;
        }
        
        public Error Host(int playerCount) {
            if (playerCount is < 2 or > 4) return Error.InvalidParameter;
            
            ENetMultiplayerPeer peer = new();
            Error error = peer.CreateServer(PORT, playerCount - 1);

            if (error != Error.Ok) {
                debug.Logger.Error($"failed to create server: {error}");
                return error;
            }

            RoomSize = playerCount;
            Multiplayer.MultiplayerPeer = peer;
            
            Players[1] = new PlayerData {
                PeerId = 1,
                Slot = 1,
                Username = "Player1",
                InLobby = true,
                AccessoryColor = GetDefaultColor(1),
                AccessoryId = GD.RandRange(0, 3)
            };
            
            debug.Logger.Log($"hosting on {PORT}, pid {Multiplayer.GetUniqueId()}");
            
            PlayersChanged?.Invoke();
            return Error.Ok;
        }
        
        public Error Join(string address) {
            ENetMultiplayerPeer peer = new();
            Error error = peer.CreateClient(address, PORT);

            if (error != Error.Ok) {
                debug.Logger.Error($"failed to join server: {error}");
                return error;
            }

            Players.Clear();
            Multiplayer.MultiplayerPeer = peer;
            
            debug.Logger.Log($"connectang to {address}:{PORT}");
            return Error.Ok;
        }

        public void Disconnect() {
            if (Multiplayer.MultiplayerPeer is ENetMultiplayerPeer peer) peer.Close();
            
            ClearSession();
            
            debug.Logger.Log("okay bye");
            Disconnected?.Invoke();
        }

        private int GetPlayerSlot(long peerId) {
            return Players.TryGetValue(peerId, out PlayerData player) ? player.Slot : -1;
        }
        
        private void AddPlayer(long peerId) {
            int slot = 1;

            while (Players.Values.Any(player => player.Slot == slot)) slot++;

            Players[peerId] = new PlayerData {
                PeerId = peerId,
                Slot = slot,
                Username = $"Player{slot}",
                InLobby = true,
                AccessoryColor = GetDefaultColor(slot),
                AccessoryId = GD.RandRange(0, 3)
            };

            PlayerConnected?.Invoke(peerId);
            PlayersChanged?.Invoke();
        }
        
        private void RemovePlayer(long peerId) {
            if (!Players.Remove(peerId)) return;

            PlayerDisconnected?.Invoke(peerId);
            PlayersChanged?.Invoke();
        }
        
        // todo: room info insteadf of one thingy
        private void OnPeerConnected(long id) {
            if (!Multiplayer.IsServer()) return;
            
            //debug.Logger.Log($"joined: {id}");
            debug.Logger.Log($"joined: {id}, room size: {RoomSize}");
            AddPlayer(id);
            RpcId(id, MethodName.ReceiveRoomSize, RoomSize);
            SendPlayerList();
        }
        
        private void OnPeerDisconnected(long id) {
            if (!Multiplayer.IsServer()) return;
            
            debug.Logger.Log($"gonerd: {id}");
            
            RemovePlayer(id);
            SendPlayerList();
        }
        
        private void OnConnectedToServer() {
            debug.Logger.Log($"connected to server, id: {Multiplayer.GetUniqueId()}");
            Connected?.Invoke();
        }
        
        private void OnConnectionFailed() {
            debug.Logger.Error("connection failed");

            ClearSession();
            ConnectionFailed?.Invoke();
        }

        private void OnServerDisconnected() {
            debug.Logger.Log("host fucked off");
            
            ClearSession();
            Disconnected?.Invoke();
        }
        
        [Rpc(MultiplayerApi.RpcMode.Authority)]
        private void ReceiveRoomSize(int roomSize) {
            debug.Logger.Log($"received room size: {roomSize}");

            RoomSize = roomSize;
            PlayersChanged?.Invoke();
        }
        
        private void SendPlayerList() {
            Rpc(MethodName.ReceivePlayerList, SerializePlayers());
        }

        private Array<Dictionary> SerializePlayers() {
            Array<Dictionary> list = [];

            foreach (PlayerData player in Players.Values) {
                list.Add(new Dictionary {
                    { "peer_id", player.PeerId },
                    { "slot", player.Slot },
                    { "username", player.Username },
                    { "accessory_id", player.AccessoryId },
                    { "accessory_color", player.AccessoryColor },
                    { "in_lobby", player.InLobby },
                    { "ready", player.IsReady }
                });
            }

            return list;
        }

        [Rpc(MultiplayerApi.RpcMode.Authority)]
        private void ReceivePlayerList(Array<Dictionary> list) {
            HashSet<long> previousPlayers = [.. Players.Keys];
            
            Players.Clear();

            foreach (Dictionary data in list) {
                long peerId = (long) data["peer_id"];

                Players[peerId] = new PlayerData {
                    PeerId = peerId,
                    Slot = (int) data["slot"],
                    Username = (string) data["username"],
                    AccessoryId = (int) data["accessory_id"],
                    AccessoryColor = (Color) data["accessory_color"],
                    InLobby = (bool) data["in_lobby"],
                    IsReady = (bool) data["ready"]
                };
                
                if (!previousPlayers.Contains(peerId)) PlayerConnected?.Invoke(peerId);
            }
            
            foreach (long peerId in previousPlayers.Where(peerId => !Players.ContainsKey(peerId))) {
                PlayerDisconnected?.Invoke(peerId);
            }

            debug.Logger.Log($"refreshed player list");
            PlayersChanged?.Invoke();
        }
        
        private void ClearSession() {
            Multiplayer.MultiplayerPeer = null;
            Players.Clear();
            PlayersChanged?.Invoke();
        }
        
        public void SetUsername(string username) {
            if (LocalPlayer == null) return;
            
            username = username.Trim();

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
            player.Username = string.IsNullOrEmpty(username) ? $"Player{player.Slot}" : username;

            PlayersChanged?.Invoke();
            SendPlayerList();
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
        
        public void SetAccessory(int accessoryId) {
            if (LocalPlayer == null) return;

            SubmitCustomization(accessoryId, LocalPlayer.AccessoryColor);
        }

        public void SetAccessoryColor(Color color) {
            if (LocalPlayer == null) return;

            SubmitCustomization(LocalPlayer.AccessoryId, color);
        }

        private void SubmitCustomization(int accessoryId, Color color) {
            if (Multiplayer.IsServer()) {
                ApplyCustomization(Multiplayer.GetUniqueId(), accessoryId, color);
            } else {
                RpcId(1, MethodName.RequestCustomization, accessoryId, color);
            }
        }

        [Rpc(MultiplayerApi.RpcMode.AnyPeer)]
        private void RequestCustomization(int accessoryId, Color color) {
            if (!Multiplayer.IsServer()) return;

            long senderId = Multiplayer.GetRemoteSenderId();
            if (!Players.ContainsKey(senderId)) return;

            ApplyCustomization(senderId, accessoryId, color);
        }

        private void ApplyCustomization(long peerId, int accessoryId, Color color) {
            if (!Players.TryGetValue(peerId, out PlayerData player)) return;

            player.AccessoryId = accessoryId;
            player.AccessoryColor = color;

            PlayersChanged?.Invoke();
            SendPlayerList();
        }
        
        public void SetPlayerReady(bool ready) {
            if (LocalPlayer == null) return;

            if (Multiplayer.IsServer()) {
                ApplyReadyState(Multiplayer.GetUniqueId(), ready);
            } else {
                RpcId(1, MethodName.RequestReadyState, ready);
            }
        }

        [Rpc(MultiplayerApi.RpcMode.AnyPeer)]
        private void RequestReadyState(bool ready) {
            if (!Multiplayer.IsServer()) return;

            long senderId = Multiplayer.GetRemoteSenderId();
            if (!Players.ContainsKey(senderId)) return;

            ApplyReadyState(senderId, ready);
        }

        private void ApplyReadyState(long peerId, bool ready) {
            if (!Players.TryGetValue(peerId, out PlayerData player)) return;

            player.IsReady = ready;
            PlayersChanged?.Invoke();
            SendPlayerList();
        }
    }
}
