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

        [Export] private Button _saveButton;
        [Export] private Button _soundTestButton;
        
        // todo probably make autoloads helper
        private MultiplayerManager _mp;
        private PlayerManager _pm;
        private LobbyManager _lm;
        private Settings _settings;
        private AudioManager _audio;

        private bool _soundTest;

        public override void _Ready() {
            _mp = GetTree().Root.GetNode<MultiplayerManager>("MultiplayerManager");
            _pm = GetTree().Root.GetNode<PlayerManager>("PlayerManager");
            _lm = GetTree().Root.GetNode<LobbyManager>("LobbyManager");
            _settings = GetTree().Root.GetNode<Settings>("Settings");
            _audio = GetTree().Root.GetNode<AudioManager>("AudioManager");
            
            _mp.Connected += OnConnectedToServer;
            _lm.JoinedLobby += OnJoinedLobby;
            _lm.JoinRejected += OnJoinRejected;
            _mp.ConnectionFailed += OnConnectionFailed;
            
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

            _masterSlider.ValueChanged += value => _settings.MasterVolume = (int) value;
            _musicSlider.ValueChanged += value => _settings.MusicVolume = (int) value;
            _soundSlider.ValueChanged += value => _settings.SfxVolume = (int) value;
            _saveButton.Pressed += OnSaveButtonPressed;
            _soundTestButton.Pressed += OnSoundTestButtonPressed;

            _addressField.SetPlaceholder("localhost");
            _connectPortField.SetPlaceholder(MultiplayerManager.DEFAULT_PORT.ToString());
            _hostPortField.SetPlaceholder(MultiplayerManager.DEFAULT_PORT.ToString());
            _statusLabel.SetText("Ready");
            
            _masterSlider.Value = _settings.MasterVolume;
            _musicSlider.Value = _settings.MusicVolume;
            _soundSlider.Value = _settings.SfxVolume;
            
            if (!_audio.IsPlayingMusic()) _audio.PlayRandomSongFromSelection("menu");
        }

        public override void _ExitTree() {
            if (_mp == null) return;

            _mp.Connected -= OnConnectedToServer;
            _lm.JoinedLobby -= OnJoinedLobby;
            _lm.JoinRejected -= OnJoinRejected;
            _mp.ConnectionFailed -= OnConnectionFailed;
        }

        private void OnAddressFieldTextChanged(string text) {
            if (!text.Contains(':')) return;
            _addressField.Text = text.Split(':')[0];
            _connectPortField.Text = text.Split(':')[1];
        }

        private void OnHostButtonPressed() {
            int playerCount = (int) _playerCountField.Value;
            ushort port = MultiplayerManager.DEFAULT_PORT;
            if (ValidatePort(ref port, _hostPortField.Text)) {
                debug.Logger.Error("invalid port number");
                return;
            }
            
            if (_mp.Host(playerCount, port) != Error.Ok) return;

            _pm.SetUsername(_usernameField.Text);

            SetUiConnectionStatus(true);
            _statusLabel.SetText("Creating server...");

            GetTree().ChangeSceneToFile("res://scenes/lobby.tscn");
        }

        private void OnQuickJoinButtonPressed() {
            ushort port = MultiplayerManager.DEFAULT_PORT;
            
            string clipboard = DisplayServer.ClipboardGet().Trim();
            string[] clipAddress = (string.IsNullOrEmpty(clipboard) ? $"localhost:{port}" : clipboard).Split(':');
            
            debug.Logger.Log($"attempting to quickjoin via clipboard contents: {clipboard}");

            if (string.IsNullOrWhiteSpace(clipAddress[^1])) clipAddress[^1] = port.ToString();

            if (ValidatePort(ref port, clipAddress[^1])) {
                debug.Logger.Error("invalid port number");
                return;
            }

            if (_mp.Join(clipAddress[0], port) != Error.Ok) return;

            SetUiConnectionStatus(true);
            _statusLabel.SetText("Connecting...");
        }

        private void OnJoinButtonPressed() {
            ushort port = MultiplayerManager.DEFAULT_PORT;
            if (ValidatePort(ref port, _connectPortField.Text)) {
                debug.Logger.Error("invalid port number");
                return;
            }

            if (_mp.Join(_addressField.Text.Trim(), port) != Error.Ok) return;

            SetUiConnectionStatus(true);
            _statusLabel.SetText("Connecting...");
        }

        private bool ValidatePort(ref ushort port, string portString) {
            return !string.IsNullOrWhiteSpace(portString) && !ushort.TryParse(portString.Trim(), out port) || port == 0;
        }

        private void OnConnectedToServer() {
            _statusLabel.SetText("Connection established");
        }

        private void OnJoinedLobby() {
            _pm.SetUsername(_usernameField.Text);
            _statusLabel.SetText("Entering lobby...");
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
        
        private void OnSaveButtonPressed() {
            _settings.SaveSettings();
        }

        private void OnSoundTestButtonPressed() {
            if (!_soundTest) {
                _audio.PlaySound("soundtest");
                
                _soundTestButton.Text = "Stop Sound Test";
                _soundTest = true;
            } else {
                _audio.StopAllSounds();
                
                _soundTestButton.Text = "Play Sound Test";
                _soundTest = false;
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
