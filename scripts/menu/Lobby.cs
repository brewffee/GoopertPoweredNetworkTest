using System.Linq;
using Godot;
using gpnt.scripts.net;
using gpnt.scripts.player;

namespace gpnt.scripts.menu {
    public partial class Lobby : Control {
        private MultiplayerManager _mp;

        [Export] private Label _lobbyLabel;

        // todo: don't look at me man i'm lazy
        [Export] private Label _p1Name;
        [Export] private Label _p1Ready;
        // todo [Export] private Sprite _p1Sprite; will have base w accessory modulated
        //[Export] private Label _p1Waiting;
        
        [Export] private Label _p2Name;
        [Export] private Label _p2Ready;
        //
        [Export] private Label _p2Waiting;

        [Export] private ColorPickerButton _colorPicker;
        [Export] private Button _readyButton;
        [Export] private Button _startButton;

        public override void _Ready() {
            _mp = GetNode<MultiplayerManager>("/root/MultiplayerManager");
            
            _lobbyLabel = GetNode<Label>("VBoxContainer/Label");
            
            //_colorPicker.ColorChanged += OnColorChanged;
            //_readyButton.Pressed += OnReadyPressed;
            //_startButton.Pressed += OnStartPressed;
            
            _mp.PlayersChanged += RefreshLobby;

            RefreshLobby();
        }

        public override void _ExitTree() {
            if (_mp != null) _mp.PlayersChanged -= RefreshLobby;
        }
        
        private void RefreshLobby() {
            int playerCount = _mp.Players.Count;

            _lobbyLabel.Text = $"todo's Lobby\n{playerCount}/2 Players";

            RefreshPlayerSlot(1, _p1Name, _p1Ready, null);
            RefreshPlayerSlot(2, _p2Name, _p2Ready, _p2Waiting);
        }
        
        private void RefreshPlayerSlot(int slot, Label nameLabel, Label readyLabel, Label waitingLabel) {
            Player player = _mp.Players.Values.FirstOrDefault(candidate => candidate.Slot == slot);

            bool occupied = player != null;

            if (waitingLabel != null) waitingLabel.Visible = !occupied;

            nameLabel.Text = $"{(slot == 1 ? "@" : "")}Player {slot}";

            readyLabel.Visible = occupied;
            readyLabel.Text = occupied && player.IsReady ? "READY" : "NOT READY";
        }
    }
}