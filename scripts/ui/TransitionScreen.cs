using System.Threading.Tasks;
using Godot;

namespace gpnt.scripts.ui {
    public partial class TransitionScreen: CanvasLayer {
        public enum Direction {
            Left,
            None,
            Right
        }
        
        private const double FADE_TIME = 0.4;
        private const int MIN_DURATION = 400;
        
        [Export] private ColorRect _background;
        [Export] private bool _active;

        public override void _Ready() {
            _background.Visible = false;
            _background.Modulate = new Color(1, 1, 1, 0);
        }

        private async Task FadeIn(Direction direction) {
            _background.Visible = true;
            
            Vector2 start = direction switch {
                Direction.Left => new Vector2(-_background.Size.X, 0),
                Direction.Right => new Vector2(GetViewport().GetVisibleRect().Size.X, 0),
                _ => Vector2.Zero
            };

            _background.Position = start;
            
            Tween tween = CreateTween();
            tween.SetParallel();
            tween.TweenProperty(_background, "position", Vector2.Zero, FADE_TIME / 1.2)
                .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            tween.TweenProperty(_background, "modulate:a", 1, FADE_TIME)
                .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);

            await ToSignal(tween, Tween.SignalName.Finished);
        }
        
        private async Task FadeOut(Direction direction) {
            Vector2 target = direction switch {
                Direction.Right => new Vector2(-_background.Size.X, 0),
                Direction.Left => new Vector2(GetViewport().GetVisibleRect().Size.X, 0),
                _ => Vector2.Zero
            };
            
            Tween tween = CreateTween();
            tween.SetParallel();
            tween.TweenProperty(_background, "position", target, FADE_TIME / 1.2)
                .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.In);
            tween.TweenProperty(_background, "modulate:a", 0, FADE_TIME + 0.4)
                .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.In);

            await ToSignal(tween, Tween.SignalName.Finished);
            
            _background.Visible = false;
        }

        public async Task<Error> ChangeScene(string scenePath, Direction dir = Direction.Left) {
            if (_active) return Error.Busy;
            _active = true;
            
            await FadeIn(dir);
            ulong start = Time.GetTicksMsec();

            Error error = GetTree().ChangeSceneToFile(scenePath);
            if (error != Error.Ok) {
                debug.Logger.Error($"unable to change to scene {scenePath}: {error}");
            }
            
            ulong elapsed = Time.GetTicksMsec() - start;
            ulong remaining = elapsed < MIN_DURATION ? MIN_DURATION - elapsed : 0;

            if (remaining > 0) {
                await Task.Delay((int) remaining);
            }
            
            await FadeOut(dir);
            _active = false;

            return error;
        }
    }
}
