using System.Collections.Generic;
using UnityEngine;

namespace TheLastArk.Battle
{
    public sealed class BattleSound : MonoBehaviour
    {
        public const string ResourceFolder = "Sound/Battle/";
        private const int SourcePoolSize = 4;
        private const float SubtlePitchVariance = 0.035f;
        private const float SubtleVolumeMinScale = 0.94f;

        private static readonly HashSet<string> VariedSoundIds = new HashSet<string>
        {
            "dice_pick",
            "dice_place",
            "dice_roll",
            "hit",
            "shield_block",
            "buff_apply",
            "debuff_apply",
            "magic_cast",
            "swing_light",
            "swing_medium",
            "swing_heavy"
        };

        private static BattleSound instance;
        private readonly Dictionary<string, int> lastFrames = new Dictionary<string, int>();
        private AudioSource[] sources;
        private int nextSourceIndex;

        public static void Play(string id)
        {
            if (!Application.isPlaying || BattleManager.Active == null) return;
            if (instance == null)
            {
                var soundObject = new GameObject("Battle Sound");
                instance = soundObject.AddComponent<BattleSound>();
                instance.sources = new AudioSource[SourcePoolSize];
                for (int i = 0; i < SourcePoolSize; i++)
                {
                    AudioSource s = soundObject.AddComponent<AudioSource>();
                    s.playOnAwake = false;
                    s.spatialBlend = 0f;
                    s.ignoreListenerVolume = true;
                    instance.sources[i] = s;
                }
            }
            instance.PlayClip(id);
        }

        private void PlayClip(string id)
        {
            if (lastFrames.TryGetValue(id, out int lastFrame) && lastFrame == Time.frameCount) return;
            AudioClip clip = TheLastArk.UI.SoundLibrary.Load(ResourceFolder + id);
            if (clip == null) return;
            float volume = TheLastArk.UI.SoundLibrary.SfxVolume;
            if (volume <= 0f) return;

            AudioSource source = sources[nextSourceIndex];
            nextSourceIndex = (nextSourceIndex + 1) % sources.Length;

            if (VariedSoundIds.Contains(id))
            {
                source.pitch = 1f + Random.Range(-SubtlePitchVariance, SubtlePitchVariance);
                volume *= Random.Range(SubtleVolumeMinScale, 1f);
            }
            else
            {
                source.pitch = 1f;
            }

            lastFrames[id] = Time.frameCount;
            source.PlayOneShot(clip, volume);
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }
    }
}
