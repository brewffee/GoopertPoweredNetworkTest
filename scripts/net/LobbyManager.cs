using System;
using System.Linq;
using Godot;
using gpnt.scripts.game;
using gpnt.scripts.player;

namespace gpnt.scripts.net {
    public partial class LobbyManager: Node {
        public const int MIN_PLAYERS = 2;
        public const int MAX_PLAYERS = 4;
        
        public int RoomSize { get; private set; } = 2;
        public GameInfo SelectedGame { get; private set; } = GameModes.First();
        public bool InputDelayEnabled { get; private set; }
        public int InputDelayMs { get; private set; } // todo: min game + per player addition
        
        public event Action JoinedLobby;
        public event Action<string> JoinRejected;
        public event Action SettingsChanged;
        
        public void InitializeHost(int playerCount) {
            RoomSize = playerCount;
            Gpnt.MultiplayerManager.SetSessionState(Session.Lobby);
        }
        
        public void HandlePeerConnected(long id) {
            if (!Multiplayer.IsServer()) return;
            
            if (Gpnt.PlayerManager.Players.Count >= RoomSize) {
                debug.Logger.Log($"sorry {id}, but the room's full. cya");
                RpcId(id, MethodName.RejectJoin, $"that lobby's too big and round for the {RoomSize + 1} of yous");
                return;
            }
            
            Gpnt.PlayerManager.AddPlayer(id);
            
            Gpnt.MultiplayerManager.SendSessionState(id);
            RpcId(id, MethodName.ReceiveRoomSize, RoomSize);
            RpcId(id, MethodName.ReceiveGameSettings, SelectedGame.Id, InputDelayEnabled, InputDelayMs);
            
            Gpnt.PlayerManager.BroadcastPlayerList();
            
            RpcId(id, MethodName.AcceptJoin);
            
            debug.Logger.Log($"letting {id} into the looby ({Gpnt.PlayerManager.Players.Count}/{RoomSize})");
        }
        
        public void HandlePeerDisconnected(long id) {
            if (!Multiplayer.IsServer()) return;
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
            debug.Logger.Log($"received room size: {roomSize}");
            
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
            debug.Logger.Error($"cant join, {reason}");
            
            JoinRejected?.Invoke(reason);
            RpcId(1, MethodName.AcknowledgeRejection);
        }

        [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
        private void AcknowledgeRejection() {
            if (!Multiplayer.IsServer()) return;
            
            int senderId = Multiplayer.GetRemoteSenderId();
            debug.Logger.Log($"disconnecting rejected {senderId}");
            
            if (Multiplayer.MultiplayerPeer is ENetMultiplayerPeer peer) {
                peer.DisconnectPeer(senderId);
            }
        }
        
        [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
        private void AcceptJoin() {
            debug.Logger.Log("host is happy to let you in");
            
            JoinedLobby?.Invoke();
        }
        
        [Rpc(MultiplayerApi.RpcMode.AnyPeer)]
        private void RequestReadyState(bool ready) {
            if (!Multiplayer.IsServer()) return;
            
            long senderId = Multiplayer.GetRemoteSenderId();
            debug.Logger.Log($"received ready from {senderId}: {ready}");
            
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
