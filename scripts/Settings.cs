using Godot;

using static Godot.DisplayServer;
using static Godot.AudioServer;

namespace gpnt.scripts {
    public partial class Settings: Node {
        private int _volume = 50;

        public int Volume {
            get => _volume;
            set {
                _volume = Mathf.Clamp(value, 0, 100);
                SetBusVolumeDb(GetBusIndex("Master"), Mathf.LinearToDb(_volume / 100f));
            }
        }

        public override void _Ready() {
            Volume = _volume;
        }
        
        public override void _UnhandledKeyInput(InputEvent @event) {
            if (Input.IsActionJustPressed("fullscreen")) ToggleFullscreen();
        }

        private void ToggleFullscreen() {
            WindowSetMode(WindowGetMode() == WindowMode.Fullscreen ? WindowMode.Windowed : WindowMode.Fullscreen);

            GetViewport().SetInputAsHandled();
        }
    }
}
