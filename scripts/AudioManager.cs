using System.Collections.Generic;
using System.Linq;
using Godot;

namespace gpnt.scripts {
    public partial class AudioManager: Node {
        private AudioStreamPlayer _musicPlayer;
        private AudioStreamPlayer _sfxPlayer;

        private string _selection;

        public override void _Ready() {
            _musicPlayer = new AudioStreamPlayer();
            _sfxPlayer = new AudioStreamPlayer();
            
            _musicPlayer.Bus = "music";
            _sfxPlayer.Bus = "sfx";
            _sfxPlayer.MaxPolyphony = 32;
            
            AddChild(_musicPlayer);
            AddChild(_sfxPlayer);
        }

        public void PlayMusic(AudioStream stream) {
            if (_musicPlayer.Stream == stream && _musicPlayer.Playing) return;

            _musicPlayer.Stream = stream;
            _musicPlayer.Play();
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
        
        public void PlaySound(string filename) {
            AudioStream stream = GD.Load<AudioStream>($"res://sound/{filename}.wav");
            if (stream == null) {
                debug.Logger.Error($"could not load sound {filename}.wav");
            }
            PlaySound(stream);
        }

        public void PlaySound(AudioStream stream) {
            _sfxPlayer.Stream = stream;
            _sfxPlayer.Play();
        }

        public void StopAllSounds() {
            _sfxPlayer.Stop();
        }
        
        public void PlayRandomSongFromSelection(string selection) {
            string path = $"res://sound/music/{selection}/";
            _selection = selection;
            
            string[] files = ResourceLoader.ListDirectory(path);
            List<string> songs = [.. from fileName in files where !fileName.EndsWith('/') select path + fileName];
            
            if (songs.Count == 0) {
                debug.Logger.Error($"{path} got nothing to play");
                return;
            }
            
            string selected = songs[GD.RandRange(0, songs.Count - 1)];
            PlayMusic(GD.Load<AudioStream>(selected));
        }
    }
}