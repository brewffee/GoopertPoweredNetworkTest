using System;
using Godot;
using gpnt.scripts.debug;

namespace gpnt.scripts.net {
    public partial class MultiplayerManager: Node {
        public enum DisconnectReason {
            None,
            Local,
            HostLeft,
            Kicked,
            ConnectionLost,
            JoinRejected,
            Canceled
        }
        
        public const ushort DEFAULT_PORT = 7778;
                
        public string PublicIp { get; private set; } = "localhost";
        public int Port { get; private set; } = DEFAULT_PORT;
        public Session SessionState { get; private set; } = Session.None;
        
        private HttpRequest _httpRequest = new();
        
        private DisconnectReason _disconnectReason;
        private string _disconnectMessage;
        
        public event Action<Session> SessionChanged;
        public event Action Connected;
        public event Action ConnectionFailed;
        public event Action<DisconnectReason, string> Disconnected;
        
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
            
            ClearSession();
            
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
        
        public void SetDisconnectReason(DisconnectReason reason, string message = "") {
            _disconnectReason = reason;
            _disconnectMessage = message;
        }
        
        public void Disconnect() {
            bool wasHost = Multiplayer.HasMultiplayerPeer() && Multiplayer.IsServer();
            DisconnectReason reason = wasHost ? DisconnectReason.HostLeft : DisconnectReason.Local;
            if (SessionState == Session.None) reason = DisconnectReason.Canceled;
            
            if (Multiplayer.MultiplayerPeer is ENetMultiplayerPeer peer) peer.Close();
            
            Gpnt.Logger.Log("okay bye");
            
            ClearSession();
            
            _disconnectReason = DisconnectReason.None;
            _disconnectMessage = null;

            NotifyDisconnect(reason, null, wasHost);
            Disconnected?.Invoke(reason, "");
        }
        
        public void SetSessionState(Session state) {
            if (!Multiplayer.HasMultiplayerPeer()) {
                ApplySessionState(state);
                return;
            }
            
            if (!Multiplayer.IsServer()) return;
            this.SendRpc(MethodName.ReceiveSessionState, (int) state);
        }
        
        public void SendSessionState(long peerId) {
            if (!Multiplayer.IsServer()) return;
            this.SendRpcId(peerId, MethodName.ReceiveSessionState, (int) SessionState);
        }

        private void ClearSession() {
            Multiplayer.MultiplayerPeer = null;

            Port = 0;
            PublicIp = null;
            ApplySessionState(Session.None);
            
            Gpnt.PlayerManager.ClearPlayers();
            Gpnt.GameManager.ResetGameSession();
        }
        
        [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
        private void ReceiveDisconnectReason(int reason) {
            this.LogRpcReceived(MethodName.ReceiveDisconnectReason, reason);
            SetDisconnectReason((DisconnectReason) reason);
        }
        
        [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
        private void ReceiveSessionState(int state) {
            this.LogRpcReceived(MethodName.ReceiveSessionState, state);
            if (!Enum.IsDefined(typeof(Session), state)) return;
            ApplySessionState((Session) state);
        }
        
        private void ApplySessionState(Session state) {
            if (SessionState == state) return;
            
            Gpnt.Logger.Log($"updated session state {SessionState} -> {state}");
            
            SessionState = state;
            SessionChanged?.Invoke(state);
        }
        
        private void NotifyDisconnect(DisconnectReason reason, string message = "", bool wasHost = false) {
            switch (reason) {
                case DisconnectReason.Local:
                    Gpnt.Notify("You left the lobby!", 8000);
                    break;
                case DisconnectReason.HostLeft:
                    Gpnt.Notify(wasHost ? "You disbanded the lobby!" : "The host has disbanded the lobby!", 8000);
                    break;
                case DisconnectReason.Kicked:
                    Gpnt.Notify("You were kicked from the lobby!", 8000);
                    break;
                case DisconnectReason.ConnectionLost:
                    Gpnt.Notify("Connection to the lobby was lost!", 8000);
                    break;
                case DisconnectReason.JoinRejected:
                    Gpnt.Notify($"Unable to join lobby: {message}", 8000);
                    break;
                case DisconnectReason.None:
                    Gpnt.Notify("DisconnectNone", 8000); 
                    break;
                default:
                    break;
            }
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
            
            DisconnectReason reason = _disconnectReason == DisconnectReason.None ? DisconnectReason.ConnectionLost : _disconnectReason;
            
            ClearSession();
            
            _disconnectReason = DisconnectReason.None;
            NotifyDisconnect(reason, _disconnectMessage);
            Disconnected?.Invoke(reason, _disconnectMessage);
            _disconnectMessage = null;
        }
    }
}
