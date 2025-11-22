using AdminToys;
using LabApi.Features.Wrappers;
using Mirror;
using NVorbis;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using VoiceChat.Networking;
using SpeakerToy = AdminToys.SpeakerToy;

namespace SimpleMusicAPI.AudioPlayer
{
    public class Speaker:MonoBehaviour
    {
        public Speaker(SpeakerToy speakerToy)
        {
            this.Base = speakerToy;
        }
        public static Speaker Create(string Name ="")
        {
            GameObject speakerObject = UnityEngine.Object.Instantiate(NetworkManager.singleton.spawnPrefabs.Find(p => p.GetComponent<SpeakerToy>() != null));
            SpeakerToy speakerToy = speakerObject.GetComponent<SpeakerToy>();

            if (speakerToy == null)
            {
                UnityEngine.Object.Destroy(speakerObject);
                return null;
            }
            NetworkServer.Spawn(speakerObject);
            speakerObject.name = Name;
            Speaker speaker = speakerObject.AddComponent<Speaker>();

            return speaker;
        }
        public SpeakerToy Base;
        public float Volume
        {
            get
            {
                return this.Base.NetworkVolume;
            }
            set
            {
                this.Base.NetworkVolume = value;
            }
        }

        public bool IsSpatial
        {
            get
            {
                return this.Base.NetworkIsSpatial;
            }
            set
            {
                this.Base.NetworkIsSpatial = value;
            }
        }

        public string Name
        {
            get => Base.name; 
            set => Base.name = value;
        }
        public byte ControllerId
        {
            get => Base.ControllerId;
            set => Base.GeneratedSyncVarSetter(value, ref Base.ControllerId, 32uL, OnControllerIdChanged);
        }
        public float MinDistance
        {
            get { return Base.MinDistance; }
            set => Base.MinDistance = value;
        }
        public float MaxDistance
        {
            get => Base.MaxDistance; 
            set => Base.MaxDistance = value;
        }
        private void OnControllerIdChanged(byte _, byte id)
        {
            Base.Playback.ControllerId = id;
        }
        public void Play(AudioMessage message)
        {
            foreach (Player player in Player.List)
            {
                if (player.Connection != null)
                {
                    player.Connection.Send(message);
                }
            }
        }

        public void Play(byte[] samples, int? length = null)
        {
            Play(new AudioMessage(this.ControllerId, samples, length ?? samples.Length));
        }

        public void Play(string filePath)
        {
            if (!System.IO.File.Exists(filePath))
            {
                Debug.LogError($"Audio file not found: {filePath}");
                return;
            }

            AudioMessage audioMessage = ConvertOggToAudioMessage(filePath, ControllerId);
            this.Play(audioMessage);
        }

        public void Stop()
        {
            AudioMessage stopMessage = new AudioMessage(this.ControllerId, new byte[0], 0);
            Play(stopMessage);
        }
        public static AudioMessage ConvertOggToAudioMessage(string filePath, byte controllerId)
        {
            if (!File.Exists(filePath))
            {
                throw new FileNotFoundException("OGG file not found: " + filePath);
            }

            if (Path.GetExtension(filePath).ToLower() != ".ogg")
            {
                throw new System.ArgumentException("Only .ogg format is supported");
            }

            using (var vorbisReader = new VorbisReader(filePath))
            {
                if (vorbisReader.SampleRate != 48000)
                {
                    throw new InvalidDataException("Only 48000Hz sample rate is supported, current: " + vorbisReader.SampleRate + "Hz");
                }

                if (vorbisReader.Channels != 1)
                {
                    throw new InvalidDataException("Only mono channel is supported, current channels: " + vorbisReader.Channels);
                }

                float[] audioSamples = ReadAllSamples(vorbisReader);
                byte[] audioData = FloatArrayToByteArray(audioSamples);

                AudioMessage audioMessage = new AudioMessage(controllerId, audioData, audioData.Length);

                return audioMessage;
            }
        }
        public static float[] ReadAllSamples(VorbisReader reader)
        {
            int totalSamples = (int)(reader.TotalSamples * reader.Channels);
            float[] samples = new float[totalSamples];

            int samplesRead = 0;
            float[] buffer = new float[4096];

            while (true)
            {
                int read = reader.ReadSamples(buffer, 0, buffer.Length);
                if (read == 0) break;

                System.Array.Copy(buffer, 0, samples, samplesRead, read);
                samplesRead += read;
            }

            if (samplesRead < totalSamples)
            {
                System.Array.Resize(ref samples, samplesRead);
            }

            return samples;
        }

        public static byte[] FloatArrayToByteArray(float[] floatArray)
        {
            byte[] byteArray = new byte[floatArray.Length * sizeof(float)];
            System.Buffer.BlockCopy(floatArray, 0, byteArray, 0, byteArray.Length);
            return byteArray;
        }
        public void Destroy()
        {
            if (Base != null && Base.gameObject != null)
            {
                NetworkServer.Destroy(Base.gameObject);
            }
        }
    }
}
