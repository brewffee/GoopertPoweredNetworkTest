using System;
using Godot;

namespace gpnt.scripts.ui {
    public partial class NotificationManager: CanvasLayer {
        [Export] private PackedScene _notificationPanel;
        [Export] private VBoxContainer _container;

        public void Notify(string message, int duration, Func<bool> onClick) {
            Notification notif = _notificationPanel.Instantiate<Notification>();
            
            if (GetTree().CurrentScene is Control scene) {
                notif.Theme = scene.GetTheme();
            }
            
            _container.AddChild(notif);
            notif.Create(message, duration, onClick);
        }
    }
}
