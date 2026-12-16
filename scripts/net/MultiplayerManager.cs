using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Godot.Collections;
using gpnt.scripts.game;
using gpnt.scripts.player;

namespace gpnt.scripts.net {
    public partial class MultiplayerManager: Node {
        public const ushort DEFAULT_PORT = 7778;
        public const int MIN_PLAYERS = 2;
        public const int MAX_PLAYERS = 4;
        private const int TIMEOUT_WAIT  = 30;
        private const double PING_INTERVAL = 0.5;

        private HttpRequest _httpRequest;
        private double _pingTimer;
        private ulong _loadTimer;
        private readonly HashSet<long> _loadedPlayers = [];
        private bool _receivedInitialPlayerList;

        public int RoomSize { get; private set; } = 2;

        public string PublicIp { get; private set; } = "localhost";
        public int Port { get; private set; } = DEFAULT_PORT;
        public Game SelectedGame { get; private set; } = GameModes.GameA;
        public bool InputDelayEnabled { get; private set; }
        public int InputDelayMs { get; private set; }

        public System.Collections.Generic.Dictionary<long, PlayerData> Players { get; } = new();
        public PlayerData LocalPlayer => Multiplayer.MultiplayerPeer == null ? null : Players.GetValueOrDefault(Multiplayer.GetUniqueId());
        public PlayerData HostPlayer => Players.GetValueOrDefault(1);

        public Session SessionState { get; private set; } = Session.None;
        
        public event Action Connected;
        public event Action Disconnected;
        public event Action ConnectionFailed;
        public event Action<long> PlayerConnected;
        public event Action<long> PlayerDisconnected;
        public event Action PlayersChanged;
        public event Action PingUpdated;
        public event Action<Session> SessionChanged;
        public event Action JoinedLobby;
        public event Action<string> JoinRejected;
        
        public override void _Ready() {
            _httpRequest = new HttpRequest();
            AddChild(_httpRequest);
            
            Multiplayer.PeerConnected += OnPeerConnected;
            Multiplayer.PeerDisconnected += OnPeerDisconnected;
            Multiplayer.ConnectedToServer += OnConnectedToServer;
            Multiplayer.ConnectionFailed += OnConnectionFailed;
            Multiplayer.ServerDisconnected += OnServerDisconnected;
            
            _httpRequest.RequestCompleted += OnPublicIpReceived;

            debug.Logger.Log("megaman is ready");
        }

        public override void _Process(double delta) {
            if (Multiplayer.MultiplayerPeer == null) return;
            
            if (Multiplayer.IsServer() && SessionState == Session.Loading && Time.GetTicksUsec() >= _loadTimer) {
                HandleLoadTimeout();
            }
            
            _pingTimer += delta;

            if (_pingTimer < PING_INTERVAL) return;

            _pingTimer = 0;
            PingUpdated?.Invoke();
        }

        public override void _ExitTree() {
            if (Multiplayer.MultiplayerPeer is ENetMultiplayerPeer peer) peer.Close();
            Multiplayer.MultiplayerPeer = null;
        }

        public Error Host(int playerCount, ushort port) {
            if (playerCount is < MIN_PLAYERS or > MAX_PLAYERS) return Error.InvalidParameter;
            debug.Logger.Log($"creating server on port {port}...");

            ENetMultiplayerPeer peer = new();
            Error error = peer.CreateServer(port, MAX_PLAYERS);
            if (error != Error.Ok) {
                debug.Logger.Error($"failed to create server: {error}");
                return error;
            }
            
            Error reqError = _httpRequest.Request("https://icanhazip.com/");
            if (reqError != Error.Ok) {
                debug.Logger.Error($"couldnt request public ip: {error}");
            }

            Port = port;
            RoomSize = playerCount;
            Multiplayer.MultiplayerPeer = peer;

            Players[1] = CreatePlayer(1, 1);
            SetSessionState(Session.Lobby);
            
            debug.Logger.Log($"hosting {RoomSize} size lobby on {port}, uid {Multiplayer.GetUniqueId()}");
            return Error.Ok;
        }
        
        private void OnPublicIpReceived(long result, long code, string[] headers, byte[] body) {
            if (code != 200) {
                debug.Logger.Error($"couldnt get ip addr, http error: {code}\n{body}");
                return;
            }

            PublicIp = System.Text.Encoding.UTF8.GetString(body).Trim();
            debug.Logger.Log($"got publix ip: {PublicIp}");
        }

        public Error Join(string address, ushort port) {
            debug.Logger.Log($"connectang to {address}:{port}");
            
            ENetMultiplayerPeer peer = new();
            Error error = peer.CreateClient(address, port);
            if (error != Error.Ok) {
                debug.Logger.Error($"failed to join server: {error}");
                return error;
            }

            PublicIp = address; // client only really needs to know connecting address
            Port = port;
            Players.Clear();
            Multiplayer.MultiplayerPeer = peer;
            _receivedInitialPlayerList = false;
            
            debug.Logger.Log($"created peer {Multiplayer.GetUniqueId()}");
            return Error.Ok;
        }

        public void Disconnect() {
            if (Multiplayer.MultiplayerPeer is ENetMultiplayerPeer peer) peer.Close();
            ClearSession();

            debug.Logger.Log("okay bye");
            Disconnected?.Invoke();
        }

        private PlayerData CreatePlayer(long peerId, int slot, bool notifyChange = true) {
            PlayerData player = new() {
                PeerId = peerId,
                Slot = slot,
                Username = $"Player{slot}",
                InLobby = true,
                Color = GetDefaultColor(slot),
                AccessoryIds = [GD.RandRange(0, 1), GD.RandRange(0, 1), GD.RandRange(0, 1)] // todo: PlayerData.RandomizeAccessories()
            };
            
            if (notifyChange) PlayersChanged?.Invoke();
            return player;
        }

        private void AddPlayer(long peerId) {
            int slot = 1;
            while (Players.Values.Any(player => player.Slot == slot)) slot++;

            Players[peerId] = CreatePlayer(peerId, slot);
            debug.Logger.Log($"player joined lobby: {peerId} slot {slot}");
            PlayerConnected?.Invoke(peerId);
        }

        public PlayerData[] GetPlayersBySlot() {
            PlayerData[] players = new PlayerData[RoomSize];
            foreach (PlayerData player in Players.Values) players[player.Slot - 1] = player;
            return players;
        }

        private void RemovePlayer(long peerId, bool notifyChange = true) {
            if (!Players.Remove(peerId, out PlayerData player)) return;
            debug.Logger.Log($"player gonerd: {peerId} ({player.Username}, slot {player.Slot})");
            
            if (Multiplayer.IsServer()) {
                foreach (PlayerData other in Players.Values.Where(other => other.Slot > player.Slot)) {
                    other.Slot--;
                    debug.Logger.Log($"scooting {other.Username} to slot {other.Slot}");
                }
            }
            
            PlayerDisconnected?.Invoke(peerId);
            if (notifyChange) PlayersChanged?.Invoke();
        }

        public void KickPlayer(long peerId) {
            if (!Multiplayer.IsServer() || peerId == 1 || !Players.ContainsKey(peerId)) return;
            debug.Logger.Log($"making {peerId} walk thee plank");
            Multiplayer.MultiplayerPeer.DisconnectPeer((int) peerId);
        }
        
        public void SetRoomSize(int size) {
            if (!Multiplayer.IsServer()) return;
            if (size is < MIN_PLAYERS or > MAX_PLAYERS) return;
            if (size < RoomSize && Players.Values.Any(player => player.Slot == size + 1)) return;
            RoomSize = size;
            Rpc(MethodName.ReceiveRoomSize, size);
        }

        public int GetPlayerPing(long peerId) {
            if (Multiplayer.MultiplayerPeer is not ENetMultiplayerPeer enet) return -1;

            if (Multiplayer.IsServer()) {
                if (!Players.ContainsKey(peerId)) return -1;
            }else {
                if (peerId != Multiplayer.GetUniqueId()) return -1;
                peerId = 1;
            }

            ENetPacketPeer peer = enet.GetPeer((int) peerId);

            if (peer == null || !peer.IsActive()) return -1;
            return (int) peer.GetStatistic(ENetPacketPeer.PeerStatistic.LastRoundTripTime);
        }

        public void SetGameSettings(Game game, bool delayEnabled, int delayMs) {
            if (Multiplayer.MultiplayerPeer == null || !Multiplayer.IsServer()) return;
            if (game == null) return;

            SelectedGame = game;
            InputDelayEnabled = delayEnabled;
            InputDelayMs = Math.Max(0, delayMs);

            PlayersChanged?.Invoke();
            Rpc(MethodName.ReceiveGameSettings, SelectedGame.Id, InputDelayEnabled, InputDelayMs);
        }

        [Rpc(MultiplayerApi.RpcMode.Authority)]
        private void ReceiveGameSettings(int game, bool delayEnabled, int delayMs) {
            Game selectedGame = GameModes.GetGameById(game);
            if (selectedGame == null) return;

            SelectedGame = selectedGame;
            InputDelayEnabled = delayEnabled;
            InputDelayMs = Math.Max(0, delayMs);

            PlayersChanged?.Invoke();
        }

        // todo: room info insteadf of one thingy
        private void OnPeerConnected(long id) {
            //debug.Logger.Log($"peer connected: {id}");
            if (!Multiplayer.IsServer()) return;

            if (Players.Count >= RoomSize) {
                debug.Logger.Log($"sorry {id}, but the room's full. cya");
                RpcId(id, MethodName.RejectJoin, $"that lobby's too big and round for the {RoomSize + 1} of yous");
                return;
            }

            AddPlayer(id);
            RpcId(id, MethodName.ReceiveRoomSize, RoomSize);
            RpcId(id, MethodName.ReceiveGameSettings, SelectedGame.Id, InputDelayEnabled, InputDelayMs);
            Rpc(MethodName.ReceivePlayerList, SerializePlayers());
            
            RpcId(id, MethodName.AcceptJoin);
            debug.Logger.Log($"letting {id} into the looby ({Players.Count}/{RoomSize})");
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
        
        private void OnPeerDisconnected(long id) {
            //debug.Logger.Log($"peer gonerd: {id}, room size: {Players.Count}/{RoomSize}");
            if (!Multiplayer.IsServer()) return;
            
            _loadedPlayers.Remove(id);
            RemovePlayer(id);
            Rpc(MethodName.ReceivePlayerList, SerializePlayers());
            CheckLoading();
        }

        private void OnConnectedToServer() {
            debug.Logger.Log($"connected to server");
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

        private Array<Dictionary> SerializePlayers() {
            Array<Dictionary> list = [];
            foreach (PlayerData player in Players.Values) list.Add(player.Serialize());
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
                    
                    if (_receivedInitialPlayerList) {
                        debug.Logger.Log($"player joined lobby: {peerId}");
                        PlayerConnected?.Invoke(peerId);
                    }
                }
            }

            foreach (long peerId in Players.Keys.Where(id => !receivedPlayers.Contains(id)).ToArray()) {
                RemovePlayer(peerId, false);
            }

            _receivedInitialPlayerList = true;
            PlayersChanged?.Invoke();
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

        private void ClearSession() {
            Multiplayer.MultiplayerPeer = null;
            _pingTimer = 0;
            _loadTimer = 0;
            _loadedPlayers.Clear();
            _receivedInitialPlayerList = false;
            Players.Clear();
            SetSessionState(Session.None);
            PlayersChanged?.Invoke();
        }

        public void SetUsername(string username) {
            if (Multiplayer.MultiplayerPeer == null) return;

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
            Rpc(MethodName.ReceivePlayerList, SerializePlayers());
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

        public void SetAccessory(PlayerData.AccessorySlot slot, int accessoryId) {
            if (LocalPlayer == null || LocalPlayer.IsReady) return;
            
            int[] ids = [LocalPlayer.AccessoryIds[0], LocalPlayer.AccessoryIds[1], LocalPlayer.AccessoryIds[2]];
            
            ids[(int) slot] = accessoryId;
            
            SetCustomization(ids[0], ids[1], ids[2], LocalPlayer.Color);
        }

        public void SetAccessoryColor(Color color) {
            if (LocalPlayer == null || LocalPlayer.IsReady) return;
            
            SetCustomization(LocalPlayer.AccessoryIds[0], LocalPlayer.AccessoryIds[1], LocalPlayer.AccessoryIds[2], color);
        }

        public void SetCustomization(int head, int face, int body, Color color) {
            if (LocalPlayer == null || LocalPlayer.IsReady) return;
            
            SubmitCustomization(head, face, body, color);
        }

        private void SubmitCustomization(int head, int face, int body, Color color) {
            if (Multiplayer.IsServer()) {
                ApplyCustomization(Multiplayer.GetUniqueId(), head, face, body, color);
            } else {
                RpcId(1, MethodName.RequestCustomization, head, face, body, color);
            }
        }

        [Rpc(MultiplayerApi.RpcMode.AnyPeer)]
        private void RequestCustomization(int head, int face, int body, Color color) {
            if (!Multiplayer.IsServer()) return;
            
            long senderId = Multiplayer.GetRemoteSenderId();
            if (!Players.TryGetValue(senderId, out PlayerData player) || player.IsReady) return;
            
            ApplyCustomization(senderId, head, face, body, color);
        }

        private void ApplyCustomization(long peerId, int head, int face, int body, Color color) {
            if (!Players.TryGetValue(peerId, out PlayerData player)) return;
            
            if (head is < 0 or > 1) return;
            if (face is < 0 or > 1) return;
            if (body is < 0 or > 1) return;
            
            player.AccessoryIds = [head, face, body];
            player.Color = color;
            
            PlayersChanged?.Invoke();
            Rpc(MethodName.ReceivePlayerList, SerializePlayers());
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
            debug.Logger.Log($"received ready from {senderId}: {ready}");
            if (!Players.ContainsKey(senderId)) return;

            ApplyReadyState(senderId, ready);
        }

        private void ApplyReadyState(long peerId, bool ready) {
            if (!Players.TryGetValue(peerId, out PlayerData player)) return;

            player.IsReady = ready;
            PlayersChanged?.Invoke();
            Rpc(MethodName.ReceivePlayerList, SerializePlayers());
        }

        public void StartGame() {
            if (!Multiplayer.IsServer() || SessionState != Session.Lobby || Players.Values.Any(player => !player.IsReady)) return;
            debug.Logger.Log($"starting game {SelectedGame.Name} ({SelectedGame.Id})");

            _loadedPlayers.Clear();
            _loadTimer = Time.GetTicksUsec() + TIMEOUT_WAIT * 1000000L;
            
            SetSessionState(Session.Loading);
            Rpc(MethodName.BeginGameLoad);
        }
        
        [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
        private void BeginGameLoad() {
            SetSessionState(Session.Loading);
            debug.Logger.Error($"loading game scene");
            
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
            if (!Players.ContainsKey(peerId)) return;
            
            _loadedPlayers.Add(peerId);
            
            debug.Logger.Log($"excuse {peerId} for dropping in ({_loadedPlayers.Count}/{Players.Count})");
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
            if (!Multiplayer.IsServer() || SessionState is not (Session.Loading or Session.WaitingForPlayers)) return;
            
            if (Players.Count < MIN_PLAYERS) {
                AbortGameStart();
                return;
            }
            
            if (_loadedPlayers.Count != Players.Count) return;
            _loadTimer = 0;
            
            if (SessionState == Session.WaitingForPlayers) return;
            
            debug.Logger.Log("everyone is here!!!!");
            SetSessionState(Session.WaitingForPlayers);
            //Rpc(MethodName.ReceiveSessionState, (int) Session.WaitingForPlayers);
        }
        
        private void HandleLoadTimeout() {
            if (!Multiplayer.IsServer() || SessionState != Session.Loading) return;
            
            if (!_loadedPlayers.Contains(1)) {
                debug.Logger.Log("host dropped the ball, great going");
                AbortGameStart();
                return;
            }
            
            long[] missing = [.. Players.Keys.Where(peerId => !_loadedPlayers.Contains(peerId))];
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
            RemovePlayer(peerId);
            Rpc(MethodName.ReceivePlayerList, SerializePlayers());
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
