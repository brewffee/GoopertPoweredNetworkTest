using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using gpnt.scripts.debug;
using gpnt.scripts.game;

namespace gpnt.scripts.net {
    public partial class GameManager: Node {
        private const int CLOCK_SYNC_SAMPLES = 4;
        private const long CLOCK_SYNC_INTERVAL = 100_000;
        private const long START_DELAY_USEC = 3_000_000; 
        private const long TIMEOUT_WAIT_USEC = 30_000_000;
        
        private Game _activeGame;
        private long _loadTimer;
        private readonly HashSet<long> _loadedPlayers = [];
        private readonly Dictionary<long, ClockSyncPeer> _clockSyncPeers = new();
        private int _clockSyncSeq;
        private long _scheduledStartUsec;
        private bool _startScheduled;
        private readonly HashSet<long> _finishedPlayers = [];
        
        public override void _Process(double delta) {
            if (Multiplayer.MultiplayerPeer == null || !Multiplayer.HasMultiplayerPeer()) return;
            
            if (_startScheduled && (long) Time.GetTicksUsec() >= _scheduledStartUsec) {
                _startScheduled = false;
                StartGame();
            }
            
            if (!Multiplayer.IsServer()) return;
            
            if (Gpnt.MultiplayerManager.SessionState == Session.Loading && (long) Time.GetTicksUsec() >= _loadTimer) {
                HandleLoadTimeout();
            }
            
            if (Gpnt.MultiplayerManager.SessionState == Session.Synchronizing) {
                ProcessClockSynchronization();
            }
        }
        
        public void ResetGameSession() {
            _activeGame = null;
            _loadTimer = 0;
            _loadedPlayers.Clear();
            _clockSyncPeers.Clear();
            _clockSyncSeq = 0;
            _scheduledStartUsec = 0;
            _startScheduled = false;
            _finishedPlayers.Clear();
        }
        
        public void HandlePeerDisconnected(long id) {
            if (!Multiplayer.IsServer()) return;
            
            _clockSyncPeers.Remove(id);
            if (Gpnt.MultiplayerManager.SessionState == Session.Synchronizing) {
                if (Gpnt.PlayerManager.Players.Count < LobbyManager.MIN_PLAYERS) {
                    AbortGameStart();
                    return;
                }
                
                CheckClockSynchronization();
            }
            
            _loadedPlayers.Remove(id);
            CheckLoading();
        }
        
        public void StartSession(GameInfo selectedGame) {
            if (!Multiplayer.HasMultiplayerPeer() || !Multiplayer.IsServer() || selectedGame == null) return;
            
            Gpnt.Logger.Log($"starting game {selectedGame.Name} ({selectedGame.Id})");
            
            _loadedPlayers.Clear();
            _loadTimer = (long) Time.GetTicksUsec() + TIMEOUT_WAIT_USEC;
            
            Gpnt.MultiplayerManager.SetSessionState(Session.Loading);
            this.SendRpc(MethodName.BeginGameLoad, selectedGame.Id);
        }
        
        public void NotifyGameLoaded(Game instance) {
            if (Gpnt.MultiplayerManager.SessionState != Session.Loading || Multiplayer.MultiplayerPeer == null) return;
            
            _activeGame = instance;
            
            if (Multiplayer.IsServer()) {
                RegisterLoadedPlayer(1);
            } else {
                this.SendRpcId(1, MethodName.RequestGameLoaded);
            }
        }
        
        [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
        private async void BeginGameLoad(int gameId) {
            this.LogRpcReceived(MethodName.BeginGameLoad, gameId);

            GameInfo gameInfo = GameModes.GetGameById(gameId);
            if (gameInfo == null) {
                Gpnt.Logger.Error($"received a weeird game id, that's not right: {gameId}");
                return;
            }
            
            Gpnt.MultiplayerManager.SetSessionState(Session.Loading);
            Gpnt.Logger.Log("loading game scene");
            
            Error error = await Gpnt.TransitionToScene(gameInfo.ScenePath);
            if (error == Error.Ok) return;
            
            Gpnt.Logger.Error($"failed to load game scene: {error}");
            if (Multiplayer.IsServer()) {
                AbortGameStart();
            } else {
                this.SendRpcId(1, MethodName.ReportGameLoadFailure, (int) error);
            }
        }
        
        [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
        private void RequestGameLoaded() {
            this.LogRpcReceived(MethodName.RequestGameLoaded);
            if (!Multiplayer.IsServer() || Gpnt.MultiplayerManager.SessionState != Session.Loading) return;
            RegisterLoadedPlayer(Multiplayer.GetRemoteSenderId());
        }
        
        private void RegisterLoadedPlayer(long peerId) {
            if (Gpnt.MultiplayerManager.SessionState != Session.Loading || !Gpnt.PlayerManager.Players.ContainsKey(peerId)) return;
            if (!_loadedPlayers.Add(peerId)) return;
            
            Gpnt.Logger.Log($"excuse {peerId} for dropping in ({_loadedPlayers.Count}/{Gpnt.PlayerManager.Players.Count})");
            
            CheckLoading();
        }
        
        [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
        private void ReportGameLoadFailure(int error) {
            this.LogRpcReceived(MethodName.ReportGameLoadFailure, error);
            if (!Multiplayer.IsServer() || Gpnt.MultiplayerManager.SessionState != Session.Loading) return;
            
            long sender = Multiplayer.GetRemoteSenderId();
            Gpnt.Logger.Error($"{sender} failed to load {(Error)error}");
            
            if (sender == 1) {
                AbortGameStart();
                return;
            }
            
            DisconnectUnloadedPlayer(sender);
            CheckLoading();
        }

        private void CheckLoading() {
            if (!Multiplayer.HasMultiplayerPeer() || !Multiplayer.IsServer() || Gpnt.MultiplayerManager.SessionState is not (Session.Loading or Session.WaitingForPlayers)) {
                return;
            }
            
            if (Gpnt.PlayerManager.Players.Count < LobbyManager.MIN_PLAYERS) {
                AbortGameStart();
                return;
            }
            
            if (_loadedPlayers.Count != Gpnt.PlayerManager.Players.Count) return;
            _loadTimer = 0;
            
            if (Gpnt.MultiplayerManager.SessionState == Session.WaitingForPlayers) return;
            
            Gpnt.Logger.Log("everyone is here!!!!");
            Gpnt.MultiplayerManager.SetSessionState(Session.WaitingForPlayers);
            BeginClockSynchronization();
        }
        
        private void HandleLoadTimeout() {
            if (!Multiplayer.HasMultiplayerPeer() || !Multiplayer.IsServer() || Gpnt.MultiplayerManager.SessionState != Session.Loading) return;
            
            if (!_loadedPlayers.Contains(1)) {
                Gpnt.Logger.Log("host dropped the ball, great going");
                AbortGameStart();
                return;
            }
            
            long[] missing = [.. Gpnt.PlayerManager.Players.Keys.Where(peerId => !_loadedPlayers.Contains(peerId))];
            
            Gpnt.Logger.Log($"loading timed out after {TIMEOUT_WAIT_USEC / 1_000_000}s, kicking the chuds");
            Gpnt.Logger.Log($"safe: [{string.Join(", ", _loadedPlayers)}], chuds: [{string.Join(", ", missing)}]");
            
            foreach (long peerId in missing) DisconnectUnloadedPlayer(peerId);
            CheckLoading();
        }
        
        private void DisconnectUnloadedPlayer(long peerId) {
            if (peerId == 1 || !Gpnt.PlayerManager.Players.ContainsKey(peerId)) return;
            
            Gpnt.Logger.Log($"byebye israel {peerId} (failed to load)");
            
            if (Multiplayer.MultiplayerPeer is ENetMultiplayerPeer peer) {
                peer.DisconnectPeer((int) peerId, true);
            }
            
            _loadedPlayers.Remove(peerId);
            Gpnt.PlayerManager.RemovePlayer(peerId);
        }
        
        private void AbortGameStart() {
            if (!Multiplayer.HasMultiplayerPeer() || !Multiplayer.IsServer()) return;
            
            Gpnt.Logger.Log("game start aborted");
            SendPlayerData();
            this.SendRpc(MethodName.ReturnToLobby);
        }

        private void SendPlayerData() {
            if (!Multiplayer.IsServer()) return;

            foreach (long peerId in Gpnt.PlayerManager.Players.Keys.Where(peerId => peerId != 1)) {
                Gpnt.PlayerManager.SendInitialPlayerList(peerId);
            }
        }
        
        private void BeginClockSynchronization() {
            if (!Multiplayer.IsServer()) return;
            
            Gpnt.MultiplayerManager.SetSessionState(Session.Synchronizing);
            _clockSyncPeers.Clear();
            _clockSyncSeq = 0;
            
            long now = (long) Time.GetTicksUsec();
            foreach (long peerId in Gpnt.PlayerManager.Players.Keys.Where(peerId => peerId != 1)) {
                _clockSyncPeers[peerId] = new ClockSyncPeer {
                    NextRequestUsec = now
                };
            }
            
            Gpnt.Logger.Log($"starting clocksync for {_clockSyncPeers.Count} peers");
            
            if (_clockSyncPeers.Count == 0) FinishClockSynchronization();
        }
        
        private void ProcessClockSynchronization() {
            long now = (long) Time.GetTicksUsec();
            
            foreach ((long peerId, ClockSyncPeer peer) in _clockSyncPeers) {
                if (peer.Synchronized || peer.Pending) continue;
                if (now < peer.NextRequestUsec) continue;
                
                int sampleId = ++_clockSyncSeq;
                
                peer.Pending = true;
                peer.PendingSampleId = sampleId;
                peer.HostTimestampUsec = now;
                peer.NextRequestUsec = now + CLOCK_SYNC_INTERVAL;
                
                this.SendRpcId(peerId, MethodName.ReceiveClockSyncRequest, sampleId);
            }
        }
        
        [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
        private void ReceiveClockSyncRequest(int sampleId) {
            this.LogRpcReceived(MethodName.ReceiveClockSyncRequest, sampleId);
            if (Multiplayer.IsServer()) return;
            
            long t2 = (long) Time.GetTicksUsec();
            long t3 = (long) Time.GetTicksUsec();
            
            this.SendRpcId(1, MethodName.ReceiveClockSyncResponse, sampleId, t2, t3);
        }
        
        [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
        private void ReceiveClockSyncResponse(int sampleId, long t2, long t3) {
            this.LogRpcReceived(MethodName.ReceiveClockSyncResponse, sampleId, t2, t3);
            if (!Multiplayer.IsServer()) return;
            
            long peerId = Multiplayer.GetRemoteSenderId();
            
            if (!_clockSyncPeers.TryGetValue(peerId, out ClockSyncPeer peer)) return;
            if (!peer.Pending || peer.PendingSampleId != sampleId) return;
            
            long t4 = (long) Time.GetTicksUsec();
            long t1 = peer.HostTimestampUsec;
            
            peer.Pending = false;
            
            long rtt = (t4 - t1) - (t3 - t2);
            long offset = ((t2 - t1) + (t3 - t4)) / 2;
            
            peer.SamplesReceived++;
            
            if (rtt < peer.BestRttUsec) {
                peer.BestRttUsec = rtt;
                peer.BestOffsetUsec = offset;
            }
            
            Gpnt.Logger.Log(
                $"sample from {peerId}: {peer.SamplesReceived}/{CLOCK_SYNC_SAMPLES}, offset {offset / 1000.0:f2}ms, rtt {rtt / 1000.0:f2}ms"
            );
            
            if (peer.SamplesReceived >= CLOCK_SYNC_SAMPLES) {
                peer.Synchronized = true;
                
                Gpnt.Logger.Log(
                    $"clock synced with {peerId}: offset {peer.BestOffsetUsec / 1000.0:f2}ms, best rtt {peer.BestRttUsec / 1000.0:f2}ms"
                );
            }
            
            CheckClockSynchronization();
        }
        
        private void CheckClockSynchronization() {
            if (_clockSyncPeers.Values.Any(peer => !peer.Synchronized)) {
                return;
            }
            
            FinishClockSynchronization();
        }
        
        private void FinishClockSynchronization() {
            Gpnt.Logger.Log("everyone's on the same page");
            
            foreach (KeyValuePair<long,ClockSyncPeer> entry in _clockSyncPeers) {
                Gpnt.Logger.Log($"peer {entry.Key}: offset {entry.Value.BestOffsetUsec / 1000:f2}ms");
                
                this.SendRpcId(entry.Key, MethodName.ReceiveClockSyncComplete, entry.Value.BestOffsetUsec, entry.Value.BestRttUsec);
            }
            
            ScheduleGameStart();
        }
        
        [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
        private void ReceiveClockSyncComplete(long offsetUsec, long rttUsec) {
            this.LogRpcReceived(MethodName.ReceiveClockSyncComplete, offsetUsec, rttUsec);
            if (Multiplayer.IsServer()) return;
            
            Gpnt.Logger.Log($"clock synced with host: offset {offsetUsec / 1000:f2}ms, best rtt {rttUsec / 1000:f2}ms");
        }
        
        private void ScheduleGameStart() {
            if (!Multiplayer.IsServer()) return;
            
            Gpnt.MultiplayerManager.SetSessionState(Session.Starting);
            
            _scheduledStartUsec = (long) Time.GetTicksUsec() + START_DELAY_USEC;
            
            foreach ((long peerId, ClockSyncPeer peer) in _clockSyncPeers) {
                long clientStartUsec = _scheduledStartUsec + peer.BestOffsetUsec;
                this.SendRpcId(peerId, MethodName.ReceiveScheduledStart, clientStartUsec);
            }
            
            StartAtScheduledTime(_scheduledStartUsec);
        }
        
        [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
        private void ReceiveScheduledStart(long startTimeUsec) {
            this.LogRpcReceived(MethodName.ReceiveScheduledStart, startTimeUsec);
            if (Multiplayer.IsServer()) return;
            
            StartAtScheduledTime(startTimeUsec);
        }
        
        private void StartAtScheduledTime(long startTimeUsec) {
            _scheduledStartUsec = startTimeUsec;
            _startScheduled = true;
            
            long remainingUsec = Math.Max(0, startTimeUsec - (long) Time.GetTicksUsec());
            DateTime startTime = DateTime.Now.AddMilliseconds(remainingUsec / 1000f);

            Gpnt.Logger.Log($"game will start in {remainingUsec / 1000:f0}ms ({startTime:HH:mm:ss.fff})");
        }
        
        private void StartGame() {
            if (Gpnt.MultiplayerManager.SessionState is not (Session.Starting or Session.InProgress)) return;
            
            if (Multiplayer.IsServer()) {
                Gpnt.MultiplayerManager.SetSessionState(Session.InProgress);
            }
            
            Gpnt.Logger.Log($"starting game: {_activeGame?.GetType().Name}");
            _activeGame?.StartGame();
        }
        
        public void NotifyGameFinished() {
            if (!Multiplayer.HasMultiplayerPeer()) return;

            if (Multiplayer.IsServer()) {
                RegisterFinishedPlayer(Multiplayer.GetUniqueId());
            } else {
                this.SendRpcId(1, MethodName.ReceiveGameFinished);
            }
        }
        
        [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
        private void ReceiveGameFinished() {
            this.LogRpcReceived(MethodName.ReceiveGameFinished);
            long id = Multiplayer.GetRemoteSenderId();
            RegisterFinishedPlayer(id);
        }

        private void RegisterFinishedPlayer(long id) {
            if (!Multiplayer.IsServer() || Gpnt.MultiplayerManager.SessionState != Session.InProgress || !Gpnt.PlayerManager.Players.ContainsKey(id)) return;

            if (!_finishedPlayers.Add(id)) return;
            
            Gpnt.Logger.Log($"player {id} has finished playing");
            
            if (_finishedPlayers.Count < Gpnt.PlayerManager.Players.Count) return;
            
            // todo: set game end state before leaving, require player ready to leave W TIMEOUT!!!
            Gpnt.Logger.Log($"alright time to pack it up");
            SendPlayerData();
            this.SendRpc(MethodName.ReturnToLobby);
        }
        
        [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
        private void ReturnToLobby() {
            this.LogRpcReceived(MethodName.ReturnToLobby);
            ResetGameSession();
            Gpnt.Logger.Log("return to sender");
            
            if (Multiplayer.IsServer()) {
                Gpnt.LobbyManager.ResetReadyStates();
            }
            
            Gpnt.MultiplayerManager.SetSessionState(Session.Lobby);
            Gpnt.TransitionToScene(Gpnt.LOBBY_SCENE);
        }
    }
}

