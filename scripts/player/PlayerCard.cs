using System;
using System.Linq;
using Godot;

namespace gpnt.scripts.player {
    [Tool] // todo: eyes emoji
    public partial class PlayerCard: PanelContainer {
        [Export] private PanelContainer _playerNameplate;
        [Export] private Label _playerName;
        [Export] private MenuButton _playerMenu;
        [Export] private Portrait _playerPortrait;
        [Export] private Label _playerReady;

        [Export] private PanelContainer _playerWaitingContainer;
        [Export] private Label _playerWaiting;

        private bool _host;
        private int _ping = -1;
        private bool _pingHovered;
        private bool _menuOpen;

        private PlayerData _player;
        
        private StyleBoxFlat _cardStyle;
        private StyleBoxFlat _nameplateStyle;

        public override void _Ready() {
            Theme = ThemeDB.GetDefaultTheme();
            if (Engine.IsEditorHint()) return;
            
            Visible = false;

            _cardStyle = (StyleBoxFlat) GetThemeStylebox("panel").Duplicate();
            _nameplateStyle = (StyleBoxFlat) _playerNameplate.GetThemeStylebox("panel").Duplicate();
            
            _playerPortrait.Others = GetParent().GetChildren().OfType<PlayerCard>().Where(n => n != this).ToArray();
            
            if (Multiplayer.MultiplayerPeer is not ENetMultiplayerPeer) return;
            
            if (Gpnt.PlayerManager.LocalPlayer.PeerId != 1) {
                _playerMenu.MouseFilter = MouseFilterEnum.Ignore;
                return;
            }
            
            PopupMenu menu = _playerMenu.GetPopup();
            menu.AboutToPopup += PopulateMenu;
            menu.IdPressed += OnPlayerActionSelected;

            menu.VisibilityChanged += () => {
                _menuOpen = menu.Visible;
                RefreshPingDisplay();
            };

            _playerMenu.MouseEntered += () => {
                _pingHovered = true;
                RefreshPingDisplay();
            };

            _playerMenu.MouseExited += () => {
                _pingHovered = false;
                RefreshPingDisplay();
            };
        }

        public Portrait GetPortrait() {
            return _playerPortrait;
        }

        public void Update(PlayerData player) {
            _player = player;
            _playerPortrait.Player = _player;
            
            bool occupied = player != null;
            SetHost(player is { PeerId: 1 });

            _playerNameplate.Visible = occupied;
            _playerMenu.Visible = occupied;
            _playerWaitingContainer.Visible = occupied;
            _playerWaiting.Visible = !occupied;
            _playerPortrait.Visible = occupied;
            _playerReady.Visible = occupied;

            if (!occupied) {
                _playerName.Text = "";
                _playerReady.Text = "";

                _cardStyle.BgColor = new Color(0.1f, 0.1f, 0.1f, 0.6f);
                AddThemeStyleboxOverride("panel", _cardStyle);

                UpdatePing(-1);
                return;
            }

            Color color = player.Color.Darkened(0.8f);
            _cardStyle.BgColor = new Color(color.R, color.G, color.B, 0.6f);
            AddThemeStyleboxOverride("panel", _cardStyle);
            
            
            // fucking sucks ass
            float luminance = 0.2126f * player.Color.R + 0.7152f * player.Color.G + 0.0722f * player.Color.B;
            Color textColor = luminance > 0.45f ? Colors.Black : Colors.White;
            
            _nameplateStyle.BgColor = player.Color;
            _playerNameplate.AddThemeStyleboxOverride("panel", _nameplateStyle);

            _playerName.Text = player.Username;
            _playerName.AddThemeColorOverride("font_color", textColor);

            _playerReady.Text = player.IsReady ? "READY" : "NOT READY";
            _playerPortrait.SetAccessories(player.AccessoryIds, player.Color);
            _playerPortrait.SetHappy(player.IsReady);
        }

        private void SetHost(bool isHost) {
            _host = isHost;
            _playerMenu.AddThemeColorOverride("font_color", isHost ? Colors.Gold : Colors.White);
            
            RefreshPingDisplay();
        }
        
        public void UpdatePing(int ping) {
            _ping = ping;
            RefreshPingDisplay();
        }

        private void RefreshPingDisplay() {
            _playerMenu.Text = _pingHovered || _menuOpen ? "⋅⋅⋅" : _host ? "Host" : $"{Math.Max(0, _ping)}ms";
        }
        
        private void PopulateMenu() {
            PopupMenu menu = _playerMenu.GetPopup();
            menu.Clear();
            
            if (_player == null) return;
            
            if (_player.PeerId != Gpnt.PlayerManager.LocalPlayer.PeerId) menu.AddItem("Kick Player", 0); // is self
            menu.AddItem("action 2", 1);
        }
        
        private void OnPlayerActionSelected(long id) {
            switch (id) {
                case 0:
                    Gpnt.PlayerManager.KickPlayer(_player.PeerId);
                    break;
                case 1:
                    Gpnt.Logger.Log("action 2");
                    break;
            }
        }
    }
}
