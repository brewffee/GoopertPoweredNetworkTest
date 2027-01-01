using System;
using System.Linq;
using Godot;

namespace gpnt.scripts.player {
    public partial class PlayerCard: PanelContainer {
        [Export] private Container _hostCrown;
        [Export] private Control _hostSpacer;
        [Export] private PanelContainer _playerNameplate;
        [Export] private Label _playerName;
        [Export] private MarginContainer _pmSpacer;
        [Export] private MenuButton _playerMenu;
        [Export] private Portrait _playerPortrait;
        [Export] private PanelContainer _playerReady;
        [Export] private Label _playerWaiting;
        [Export] private Container _pingContainer;
        [Export] private Label _pingDisplay;
        
        private PopupMenu _menu;
        
        private StyleBoxFlat _cardStyle;
        private StyleBoxFlat _readyStyle;
        private StyleBoxFlat _nameplateStyle;
        private StyleBoxFlat _playerMenuStyle;
        private StyleBoxFlat _playerMenuHoverStyle;
        
        private bool _host;
        private int _ping = -1;
        private bool _pingHovered;
        private bool _menuOpen;

        private PlayerData _player;
        
        private bool _menuInitialized;

        public override void _Ready() {
            Visible = false;

            _cardStyle = (StyleBoxFlat) GetThemeStylebox("panel").Duplicate();
            _readyStyle = (StyleBoxFlat) _playerReady.GetThemeStylebox("panel").Duplicate();
            _nameplateStyle = (StyleBoxFlat) _playerNameplate.GetThemeStylebox("panel").Duplicate();
            _playerMenuStyle = (StyleBoxFlat) _playerMenu.GetPopup().GetThemeStylebox("panel").Duplicate();
            _playerMenuHoverStyle = (StyleBoxFlat) _playerMenu.GetPopup().GetThemeStylebox("hover").Duplicate();
            
            _playerPortrait.Others = [.. GetParent().GetChildren().OfType<PlayerCard>().Where(n => n != this)];
            
            if (Multiplayer.MultiplayerPeer is not ENetMultiplayerPeer) return;
            
            _menu = _playerMenu.GetPopup();
            
            _menu.IdPressed += OnPlayerActionSelected;

            _menu.VisibilityChanged += () => {
                _menuOpen = _menu.Visible;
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
            if (!_menuInitialized) PopulateMenu();
            
            bool occupied = player != null;
            SetHost(player is { PeerId: 1 });

            _playerNameplate.Visible = occupied;
            _playerWaiting.Visible = !occupied;
            _playerPortrait.Visible = occupied;
            _pingContainer.Visible = occupied;
            _pingDisplay.Visible = occupied;

            if (!occupied) {
                _playerName.Text = "";
                _playerReady.Visible = false;

                _cardStyle.BgColor = new Color(0.1f, 0.1f, 0.1f, 0.6f);
                _cardStyle.BorderColor = Gpnt.LOBBY_COLOR;
                AddThemeStyleboxOverride("panel", _cardStyle);

                UpdatePing(-1);
                return;
            }
            
            // todo: restrict color globally
            Color textColor = player.Color.Luminance > 0.58f ? player.Color.Darkened(0.72f) : Colors.White;

            float adjusted = 0.25f - 0.08f * (1f - Mathf.Exp((player.Color.Luminance - 0.25f) / 0.08f));
            float l = adjusted - player.Color.Luminance;
            
            //Gpnt.Logger.Log($"lum {player.Color.Luminance} < 0.25f = {player.Color.Luminance < 0.25f}, adjusted = {adjusted}, l = {l}");
            Color themeColor = player.Color.Luminance < 0.25f ? player.Color.Lightened(l) : player.Color;
            Color darkened = player.Color.Darkened(0.8f);
            Color border = themeColor.Darkened(0.3f);
            darkened.A = 0.6f;
            
            _cardStyle.BgColor = darkened;
            _cardStyle.BorderColor = border;
            AddThemeStyleboxOverride("panel", _cardStyle);
            
            _readyStyle.BgColor = darkened;
            _playerReady.AddThemeStyleboxOverride("panel", _readyStyle);
            
            _playerMenuStyle.BorderColor = themeColor;
            _playerMenuHoverStyle.BgColor = themeColor;
            _playerMenu.GetPopup().AddThemeStyleboxOverride("panel", _playerMenuStyle);
            _playerMenu.GetPopup().AddThemeStyleboxOverride("hover", _playerMenuHoverStyle);
            
            _nameplateStyle.BgColor = themeColor;
            _nameplateStyle.BorderColor = border;
            _playerNameplate.AddThemeStyleboxOverride("panel", _nameplateStyle);

            _hostCrown.SetModulate(themeColor);
            _pingContainer.SetModulate(themeColor);
            
            _playerName.Text = player.Username;
            _playerName.AddThemeColorOverride("font_color", textColor);
            _playerMenu.AddThemeColorOverride("font_color", textColor);
            _playerMenu.AddThemeColorOverride("font_hover_color", textColor);
            _playerMenu.AddThemeColorOverride("font_pressed_color", textColor);
            _playerMenu.AddThemeColorOverride("font_hover_pressed_color", textColor);
            
            _playerMenu.GetPopup().AddThemeColorOverride("font_hover_color", textColor);

            _playerReady.Visible = player.IsReady;
            
            _playerPortrait.SetAccessories(player.AccessoryIds, player.Color);
            _playerPortrait.SetHappy(player.IsReady);
        }

        private void SetHost(bool isHost) {
            _host = isHost;
            _hostCrown.SetVisible(isHost);
            _hostSpacer.SetVisible(isHost);
            RefreshPingDisplay();
        }
        
        public void UpdatePing(int ping) {
            _ping = ping;
            RefreshPingDisplay();
        }

        private void RefreshPingDisplay() {
            _pingDisplay.Text = _host ? "Host" : $"{Math.Max(0, _ping)}ms";
            int level = _ping < 90 ? 0 : _ping < 140 ? 1 : 2; // i'm guessing i dont know
            
            for (int i = 0; i < 3; i++) {
                _pingContainer.GetChild<Control>(i).Visible = !_host && i == level;
            }
        }
        
        private void PopulateMenu() {
            if (_player == null) return;
            
            if (_player.PeerId != Gpnt.PlayerManager.LocalPlayer.PeerId && Gpnt.PlayerManager.LocalPlayer.PeerId == 1) {
                _menu.AddItem("Kick Player", 0); // !is self
            }
            
            if (_player.PeerId == Gpnt.PlayerManager.LocalPlayer.PeerId) {
                _menu.AddItem("Edit Name", 1);
                _menu.AddItem("Reset Color", 2);
            }
            
            if (_menu.ItemCount == 0) {
                _pmSpacer.Visible = false;
                _playerMenu.Visible = false;
            }

            _menuInitialized = true;
        }
        
        private void OnPlayerActionSelected(long id) {
            switch (id) {
                case 0:
                    Gpnt.PlayerManager.KickPlayer(_player.PeerId);
                    break;
                case 1:
                    Gpnt.Logger.Log("edit name");
                    break;
                case 2: 
                    Gpnt.PlayerManager.SetAccessoryColor(PlayerData.GetDefaultColor(_player.Slot));
                    break;
            }
        }
    }
}
