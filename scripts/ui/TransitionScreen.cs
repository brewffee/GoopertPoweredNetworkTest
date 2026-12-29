using System;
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
        [Export] private Control _filter;

        public override void _Ready() {
            _filter.Visible = true;
            _background.Visible = false;
            _background.Modulate = Colors.Transparent;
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
            _filter.Visible = false;
            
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

        public async Task<Error> ChangeScene(string scenePath, Action onFinish = null, Direction dir = Direction.Left) {
            Gpnt.Logger.Log($"going from {GetTree().CurrentScene.SceneFilePath} to {scenePath}");

            if (scenePath == GetTree().CurrentScene.SceneFilePath) {
                Gpnt.Logger.Log($"already there bucko");
                return Error.AlreadyInUse;
            }
            
            await FadeIn(dir);
            ulong start = Time.GetTicksMsec();

            Error error = GetTree().ChangeSceneToFile(scenePath);
            if (error != Error.Ok) {
                Gpnt.Logger.Error($"unable to change to scene {scenePath}: {error}");
            }
            
            ulong elapsed = Time.GetTicksMsec() - start;
            ulong remaining = elapsed < MIN_DURATION ? MIN_DURATION - elapsed : 0;

            if (remaining > 0) {
                await Task.Delay((int) remaining);
            }

            onFinish?.Invoke();
            await FadeOut(dir);

            return error;
        }
    }
}
