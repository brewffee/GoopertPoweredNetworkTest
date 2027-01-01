using Godot;
using gpnt.scripts.net;

namespace gpnt.scripts.menu {
    public partial class MainMenu: Control {
        [Export] private LineEdit _usernameField;
        
        [Export] private Button _showJoinButton;
        [Export] private Button _showHostButton;
        [Export] private Container _joinContainer;   
        [Export] private Container _hostContainer;
        
        [Export] private LineEdit _addressField;
        [Export] private LineEdit _connectPortField;
        [Export] private Button _connectButton;
        [Export] private Button _quickJoinButton;
            
        [Export] private SpinBox _playerCountField;
        [Export] private LineEdit _hostPortField;
        [Export] private Button _hostButton;
        
        [Export] private Button _disconnectButton;
        [Export] private Label _statusLabel;
        
        [Export] private HSlider _masterSlider;
        [Export] private HSlider _musicSlider;
        [Export] private HSlider _soundSlider;

        [Export] private CheckBox _reduceVol;

        [Export] private Button _saveButton;
        [Export] private Button _soundTestButton;
        
        private bool _soundTest;

        public override void _Ready() {
            Gpnt.MultiplayerManager.Connected += OnConnectedToServer;
            Gpnt.LobbyManager.JoinedLobby += OnJoinedLobby;
            Gpnt.LobbyManager.JoinRejected += OnJoinRejected;
            Gpnt.MultiplayerManager.ConnectionFailed += OnConnectionFailed;

            _usernameField.Text = Gpnt.Settings.Username;
            
            _showJoinButton.Pressed += () => {
                _showJoinButton.Disabled = true;
                _joinContainer.Visible = true;
                _showHostButton.Disabled = false;
                _hostContainer.Visible = false;
            };
                
            _showHostButton.Pressed += () => {
                _showJoinButton.Disabled = false;
                _joinContainer.Visible = false;
                _showHostButton.Disabled = true;
                _hostContainer.Visible = true;
            };

            _addressField.TextChanged += OnAddressFieldTextChanged;
            
            _hostButton.Pressed += OnHostButtonPressed;
            _connectButton.Pressed += OnJoinButtonPressed;
            _quickJoinButton.Pressed += OnQuickJoinButtonPressed;
            _disconnectButton.Pressed += OnDisconnectButtonPressed;

            _masterSlider.ValueChanged += value => Gpnt.Settings.MasterVolume = (int) value;
            _musicSlider.ValueChanged += value => Gpnt.Settings.MusicVolume = (int) value;
            _soundSlider.ValueChanged += value => Gpnt.Settings.SfxVolume = (int) value;

            _reduceVol.Toggled += OnReducedVolButtonPressed;
            
            _saveButton.Pressed += OnSaveButtonPressed;
            _soundTestButton.Pressed += OnSoundTestButtonPressed;

            _addressField.SetPlaceholder("localhost");
            _connectPortField.SetPlaceholder(MultiplayerManager.DEFAULT_PORT.ToString());
            _hostPortField.SetPlaceholder(MultiplayerManager.DEFAULT_PORT.ToString());
            _statusLabel.SetText("Ready");
            
            _masterSlider.Value = Gpnt.Settings.MasterVolume;
            _musicSlider.Value = Gpnt.Settings.MusicVolume;
            _soundSlider.Value = Gpnt.Settings.SfxVolume;

            _reduceVol.SetPressedNoSignal(Gpnt.Settings.ReduceUnfocusedVolume);
            
            if (!Gpnt.AudioManager.IsPlayingMusic()) Gpnt.AudioManager.PlayRandomSongFromSelection("menu");
            Gpnt.Cursor.UpdateColor(Gpnt.MENU_COLOR);
            
            Gpnt.Logger.Log($"running release: {(OS.IsDebugBuild() ? "debug" : "release")}");
        }

        public override void _ExitTree() {
            if (Gpnt.MultiplayerManager == null) return;

            Gpnt.MultiplayerManager.Connected -= OnConnectedToServer;
            Gpnt.LobbyManager.JoinedLobby -= OnJoinedLobby;
            Gpnt.LobbyManager.JoinRejected -= OnJoinRejected;
            Gpnt.MultiplayerManager.ConnectionFailed -= OnConnectionFailed;
        }

        private void OnAddressFieldTextChanged(string text) {
            if (!text.Contains(':')) return;
            _addressField.Text = text.Split(':')[0];
            _connectPortField.Text = text.Split(':')[1];
        }

        private async void OnHostButtonPressed() {
            Gpnt.Settings.Username = _usernameField.Text;
            
            int playerCount = (int) _playerCountField.Value;
            ushort port = MultiplayerManager.DEFAULT_PORT;
            if (ValidatePort(ref port, _hostPortField.Text)) {
                Gpnt.Logger.Error("invalid port number");
                Gpnt.Notify("Invalid port number!");
                return;
            }
            
            if (Gpnt.MultiplayerManager.Host(playerCount, port) != Error.Ok) return;
            
            Gpnt.PlayerManager.SetUsername(_usernameField.Text);

            SetUiConnectionStatus(true);
            _statusLabel.SetText("Creating server...");

            await Gpnt.TransitionToScene(Gpnt.LOBBY_SCENE, () => Gpnt.Notify("Lobby created!"));
        }

        // todo: detect <ip>(:<port>)? pattern instead of blind fgaith
        private void OnQuickJoinButtonPressed() {
            Gpnt.Settings.Username = _usernameField.Text;
            ushort port = MultiplayerManager.DEFAULT_PORT;
            
            string clipboard = DisplayServer.ClipboardGet().Trim();
            string[] clipAddress = (string.IsNullOrEmpty(clipboard) ? $"localhost:{port}" : clipboard).Split(':');
            
            Gpnt.Logger.Log($"attempting to quickjoin via clipboard contents: {clipboard}");

            if (string.IsNullOrWhiteSpace(clipAddress[^1])) clipAddress[^1] = port.ToString();

            if (ValidatePort(ref port, clipAddress[^1])) {
                Gpnt.Notify("Couldn't quick join from clipboard, check if you copied the address properly");
                Gpnt.Logger.Error("invalid port number");
                return;
            }

            if (Gpnt.MultiplayerManager.Join(clipAddress[0], port) != Error.Ok) return;

            SetUiConnectionStatus(true);
            _statusLabel.SetText("Connecting...");
        }

        private void OnJoinButtonPressed() {
            Gpnt.Settings.Username = _usernameField.Text;
            ushort port = MultiplayerManager.DEFAULT_PORT;
            if (ValidatePort(ref port, _connectPortField.Text)) {
                Gpnt.Logger.Error("invalid port number");
                Gpnt.Notify("Invalid port number!");
                return;
            }

            if (Gpnt.MultiplayerManager.Join(_addressField.Text.Trim(), port) != Error.Ok) return;

            SetUiConnectionStatus(true);
            _statusLabel.SetText("Connecting...");
        }

        private static bool ValidatePort(ref ushort port, string portString) {
            return !string.IsNullOrWhiteSpace(portString) && !ushort.TryParse(portString.Trim(), out port) || port == 0;
        }

        private void OnConnectedToServer() {
            _statusLabel.SetText("Connection established");
        }

        private async void OnJoinedLobby() {
            Gpnt.PlayerManager.SetUsername(_usernameField.Text);
            _statusLabel.SetText("Entering lobby...");
            Gpnt.Notify("Entering lobby...");
            await Gpnt.TransitionToScene(Gpnt.LOBBY_SCENE, () => Gpnt.Notify("Entered the lobby!"));
        }
        
        private void OnJoinRejected(string reason) {
            SetUiConnectionStatus(false);
            _statusLabel.SetText($"Failed: {reason}");
            Gpnt.Notify($"Unable to join lobby!: {reason}", 8000);
        }

        private void OnConnectionFailed() {
            SetUiConnectionStatus(false);
            _statusLabel.Text = "Connection failed!";
            Gpnt.Notify("Could not connect to server!");
        }

        private void OnDisconnectButtonPressed() {
            Gpnt.MultiplayerManager.Disconnect();
            SetUiConnectionStatus(false);
            _statusLabel.SetText("Ready");
            Gpnt.Notify("Connection canceled!");
        }
        
        private void OnReducedVolButtonPressed(bool reduced) {
            Gpnt.Settings.ReduceUnfocusedVolume = reduced;
        }
        
        private void OnSaveButtonPressed() {
            Gpnt.Settings.SaveSettings();
        }

        private void OnSoundTestButtonPressed() {
            if (!_soundTest) {
                Gpnt.AudioManager.PlaySound("soundtest");
                
                _soundTestButton.Text = "Stop Sound Test";
                _soundTest = true;
                Gpnt.Notify("Hi markiplier", 3000, () => Gpnt.AudioManager.PlaySound("hello"));
            } else {
                Gpnt.AudioManager.StopAllSounds(); // todo: stop specific sound
                
                _soundTestButton.Text = "Play Sound Test";
                _soundTest = false;
                Gpnt.Notify("bye Markiplier", 3000, () => Gpnt.AudioManager.PlaySound("byebye"));
            }
        }

        private void SetUiConnectionStatus(bool connecting) {
            _usernameField.Editable = !connecting;
            _playerCountField.Editable = !connecting;
            _hostButton.Disabled = connecting;
            _addressField.Editable = !connecting;
            _connectButton.Disabled = connecting;
            _quickJoinButton.Disabled = connecting;

            _disconnectButton.Visible = connecting;
            _disconnectButton.Disabled = !connecting;
        }
    }
}
