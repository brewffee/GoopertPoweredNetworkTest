using Godot;

namespace gpnt.scripts.player {
    public partial class PlayerCard: PanelContainer {
        [Export] private PanelContainer _playerNameplate;
        [Export] private Label _playerName;
        [Export] private PanelContainer _pingPlate;
        [Export] private Label _playerPing;
        [Export] private Portrait _playerPortrait;
        [Export] private Label _playerReady;
        
        [Export] private PanelContainer _playerWaitingContainer;
        [Export] private Label _playerWaiting;

        private bool _host;
        
        public override void _Ready() {
            Visible = false;
        }

        public void Update(PlayerData player) {
            bool occupied = player != null;
            SetHost(player is { PeerId: 1 });

            _playerNameplate.Visible = occupied;
            _pingPlate.Visible = occupied;
            _playerPing.Visible = occupied;
            _playerWaitingContainer.Visible = occupied;
            _playerWaiting.Visible = !occupied;
            _playerPortrait.Visible = occupied;
            _playerReady.Visible = occupied;
            
            StyleBoxFlat cardStyle = (StyleBoxFlat) GetThemeStylebox("panel").Duplicate();
            
            if (!occupied) {
                _playerName.Text = "";
                _playerReady.Text = "";
                
                cardStyle.BgColor = new Color(0.1f, 0.1f, 0.1f, 0.6f);
                AddThemeStyleboxOverride("panel", cardStyle);
                
                UpdatePing(-1);
                return;
            }
            
            Color color = player.Color.Darkened(0.8f);
            cardStyle.BgColor = new Color(color.R, color.G, color.B, 0.6f);
            AddThemeStyleboxOverride("panel", cardStyle);

            StyleBoxFlat nameplateStyle = (StyleBoxFlat) _playerNameplate.GetThemeStylebox("panel").Duplicate();
            nameplateStyle.BgColor = player.Color;
            
            // fucking sucks ass
            float luminance = 0.2126f * player.Color.R + 0.7152f * player.Color.G + 0.0722f * player.Color.B;
            Color textColor = luminance > 0.45f ? Colors.Black : Colors.White;
            
            _playerNameplate.AddThemeStyleboxOverride("panel", nameplateStyle);
            
            _playerName.Text = player.Username;
            _playerName.AddThemeColorOverride("font_color", textColor);
            
            _playerReady.Text = player.IsReady ? "READY" : "NOT READY";
            _playerPortrait.SetAccessory(player.AccessoryId, player.Color);
        }

        private void SetHost(bool isHost) {
            if (isHost) _playerPing.Text = "Host";
            _playerPing.AddThemeColorOverride("font_color", isHost ? Colors.Gold : Colors.White);
            
            _host = isHost;
        }
        
        public void UpdatePing(int ping) {
            if (!_host) _playerPing.Text = (ping < 0 ? 0 : ping) + "ms";
        }
    }
}