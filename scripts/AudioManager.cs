using System.Collections.Generic;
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
            
            DirAccess dir = DirAccess.Open(path);
            if (dir == null) {
                debug.Logger.Error($"unable to play the tunes from {path}");
                return;
            }
            
            List<string> songs = [];
            
            dir.ListDirBegin();
            string fileName = dir.GetNext();

            while (fileName != "") {
                if (!dir.CurrentIsDir() && !fileName.EndsWith(".import")) songs.Add(path + fileName);
                fileName = dir.GetNext();
            }

            dir.ListDirEnd();

            if (songs.Count == 0) {
                debug.Logger.Error($"{path} got nothing to play");
                return;
            }

            string selectedSong = songs[GD.RandRange(0, songs.Count - 1)];
            PlayMusic(GD.Load<AudioStream>(selectedSong));
        }
    }
}