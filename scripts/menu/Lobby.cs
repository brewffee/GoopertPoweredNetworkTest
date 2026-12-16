using System.Linq;
using System.Threading.Tasks;
using Godot;
using gpnt.scripts.game;
using gpnt.scripts.net;
using gpnt.scripts.player;

namespace gpnt.scripts.menu {
    public partial class Lobby: Control {
        private MultiplayerManager _mp;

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

        public override void _Ready() {
            _mp = GetTree().Root.GetNode<MultiplayerManager>("MultiplayerManager");
            
            _colorPicker.GetPicker().PresetsVisible = false;
            _colorPicker.GetPicker().HexVisible = false;
            _colorPicker.GetPicker().EditAlpha = false;
            _colorPicker.GetPicker().ColorModesVisible = false;
            _colorPicker.GetPicker().SamplerVisible = false;
            _colorPicker.GetPicker().SlidersVisible = false;

            _randomizeButton.Pressed += OnRandomizePressed;
            _headPicker.ItemSelected += index => OnAccessoryChanged(index, PlayerData.AccessorySlot.Hat, _headPicker);
            _facePicker.ItemSelected += index => OnAccessoryChanged(index, PlayerData.AccessorySlot.Face, _facePicker);
            _bodyPicker.ItemSelected += index => OnAccessoryChanged(index, PlayerData.AccessorySlot.Body, _bodyPicker);
            _colorPicker.GetPopup().AboutToPopup += OnColorPickerOpened;
            _colorPicker.GetPopup().PopupHide += OnColorPickerClosed;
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
            _mp.PlayersChanged += RefreshLobby;
            _mp.PingUpdated += UpdatePingCounters;

            UpdateSlotButtons();
            RefreshLobby();
        }

        public override void _ExitTree() {
            if (_mp == null) return;

            _mp.Disconnected -= OnDisconnected;
            _mp.PlayersChanged -= RefreshLobby;
            _mp.PingUpdated -= UpdatePingCounters;
        }

        // todo: way too big
        private void RefreshLobby() {
            if (Multiplayer.MultiplayerPeer == null) return;
            bool isHost = Multiplayer.IsServer();

            _gamePicker.Disabled = !isHost;
            _enableDelay.Disabled = !isHost;
            _delayBox.Editable = isHost && _mp.InputDelayEnabled;

            _gamePicker.Select(_gamePicker.GetItemIndex(_mp.SelectedGame.Id));
            _enableDelay.ButtonPressed = _mp.InputDelayEnabled;
            _delayBox.Value = _mp.InputDelayMs;

            int readyCount = _mp.Players.Values.Count(player => player.IsReady);
            int playerCount = _mp.Players.Count;

            PlayerData[] players = _mp.GetPlayersBySlot();

            for (int i = 0; i < _playerCards.GetChildCount(); i++) {
                PlayerCard card = _playerCards.GetChild<PlayerCard>(i);
                card.Visible = i < _mp.RoomSize;

                if (card.Visible) card.Update(players[i]);
            }

            _readyButton.Text = _mp.LocalPlayer?.IsReady == true ? "Unready" : "Ready";

            _startButton.Text = $"Start ({readyCount}/{playerCount})";
            _startButton.Disabled = !Multiplayer.IsServer() || playerCount <= 1 || readyCount != playerCount;

            _lobbyLabel.Text = $"{_mp.HostPlayer?.Username}'s Lobby  ⋅  {playerCount}/{_mp.RoomSize} Players";

            if (_mp.LocalPlayer == null) return;

            bool isReady = _mp.LocalPlayer.IsReady;
            _randomizeButton.Disabled = isReady;
            _headPicker.Disabled = isReady;
            _facePicker.Disabled = isReady;
            _bodyPicker.Disabled = isReady;
            _colorPicker.Disabled = isReady;

            if (_isCustomizing) return;
            _colorPicker.Color = _mp.LocalPlayer.Color;
            _headPicker.Select(_headPicker.GetItemIndex(_mp.LocalPlayer.AccessoryIds[0]));
            _facePicker.Select(_facePicker.GetItemIndex(_mp.LocalPlayer.AccessoryIds[1]));
            _bodyPicker.Select(_bodyPicker.GetItemIndex(_mp.LocalPlayer.AccessoryIds[2]));
        }

        private void UpdatePingCounters() {
            PlayerData[] players = _mp.GetPlayersBySlot();

            for (int i = 0; i < _playerCards.GetChildCount(); i++) {
                PlayerCard card = _playerCards.GetChild<PlayerCard>(i);

                if (i >= players.Length || players[i] == null) {
                    card.UpdatePing(-1);
                    continue;
                }

                PlayerData player = players[i];
                card.UpdatePing(player.PeerId == 1 ? 0 : _mp.GetPlayerPing(player.PeerId));
            }
        }

        private void OnGameSelected(long index) {
            Game game = GameModes.GetGameById(_gamePicker.GetItemId((int) index));
            if (game == null) return;

            _mp.SetGameSettings(game, _enableDelay.ButtonPressed, (int) _delayBox.Value);
        }

        private void OnDelayToggled(bool enabled) {
            if (!Multiplayer.IsServer()) return;
            _delayBox.Editable = enabled;
            _mp.SetGameSettings(_mp.SelectedGame, enabled, (int) _delayBox.Value);
        }

        private void OnDelayChanged(double value) {
            if (!Multiplayer.IsServer()) return;
            _mp.SetGameSettings(_mp.SelectedGame, _enableDelay.ButtonPressed, (int) value);
        }

        private void OnDisconnectButtonPressed() {
            debug.Logger.Log("gettin outta here");
            _mp.Disconnect();
        }

        private void OnRandomizePressed() {
            _mp.SetCustomization(
                GD.RandRange(0, 1), // todo: prob list accessories in code otherwise will be annoying as balls
                GD.RandRange(0, 1),
                GD.RandRange(0, 1),
                new Color(
                    (float) GD.RandRange(0.3, 1),
                    (float) GD.RandRange(0.3, 1),
                    (float) GD.RandRange(0.3, 1)
                )
            );
        }

        private void OnColorPickerOpened() {
            _isCustomizing = true;
        }

        private void OnColorPickerClosed() {
            _isCustomizing = false;
            _mp.SetAccessoryColor(_colorPicker.Color);
        }

        private void OnAccessoryChanged(long index, PlayerData.AccessorySlot slot, OptionButton picker) {
            int accessoryId = picker.GetItemId((int) index);
            _mp.SetAccessory(slot, accessoryId);
        }

        private void OnAddSlotPressed() {
            _mp.SetRoomSize(_mp.RoomSize + 1);
            UpdateSlotButtons();
            RefreshLobby();
        }
        
        private void OnRemoveSlotPressed() {
            _mp.SetRoomSize(_mp.RoomSize - 1);
            UpdateSlotButtons();
            RefreshLobby();
        }
        
        private void UpdateSlotButtons() {
            _addSlotButton.Disabled = _mp.RoomSize >= MultiplayerManager.MAX_PLAYERS;
            _removeSlotButton.Disabled = _mp.RoomSize <= MultiplayerManager.MIN_PLAYERS;
        }

        private void OnReadyPressed() {
            if (_mp.LocalPlayer != null) _mp.SetPlayerReady(!_mp.LocalPlayer.IsReady);
        }

        private void OnStartPressed() {
            _mp.StartGame();
        }

        private void OnDisconnected() {
            CallDeferred(MethodName.ReturnToMenu);
        }

        private void ReturnToMenu() {
            GetTree().ChangeSceneToFile(ProjectSettings.GetSetting("application/run/main_scene").AsString());
        }
    }
}
