using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using gpnt.scripts.game;
using gpnt.scripts.net;
using gpnt.scripts.player;
using gpnt.scripts.ui;
using Accessory = gpnt.scripts.player.PlayerData.Accessory;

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
        
        [Export] private LineEdit _usernameField;
        [Export] private Button _setUsernameButton;

        [Export] private Button _randomizeButton;
        [Export] private OptionButton _headPicker;
        [Export] private OptionButton _facePicker;
        [Export] private OptionButton _bodyPicker;
        [Export] private ColorPickerButton _colorPicker;
        [Export] private Button _readyButton;

        [Export] private OptionButton _gamePicker;
        [Export] private Label _gameDescription;
        [Export] private CheckBox _enableDelay;
        [Export] private SpinBox _delayBox;

        [Export] private Button _startButton;
        
        private readonly Dictionary<string, StyleBoxFlat> _colorPickerStyles = new();
        
        private bool _isCustomizing;
        private bool _shownIpWarning;
        private bool _dismissIpWarning;
        private bool _showIp;
        
        public override async void _Ready() {
            if (Multiplayer.MultiplayerPeer is not ENetMultiplayerPeer) {
                await Gpnt.TransitionToScene(
                    Gpnt.MENU_SCENE, 
                    () => Gpnt.Notify("An error occured while transporting you to the lobby", 8000),
                    TransitionScreen.Direction.Right
                );
                return;
            }

            _colorPicker.GetPicker().PresetsVisible = false;
            
            _colorPicker.GetPicker().ColorModesVisible = false;
            _colorPicker.GetPicker().SamplerVisible = false;
            _colorPicker.GetPicker().SlidersVisible = false;

            foreach (string state in new[] { "normal", "hover", "pressed", "disabled" }) {
                StyleBoxFlat style = (StyleBoxFlat) _colorPicker.GetThemeStylebox(state).Duplicate();
                _colorPickerStyles.Add(state, style);
                _colorPicker.AddThemeStyleboxOverride(state, style);
            }

            foreach ((int id, string name, _, _, int minPlayers, int maxPlayers) in GameModes.ALL) {
                string playerInfo = minPlayers != maxPlayers ? $"{minPlayers}-{maxPlayers}" : $"{minPlayers}";
                _gamePicker.AddItem($"{name} ({playerInfo} Players)", id);
            }

            _gameDescription.Text = GameModes.GetGameById(_gamePicker.Selected).Description;
            
            foreach (Accessory.Slot slot in new[] { Accessory.Slot.Hat, Accessory.Slot.Face, Accessory.Slot.Body }) {
                OptionButton picker = slot switch {
                    Accessory.Slot.Hat => _headPicker,
                    Accessory.Slot.Face => _facePicker,
                    Accessory.Slot.Body => _bodyPicker,
                    _ => null
                };

                string[] accessories = Accessory.GetAccessories(slot);
                for (int i = 0; i < accessories.Length; ++i) {
                    picker?.AddItem(accessories[i], i);
                }
            }
            
            _setUsernameButton.Pressed += async () => {
                string username = _usernameField.Text;
                string previousName = Gpnt.PlayerManager.LocalPlayer.Username;
                Gpnt.PlayerManager.SetUsername(username);
                Gpnt.Settings.Username = username;
                
                await Task.Delay(80); // todo: should get feedback immediately
                if (Gpnt.PlayerManager.LocalPlayer.Username != previousName) {
                    Gpnt.Notify($"Changed name to {Gpnt.PlayerManager.LocalPlayer.Username}");
                }
            };
            
            _randomizeButton.Pressed += OnRandomizePressed;
            _headPicker.ItemSelected += index => OnAccessoryChanged(index, Accessory.Slot.Hat, _headPicker);
            _facePicker.ItemSelected += index => OnAccessoryChanged(index, Accessory.Slot.Face, _facePicker);
            _bodyPicker.ItemSelected += index => OnAccessoryChanged(index, Accessory.Slot.Body, _bodyPicker);
            _colorPicker.GetPopup().AboutToPopup += OnColorPickerOpened;
            _colorPicker.GetPopup().PopupHide += OnColorPickerClosed;
            _colorPicker.ColorChanged += OnColorChanged;
            _readyButton.Pressed += OnReadyPressed;
            
            if (Multiplayer.IsServer()) {
                _startButton.Pressed += OnStartPressed;
                _startButton.MouseEntered += OnStartHovered;
                _addSlotButton.Pressed += OnAddSlotPressed;
                _removeSlotButton.Pressed += OnRemoveSlotPressed;
                
                _gamePicker.ItemSelected += OnGameSelected;
                _enableDelay.Toggled += OnDelayToggled;
                _delayBox.ValueChanged += OnDelayChanged;
            } else {
                _slotButtons.Visible = false;
            }

            _disconnectButton.Pressed += OnDisconnectButtonPressed;

            _showIpButton.Pressed += async () => {
                switch (_shownIpWarning) {
                    case true when !_dismissIpWarning:
                        _dismissIpWarning = true;
                        break;
                    case false: {
                        _ipLabel.Text = "IP: Are you really sure?";
                        _shownIpWarning = true;

                        await Task.Delay(3000);
                        if (!_dismissIpWarning) {
                            _ipLabel.Text = "IP: ****************";
                            _shownIpWarning = false;
                            return;
                        }
                        break;
                    }
                }

                _showIp = !_showIp;
                
                if (_showIp) {
                    _ipLabel.Text = $"IP: {Gpnt.MultiplayerManager.PublicIp}:{Gpnt.MultiplayerManager.Port}";
                    _showIpButton.Text = "Hide";
                } else {
                    _ipLabel.Text = "IP: ****************";
                    _showIpButton.Text = "Show";  
                }
            };
            
            _copyIpButton.Pressed += async () => {
                DisplayServer.ClipboardSet($"{Gpnt.MultiplayerManager.PublicIp}:{Gpnt.MultiplayerManager.Port}");
                _copyIpButton.Text = "Copied";  
                _copyIpButton.Disabled = true;
                Gpnt.Notify("Copied server IP to clipboard!");
                await Task.Delay(3000);
                
                if (!IsInstanceValid(_copyIpButton)) return; 
                _copyIpButton.Text = "Copy";
                _copyIpButton.Disabled = false;
            };

            Gpnt.MultiplayerManager.Disconnected += OnDisconnected;

            Gpnt.PlayerManager.PlayerConnected += OnPlayerConnected;
            Gpnt.PlayerManager.PlayerDisconnected += OnPlayerDisconnected;
            Gpnt.PlayerManager.PlayerChanged += OnPlayerChanged;
            Gpnt.PlayerManager.PlayersInitialized += InitializeLobby;
            Gpnt.PlayerManager.PlayersCleared += OnPlayersCleared;

            Gpnt.LobbyManager.SettingsChanged += RefreshSettings;
            Gpnt.LobbyManager.RoomSizeChanged += OnRoomSizeChanged;
            Gpnt.PlayerManager.PingUpdated += UpdatePingCounters;

            RefreshSettings();
            UpdateSlotButtons();
            if (Gpnt.PlayerManager.HasInitialPlayerList) InitializeLobby();
            
            Gpnt.AudioManager.PlayRandomSongFromSelection("lobby");
        }

        public override void _ExitTree() {
            if (Gpnt.MultiplayerManager == null) return;

            Gpnt.MultiplayerManager.Disconnected -= OnDisconnected;
            Gpnt.PlayerManager.PlayerConnected -= OnPlayerConnected;
            Gpnt.PlayerManager.PlayerDisconnected -= OnPlayerDisconnected;
            Gpnt.PlayerManager.PlayerChanged -= OnPlayerChanged;
            Gpnt.PlayerManager.PlayersInitialized -= InitializeLobby;
            Gpnt.PlayerManager.PlayersCleared -= OnPlayersCleared;
            Gpnt.PlayerManager.PingUpdated -= UpdatePingCounters;
            Gpnt.LobbyManager.SettingsChanged -= RefreshSettings;
            Gpnt.LobbyManager.RoomSizeChanged -= OnRoomSizeChanged;
        }
        
        private void InitializeLobby() {
            RefreshSettings();
            RefreshPlayerCards();
            RefreshPlayerCounts();
            RefreshLocalControls();
        }
        
        private void RefreshSettings() {
            bool isHost = Multiplayer.IsServer();
            
            _gamePicker.Disabled = !isHost;
            _enableDelay.Disabled = !isHost;
            _delayBox.Editable = isHost && Gpnt.LobbyManager.InputDelayEnabled;
            
            _enableDelay.ButtonPressed = Gpnt.LobbyManager.InputDelayEnabled;
            _delayBox.Value = Gpnt.LobbyManager.InputDelayMs;
            _gameDescription.Text = Gpnt.LobbyManager.SelectedGame.Description;
        }

        private void OnRoomSizeChanged() {
            RefreshPlayerCards();
            RefreshPlayerCounts();
            UpdateSlotButtons();
        }
        
        private void RefreshPlayerCards() {
            PlayerData[] players = Gpnt.PlayerManager.GetPlayersBySlot();
            
            for (int i = 0; i < _playerCards.GetChildCount(); i++) {
                PlayerCard card = _playerCards.GetChild<PlayerCard>(i);
                card.Visible = i < Gpnt.LobbyManager.RoomSize;
                if (card.Visible) card.Update(i < players.Length ? players[i] : null);
            }
            
            UpdatePingCounters();
        }
        
        private void RefreshPlayerCounts() {
            int readyCount = Gpnt.PlayerManager.Players.Values.Count(player => player.IsReady);
            int playerCount = Gpnt.PlayerManager.Players.Count;
            
            _startButton.Text = $"Start ({readyCount}/{Math.Max(playerCount, LobbyManager.MIN_PLAYERS)})";
            _startButton.Disabled = !Multiplayer.IsServer() || playerCount < LobbyManager.MIN_PLAYERS || readyCount != playerCount;
            RefreshLobbyTitle();
        }
        
        private void RefreshLobbyTitle() {
            int playerCount = Gpnt.PlayerManager.Players.Count;
            _lobbyLabel.Text = $"{Gpnt.PlayerManager.HostPlayer?.Username ?? "Host"}'s Lobby  ⋅  {playerCount}/{Gpnt.LobbyManager.RoomSize} Players";
        }

        private void RefreshLocalControls() {
            PlayerData player = Gpnt.PlayerManager.LocalPlayer;
            if (player == null) return;
            
            _usernameField.Text = player.Username;
            _readyButton.Text = player.IsReady ? "Unready" : "Ready";
            
            _usernameField.Editable = !player.IsReady;
            _setUsernameButton.Disabled = player.IsReady;
            _randomizeButton.Disabled = player.IsReady;
            _headPicker.Disabled = player.IsReady;
            _facePicker.Disabled = player.IsReady;
            _bodyPicker.Disabled = player.IsReady;
            _colorPicker.Disabled = player.IsReady;
            
            if (_isCustomizing) return;
            
            _colorPicker.Color = player.Color;
            
            OnColorChanged(player.Color);
            
            _headPicker.Select(_headPicker.GetItemIndex(player.AccessoryIds[0]));
            _facePicker.Select(_facePicker.GetItemIndex(player.AccessoryIds[1]));
            _bodyPicker.Select(_bodyPicker.GetItemIndex(player.AccessoryIds[2]));
        }
        
        private void UpdatePlayerCard(PlayerData player) {
            if (player.Slot < 1 || player.Slot > _playerCards.GetChildCount()) return;
            
            PlayerCard card = _playerCards.GetChild<PlayerCard>(player.Slot - 1);
            card.Visible = player.Slot <= Gpnt.LobbyManager.RoomSize;
            if (card.Visible) card.Update(player);
        }
        
        private void OnPlayersCleared() {
            if (Multiplayer.MultiplayerPeer == null) return;
            
            RefreshPlayerCards();
            RefreshPlayerCounts();
            UpdateSlotButtons();
        }

        private void UpdateSlotButtons() {
            _addSlotButton.Disabled = Gpnt.LobbyManager.RoomSize >= LobbyManager.MAX_PLAYERS;
            _removeSlotButton.Disabled = Gpnt.LobbyManager.RoomSize <= LobbyManager.MIN_PLAYERS || Gpnt.PlayerManager.Players.Count == Gpnt.LobbyManager.RoomSize;
        }
        
        private void OnPlayerConnected(PlayerData player) {
            UpdatePlayerCard(player);
            RefreshPlayerCounts();
            UpdateSlotButtons();
        }
        
        private void OnPlayerDisconnected(PlayerData player) {
            RefreshPlayerCards();
            RefreshPlayerCounts();
            UpdateSlotButtons();
        }

        private void OnPlayerChanged(PlayerData player, PlayerManager.PlayerChange change) {
            if (change == PlayerManager.PlayerChange.Slot) {
                RefreshPlayerCards();
            } else if (player.Slot >= 1 && player.Slot <= _playerCards.GetChildCount()) {
                PlayerCard card = _playerCards.GetChild<PlayerCard>(player.Slot - 1);
                
                if (change == PlayerManager.PlayerChange.Username) card.UpdateUsername(player);
                if (change == PlayerManager.PlayerChange.Customization) card.UpdateCustomization(player);
                if (change == PlayerManager.PlayerChange.Ready) card.UpdateReadyState(player);
            }

            if (change == PlayerManager.PlayerChange.Ready) RefreshPlayerCounts();
            if (change == PlayerManager.PlayerChange.Username && player.PeerId == 1) RefreshLobbyTitle();
            if (player.PeerId == Multiplayer.GetUniqueId()) RefreshLocalControls();
        }

        private void UpdatePingCounters() {
            PlayerData[] players = Gpnt.PlayerManager.GetPlayersBySlot();

            for (int i = 0; i < _playerCards.GetChildCount(); i++) {
                PlayerCard card = _playerCards.GetChild<PlayerCard>(i);

                if (i >= players.Length || players[i] == null) {
                    card.UpdatePing(-1);
                    continue;
                }

                PlayerData player = players[i];
                card.UpdatePing(player.PeerId == 1 ? 0 : Gpnt.PlayerManager.GetPlayerPing(player.PeerId));
            }
        }

        private void OnGameSelected(long index) {
            GameInfo game = GameModes.GetGameById(_gamePicker.GetItemId((int) index));
            if (game == null) return;
            
            Gpnt.LobbyManager.SetGameSettings(game, _enableDelay.ButtonPressed, (int) _delayBox.Value);
            _gameDescription.Text = game.Description;
        }

        private void OnDelayToggled(bool enabled) {
            if (!Multiplayer.IsServer()) return;
            _delayBox.Editable = enabled;
            Gpnt.LobbyManager.SetGameSettings(Gpnt.LobbyManager.SelectedGame, enabled, (int) _delayBox.Value);
        }

        private void OnDelayChanged(double value) {
            if (!Multiplayer.IsServer()) return;
            Gpnt.LobbyManager.SetGameSettings(Gpnt.LobbyManager.SelectedGame, _enableDelay.ButtonPressed, (int) value);
        }

        private void OnDisconnectButtonPressed() {
            Gpnt.Logger.Log("gettin outta here");
            Gpnt.MultiplayerManager.Disconnect();
        }

        private void OnRandomizePressed() {
            Color randomCOlor = new(
                (float) GD.RandRange(0.3, 1),
                (float) GD.RandRange(0.3, 1),
                (float) GD.RandRange(0.3, 1)
            );
            
            Gpnt.PlayerManager.SetCustomization(Accessory.Randomize(), randomCOlor);
            OnColorChanged(randomCOlor);
        }

        private void OnColorPickerOpened() {
            _isCustomizing = true;
        }

        private void OnColorPickerClosed() {
            _isCustomizing = false;
            Gpnt.PlayerManager.SetAccessoryColor(_colorPicker.Color);
        }
        
        private void OnColorChanged(Color color) {
            color = PlayerData.NormalizeColor(color);
            
            foreach (KeyValuePair<string, StyleBoxFlat> entry in _colorPickerStyles) {
                entry.Value.BgColor = color;
            }

            Gpnt.Cursor.UpdateColor(color);
        }

        private void OnAccessoryChanged(long index, Accessory.Slot slot, OptionButton picker) {
            Gpnt.PlayerManager.SetAccessory(slot, picker.GetItemId((int) index));
        }

        private void OnAddSlotPressed() {
            Gpnt.LobbyManager.SetRoomSize(Gpnt.LobbyManager.RoomSize + 1);
        }
        
        private void OnRemoveSlotPressed() {
            Gpnt.LobbyManager.SetRoomSize(Gpnt.LobbyManager.RoomSize - 1);
        }

        private void OnReadyPressed() {
            if (Gpnt.PlayerManager.LocalPlayer != null) Gpnt.LobbyManager.SetPlayerReady(!Gpnt.PlayerManager.LocalPlayer.IsReady);
        }

        private void OnStartPressed() {
            Gpnt.LobbyManager.StartGame();
        }
        
        private void OnStartHovered() {
            _startButton.SetTooltipText(Gpnt.PlayerManager.Players.Count <= 1 ? "Not enough players!" : "");
        }
        
        private void OnDisconnected(MultiplayerManager.DisconnectReason _, string __) {
            CallDeferred(MethodName.ReturnToMenu);
        }

        private void ReturnToMenu() {
            Gpnt.TransitionToScene(Gpnt.MENU_SCENE, null, TransitionScreen.Direction.Right);
        }
    }
}
