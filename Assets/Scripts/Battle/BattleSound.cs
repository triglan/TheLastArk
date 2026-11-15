using System.Collections.Generic;
using UnityEngine;

namespace TheLastArk.Battle
{
    public sealed class BattleSound : MonoBehaviour
    {
        private static BattleSound instance;
        private readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        private readonly Dictionary<string, int> lastFrames = new Dictionary<string, int>();
        private AudioSource source;

        public static void Play(string id)
        {
            if (!Application.isPlaying || BattleManager.Active == null) return;
            if (instance == null)
            {
                var soundObject = new GameObject("Battle Sound");
                instance = soundObject.AddComponent<BattleSound>();
                instance.source = soundObject.AddComponent<AudioSource>();
                instance.source.playOnAwake = false;
                instance.source.spatialBlend = 0f;
                instance.source.ignoreListenerVolume = true;
            }
            instance.PlayClip(id);
        }

        private void PlayClip(string id)
        {
            if (lastFrames.TryGetValue(id, out int lastFrame) && lastFrame == Time.frameCount) return;
            if (!clips.TryGetValue(id, out AudioClip clip))
            {
                clip = Resources.Load<AudioClip>("Sound/Battle/" + id);
                clips[id] = clip;
            }
            if (clip == null) return;
            float volume = Mathf.Clamp01(PlayerPrefs.GetFloat("Setting.MasterVolume", 1f))
                * Mathf.Clamp01(PlayerPrefs.GetFloat("Setting.SFXVolume", 1f));
            if (volume <= 0f) return;
            lastFrames[id] = Time.frameCount;
            source.PlayOneShot(clip, volume);
        }
    }
}
