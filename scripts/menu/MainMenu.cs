using Godot;
using gpnt.scripts.net;

namespace gpnt.scripts.menu {
	public partial class MainMenu: Control {
		private MultiplayerManager _mp;
		
		[Export] private LineEdit _usernameField;
		[Export] private SpinBox _playerCountField;
		[Export] private Button _hostButton;
		[Export] private Button _joinButton;
		[Export] private LineEdit _addressField;
		[Export] private Button _disconnectButton;
		[Export] private Label _statusLabel;

		public override void _Ready() {
			_mp = GetTree().Root.GetNode<MultiplayerManager>("MultiplayerManager");
			_mp.Connected += OnConnectedToServer;
			_mp.ConnectionFailed += OnConnectionFailed;

			_hostButton.Pressed += OnHostButtonPressed;
			_joinButton.Pressed += OnJoinButtonPressed;
			_disconnectButton.Pressed += OnDisconnectButtonPressed;
			
			_statusLabel.SetText("Ready");
		}
		
		public override void _ExitTree() {
			if (_mp == null) return;

			_mp.Connected -= OnConnectedToServer;
			_mp.ConnectionFailed -= OnConnectionFailed;
		}
		
		private void OnHostButtonPressed() {
			int playerCount = (int) _playerCountField.Value;
			if (_mp.Host(playerCount) != Error.Ok) return;
			
			_mp.SetUsername(_usernameField.Text);
			
			_usernameField.SetEditable(false);
			_hostButton.SetDisabled(true);
			_addressField.SetEditable(false);
			_joinButton.SetDisabled(true);
			_disconnectButton.SetDisabled(false);
			_statusLabel.SetText("Creating server...");
			
			GetTree().ChangeSceneToFile("res://scenes/lobby.tscn");
		}

		private void OnJoinButtonPressed() {
			if (_mp.Join(_addressField.Text) != Error.Ok) return;
			
			_usernameField.SetEditable(false);
			_hostButton.SetDisabled(true);
			_addressField.SetEditable(false);
			_joinButton.SetDisabled(true);
			_disconnectButton.SetDisabled(false);
			
			_statusLabel.SetText("Connecting...");
		}
		
		private void OnConnectedToServer() {
			_mp.SetUsername(_usernameField.Text);
			GetTree().ChangeSceneToFile("res://scenes/lobby.tscn");
		}
		
		private void OnConnectionFailed() {
			_usernameField.Editable = true;
			_hostButton.Disabled = false;
			_addressField.Editable = true;
			_joinButton.Disabled = false;
			_disconnectButton.Disabled = true;

			_statusLabel.Text = "Connection failed!";
		}

		private void OnDisconnectButtonPressed() {
			_mp.Disconnect();
			
			_usernameField.SetEditable(true);
			_hostButton.SetDisabled(false);
			_addressField.SetEditable(true);
			_joinButton.SetDisabled(false);
			_disconnectButton.SetDisabled(true);
			
			_statusLabel.SetText("Ready");
		}
	}
}
