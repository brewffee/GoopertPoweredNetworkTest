using System;
using Godot;

namespace gpnt.scripts.debug {
    public partial class Console: CanvasLayer {
        [Export] private ScrollContainer _scrollContainer;
        [Export] private RichTextLabel _output;
        [Export] private Button _closeButton;
        
        public static Console Instance { get; private set; }
        
        public override void _Ready() {
            Instance = this;
            Visible = false;

            _scrollContainer.Resized += OnScrollContainerResized;
            _closeButton.Pressed += ToggleConsoleVisibility;
        }
        
        public override void _Input(InputEvent @event) {
            if (!Input.IsActionJustPressed("show_console")) return;

            ToggleConsoleVisibility();
        }
        
        public override void _ExitTree() {
            if (Instance == this) Instance = null;
        }

        private void ToggleConsoleVisibility() {
            Visible = !Visible;
            GetViewport().SetInputAsHandled();
            CallDeferred(MethodName.ScrollToBottom);
        }
        
        public string Write(string type, string message, Color color) {
            string now = $"[{DateTime.Now:HH:mm:ss}] ";
            string formatted = $"[color=gray]{now}[/color][b][color={color.ToHtml()}][{type}][/color][/b]: {message}\n";
            string raw = now + $"[{type}]: {message}";
            
            _output.AppendText(formatted);
            if (Visible) CallDeferred(MethodName.ScrollToBottom);
            return raw;
        }

        private async void ScrollToBottom() {
            try {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                _scrollContainer.ScrollVertical = (int) _scrollContainer.GetVScrollBar().MaxValue;
            } catch (Exception e) {
                GD.PrintErr("something went wrong somehow", e);
            }
        }
        
        private void OnScrollContainerResized() {
            CallDeferred(MethodName.ScrollToBottom);
        }
    }
}
