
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
        
        private const int TIMEOUT_WAIT = 30;
        
        private PlayerManager _players;
        
        private ulong _loadTimer;
        private readonly HashSet<long> _loadedPlayers = [];
        
        public int RoomSize { get; private set; } = 2;
        
        public Game SelectedGame { get; private set; } = GameModes.GameA;
        public bool InputDelayEnabled { get; private set; }
        public int InputDelayMs { get; private set; }
        
        public Session SessionState { get; private set; } = Session.None;
        
        public event Action<Session> SessionChanged;
        public event Action JoinedLobby;
        public event Action<string> JoinRejected;
        
        public override void _Ready() {
            _players = GetNode<PlayerManager>("/root/PlayerManager");
        }
        
        public override void _Process(double delta) {
            if (Multiplayer.MultiplayerPeer == null) return;
            
            if (Multiplayer.IsServer() && SessionState == Session.Loading && Time.GetTicksUsec() >= _loadTimer) {
                HandleLoadTimeout();
            }
        }
        
        public void InitializeHost(int playerCount) {
            RoomSize = playerCount;
            SetSessionState(Session.Lobby);
        }
        
        public void ResetForJoin() {
            _loadTimer = 0;
            _loadedPlayers.Clear();
        }
        
        public void HandlePeerConnected(long id) {
            if (!Multiplayer.IsServer()) return;
            
            if (_players.Players.Count >= RoomSize) {
                debug.Logger.Log($"sorry {id}, but the room's full. cya");
                RpcId(id, MethodName.RejectJoin, $"that lobby's too big and round for the {RoomSize + 1} of yous");
                return;
            }
            
            _players.AddPlayer(id);
            
            RpcId(id, MethodName.ReceiveRoomSize, RoomSize);
            RpcId(id, MethodName.ReceiveGameSettings, SelectedGame.Id, InputDelayEnabled, InputDelayMs);
            
            _players.BroadcastPlayerList();
            
            RpcId(id, MethodName.AcceptJoin);
            
            debug.Logger.Log($"letting {id} into the looby ({_players.Players.Count}/{RoomSize})");
        }
        
        public void HandlePeerDisconnected(long id) {
            if (!Multiplayer.IsServer()) return;
            _loadedPlayers.Remove(id);
            CheckLoading();
        }
        
        public void SetRoomSize(int size) {
            if (!Multiplayer.IsServer()) return;
            if (size is < MIN_PLAYERS or > MAX_PLAYERS) return;
            if (size < RoomSize && _players.Players.Values.Any(player => player.Slot > size)) return;
            
            RoomSize = size;
            Rpc(MethodName.ReceiveRoomSize, size);
        }
        
        [Rpc(MultiplayerApi.RpcMode.Authority)]
        private void ReceiveRoomSize(int roomSize) {
            debug.Logger.Log($"received room size: {roomSize}");
            
            RoomSize = roomSize;
            _players.InvokePlayersChanged();
        }

        public void SetGameSettings(Game game, bool delayEnabled, int delayMs) {
            if (Multiplayer.MultiplayerPeer == null || !Multiplayer.IsServer()) return;
            if (game == null) return;
            
            SelectedGame = game;
            InputDelayEnabled = delayEnabled;
            InputDelayMs = Math.Max(0, delayMs);
            
            _players.InvokePlayersChanged();
            Rpc(MethodName.ReceiveGameSettings, SelectedGame.Id, InputDelayEnabled, InputDelayMs);
        }
        
        [Rpc(MultiplayerApi.RpcMode.Authority)]
        private void ReceiveGameSettings(int game, bool delayEnabled, int delayMs) {
            Game selectedGame = GameModes.GetGameById(game);
            if (selectedGame == null) return;
            
            SelectedGame = selectedGame;
            InputDelayEnabled = delayEnabled;
            InputDelayMs = Math.Max(0, delayMs);
            
            _players.InvokePlayersChanged();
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
            
            SetSessionState(Session.Lobby);
            JoinedLobby?.Invoke();
        }
        
        private void SetSessionState(Session state) {
            if (SessionState == state) return;
            
            debug.Logger.Log($"updated session state {SessionState} -> {state}");
            
            SessionState = state;
            SessionChanged?.Invoke(state);
        }

        [Rpc(MultiplayerApi.RpcMode.Authority)]
        private void ReceiveSessionState(int state) {
            SetSessionState((Session) state);
        }
        
        public void ClearSession() {
            _loadTimer = 0;
            _loadedPlayers.Clear();
            
            SetSessionState(Session.None);
        }

        public void SetPlayerReady(bool ready) {
            if (_players.LocalPlayer == null) return;
            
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
            debug.Logger.Log($"received ready from {senderId}: {ready}");
            
            if (!_players.Players.ContainsKey(senderId)) return;
            
            ApplyReadyState(senderId, ready);
        }
        
        private void ApplyReadyState(long peerId, bool ready) {
            if (!_players.Players.TryGetValue(peerId, out PlayerData player)) return;
            
            player.IsReady = ready;
            
            _players.InvokePlayersChanged();
            _players.BroadcastPlayerList();
        }
        
        public void StartGame() {
            if (!Multiplayer.IsServer() || SessionState != Session.Lobby || _players.Players.Values.Any(player => !player.IsReady)) {
                return;
            }
            
            debug.Logger.Log($"starting game {SelectedGame.Name} ({SelectedGame.Id})");
            
            _loadedPlayers.Clear();
            _loadTimer = Time.GetTicksUsec() + TIMEOUT_WAIT * 1000000L;
            
            SetSessionState(Session.Loading);
            Rpc(MethodName.BeginGameLoad);
        }
        
        [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
        private void BeginGameLoad() {
            SetSessionState(Session.Loading);
            debug.Logger.Error("loading game scene");
            
            Error error = GetTree().ChangeSceneToFile(SelectedGame.ScenePath);
            if (error == Error.Ok) return;
            
            debug.Logger.Error($"failed to load game scene: {error}");
            
            if (Multiplayer.IsServer()) {
                AbortGameStart();
            } else {
                RpcId(1, MethodName.ReportGameLoadFailure, (int) error);
            }
        }
        
        public void NotifyGameLoaded() {
            if (SessionState != Session.Loading || Multiplayer.MultiplayerPeer == null) return;
            
            if (Multiplayer.IsServer()) {
                RegisterLoadedPlayer(1);
            } else {
                RpcId(1, MethodName.RequestGameLoaded);
            }
        }
        
        [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
        private void RequestGameLoaded() {
            if (!Multiplayer.IsServer() || SessionState != Session.Loading) return;
            RegisterLoadedPlayer(Multiplayer.GetRemoteSenderId());
        }
        
        private void RegisterLoadedPlayer(long peerId) {
            if (SessionState != Session.Loading) return;
            if (!_players.Players.ContainsKey(peerId)) return;
            
            _loadedPlayers.Add(peerId);
            
            debug.Logger.Log($"excuse {peerId} for dropping in ({_loadedPlayers.Count}/{_players.Players.Count})");
            
            CheckLoading();
        }
        
        [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
        private void ReportGameLoadFailure(int error) {
            if (!Multiplayer.IsServer() || SessionState != Session.Loading) return;
            
            long sender = Multiplayer.GetRemoteSenderId();
            
            debug.Logger.Error($"{sender} failed to load {(Error) error}");
            
            if (sender == 1) {
                AbortGameStart();
                return;
            }
            
            DisconnectUnloadedPlayer(sender);
            CheckLoading();
        }

        private void CheckLoading() {
            if (!Multiplayer.IsServer() || SessionState is not (Session.Loading or Session.WaitingForPlayers)) {
                return;
            }
            
            if (_players.Players.Count < MIN_PLAYERS) {
                AbortGameStart();
                return;
            }
            
            if (_loadedPlayers.Count != _players.Players.Count) return;
            _loadTimer = 0;
            
            if (SessionState == Session.WaitingForPlayers) return;
            
            debug.Logger.Log("everyone is here!!!!");
            SetSessionState(Session.WaitingForPlayers);
        }
        
        private void HandleLoadTimeout() {
            if (!Multiplayer.IsServer() || SessionState != Session.Loading) return;
            
            if (!_loadedPlayers.Contains(1)) {
                debug.Logger.Log("host dropped the ball, great going");
                AbortGameStart();
                return;
            }
            
            long[] missing = [.. _players.Players.Keys.Where(peerId => !_loadedPlayers.Contains(peerId))];
            
            debug.Logger.Log($"loading timed out after {TIMEOUT_WAIT}, kicking the chuds");
            debug.Logger.Log($"safe: [{string.Join(", ", _loadedPlayers)}], chuds: [{string.Join(", ", missing)}]");
            
            foreach (long peerId in missing) {
                DisconnectUnloadedPlayer(peerId);
            }
            
            CheckLoading();
        }
        
        private void DisconnectUnloadedPlayer(long peerId) {
            if (peerId == 1) return;
            
            debug.Logger.Log($"byebye israel {peerId} (failed to load)");
            
            if (Multiplayer.MultiplayerPeer is ENetMultiplayerPeer peer) {
                peer.DisconnectPeer((int) peerId, true);
            }
            
            _loadedPlayers.Remove(peerId);
            _players.RemovePlayer(peerId);
            _players.BroadcastPlayerList();
        }
        
        private void AbortGameStart() {
            if (!Multiplayer.IsServer()) return;
            
            debug.Logger.Log("game start aborted");
            Rpc(MethodName.ReturnToLobby);
        }
        
        [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
        private void ReturnToLobby() {
            _loadTimer = 0;
            _loadedPlayers.Clear();
            
            debug.Logger.Log("return to sender");
            
            SetSessionState(Session.Lobby);
            GetTree().ChangeSceneToFile("res://scenes/lobby.tscn");
        }
    }
}
