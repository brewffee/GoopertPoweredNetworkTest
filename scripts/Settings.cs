using Godot;

using static Godot.DisplayServer;

namespace gpnt.scripts {
    public partial class Settings: Node {
        public override void _UnhandledKeyInput(InputEvent @event) {
            if (Input.IsActionJustPressed("fullscreen")) ToggleFullscreen();
        }

        private void ToggleFullscreen() {
            WindowSetMode(WindowGetMode() == WindowMode.Fullscreen ? WindowMode.Windowed : WindowMode.Fullscreen);

            GetViewport().SetInputAsHandled();
        }
    }
}
