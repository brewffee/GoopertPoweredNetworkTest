using System;
using System.Linq;
using Godot;
using Godot.Collections;
using gpnt.scripts.debug;
using gpnt.scripts.game;

namespace gpnt.scripts.net {
    public partial class LobbyManager: Node {
        private const long REJEC_TIMEOUT_USEC = 1_000_000;
        private const long SETUP_TIMEOUT_USEC = 10_000_000;

        public const int MIN_PLAYERS = 2;
        public const int MAX_PLAYERS = 4;
        
        public int RoomSize { get; private set; } = 2;
        public GameInfo SelectedGame { get; private set; } = GameModes.First();
        public bool InputDelayEnabled { get; private set; }
        public int InputDelayMs { get; private set; } // todo: min game + per player addition
        
        private readonly Dictionary<long, long> _setupTimeouts = new();
        private readonly Dictionary<long, long> _rejectedPeers = new();
        
        public event Action JoinedLobby;
        public event Action<string> JoinRejected;
        public event Action SettingsChanged;
        public event Action RoomSizeChanged;
        
        public override void _Process(double delta) {
            if (Multiplayer.MultiplayerPeer == null || !Multiplayer.HasMultiplayerPeer()) return;
            if (!Multiplayer.IsServer()) return;
            
            long now = (long) Time.GetTicksUsec();
            
            foreach (long peerId in _rejectedPeers.Where(entry => now >= entry.Value).Select(entry => entry.Key).ToArray()) {
                _rejectedPeers.Remove(peerId);
                if (Multiplayer.MultiplayerPeer is ENetMultiplayerPeer peer) {
                    peer.DisconnectPeer((int) peerId, true);
                }
            }
            
            foreach (long peerId in _setupTimeouts.Where(entry => now >= entry.Value).Select(entry => entry.Key).ToArray()) {
                _setupTimeouts.Remove(peerId);
                if (!Gpnt.PlayerManager.IsPendingSetup(peerId)) continue;
                
                Gpnt.Logger.Log($"hah! shit luck, cya {peerId}");
                if (Multiplayer.MultiplayerPeer is ENetMultiplayerPeer peer) {
                    Gpnt.PlayerManager.RemovePlayer(peerId);
                    peer.DisconnectPeer((int) peerId, true);
                }
            }
        }
        
        public void InitializeHost(int playerCount) {
            RoomSize = playerCount;
            Gpnt.MultiplayerManager.SetSessionState(Session.Lobby);
        }
        
        public void HandlePeerConnected(long id) {
            if (!Multiplayer.IsServer()) return;
            
            if (Gpnt.PlayerManager.Players.Count >= RoomSize) {
                Gpnt.Logger.Log($"sorry {id}, but the room's full. cya");
                this.SendRpcId(id, MethodName.RejectJoin, $"that lobby's too big and round for the {RoomSize + 1} of yous");
                _rejectedPeers[id] = (long) Time.GetTicksUsec() + REJEC_TIMEOUT_USEC;
                return;
            }

            if (Gpnt.MultiplayerManager.SessionState != Session.Lobby) {
                Gpnt.Logger.Log("looks like they're partying without you");
                this.SendRpcId(id, MethodName.RejectJoin, $"a game is already in progress!");
                _rejectedPeers[id] = (long) Time.GetTicksUsec() + REJEC_TIMEOUT_USEC;
                return;
            }
            
            Gpnt.PlayerManager.AddPlayer(id);
            _setupTimeouts[id] = (long) Time.GetTicksUsec() + SETUP_TIMEOUT_USEC;
            
            Gpnt.MultiplayerManager.SendSessionState(id);
            Gpnt.PlayerManager.SendInitialPlayerList(id);
            
            this.SendRpcId(id, MethodName.ReceiveRoomSize, RoomSize);
            this.SendRpcId(id, MethodName.ReceiveGameSettings, SelectedGame.Id, InputDelayEnabled, InputDelayMs);
            
            Gpnt.Logger.Log($"letting {id} into the looby ({Gpnt.PlayerManager.Players.Count}/{RoomSize})");
        }
        
        public void HandlePeerDisconnected(long id) {
            if (!Multiplayer.IsServer()) return;
            _setupTimeouts.Remove(id);
            _rejectedPeers.Remove(id);
            Gpnt.GameManager.HandlePeerDisconnected(id);
        }
        
        public void SetRoomSize(int size) {
            if (!Multiplayer.IsServer()) return;
            if (Gpnt.MultiplayerManager.SessionState != Session.Lobby) return;
            if (size is < MIN_PLAYERS or > MAX_PLAYERS) return;
            if (size < RoomSize && Gpnt.PlayerManager.Players.Values.Any(player => player.Slot > size)) return;
            
            RoomSize = size;
            RoomSizeChanged?.Invoke();
            this.SendRpc(MethodName.ReceiveRoomSize, size);
        }
        
        public void SetGameSettings(GameInfo game, bool delayEnabled, int delayMs) {
            if (Multiplayer.MultiplayerPeer == null || !Multiplayer.IsServer()) return;
            if (Gpnt.MultiplayerManager.SessionState != Session.Lobby) return;
            if (game == null) return;
            
            SelectedGame = game;
            InputDelayEnabled = delayEnabled;
            InputDelayMs = Math.Max(0, delayMs);
            
            SettingsChanged?.Invoke();
            this.SendRpc(MethodName.ReceiveGameSettings, SelectedGame.Id, InputDelayEnabled, InputDelayMs);
        }
        
        public void SetPlayerReady(bool ready) {
            if (Gpnt.PlayerManager.LocalPlayer == null || Gpnt.MultiplayerManager.SessionState != Session.Lobby) return;
            
            if (Multiplayer.IsServer()) {
                ApplyReadyState(Multiplayer.GetUniqueId(), ready);
            } else {
                Gpnt.Logger.Log($"Players: {string.Join(", ", Gpnt.PlayerManager.Players.Keys)}");
                Gpnt.Logger.Log($"Connected peers: {string.Join(", ", Multiplayer.GetPeers())}");
                this.SendRpcId(1, MethodName.RequestReadyState, ready);
            }
        }
        
        public void StartGame() {
            if (!Multiplayer.IsServer()) return;
            if (Gpnt.MultiplayerManager.SessionState != Session.Lobby) return;
            if (Gpnt.PlayerManager.Players.Count < MIN_PLAYERS) return;
            if (Gpnt.PlayerManager.Players.Values.Any(player => !player.IsReady)) return;
            
            Gpnt.GameManager.StartSession(SelectedGame);
        }
        
        [Rpc(MultiplayerApi.RpcMode.Authority)]
        private void ReceiveRoomSize(int roomSize) {
            this.LogRpcReceived(MethodName.ReceiveRoomSize);
            Gpnt.Logger.Log($"received room size: {roomSize}");
            
            RoomSize = roomSize;
            RoomSizeChanged?.Invoke();
        }
        
        [Rpc(MultiplayerApi.RpcMode.Authority)]
        private void ReceiveGameSettings(int game, bool delayEnabled, int delayMs) {
            this.LogRpcReceived(MethodName.ReceiveGameSettings, game, delayEnabled, delayMs);
            GameInfo selectedGame = GameModes.GetGameById(game);
            if (selectedGame == null) return;
            
            SelectedGame = selectedGame;
            InputDelayEnabled = delayEnabled;
            InputDelayMs = Math.Max(0, delayMs);
            
            SettingsChanged?.Invoke();
        }

        [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
        private void RejectJoin(string reason) {
            this.LogRpcReceived(MethodName.RejectJoin, reason);
            Gpnt.Logger.Error($"cant join, {reason}");
            
            Gpnt.MultiplayerManager.SetDisconnectReason(MultiplayerManager.DisconnectReason.JoinRejected, reason);
            JoinRejected?.Invoke(reason);
            
            this.SendRpcId(1, MethodName.AcknowledgeRejection);
        }

        [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
        private void AcknowledgeRejection() {
            this.LogRpcReceived(MethodName.AcknowledgeRejection);
            if (!Multiplayer.IsServer()) return;
            
            int senderId = Multiplayer.GetRemoteSenderId();
            if (!_rejectedPeers.ContainsKey(senderId)) return;
            Gpnt.Logger.Log($"disconnecting rejected {senderId}");
            
            if (Multiplayer.MultiplayerPeer is ENetMultiplayerPeer peer) {
                peer.DisconnectPeer(senderId);
            }
        }
        
        public void CompleteJoin(long peerId) {
            if (!Multiplayer.IsServer()) return;
            _setupTimeouts.Remove(peerId);
            this.SendRpcId(peerId, MethodName.AcceptJoin);
        }
        
        [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
        private void AcceptJoin() {
            this.LogRpcReceived(MethodName.AcceptJoin);
            Gpnt.Logger.Log("host is happy to let you in");
            JoinedLobby?.Invoke();
        }
        
        [Rpc(MultiplayerApi.RpcMode.AnyPeer)]
        private void RequestReadyState(bool ready) {
            this.LogRpcReceived(MethodName.RequestReadyState, ready);
            if (!Multiplayer.IsServer() || Gpnt.MultiplayerManager.SessionState != Session.Lobby) return;
            
            long senderId = Multiplayer.GetRemoteSenderId();
            Gpnt.Logger.Log($"received ready from {senderId}: {ready}");
            
            if (!Gpnt.PlayerManager.Players.ContainsKey(senderId) || Gpnt.PlayerManager.IsPendingSetup(senderId)) return;
            
            ApplyReadyState(senderId, ready);
        }
        
        private void ApplyReadyState(long peerId, bool ready) {
            Gpnt.PlayerManager.ApplyReadyState(peerId, ready);
        }

        public void ResetReadyStates() {
            if (!Multiplayer.IsServer()) return;

            foreach (long peerId in Gpnt.PlayerManager.Players.Keys.ToArray()) {
                ApplyReadyState(peerId, false);
            }
        }
    }
}
