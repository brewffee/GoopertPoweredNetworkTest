using Godot;

namespace gpnt.scripts {
    public partial class Settings: Node {
        public override void _UnhandledKeyInput(InputEvent @event) {
            if (!Input.IsActionJustPressed("fullscreen")) return;

            DisplayServer.WindowSetMode(
                DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen ? DisplayServer.WindowMode.Windowed : DisplayServer.WindowMode.Fullscreen
            );
            
            GetViewport().SetInputAsHandled();
        }
    }
}
