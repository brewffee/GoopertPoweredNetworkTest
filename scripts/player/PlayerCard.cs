using Godot;

namespace gpnt.scripts.player {
    public partial class PlayerCard: PanelContainer {
        [Export] private Label _playerName;
        [Export] private Label _playerPing;
        [Export] private Portrait _playerPortrait;
        [Export] private Label _playerReady;
        [Export] private Label _playerWaiting;
        
        public override void _Ready() {
            Visible = false;
        }

        public void Update(PlayerData player) {
            bool occupied = player != null;
            
            _playerWaiting.Visible = !occupied;
            _playerPortrait.Visible = occupied;
            _playerReady.Visible = occupied;
            
            if (!occupied) {
                _playerName.Text = "";
                _playerReady.Text = "";
                UpdatePing(-1);
                return;
            }
            
            _playerName.Text = player.Username;
            _playerReady.Text = player.IsReady ? "READY" : "NOT READY";
            _playerPortrait.SetAccessory(player.AccessoryId, player.AccessoryColor);
        }
        
        public void UpdatePing(int ping) {
            _playerPing.Text = (ping < 0 ? 0 : ping) + "ms";
        }
    }
}