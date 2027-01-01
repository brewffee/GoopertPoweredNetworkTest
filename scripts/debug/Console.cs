using System;
using Godot;

namespace gpnt.scripts.debug {
    public partial class Console: CanvasLayer {
        [Export] private ScrollContainer _scrollContainer;
        [Export] private RichTextLabel _output;
        [Export] private Button _closeButton;
        
        #if DEBUG
        private TabContainer _debugger;
        private Func<string> _inspector;
        private Label _inspectorOutput;
        #endif
        
        public static Console Instance { get; private set; }
        
        public override void _Ready() {
            Instance = this;
            Visible = false;
            
            foreach (Logger.LogEntry entry in Gpnt.Logger.Queue) {
                Write(entry.Type, entry.Message, entry.SubType);
            }
            
            Gpnt.Logger.Queue.Clear();

            _scrollContainer.Resized += OnScrollContainerResized;
            _closeButton.Pressed += ToggleConsoleVisibility;
            
            #if DEBUG
            _debugger = GetNode<TabContainer>("Control/Control/VSplitContainer/TabContainer");
            _debugger.Visible = true;
            CreateDebugTabs();
            #endif
        }
        
        public override void _Input(InputEvent @event) {
            if (!Input.IsActionJustPressed("show_console")) return;

            ToggleConsoleVisibility();
        }
        
        public override void _ExitTree() {
            if (Instance == this) Instance = null;
        }

        #if DEBUG   // todo: too complex, move inspector to a scene
        private void CreateDebugTabs() {
            VBoxContainer template = _debugger.GetNode<VBoxContainer>("template");
            //CreateDebugTab(template, "Gpnt");
            CreateDebugTab(template, "AudioManager");
            CreateDebugTab(template, "MultiplayerManager");
            CreateDebugTab(template, "PlayerManager");
            CreateDebugTab(template, "LobbyManager");
            CreateDebugTab(template, "GameManager");
            CreateDebugTab(template, "Settings");
            CreateDebugTab(template, "Cursor");

            _debugger.TabChanged += _ => StopInspection();
        }

        private VBoxContainer CreateDebugTab(VBoxContainer template, string name) {
            VBoxContainer tab = (VBoxContainer) template.Duplicate();
            tab.Name = name;
            tab.Visible = true;
            
            Label output = tab.GetNode<Label>("ScrollContainer/output");
            Button start =  tab.GetNode<Button>("HBoxContainer/Button");
            Button stop = tab.GetNode<Button>("HBoxContainer/Button2");
            start.Pressed += () => StartInspection(name, output);
            stop.Pressed += StopInspection;
            
            _debugger.AddChild(tab);
            return tab;
        }

        private void StartInspection(string name, Label output) {
            switch (name) {
                case "AudioManager": _inspector = () => Gpnt.AudioManager._Inspect(); break;
                case "MultiplayerManager": _inspector = () => Gpnt.MultiplayerManager._Inspect(); break;
                case "PlayerManager": _inspector = () => Gpnt.PlayerManager._Inspect(); break;
                case "LobbyManager": _inspector = () => Gpnt.LobbyManager._Inspect(); break;
                case "GameManager": _inspector = () => Gpnt.GameManager._Inspect(); break;
                case "Settings": _inspector = () => Gpnt.Settings._Inspect(); break;
                case "Cursor": _inspector = () => Gpnt.Cursor._Inspect(); break;
                default: return;
            }
            
            _inspectorOutput = output;
            SetProcess(true);

            if (_inspector != null && _inspectorOutput != null) _inspectorOutput.Text = _inspector();
        }

        private void StopInspection() {
            _inspector = null;
            _inspectorOutput = null;
            SetProcess(false);
        }

        public override void _Process(double delta) {
            if (_inspector != null && _inspectorOutput != null) _inspectorOutput.Text = _inspector();
        }
        #endif  
        
        private void ToggleConsoleVisibility() {
            Visible = !Visible;
            GetViewport().SetInputAsHandled();
            CallDeferred(MethodName.ScrollToBottom);
        }
        
        public string Write(Logger.LogType type, string message, Logger.LogType? subType = null) {
            (string name, Color color) = Logger.GetLogStyle(type);
            
            string now = $"[{DateTime.Now:HH:mm:ss}] ";
            string formatted = $"[color=gray]{now}[/color]";
            string raw = now;
            formatted += $"[b][color={color.ToHtml()}][{name}][/color][/b]";
            raw += $"[{name}]";
            
            if (subType.HasValue) {
                (string subName, Color subColor) = Logger.GetLogStyle(subType.Value);
                formatted += $" [b][color={subColor.ToHtml()}][{subName}][/color][/b]";
                raw += $" [{subName}]";
            }
            
            formatted += $": {message}\n";
            raw += $": {message}";
            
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
