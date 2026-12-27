using System.Threading.Tasks;
using Godot;

namespace gpnt.scripts.menu {
    public partial class TransitionScreen: CanvasLayer {
        private const double FADE_TIME = 0.2;
        private const int MIN_DURATION = 320;
        
        [Export] private ColorRect _background;
        [Export] private bool _active;

        public override void _Ready() {
            _background.Visible = false;
            _background.Modulate = new Color(1, 1, 1, 0);
        }

        private async Task FadeIn() {
            _background.Visible = true;

            Tween tween = CreateTween();
            tween.TweenProperty(_background, "modulate:a", 1, FADE_TIME);

            await ToSignal(tween, Tween.SignalName.Finished);
        }
        
        private async Task FadeOut() {
            Tween tween = CreateTween();
            tween.TweenProperty(_background, "modulate:a", 0, FADE_TIME + 0.2);

            await ToSignal(tween, Tween.SignalName.Finished);
            
            _background.Visible = false;
        }

        public async Task<Error> ChangeScene(string scenePath) {
            if (_active) return Error.Busy;
            _active = true;
            
            await FadeIn();
            ulong start = Time.GetTicksMsec();

            Error error = GetTree().ChangeSceneToFile(scenePath);
            if (error != Error.Ok) {
                debug.Logger.Error($"unable to change to scene {scenePath}: {error}");
            }
            
            ulong elapsed = Time.GetTicksMsec() - start;
            ulong remaining = MIN_DURATION - elapsed;

            if (remaining > 0) {
                await Task.Delay((int) remaining);
            }
            
            await FadeOut();
            _active = false;

            return error;
        }
    }
}
