using Godot;
using gpnt.scripts.net;

namespace gpnt.scripts.menu {
    public partial class MainMenu: Control {
        private MultiplayerManager _mp;

        [Export] private LineEdit _usernameField;
        [Export] private SpinBox _playerCountField;
        [Export] private Button _hostButton;
        [Export] private Button _joinButton;
        [Export] private LineEdit _addressField;
        [Export] private LineEdit _portField;
        [Export] private Button _disconnectButton;
        [Export] private Label _statusLabel;

        public override void _Ready() {
            _mp = GetTree().Root.GetNode<MultiplayerManager>("MultiplayerManager");
            _mp.Connected += OnConnectedToServer;
            _mp.JoinedLobby += OnJoinedLobby;
            _mp.JoinRejected += OnJoinRejected;
            _mp.ConnectionFailed += OnConnectionFailed;

            _hostButton.Pressed += OnHostButtonPressed;
            _joinButton.Pressed += OnJoinButtonPressed;
            _disconnectButton.Pressed += OnDisconnectButtonPressed;

            _addressField.SetPlaceholder("localhost");
            _portField.SetPlaceholder(MultiplayerManager.DEFAULT_PORT.ToString());
            _statusLabel.SetText("Ready");
        }

        public override void _ExitTree() {
            if (_mp == null) return;

            _mp.Connected -= OnConnectedToServer;
            _mp.JoinedLobby -= OnJoinedLobby;
            _mp.JoinRejected -= OnJoinRejected;
            _mp.ConnectionFailed -= OnConnectionFailed;
        }

        private void OnHostButtonPressed() {
            int playerCount = (int) _playerCountField.Value;
            if (_mp.Host(playerCount) != Error.Ok) return;

            _mp.SetUsername(_usernameField.Text);

            SetUiConnectionStatus(true);
            _statusLabel.SetText("Creating server...");

            GetTree().ChangeSceneToFile("res://scenes/lobby.tscn");
        }

        private void OnJoinButtonPressed() {
            int port = MultiplayerManager.DEFAULT_PORT;
            if (!string.IsNullOrWhiteSpace(_portField.Text) && !int.TryParse(_portField.Text, out port) || port is < 1 or > 65535) {
                debug.Logger.Error("invalid port number");
                return;
            }

            if (_mp.Join(_addressField.Text.Trim(), port) != Error.Ok) return;

            SetUiConnectionStatus(true);
            _statusLabel.SetText("Connecting...");
        }
        
        private void OnConnectedToServer() {
            _statusLabel.SetText("Connection established");
        }

        private void OnJoinedLobby() {
            _mp.SetUsername(_usernameField.Text);
            GetTree().ChangeSceneToFile("res://scenes/lobby.tscn");
        }
        
        private void OnJoinRejected(string reason) {
            SetUiConnectionStatus(false);
            _statusLabel.SetText($"Failed: {reason}");
        }

        private void OnConnectionFailed() {
            SetUiConnectionStatus(false);
            _statusLabel.Text = "Connection failed!";
        }

        private void OnDisconnectButtonPressed() {
            _mp.Disconnect();
            SetUiConnectionStatus(false);
            _statusLabel.SetText("Ready");
        }

        private void SetUiConnectionStatus(bool connecting) {
            _usernameField.Editable = !connecting;
            _playerCountField.Editable = !connecting;
            _hostButton.Disabled = connecting;
            _addressField.Editable = !connecting;
            _joinButton.Disabled = connecting;

            _disconnectButton.Visible = connecting;
            _disconnectButton.Disabled = !connecting;
        }
    }
}
