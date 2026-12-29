using System;
using System.Threading.Tasks;
using Godot;

namespace gpnt.scripts.ui {
    public partial class Notification: Control {
        private const double ANIM_TIME = 0.4;

        [Export] private PanelContainer _panel;
        [Export] private Label _content;
        [Export] private ProgressBar _bar;

        private Tween _tween;
        private bool _expired;

        private Func<bool> _onClick;

        public override void _Ready() {
            _panel.MouseEntered += OnMouseEntered;
            _panel.MouseExited += OnMouseExited;
            _panel.GuiInput += OnGuiInput;
        }

        public async Task Create(string message, int duration, Func<bool> onClick) {
            _content.Text = message;
            _bar.Value = 100;
            _onClick = onClick;
            
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            
            float width = Mathf.Min(_panel.GetCombinedMinimumSize().X, 256f);
                
            _panel.CustomMinimumSize = new Vector2(width, 0);
            _content.AutowrapMode = TextServer.AutowrapMode.Word;
            
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            
            CustomMinimumSize = new Vector2(width, _panel.GetCombinedMinimumSize().Y);
            
            Vector2 target = new(-32, 0);
            _panel.Position = new Vector2(_panel.Size.X, target.Y);
            
            Tween transition = CreateTween();
            transition.TweenProperty(_panel, "position", target, ANIM_TIME).SetTrans(Tween.TransitionType.Cubic)
                .SetEase(Tween.EaseType.Out);

            _tween = CreateTween();
            _tween.TweenProperty(_bar, "value", -2, duration / 1000f);
            _tween.TweenCallback(Callable.From(Dismiss));
        }

        private async void Dismiss() {
            if (!IsInstanceValid(this) || _expired) return;
            _expired = true;

            Tween transition = CreateTween();
            transition.TweenProperty(_panel, "position", _panel.Position + new Vector2(_panel.Size.X + 32, 0), ANIM_TIME)
               .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.In);
            
            transition.TweenCallback(Callable.From(QueueFree));
            await ToSignal(transition, Tween.SignalName.Finished);
        }

        private void OnMouseEntered() {
            Modulate = Colors.White * 1.4f;
            if (_tween != null && _tween.IsValid()) _tween.Pause();
        }

        private void OnMouseExited() {
            Modulate = Colors.White;
            if (_tween != null && _tween.IsValid()) _tween.Play();
        }

        private void OnGuiInput(InputEvent @event) {
            if (@event is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) return;
            if (_onClick != null) {
                debug.Logger.Log("clling onClick for notification");
                _onClick();
            }

            Dismiss();
            AcceptEvent();
        }
    }
}