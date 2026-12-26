using Godot;

using static Godot.DisplayServer;
using static Godot.AudioServer;

namespace gpnt.scripts {
    public partial class Settings: Node {
        private int _volume = 50;
        private bool _fullscreen;
        
        private ConfigFile _config = new();
        private bool _loaded;

        public int Volume {
            get => _volume;
            set {
                _volume = Mathf.Clamp(value, 0, 100);
                SetBusVolumeDb(GetBusIndex("Master"), Mathf.LinearToDb(_volume / 100f));
                SaveSettings(); // todo: manually require saving for shit like this
            }
        }
        
        public bool Fullscreen {
            get => _fullscreen;
            set {
                _fullscreen = value;
                WindowSetMode(_fullscreen ? WindowMode.Fullscreen : WindowMode.Windowed);
                SaveSettings();
            }
        }
        
        public override void _Ready() {
            Error error = _config.Load("user://settings.cfg");
            debug.Logger.Log($"reading settings from {ProjectSettings.GlobalizePath("user://settings.cfg")}");
            
            if (error == Error.Ok) {
                _volume = (int) _config.GetValue("Audio", "Volume", 50);
                _fullscreen = (bool) _config.GetValue("Graphics", "Fullscreen", false);
            }
            
            _loaded = true;
            ApplySettings();
        }
        
        private void ApplySettings() {
            Volume = _volume;
            Fullscreen = _fullscreen;
        }
        
        private void SaveSettings() {
            if (!_loaded) return;
            
            _config.SetValue("Audio", "Volume", _volume);
            _config.SetValue("Graphics", "Fullscreen", _fullscreen);
            
            Error error = _config.Save("user://settings.cfg");
            if (error != Error.Ok) debug.Logger.Error($"cant save to settings for some reason: {error}");
        }
        
        private static void DeleteConfig() {
            debug.Logger.Log("forget everything you know");
            Error error = DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath("user://settings.cfg"));
            if (error != Error.Ok) debug.Logger.Error($"nevermind i'm super smart: {error}");
        }
        
        public override void _UnhandledKeyInput(InputEvent _) {
            if (Input.IsActionJustPressed("fullscreen")) Fullscreen = !Fullscreen;
            if (Input.IsActionJustPressed("purgeconfig")) DeleteConfig();
        }
    }
}
