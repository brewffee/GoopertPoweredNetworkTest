using System.Linq;
using Godot;
using gpnt.scripts.game;
using gpnt.scripts.net;
using gpnt.scripts.player;

namespace gpnt.scripts.menu {
    public partial class Lobby: Control {
        private MultiplayerManager _mp;

        [Export] private Label _lobbyLabel;
        [Export] private Button _disconnectButton;

        [Export] private HBoxContainer _playerCards;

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

        public override void _Ready() {
            _mp = GetNode<MultiplayerManager>("/root/MultiplayerManager");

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

            if (Multiplayer.IsServer()) _startButton.Pressed += OnStartPressed;

            _disconnectButton.Pressed += OnDisconnectButtonPressed;

            _gamePicker.ItemSelected += OnGameSelected;
            _enableDelay.Toggled += OnDelayToggled;
            _delayBox.ValueChanged += OnDelayChanged;

            _mp.Disconnected += OnDisconnected;
            _mp.PlayersChanged += RefreshLobby;
            _mp.PingUpdated += UpdatePingCounters;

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

            _lobbyLabel.Text = $"{_mp.HostPlayer?.Username}'s Lobby\n{playerCount}/{_mp.RoomSize} Players";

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
