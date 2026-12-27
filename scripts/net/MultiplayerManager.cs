
using System;
using Godot;

namespace gpnt.scripts.net {
    public partial class MultiplayerManager: Node {
        public const ushort DEFAULT_PORT = 7778;
                
        public string PublicIp { get; private set; } = "localhost";
        public int Port { get; private set; } = DEFAULT_PORT;
        public Session SessionState { get; private set; } = Session.None;
        
        private HttpRequest _httpRequest;
        
        public event Action<Session> SessionChanged;
        public event Action Connected;
        public event Action Disconnected;
        public event Action ConnectionFailed;
        
        private PlayerManager _pm;
        private LobbyManager _lm;
        private GameManager _gm;
        
        public override void _Ready() {
            _pm = GetTree().Root.GetNode<PlayerManager>("PlayerManager");
            _lm = GetTree().Root.GetNode<LobbyManager>("LobbyManager");
            _gm = GetTree().Root.GetNode<GameManager>("GameManager");
            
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
        
        public override void _ExitTree() {
            if (Multiplayer.MultiplayerPeer is ENetMultiplayerPeer peer) peer.Close();
            Multiplayer.MultiplayerPeer = null;
        }
        
        public Error Host(int playerCount, ushort port) {
            if (playerCount is < LobbyManager.MIN_PLAYERS or > LobbyManager.MAX_PLAYERS) {
                return Error.InvalidParameter;
            }
            
            debug.Logger.Log($"creating server on port {port}...");
            
            ENetMultiplayerPeer peer = new();
            Error error = peer.CreateServer(port, LobbyManager.MAX_PLAYERS);
            if (error != Error.Ok) {
                debug.Logger.Error($"failed to create server: {error}");
                return error;
            }
            
            Error reqError = _httpRequest.Request("https://icanhazip.com/");
            if (reqError != Error.Ok) {
                debug.Logger.Error($"couldnt request public ip: {reqError}");
            }
            
            _gm.ResetForSession();
            _pm.ClearPlayers(false);
            
            Port = port;
            Multiplayer.MultiplayerPeer = peer;
            
            _pm.CreateHostPlayer();
            _lm.InitializeHost(playerCount);
            
            debug.Logger.Log($"hosting {playerCount} size lobby on {port}, uid {Multiplayer.GetUniqueId()}");
            return Error.Ok;
        }
        
        public Error Join(string address, ushort port) {
            debug.Logger.Log($"connectang to {address}:{port}");
            
            ENetMultiplayerPeer peer = new();
            Error error = peer.CreateClient(address, port);
            if (error != Error.Ok) {
                debug.Logger.Error($"failed to join server: {error}");
                return error;
            }
            
            PublicIp = address;
            Port = port;
            
            _pm.ClearPlayers();
            _gm.ResetForSession();
            ClearSession();
            
            Multiplayer.MultiplayerPeer = peer;
            
            debug.Logger.Log($"created peer {Multiplayer.GetUniqueId()}");
            return Error.Ok;
        }
        
        public void Disconnect() {
            if (Multiplayer.MultiplayerPeer is ENetMultiplayerPeer peer) peer.Close();
            Multiplayer.MultiplayerPeer = null;
            
            _gm.ResetForSession();
            ClearSession();
            _pm.ClearPlayers(false);
            
            debug.Logger.Log("okay bye");
            Disconnected?.Invoke();
        }
        
        public void SetSessionState(Session state) {
            if (!Multiplayer.HasMultiplayerPeer()) {
                ApplySessionState(state);
                return;
            }
            
            if (!Multiplayer.IsServer()) return;
            Rpc(MethodName.ReceiveSessionState, (int) state);
        }
        
        public void SendSessionState(long peerId) {
            if (!Multiplayer.IsServer()) return;
            RpcId(peerId, MethodName.ReceiveSessionState, (int) SessionState);
        }
        
        public void ClearSession() {
            ApplySessionState(Session.None);
        }
        
        [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
        private void ReceiveSessionState(int state) {
            if (!Enum.IsDefined(typeof(Session), state)) return;
            ApplySessionState((Session) state);
        }
        
        private void ApplySessionState(Session state) {
            if (SessionState == state) return;
            
            debug.Logger.Log($"updated session state {SessionState} -> {state}");
            
            SessionState = state;
            SessionChanged?.Invoke(state);
        }
        
        private void OnPublicIpReceived(long result, long code, string[] headers, byte[] body) {
            if (code != 200) {
                debug.Logger.Error($"couldnt get ip addr, http error: {code}\n{body}");
                return;
            }
            
            PublicIp = System.Text.Encoding.UTF8.GetString(body).Trim();
            debug.Logger.Log($"got publix ip: {PublicIp}");
        }

        private void OnPeerConnected(long id) {
            if (!Multiplayer.IsServer()) return;
            
            _lm.HandlePeerConnected(id);
        }

        private void OnPeerDisconnected(long id) {
            if (!Multiplayer.IsServer()) return;
            
            _pm.RemovePlayer(id);
            _pm.BroadcastPlayerList();
            _lm.HandlePeerDisconnected(id);
        }

        private void OnConnectedToServer() {
            debug.Logger.Log("connected to server");
            Connected?.Invoke();
        }

        private void OnConnectionFailed() {
            debug.Logger.Error("connection failed");
            
            ClearSession();
            _pm.ClearPlayers();
            
            ConnectionFailed?.Invoke();
        }

        private void OnServerDisconnected() {
            debug.Logger.Log("host fucked off");
            
            Multiplayer.MultiplayerPeer = null;
            
            ClearSession();
            _pm.ClearPlayers(false);
            
            Disconnected?.Invoke();
        }
    }
}
