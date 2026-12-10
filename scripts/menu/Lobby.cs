using System.Linq;
using Godot;
using gpnt.scripts.net;
using gpnt.scripts.player;

namespace gpnt.scripts.menu {
    public partial class Lobby: Control {
        private MultiplayerManager _mp;

        [Export] private Label _lobbyLabel;
        [Export] private Button _disconnectButton;

        // todo: don't look at me man i'm lazy
        [Export] private Label _p1Name;
        [Export] private Label _p1Ready;
        [Export] private Portrait _p1Portrait;
        //[Export] private Label _p1Waiting;
        
        [Export] private Label _p2Name;
        [Export] private Label _p2Ready;
        [Export] private Portrait _p2Portrait;
        [Export] private Label _p2Waiting;

        [Export] private OptionButton _accessoryPicker;
        [Export] private ColorPickerButton _colorPicker;
        [Export] private Button _readyButton;
        [Export] private Button _startButton;

        public override void _Ready() {
            _mp = GetNode<MultiplayerManager>("/root/MultiplayerManager");
            
            _lobbyLabel = GetNode<Label>("VBoxContainer/Label");
            
            _colorPicker.GetPicker().PresetsVisible = false;
            _colorPicker.GetPicker().SlidersVisible = true;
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

            RefreshLobby();
        }

        public override void _ExitTree() {
            if (_mp == null) return;
            
            _mp.PlayersChanged -= RefreshLobby;
            _mp.Disconnected -= OnDisconnected;
        }
        
        private void RefreshLobby() {
            int readyCount = _mp.Players.Values.Count(player => player.IsReady);
            int playerCount = _mp.Players.Count;
            
            _readyButton.Text = _mp.LocalPlayer?.IsReady == true ? "Unready" : "Ready";
            
            _startButton.Text = $"Start ({readyCount}/{playerCount})";
            _startButton.Disabled = !Multiplayer.IsServer() || readyCount != playerCount;
            
            _lobbyLabel.Text = $"{_mp.HostPlayer?.Username}'s Lobby\n{playerCount}/2 Players";

            RefreshPlayerSlot(1, _p1Name, _p1Ready, null, _p1Portrait);
            RefreshPlayerSlot(2, _p2Name, _p2Ready, _p2Waiting, _p2Portrait);
            
            if (_mp.LocalPlayer == null) return;
            
            _colorPicker.Color = _mp.LocalPlayer.AccessoryColor;
            int selected = _accessoryPicker.GetItemIndex(_mp.LocalPlayer.AccessoryId);
            _accessoryPicker.Select(selected);
        }
        
        private void RefreshPlayerSlot(int slot, Label nameLabel, Label readyLabel, Label waitingLabel, Portrait portrait) {
            Player player = _mp.Players.Values.FirstOrDefault(candidate => candidate.Slot == slot);

            bool occupied = player != null;

            if (waitingLabel != null) waitingLabel.Visible = !occupied;
            if (portrait != null) {
                portrait.Visible = occupied;
                
                if (occupied) portrait.SetAccessory(player.AccessoryId, player.AccessoryColor);
            }

            nameLabel.Text = (slot == 1 ? "@" : "") + player?.Username;

            readyLabel.Visible = occupied;
            readyLabel.Text = occupied && player.IsReady ? "READY" : "NOT READY";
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
            _mp.SetPlayerReady(!_mp.LocalPlayer.IsReady);
        }
        
        private void OnDisconnected() {
            CallDeferred(MethodName.ReturnToMenu);
        }

        private void ReturnToMenu() {
            GetTree().ChangeSceneToFile(ProjectSettings.GetSetting("application/run/main_scene").AsString());
        }
    }
}