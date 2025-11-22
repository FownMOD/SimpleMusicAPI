using MEC;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace SimpleMusicAPI.AudioPlayer
{
    public class AudioBase : MonoBehaviour
    {
        public static Dictionary<string, AudioBase> BaseByName = new Dictionary<string, AudioBase>();
        public static Dictionary<AudioBase, Speaker> SpeakerByAudioBase = new Dictionary<AudioBase, Speaker>();
        public static event Action<AudioBase> OnAudioBaseCreated;
        public static event Action<AudioBase> OnAudioBaseDestroy;
        public static event Action<AudioBase> OnAudioStartPlay;
        public static event Action<AudioBase> OnAudioStopPlay;
        public static event Action<AudioBase> OnAudioPlayFinished;

        private CoroutineHandle _playbackMonitorHandle;
        private string _currentFilePath;

        public string Name
        {
            get => this.gameObject.name;
            set => this.gameObject.name = value;
        }

        public Speaker MainSpeaker;
        public bool IsPlaying { get; set; } = false;
        public bool IsLoop { get; set; } = false;
        public float AudioLength { get; private set; }
        public static AudioBase Get(string name)
        {
            return BaseByName[name];
        }
        public static bool TryGet(string name, out AudioBase result)
        {
            AudioBase audioBase = Get(name);
            if (audioBase == null)
            {
                result = null;
                return false;
            }
            result = audioBase;
            return true;
        }
        public void Stop(bool Destroy = false)
        {
            if (IsPlaying)
            {
                IsPlaying = false;
                StopPlaybackMonitor();
                MainSpeaker.Stop();
                OnAudioStopPlay.Invoke(this);
                if (Destroy)
                {
                    this.Destroy(Destroy);
                }
            }
        }

        public void Play(string FilePath, bool Loop = false)
        {
            if (MainSpeaker != null)
            {
                if (IsPlaying)
                {
                    GameCore.Console.AddLog($"[ERROR]{Name}播放器正在播放音频无法使用", Color.red);
                    return;
                }

                StopPlaybackMonitor();

                MainSpeaker.Play(FilePath);
                IsPlaying = true;
                OnAudioStartPlay.Invoke(this);
                IsLoop = Loop;
                _currentFilePath = FilePath;

                AudioLength = GetAudioLength(FilePath);
                if (AudioLength > 0)
                {
                    _playbackMonitorHandle = Timing.CallDelayed(AudioLength, HandlePlaybackFinished);
                }
            }
            else
            {
                GameCore.Console.AddLog($"[ERROR]{Name}播放器未绑定Speaker无法播放音频", Color.red);
            }
        }

        private void HandlePlaybackFinished()
        {
            if (!IsPlaying) return;

            IsPlaying = false;

            OnAudioPlayFinished?.Invoke(this);

            if (IsLoop)
            {
                Play(_currentFilePath, true);
            }
        }

        private void StopPlaybackMonitor()
        {
            if (_playbackMonitorHandle.IsRunning)
            {
                Timing.KillCoroutines(_playbackMonitorHandle);
            }
        }

        private float GetAudioLength(string filePath)
        {
            if (File.Exists(filePath) && Path.GetExtension(filePath).ToLower() == ".ogg")
            {
                using (var vorbisReader = new NVorbis.VorbisReader(filePath))
                {
                    return (float)vorbisReader.TotalSamples / 48000f;
                }
            }

            return 0f;
        }

        public static AudioBase Create(string Name = "", bool CreateAndAddSpeaker = true)
        {
            GameObject gameObject = new GameObject(Name);
            AudioBase audioBase = gameObject.AddComponent<AudioBase>();

            if (!string.IsNullOrEmpty(Name))
            {
                BaseByName.Add(Name, audioBase);
            }

            audioBase.Name = Name;
            if (CreateAndAddSpeaker)
            {
                Speaker speaker = Speaker.Create(Name);
                SpeakerByAudioBase.Add(audioBase, speaker);
                audioBase.MainSpeaker = speaker;
            }
            OnAudioBaseCreated?.Invoke(audioBase);
            return audioBase;
        }

        public void Destroy(bool DestroySpeaker = true)
        {
            StopPlaybackMonitor();

            if (BaseByName.ContainsValue(this))
            {
                var key = BaseByName.FirstOrDefault(x => x.Value == this).Key;
                if (key != null)
                {
                    BaseByName.Remove(key);
                }
            }

            if (SpeakerByAudioBase.ContainsKey(this))
            {
                if (DestroySpeaker)
                {
                    SpeakerByAudioBase[this].Destroy();
                }
                SpeakerByAudioBase.Remove(this);
            }

            OnAudioBaseDestroy?.Invoke(this);
            GameObject.Destroy(gameObject);
        }

        private void OnDestroy()
        {
            StopPlaybackMonitor();
        }
    }
}
