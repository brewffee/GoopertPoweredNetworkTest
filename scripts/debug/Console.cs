using System;
using Godot;

namespace gpnt.scripts.debug {
    public partial class Console: CanvasLayer {
        [Export] private ScrollContainer _scrollContainer;
        [Export] private RichTextLabel _output;
        
        public static Console Instance { get; private set; }
        
        public override void _Ready() {
            Instance = this;
            Visible = false;
        }
        
        public override void _Input(InputEvent @event) {
            if (!Input.IsActionJustPressed("show_console")) return;

            Visible = !Visible;
            GetViewport().SetInputAsHandled();
        }

        public override void _ExitTree() {
            if (Instance == this) Instance = null;
        }

        public void Write(string message) {
            _output.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}\n");
            CallDeferred(MethodName.ScrollToBottom);
        }

        private async void ScrollToBottom() {
            try {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                _scrollContainer.ScrollVertical = (int) _scrollContainer.GetVScrollBar().MaxValue;
            } catch (Exception e) {
                GD.PrintErr("something went wrong somehow", e);
            }
        }
    }
}
