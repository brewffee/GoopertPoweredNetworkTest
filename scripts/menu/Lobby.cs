using System.Linq;
using System.Threading.Tasks;
using Godot;
using gpnt.scripts.game;
using gpnt.scripts.net;
using gpnt.scripts.player;

namespace gpnt.scripts.menu {
    public partial class Lobby: Control {
        [Export] private Label _lobbyLabel;
        [Export] private Button _disconnectButton;
        [Export] private Label _ipLabel;
        [Export] private Button _showIpButton;
        [Export] private Button _copyIpButton;

        [Export] private Container _playerCards;
        [Export] private Container _slotButtons;
        [Export] private Button _addSlotButton;
        [Export] private Button _removeSlotButton;

        [Export] private Button _randomizeButton;
        [Export] private OptionButton _headPicker;
        [Export] private OptionButton _facePicker;
        [Export] private OptionButton _bodyPicker;
        [Export] private ColorPickerButton _colorPicker;
        [Export] private Button _readyButton;

        [Export] private OptionButton _gamePicker;
        [Export] private CheckBox _enableDelay;
        [Export] private SpinBox _delayBox;

        [Export] private Button _startButton;

        private bool _isCustomizing;
        private bool _showIp;
        
        private MultiplayerManager _mp;
        private PlayerManager _pm;
        private LobbyManager _lm;
        private AudioManager _audio;

        public override void _Ready() {
            _mp = GetTree().Root.GetNode<MultiplayerManager>("MultiplayerManager");
            _pm = GetTree().Root.GetNode<PlayerManager>("PlayerManager");
            _lm = GetTree().Root.GetNode<LobbyManager>("LobbyManager");
            _audio = GetTree().Root.GetNode<AudioManager>("AudioManager");
            
            _colorPicker.GetPicker().PresetsVisible = false;
            _colorPicker.GetPicker().ColorModesVisible = false;
            _colorPicker.GetPicker().SamplerVisible = false;
            _colorPicker.GetPicker().SlidersVisible = false;

            _randomizeButton.Pressed += OnRandomizePressed;
            _headPicker.ItemSelected += index => OnAccessoryChanged(index, PlayerData.Accessory.Slot.Hat, _headPicker);
            _facePicker.ItemSelected += index => OnAccessoryChanged(index, PlayerData.Accessory.Slot.Face, _facePicker);
            _bodyPicker.ItemSelected += index => OnAccessoryChanged(index, PlayerData.Accessory.Slot.Body, _bodyPicker);
            _colorPicker.GetPopup().AboutToPopup += OnColorPickerOpened;
            _colorPicker.GetPopup().PopupHide += OnColorPickerClosed;
            _colorPicker.ColorChanged += OnColorChanged;
            _readyButton.Pressed += OnReadyPressed;

            if (Multiplayer.IsServer()) {
                _startButton.Pressed += OnStartPressed;
                _addSlotButton.Pressed += OnAddSlotPressed;
                _removeSlotButton.Pressed += OnRemoveSlotPressed;
                
                _gamePicker.ItemSelected += OnGameSelected;
                _enableDelay.Toggled += OnDelayToggled;
                _delayBox.ValueChanged += OnDelayChanged;
            } else {
                _slotButtons.Visible = false;
            }

            _disconnectButton.Pressed += OnDisconnectButtonPressed;

            _showIpButton.Pressed += () => {
                _showIp = !_showIp;
                
                if (_showIp) {
                    _ipLabel.Text = $"IP: {_mp.PublicIp}:{_mp.Port}";
                    _showIpButton.Text = "Hide";
                } else {
                    _ipLabel.Text = $"IP: ****************";
                    _showIpButton.Text = "Show";  
                }
            };
            
            _copyIpButton.Pressed += async () => {
                DisplayServer.ClipboardSet($"{_mp.PublicIp}:{_mp.Port}");
                _copyIpButton.Text = "Copied";  
                _copyIpButton.Disabled = true;
                await Task.Delay(3000);
                
                if (!IsInstanceValid(_copyIpButton)) return; 
                _copyIpButton.Text = "Copy";
                _copyIpButton.Disabled = false;
            };

            _mp.Disconnected += OnDisconnected;
            _pm.PlayersChanged += RefreshLobby;
            _pm.PingUpdated += UpdatePingCounters;

            UpdateSlotButtons();
            RefreshLobby();
            
            _audio.StopMusic();
            _audio.PlayRandomSongFromSource("lobby");
        }

        public override void _ExitTree() {
            if (_mp == null) return;

            _mp.Disconnected -= OnDisconnected;
            _pm.PlayersChanged -= RefreshLobby;
            _pm.PingUpdated -= UpdatePingCounters;
        }

        // todo: way too big
        private void RefreshLobby() {
            if (Multiplayer.MultiplayerPeer == null) return;
            bool isHost = Multiplayer.IsServer();

            _gamePicker.Disabled = !isHost;
            _enableDelay.Disabled = !isHost;
            _delayBox.Editable = isHost && _lm.InputDelayEnabled;

            _gamePicker.Select(_gamePicker.GetItemIndex(_lm.SelectedGame.Id));
            _enableDelay.ButtonPressed = _lm.InputDelayEnabled;
            _delayBox.Value = _lm.InputDelayMs;

            int readyCount = _pm.Players.Values.Count(player => player.IsReady);
            int playerCount = _pm.Players.Count;

            PlayerData[] players = _pm.GetPlayersBySlot();

            for (int i = 0; i < _playerCards.GetChildCount(); i++) {
                PlayerCard card = _playerCards.GetChild<PlayerCard>(i);
                card.Visible = i < _lm.RoomSize;

                if (card.Visible) card.Update(players[i]);
            }

            _readyButton.Text = _pm.LocalPlayer?.IsReady == true ? "Unready" : "Ready";

            _startButton.Text = $"Start ({readyCount}/{playerCount})";
            _startButton.Disabled = !Multiplayer.IsServer() || playerCount <= 1 || readyCount != playerCount;

            _lobbyLabel.Text = $"{_pm.HostPlayer?.Username}'s Lobby  ⋅  {playerCount}/{_lm.RoomSize} Players";

            if (_pm.LocalPlayer == null) return;

            bool isReady = _pm.LocalPlayer.IsReady;
            _randomizeButton.Disabled = isReady;
            _headPicker.Disabled = isReady;
            _facePicker.Disabled = isReady;
            _bodyPicker.Disabled = isReady;
            _colorPicker.Disabled = isReady;

            if (_isCustomizing) return;
            _colorPicker.Color = _pm.LocalPlayer.Color;
            OnColorChanged(_pm.LocalPlayer.Color);
            _headPicker.Select(_headPicker.GetItemIndex(_pm.LocalPlayer.AccessoryIds[0]));
            _facePicker.Select(_facePicker.GetItemIndex(_pm.LocalPlayer.AccessoryIds[1]));
            _bodyPicker.Select(_bodyPicker.GetItemIndex(_pm.LocalPlayer.AccessoryIds[2]));
        }

        private void UpdatePingCounters() {
            PlayerData[] players = _pm.GetPlayersBySlot();

            for (int i = 0; i < _playerCards.GetChildCount(); i++) {
                PlayerCard card = _playerCards.GetChild<PlayerCard>(i);

                if (i >= players.Length || players[i] == null) {
                    card.UpdatePing(-1);
                    continue;
                }

                PlayerData player = players[i];
                card.UpdatePing(player.PeerId == 1 ? 0 : _pm.GetPlayerPing(player.PeerId));
            }
        }

        private void OnGameSelected(long index) {
            Game game = GameModes.GetGameById(_gamePicker.GetItemId((int) index));
            if (game == null) return;

            _lm.SetGameSettings(game, _enableDelay.ButtonPressed, (int) _delayBox.Value);
        }

        private void OnDelayToggled(bool enabled) {
            if (!Multiplayer.IsServer()) return;
            _delayBox.Editable = enabled;
            _lm.SetGameSettings(_lm.SelectedGame, enabled, (int) _delayBox.Value);
        }

        private void OnDelayChanged(double value) {
            if (!Multiplayer.IsServer()) return;
            _lm.SetGameSettings(_lm.SelectedGame, _enableDelay.ButtonPressed, (int) value);
        }

        private void OnDisconnectButtonPressed() {
            debug.Logger.Log("gettin outta here");
            _mp.Disconnect();
        }

        private void OnRandomizePressed() {
            Color randomCOlor = new(
                (float) GD.RandRange(0.3, 1),
                (float) GD.RandRange(0.3, 1),
                (float) GD.RandRange(0.3, 1)
            );
            
            _pm.SetCustomization(PlayerData.Accessory.Randomize(), randomCOlor);
            OnColorChanged(randomCOlor);
        }

        private void OnColorPickerOpened() {
            _isCustomizing = true;
        }

        private void OnColorPickerClosed() {
            _isCustomizing = false;
            _pm.SetAccessoryColor(_colorPicker.Color);
        }
        
        private void OnColorChanged(Color color) {
            foreach (string state in new[] { "normal", "hover", "pressed" }) {
                StyleBoxFlat style = (StyleBoxFlat) _colorPicker.GetThemeStylebox(state).Duplicate();
                style.BgColor = color;
                
                _colorPicker.AddThemeStyleboxOverride(state, style);
            }
        }

        private void OnAccessoryChanged(long index, PlayerData.Accessory.Slot slot, OptionButton picker) {
            int accessoryId = picker.GetItemId((int) index);
            _pm.SetAccessory(slot, accessoryId);
        }

        private void OnAddSlotPressed() {
            _lm.SetRoomSize(_lm.RoomSize + 1);
            UpdateSlotButtons();
            RefreshLobby();
        }
        
        private void OnRemoveSlotPressed() {
            _lm.SetRoomSize(_lm.RoomSize - 1);
            UpdateSlotButtons();
            RefreshLobby();
        }
        
        private void UpdateSlotButtons() {
            _addSlotButton.Disabled = _lm.RoomSize >= LobbyManager.MAX_PLAYERS;
            _removeSlotButton.Disabled = _lm.RoomSize <= LobbyManager.MIN_PLAYERS;
        }

        private void OnReadyPressed() {
            if (_pm.LocalPlayer != null) _lm.SetPlayerReady(!_pm.LocalPlayer.IsReady);
        }

        private void OnStartPressed() {
            _lm.StartGame();
        }

        private void OnDisconnected() {
            CallDeferred(MethodName.ReturnToMenu);
        }

        private void ReturnToMenu() {
            GetTree().ChangeSceneToFile(ProjectSettings.GetSetting("application/run/main_scene").AsString());
        }
    }
}
