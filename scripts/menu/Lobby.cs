using System.Linq;
using Godot;
using gpnt.scripts.net;
using gpnt.scripts.player;

namespace gpnt.scripts.menu {
    public partial class Lobby: Control {
        private MultiplayerManager _mp;

        [Export] private Label _lobbyLabel;
        [Export] private Button _disconnectButton;
        
        [Export] private HBoxContainer _playerCards; // for some reason doesnt work with export

        [Export] private OptionButton _accessoryPicker;
        [Export] private ColorPickerButton _colorPicker;
        [Export] private Button _readyButton;
        [Export] private Button _startButton;

        public override void _Ready() {
            _mp = GetNode<MultiplayerManager>("/root/MultiplayerManager");
            
            _playerCards = GetNode<HBoxContainer>("VBoxContainer/PlayerContainer");

            _colorPicker.GetPicker().PresetsVisible = false;
            _colorPicker.GetPicker().HexVisible = false;
            _colorPicker.GetPicker().EditAlpha = false;
            _colorPicker.GetPicker().ColorModesVisible = false;
            _colorPicker.GetPicker().SamplerVisible = false;
            _colorPicker.GetPicker().SlidersVisible = false;
            
            _colorPicker.GetPopup().PopupHide += OnColorPickerClosed;
            _accessoryPicker.ItemSelected += OnAccessoryChanged;
            _readyButton.Pressed += OnReadyPressed;

            if (Multiplayer.IsServer()) {
                //_startButton.Pressed += OnStartPressed;
            }

			_disconnectButton.Pressed += OnDisconnectButtonPressed;
            _mp.Disconnected += OnDisconnected;
            _mp.PlayersChanged += RefreshLobby;
            _mp.PingUpdated += UpdatePingCounters;

            RefreshLobby();
        }

        public override void _ExitTree() {
            if (_mp == null) return;
            
            _mp.PlayersChanged -= RefreshLobby;
            _mp.Disconnected -= OnDisconnected;
        }
        
        private void RefreshLobby() {
            if (Multiplayer.MultiplayerPeer == null) return;

            int readyCount = _mp.Players.Values.Count(player => player.IsReady);
            int playerCount = _mp.Players.Count;
            
            for (int i = 0; i < _playerCards.GetChildCount(); ++i) {
                PlayerCard card = _playerCards.GetChild<PlayerCard>(i);
                card.Visible = i < _mp.RoomSize;

                if (card.Visible) card.UpdateCard(_mp.GetPlayerBySlot(i + 1));
            }
            
            _readyButton.Text = _mp.LocalPlayer?.IsReady == true ? "Unready" : "Ready";
            
            _startButton.Text = $"Start ({readyCount}/{playerCount})";
            _startButton.Disabled = !Multiplayer.IsServer() || readyCount != playerCount;
            
            _lobbyLabel.Text = $"{_mp.HostPlayer?.Username}'s Lobby\n{playerCount}/{_mp.RoomSize} Players";
            
            if (_mp.LocalPlayer == null) return;
            
            _colorPicker.Color = _mp.LocalPlayer.AccessoryColor;
            int selected = _accessoryPicker.GetItemIndex(_mp.LocalPlayer.AccessoryId);
            _accessoryPicker.Select(selected);
        }

        private void RefreshPlayerSlot(int slot, PlayerCard cardNode) {
            PlayerData player = _mp.Players.Values.FirstOrDefault(candidate => candidate.Slot == slot);
            cardNode.UpdateCard(player);
        }
        
        private void UpdatePingCounters() {
            for (int i = 0; i < _playerCards.GetChildCount(); i++) {
                PlayerCard card = _playerCards.GetChild<PlayerCard>(i);
                PlayerData player = _mp.GetPlayerBySlot(i + 1);

                if (player == null) {
                    card.UpdatePing(-1);
                    continue;
                }

                card.UpdatePing(player.PeerId == 1 ? 0 : _mp.GetPlayerPing(player.PeerId));
            }
        }
        
        private void OnDisconnectButtonPressed() {
            debug.Logger.Log("gettin outta here");
            _mp.Disconnect();
        }
        
        private void OnColorPickerClosed() {
            _mp.SetAccessoryColor(_colorPicker.Color);
        }
        
        private void OnAccessoryChanged(long index) {
            int accessoryId = _accessoryPicker.GetItemId((int)index);
            _mp.SetAccessory(accessoryId);
        }
        
        private void OnReadyPressed() {
            if (_mp.LocalPlayer != null) _mp.SetPlayerReady(!_mp.LocalPlayer.IsReady);
        }
        
        private void OnDisconnected() {
            CallDeferred(MethodName.ReturnToMenu);
        }

        private void ReturnToMenu() {
            GetTree().ChangeSceneToFile(ProjectSettings.GetSetting("application/run/main_scene").AsString());
        }
    }
}