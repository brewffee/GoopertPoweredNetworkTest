using Godot;

using static Godot.DisplayServer;
using static Godot.AudioServer;

namespace gpnt.scripts {
    // todo: resolution, menu, unfocused audio prefs
    public partial class Settings: Node {
        private string _username;
        
        private int _masterVolume = 50;
        private int _musicVolume = 50;
        private int _sfxVolume = 50;

        private bool _fullscreen;
        
        private ConfigFile _config = new();
        private bool _loaded;

        public string Username {
            get => _username;
            set {
                _username = value.Trim();
                if (_username.Length > 32) _username = _username[..32];
                SaveSettings(false);
            }
        }

        public int MasterVolume {
            get => _masterVolume;
            set {
                _masterVolume = Mathf.Clamp(value, 0, 100);
                SetBusVolumeDb(GetBusIndex("Master"), Mathf.LinearToDb(_masterVolume / 100f));
            }
        }
        
        public int MusicVolume {
            get => _musicVolume;
            set {
                _musicVolume = Mathf.Clamp(value, 0, 100);
                SetBusVolumeDb(GetBusIndex("music"), Mathf.LinearToDb(_musicVolume / 100f));
            }
        }
        
        public int SfxVolume {
            get => _sfxVolume;
            set {
                _sfxVolume = Mathf.Clamp(value, 0, 100);
                SetBusVolumeDb(GetBusIndex("sfx"), Mathf.LinearToDb(_sfxVolume / 100f));
            }
        }
        
        public bool ReduceUnfocusedVolume { get; set; } = true;

        public bool Fullscreen {
            get => _fullscreen;
            set {
                _fullscreen = value;
                WindowSetMode(_fullscreen ? WindowMode.Fullscreen : WindowMode.Windowed);
                SaveSettings(false);
            }
        }
        
        public override void _Ready() {
            Error error = _config.Load("user://settings.cfg");
            Gpnt.Logger.Log($"reading settings from {ProjectSettings.GlobalizePath("user://settings.cfg")}");
            
            if (error == Error.Ok) {
                _username = (string) _config.GetValue("User", "Username", "");
                _masterVolume = (int) _config.GetValue("Audio", "MasterVolume", 50);
                _musicVolume = (int) _config.GetValue("Audio", "MusicVolume", 50);
                _sfxVolume = (int) _config.GetValue("Audio", "SfxVolume", 50);
                ReduceUnfocusedVolume = (bool) _config.GetValue("Audio", "ReduceUnfocusedVolume", false);
                _fullscreen = (bool) _config.GetValue("Graphics", "Fullscreen", false);
            }
            
            GetViewport().SizeChanged += OnVewportResized;
            OnVewportResized();
            
            _loaded = true;
            ApplySettings();
        }

        public override void _Process(double delta) {
            ProcessMode = ProcessModeEnum.Always;
        }

        public override void _UnhandledKeyInput(InputEvent _) {
            if (Input.IsActionJustPressed("fullscreen")) Fullscreen = !Fullscreen; 
            if (Input.IsActionJustPressed("purgeconfig")) DeleteConfig();
            if (Input.IsActionJustPressed("freeze")) Gpnt.Freeze();
        }
        
        private void ApplySettings() {
            Username = _username;
            MasterVolume = _masterVolume;
            MusicVolume = _musicVolume;
            SfxVolume = _sfxVolume;
            Fullscreen = _fullscreen;
        }
        
        public void SaveSettings(bool notify = true) {
            if (!_loaded) return;
            
            _config.SetValue("User", "Username", _username);
            _config.SetValue("Audio", "MasterVolume", _masterVolume);
            _config.SetValue("Audio", "MusicVolume", _musicVolume);
            _config.SetValue("Audio", "SfxVolume", _sfxVolume);
            _config.SetValue("Audio", "ReduceUnfocusedVolume", ReduceUnfocusedVolume);
            _config.SetValue("Graphics", "Fullscreen", _fullscreen);
            
            Error error = _config.Save("user://settings.cfg");
            if (error != Error.Ok) {
                Gpnt.Logger.Error($"cant save to settings for some reason: {error}");
                if (notify) Gpnt.Notify($"Couldn't save settings: {error}");
            } else  {
                Gpnt.Logger.Log($"saved new settings");
                if (notify) Gpnt.Notify("Settings have been saved");
            }
        }
        
        private static void DeleteConfig() {
            Gpnt.Logger.Log("forget everything you know");
            Gpnt.Notify("Deleting config file");
            Error error = DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath("user://settings.cfg"));
            if (error != Error.Ok) Gpnt.Logger.Error($"nevermind i'm super smart: {error}");
        }

        private void OnVewportResized() {
            RenderingServer.GlobalShaderParameterSet("viewport_size", GetTree().Root.Size);
        }
    }
}
