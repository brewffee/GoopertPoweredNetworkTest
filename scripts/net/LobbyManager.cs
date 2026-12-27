
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using gpnt.scripts.game;
using gpnt.scripts.player;

namespace gpnt.scripts.net {
    public partial class LobbyManager: Node {
        public const int MIN_PLAYERS = 2;
        public const int MAX_PLAYERS = 4;
        
        public int RoomSize { get; private set; } = 2;
        public Game SelectedGame { get; private set; } = GameModes.GameA;
        public bool InputDelayEnabled { get; private set; }
        public int InputDelayMs { get; private set; } // todo
        
        public event Action JoinedLobby;
        public event Action<string> JoinRejected;
        
        private PlayerManager _pm;
        private MultiplayerManager _mp;
        private GameManager _gm;
        
        public override void _Ready() {
            _pm = GetTree().Root.GetNode<PlayerManager>("PlayerManager");
            _mp = GetTree().Root.GetNode<MultiplayerManager>("MultiplayerManager");
            _gm = GetTree().Root.GetNode<GameManager>("GameManager");
        }
        
        public void InitializeHost(int playerCount) {
            RoomSize = playerCount;
            _mp.SetSessionState(Session.Lobby);
        }
        
        public void HandlePeerConnected(long id) {
            if (!Multiplayer.IsServer()) return;
            
            if (_pm.Players.Count >= RoomSize) {
                debug.Logger.Log($"sorry {id}, but the room's full. cya");
                RpcId(id, MethodName.RejectJoin, $"that lobby's too big and round for the {RoomSize + 1} of yous");
                return;
            }
            
            _pm.AddPlayer(id);
            
            _mp.SendSessionState(id);
            RpcId(id, MethodName.ReceiveRoomSize, RoomSize);
            RpcId(id, MethodName.ReceiveGameSettings, SelectedGame.Id, InputDelayEnabled, InputDelayMs);
            
            _pm.BroadcastPlayerList();
            
            RpcId(id, MethodName.AcceptJoin);
            
            debug.Logger.Log($"letting {id} into the looby ({_pm.Players.Count}/{RoomSize})");
        }
        
        public void HandlePeerDisconnected(long id) {
            if (!Multiplayer.IsServer()) return;
            _gm.HandlePeerDisconnected(id);
        }
        
        public void SetRoomSize(int size) {
            if (!Multiplayer.IsServer()) return;
            if (size is < MIN_PLAYERS or > MAX_PLAYERS) return;
            if (size < RoomSize && _pm.Players.Values.Any(player => player.Slot > size)) return;
            
            RoomSize = size;
            Rpc(MethodName.ReceiveRoomSize, size);
        }
        
        public void SetGameSettings(Game game, bool delayEnabled, int delayMs) {
            if (Multiplayer.MultiplayerPeer == null || !Multiplayer.IsServer()) return;
            if (game == null) return;
            
            SelectedGame = game;
            InputDelayEnabled = delayEnabled;
            InputDelayMs = Math.Max(0, delayMs);
            
            _pm.InvokePlayersChanged();
            Rpc(MethodName.ReceiveGameSettings, SelectedGame.Id, InputDelayEnabled, InputDelayMs);
        }
        
        public void SetPlayerReady(bool ready) {
            if (_pm.LocalPlayer == null) return;
            
            if (Multiplayer.IsServer()) {
                ApplyReadyState(Multiplayer.GetUniqueId(), ready);
            } else {
                RpcId(1, MethodName.RequestReadyState, ready);
            }
        }
        
        public void StartGame() {
            if (!Multiplayer.IsServer() || _mp.SessionState != Session.Lobby || _pm.Players.Values.Any(player => !player.IsReady)) {
                return;
            }

            _gm.StartSession(SelectedGame);
        }
        
        [Rpc(MultiplayerApi.RpcMode.Authority)]
        private void ReceiveRoomSize(int roomSize) {
            debug.Logger.Log($"received room size: {roomSize}");
            
            RoomSize = roomSize;
            _pm.InvokePlayersChanged();
        }
        
        [Rpc(MultiplayerApi.RpcMode.Authority)]
        private void ReceiveGameSettings(int game, bool delayEnabled, int delayMs) {
            Game selectedGame = GameModes.GetGameById(game);
            if (selectedGame == null) return;
            
            SelectedGame = selectedGame;
            InputDelayEnabled = delayEnabled;
            InputDelayMs = Math.Max(0, delayMs);
            
            _pm.InvokePlayersChanged();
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
            
            if (!_pm.Players.ContainsKey(senderId)) return;
            
            ApplyReadyState(senderId, ready);
        }
        
        private void ApplyReadyState(long peerId, bool ready) {
            if (!_pm.Players.TryGetValue(peerId, out PlayerData player)) return;
            
            player.IsReady = ready;
            
            _pm.InvokePlayersChanged();
            _pm.BroadcastPlayerList();
        }
    }
}
