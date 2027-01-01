using System;
using System.Threading.Tasks;
using Godot;

namespace gpnt.scripts.ui {
    public partial class NotificationManager: CanvasLayer {
        [Export] private PackedScene _notificationPanel;
        [Export] private VBoxContainer _container;
        
        [Export] private Control _songInfoContainer;
        [Export] private Label _songInfo;
        
        [Export] private Label _buildInfo;
        
        private Tween _songInfoTween;
        private Vector2 _songInfoPosition;

        public override void _Ready() {
            _songInfoPosition = _songInfoContainer.Position;
            _songInfoContainer.Position = new Vector2(_songInfoPosition.X - _songInfoContainer.Size.X, _songInfoPosition.Y);
            
            _buildInfo.Text = Gpnt.GetReleaseString();
        }
        
        public async Task NotifySong(string song) {
            if (GetTree().CurrentScene is Control scene) {
                _songInfoContainer.Theme = scene.GetTheme();
            }
            
            _songInfoTween?.Kill();

            _songInfo.Text = "♫ " + song;
            //_songInfo.ResetSize();
                
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            
            Vector2 shown = new(_songInfoPosition.X - 16, _songInfoPosition.Y);
            Vector2 hidden = shown - new Vector2(_songInfoContainer.Size.X, 0);
            _songInfoContainer.Position = hidden;
            
            _songInfoTween = CreateTween();
            _songInfoTween.TweenProperty(_songInfoContainer, "position", shown, 0.4).SetTrans(Tween.TransitionType.Cubic)
                .SetEase(Tween.EaseType.Out);
            _songInfoTween.TweenInterval(3.0);
            _songInfoTween.TweenProperty(_songInfoContainer, "position", hidden, 0.4).SetTrans(Tween.TransitionType.Cubic)
                .SetEase(Tween.EaseType.In);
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
