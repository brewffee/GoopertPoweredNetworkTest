using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

using static Godot.AudioServer;

namespace gpnt.scripts {
    public partial class AudioManager: Node {
        private AudioStreamPlayer _musicPlayer;
        private readonly List<AudioStreamPlayer> _sfxPlayers = [];
        
        private Tween _unfocusedTween;

        public override void _Ready() {
            _musicPlayer = new AudioStreamPlayer { Bus = "music" };
            AddChild(_musicPlayer);

            for (int i = 0; i < 32; ++i) {
                AudioStreamPlayer sfxPlayer = new() { Bus = "sfx" }; 
                AddChild(sfxPlayer);
                _sfxPlayers.Add(sfxPlayer);
            }

            GetWindow().FocusExited += OnWindowFocusChanged;
            GetWindow().FocusEntered += OnWindowFocusChanged;
        }

        public void PlayMusic(AudioStream stream) {
            if (stream == null) {
                Gpnt.Logger.Error($"reveived a null stream, couldnt put that shit on");
                return;
            }
            
            _musicPlayer.Stream = stream;
            _musicPlayer.Play();
            Gpnt.Logger.Log($"now playing: {Path.GetFileNameWithoutExtension(stream.ResourcePath)}");
            Gpnt.NotifySong(Path.GetFileNameWithoutExtension(stream.ResourcePath));
        }
        
        public void PauseMusic(bool pause) {
            _musicPlayer.SetStreamPaused(pause);
        }

        public bool IsPlayingMusic() {
            return _musicPlayer.IsPlaying();
        }

        public void StopMusic() {
            _musicPlayer.Stop();
        }
        
        public AudioStreamPlayer PlaySound(string filename) {
            AudioStream stream = GD.Load<AudioStream>($"res://sound/{filename}.wav");
            if (stream == null) {
                Gpnt.Logger.Error($"could not load sound {filename}.wav");
                return null;
            }
            
            return PlaySound(stream);
        }

        public AudioStreamPlayer PlaySound(AudioStream stream) {
            if (stream == null) {
                Gpnt.Logger.Error($"reveived a null stream, cant play that shit");
                return null;
            }
            
            AudioStreamPlayer sfxPlayer = _sfxPlayers.FirstOrDefault(p => !p.IsPlaying());
            if (sfxPlayer == null) {
                Gpnt.Logger.Error("cant find someone willing to play that");
                return null;
            }
            
            sfxPlayer.Stream = stream;
            sfxPlayer.Play();

            return sfxPlayer;
        }

        public void StopSound(AudioStreamPlayer sfxPlayer) {
            sfxPlayer?.Stop();
        }

        public void StopAllSounds() {
            foreach (AudioStreamPlayer sfxPlayer in _sfxPlayers) {
                sfxPlayer.Stop();
            }
        }
        
        public void PlayRandomSongFromSelection(string selection) {
            string path = $"res://sound/music/{selection}/";
            
            string[] files = ResourceLoader.ListDirectory(path);
            List<string> songs = [.. from fileName in files where !fileName.EndsWith('/') select path + fileName];
            
            if (songs.Count == 0) {
                Gpnt.Logger.Error($"{path} got nothing to play");
                return;
            }
            
            if (songs.Count > 1 && _musicPlayer.Stream != null) {
                songs.Remove(_musicPlayer.Stream.ResourcePath);
            }

            string selected = songs[GD.RandRange(0, songs.Count - 1)];
            AudioStream stream = GD.Load<AudioStream>(selected);
            if (stream == null) {
                Gpnt.Logger.Error($"tried playing {selected} but couldnt load the stream");
                return;
            }
            
            PlayMusic(stream);
        }
        
        private void ReduceVolume(float mult) {
            _unfocusedTween?.Kill();

            float vol = Gpnt.Settings.MasterVolume / 100f * mult;
            float db = vol > 0 ? Mathf.LinearToDb(vol) : -80f;
            int master = GetBusIndex("Master");

            _unfocusedTween = CreateTween();
            _unfocusedTween.TweenMethod(Callable.From<float>(v => SetBusVolumeDb(master, v)), GetBusVolumeDb(master), db, 0.5f);
        }
        
        private async void OnWindowFocusChanged() {
            await Task.Delay(100);

            bool minimized = GetWindow().Mode == Window.ModeEnum.Minimized;
            bool unfocused = !GetWindow().HasFocus() || minimized;

            ReduceVolume(unfocused && Gpnt.Settings.ReduceUnfocusedVolume ? 0.3f : 1f);
        }
    }
}
