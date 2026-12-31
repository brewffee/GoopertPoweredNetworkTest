using System;
using System.Linq;
using Godot;
using Godot.Collections;
using gpnt.scripts.game;
using gpnt.scripts.player;

namespace gpnt.scripts.net {
    public partial class LobbyManager: Node {
        private const long REJEC_TIMEOUT_USEC = 1_000_000;

        public const int MIN_PLAYERS = 2;
        public const int MAX_PLAYERS = 4;
        
        public int RoomSize { get; private set; } = 2;
        public GameInfo SelectedGame { get; private set; } = GameModes.First();
        public bool InputDelayEnabled { get; private set; }
        public int InputDelayMs { get; private set; } // todo: min game + per player addition
        
        private readonly Dictionary<long, long> _rejectedPeers = new();
        
        public event Action JoinedLobby;
        public event Action<string> JoinRejected;
        public event Action SettingsChanged;
        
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
        }
        
        public void InitializeHost(int playerCount) {
            RoomSize = playerCount;
            Gpnt.MultiplayerManager.SetSessionState(Session.Lobby);
        }
        
        public void HandlePeerConnected(long id) {
            if (!Multiplayer.IsServer()) return;
            
            if (Gpnt.PlayerManager.Players.Count >= RoomSize) {
                Gpnt.Logger.Log($"sorry {id}, but the room's full. cya");
                RpcId(id, MethodName.RejectJoin, $"that lobby's too big and round for the {RoomSize + 1} of yous");
                _rejectedPeers[id] = (long) Time.GetTicksUsec() + REJEC_TIMEOUT_USEC;
                return;
            }

            if (Gpnt.MultiplayerManager.SessionState != Session.Lobby) {
                Gpnt.Logger.Log("looks like they're partying without you");
                RpcId(id, MethodName.RejectJoin, $"a game is already in progress!");
                _rejectedPeers[id] = (long) Time.GetTicksUsec() + REJEC_TIMEOUT_USEC;
                return;
            }
            
            Gpnt.PlayerManager.AddPlayer(id);
            
            Gpnt.MultiplayerManager.SendSessionState(id);
            RpcId(id, MethodName.ReceiveRoomSize, RoomSize);
            RpcId(id, MethodName.ReceiveGameSettings, SelectedGame.Id, InputDelayEnabled, InputDelayMs);
            
            Gpnt.PlayerManager.BroadcastPlayerList();
            
            RpcId(id, MethodName.AcceptJoin);
            
            Gpnt.Logger.Log($"letting {id} into the looby ({Gpnt.PlayerManager.Players.Count}/{RoomSize})");
        }
        
        public void HandlePeerDisconnected(long id) {
            if (!Multiplayer.IsServer()) return;
            _rejectedPeers.Remove(id);
            Gpnt.GameManager.HandlePeerDisconnected(id);
        }
        
        public void SetRoomSize(int size) {
            if (!Multiplayer.IsServer()) return;
            if (Gpnt.MultiplayerManager.SessionState != Session.Lobby) return;
            if (size is < MIN_PLAYERS or > MAX_PLAYERS) return;
            if (size < RoomSize && Gpnt.PlayerManager.Players.Values.Any(player => player.Slot > size)) return;
            
            RoomSize = size;
            Rpc(MethodName.ReceiveRoomSize, size);
        }
        
        public void SetGameSettings(GameInfo game, bool delayEnabled, int delayMs) {
            if (Multiplayer.MultiplayerPeer == null || !Multiplayer.IsServer()) return;
            if (Gpnt.MultiplayerManager.SessionState != Session.Lobby) return;
            if (game == null) return;
            
            SelectedGame = game;
            InputDelayEnabled = delayEnabled;
            InputDelayMs = Math.Max(0, delayMs);
            
            Gpnt.PlayerManager.InvokePlayersChanged();
            Rpc(MethodName.ReceiveGameSettings, SelectedGame.Id, InputDelayEnabled, InputDelayMs);
        }
        
        public void SetPlayerReady(bool ready) {
            if (Gpnt.PlayerManager.LocalPlayer == null || Gpnt.MultiplayerManager.SessionState != Session.Lobby) return;
            
            if (Multiplayer.IsServer()) {
                ApplyReadyState(Multiplayer.GetUniqueId(), ready);
            } else {
                RpcId(1, MethodName.RequestReadyState, ready);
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
            Gpnt.Logger.Log($"received room size: {roomSize}");
            
            RoomSize = roomSize;
            SettingsChanged?.Invoke();
        }
        
        [Rpc(MultiplayerApi.RpcMode.Authority)]
        private void ReceiveGameSettings(int game, bool delayEnabled, int delayMs) {
            GameInfo selectedGame = GameModes.GetGameById(game);
            if (selectedGame == null) return;
            
            SelectedGame = selectedGame;
            InputDelayEnabled = delayEnabled;
            InputDelayMs = Math.Max(0, delayMs);
            
            SettingsChanged?.Invoke();
        }

        [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
        private void RejectJoin(string reason) {
            Gpnt.Logger.Error($"cant join, {reason}");
            
            JoinRejected?.Invoke(reason);
            RpcId(1, MethodName.AcknowledgeRejection);
        }

        [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
        private void AcknowledgeRejection() {
            if (!Multiplayer.IsServer()) return;
            
            int senderId = Multiplayer.GetRemoteSenderId();
            if (!_rejectedPeers.ContainsKey(senderId)) return;
            Gpnt.Logger.Log($"disconnecting rejected {senderId}");
            
            if (Multiplayer.MultiplayerPeer is ENetMultiplayerPeer peer) {
                peer.DisconnectPeer(senderId);
            }
        }
        
        [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
        private void AcceptJoin() {
            Gpnt.Logger.Log("host is happy to let you in");
            JoinedLobby?.Invoke();
        }
        
        [Rpc(MultiplayerApi.RpcMode.AnyPeer)]
        private void RequestReadyState(bool ready) {
            if (!Multiplayer.IsServer() || Gpnt.MultiplayerManager.SessionState != Session.Lobby) return;
            
            long senderId = Multiplayer.GetRemoteSenderId();
            Gpnt.Logger.Log($"received ready from {senderId}: {ready}");
            
            if (!Gpnt.PlayerManager.Players.ContainsKey(senderId)) return;
            
            ApplyReadyState(senderId, ready);
        }
        
        private void ApplyReadyState(long peerId, bool ready) {
            if (!Gpnt.PlayerManager.Players.TryGetValue(peerId, out PlayerData player)) return;
            
            player.IsReady = ready;
            
            Gpnt.PlayerManager.InvokePlayersChanged();
            Gpnt.PlayerManager.BroadcastPlayerList();
        }

        public void ResetReadyStates() {
            if (!Multiplayer.IsServer()) return;

            foreach (PlayerData player in Gpnt.PlayerManager.Players.Values) {
                player.IsReady = false;
            }
            
            Gpnt.PlayerManager.InvokePlayersChanged();
            Gpnt.PlayerManager.BroadcastPlayerList();
        }
    }
}
