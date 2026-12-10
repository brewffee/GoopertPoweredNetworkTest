using Godot;
using gpnt.scripts.net;

namespace gpnt.scripts.menu {
	public partial class MainMenu: Control {
		private MultiplayerManager _mp;
		[Export] private Button _hostButton;
		[Export] private Button _joinButton;
		[Export] private LineEdit _addressField;
		[Export] private Button _disconnectButton;
		[Export] private Label _statusLabel;

		public override void _Ready() {
			_mp = GetTree().Root.GetNode<MultiplayerManager>("MultiplayerManager");
			_mp.Connected += OnConnectedToServer;
			
			_hostButton.Pressed += OnHostButtonPressed;
			_joinButton.Pressed += OnJoinButtonPressed;
			_disconnectButton.Pressed += OnDisconnectButtonPressed;
			
			_statusLabel.SetText("Ready");
		}
		
		private void OnHostButtonPressed() {
			if (_mp.Host() != Error.Ok) return;
			
			_hostButton.SetDisabled(true);
			_addressField.SetEditable(false);
			_joinButton.SetDisabled(true);
			_disconnectButton.SetDisabled(false);
			_statusLabel.SetText("Creating server...");
			
			GetTree().ChangeSceneToFile("res://Scenes/Lobby.tscn");
		}

		private void OnJoinButtonPressed() {
			if (_mp.Join(_addressField.Text) != Error.Ok) return;
			
			_hostButton.SetDisabled(true);
			_addressField.SetEditable(false);
			_joinButton.SetDisabled(true);
			_disconnectButton.SetDisabled(false);
			
			_statusLabel.SetText("Connecting...");
		}
		
		private void OnConnectedToServer() {
			GetTree().ChangeSceneToFile("res://scenes/lobby.tscn");
		}

		private void OnDisconnectButtonPressed() {
			_mp.Disconnect();
			
			_hostButton.SetDisabled(false);
			_addressField.SetEditable(true);
			_joinButton.SetDisabled(false);
			_disconnectButton.SetDisabled(true);
			_statusLabel.SetText("Ready");
		}
	}
}
