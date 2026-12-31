using System;
using Godot;

namespace gpnt.scripts.net {
    public partial class MultiplayerManager: Node {
        public const ushort DEFAULT_PORT = 7778;
                
        public string PublicIp { get; private set; } = "localhost";
        public int Port { get; private set; } = DEFAULT_PORT;
        public Session SessionState { get; private set; } = Session.None;
        
        private HttpRequest _httpRequest = new();
        
        public event Action<Session> SessionChanged;
        public event Action Connected;
        public event Action Disconnected;
        public event Action ConnectionFailed;
        
        public override void _Ready() {
            AddChild(_httpRequest);
            
            Multiplayer.PeerConnected += OnPeerConnected;
            Multiplayer.PeerDisconnected += OnPeerDisconnected;
            Multiplayer.ConnectedToServer += OnConnectedToServer;
            Multiplayer.ConnectionFailed += OnConnectionFailed;
            Multiplayer.ServerDisconnected += OnServerDisconnected;
            
            _httpRequest.RequestCompleted += OnPublicIpReceived;
            
            Gpnt.Logger.Log("megaman is ready");
        }
        
        public override void _ExitTree() {
            if (Multiplayer.MultiplayerPeer is ENetMultiplayerPeer peer) peer.Close();
            Multiplayer.MultiplayerPeer = null;
        }
        
        public Error Host(int playerCount, ushort port) {
            if (playerCount is < LobbyManager.MIN_PLAYERS or > LobbyManager.MAX_PLAYERS) {
                return Error.InvalidParameter;
            }
            
            Gpnt.Logger.Log($"creating server on port {port}...");
            Gpnt.Notify("Creating multiplayer lobby...");
            
            ENetMultiplayerPeer peer = new();
            Error error = peer.CreateServer(port, LobbyManager.MAX_PLAYERS * 2);
            if (error != Error.Ok) {
                Gpnt.Logger.Error($"failed to create server: {error}");
                Gpnt.Notify($"Unable to create server: {error}");
                return error;
            }
            
            Error reqError = _httpRequest.Request("https://icanhazip.com/");
            if (reqError != Error.Ok) {
                Gpnt.Logger.Error($"couldnt request public ip: {reqError}");
            }
            
            ClearSession(false);
            
            Port = port;
            Multiplayer.MultiplayerPeer = peer;
            
            Gpnt.PlayerManager.CreateHostPlayer();
            Gpnt.LobbyManager.InitializeHost(playerCount);
            
            Gpnt.Logger.Log($"hosting {playerCount} size lobby on {port}, uid {Multiplayer.GetUniqueId()}");
            return Error.Ok;
        }
        
        public Error Join(string address, ushort port) {
            Gpnt.Logger.Log($"connectang to {address}:{port}");
            
            ENetMultiplayerPeer peer = new();
            Error error = peer.CreateClient(address, port);
            if (error != Error.Ok) {
                Gpnt.Logger.Error($"failed to join server: {error}");
                return error;
            }
            
            ClearSession();
            
            Port = port;
            PublicIp = address;
            Multiplayer.MultiplayerPeer = peer;
            
            Gpnt.Logger.Log($"created peer {Multiplayer.GetUniqueId()}");
            return Error.Ok;
        }
        
        public void Disconnect() {
            if (Multiplayer.MultiplayerPeer is ENetMultiplayerPeer peer) peer.Close();
            ClearSession(false);
            
            Gpnt.Logger.Log("okay bye");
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

        private void ClearSession(bool notifyClearPlayers = true) {
            Multiplayer.MultiplayerPeer = null;

            Port = 0;
            PublicIp = null;
            ApplySessionState(Session.None);
            
            Gpnt.PlayerManager.ClearPlayers(notifyClearPlayers);
            Gpnt.GameManager.ResetGameSession();
        }
        
        [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
        private void ReceiveSessionState(int state) {
            if (!Enum.IsDefined(typeof(Session), state)) return;
            ApplySessionState((Session) state);
        }
        
        private void ApplySessionState(Session state) {
            if (SessionState == state) return;
            
            Gpnt.Logger.Log($"updated session state {SessionState} -> {state}");
            
            SessionState = state;
            SessionChanged?.Invoke(state);
        }
        
        private void OnPublicIpReceived(long result, long code, string[] headers, byte[] body) {
            if (code != 200) {
                Gpnt.Logger.Error($"couldnt get ip addr, http error: {code}\n{body}");
                return;
            }
            
            PublicIp = System.Text.Encoding.UTF8.GetString(body).Trim();
            Gpnt.Logger.Log($"got publix ip: {PublicIp}");
        }

        private void OnPeerConnected(long id) {
            if (!Multiplayer.IsServer()) return;
            
            Gpnt.LobbyManager.HandlePeerConnected(id);
        }

        private void OnPeerDisconnected(long id) {
            if (!Multiplayer.IsServer()) return;
            
            Gpnt.PlayerManager.RemovePlayer(id);
            Gpnt.PlayerManager.BroadcastPlayerList();
            Gpnt.LobbyManager.HandlePeerDisconnected(id);
        }

        private void OnConnectedToServer() {
            Gpnt.Logger.Log("connected to server");
            Connected?.Invoke();
        }

        private void OnConnectionFailed() {
            Gpnt.Logger.Error("connection failed");
            
            ClearSession();
            
            ConnectionFailed?.Invoke();
        }

        private void OnServerDisconnected() {
            Gpnt.Logger.Log("host fucked off");
            // todo: real disconnect reson
            Gpnt.Notify("Host disbanded the lobby!", 8000);
            
            ClearSession(false);
            
            Disconnected?.Invoke(); 
        }
    }
}
