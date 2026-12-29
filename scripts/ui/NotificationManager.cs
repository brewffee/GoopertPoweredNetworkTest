using System;
using System.Threading.Tasks;
using Godot;

namespace gpnt.scripts.ui {
    public partial class NotificationManager: CanvasLayer {
        [Export] private PackedScene _notificationPanel;
        [Export] private VBoxContainer _container;
        [Export] private Label _buildInfo;

        public override void _Ready() {
            _buildInfo.Text = Gpnt.GetReleaseString();
        }

        public async Task Notify(string message, int duration, Action onClick) {
            Notification notif = _notificationPanel.Instantiate<Notification>();
            
            if (GetTree().CurrentScene is Control scene) {
                notif.Theme = scene.GetTheme();
            }
            
            _container.AddChild(notif);
            await notif.Create(message, duration, onClick);
        }
    }
}
