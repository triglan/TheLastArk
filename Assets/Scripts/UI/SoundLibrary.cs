using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace TheLastArk.UI
{
    /// <summary>
    /// 효과음 클립을 Resources 경로로 불러옵니다. 사운드 테스트룸에서 적용한 후보는 실행 중 바로 들리도록 메모리에서 대신 돌려줍니다.
    /// 끄기는 Assets/Resources/Sound/muted.txt 에 저장됩니다.
    /// </summary>
    public static class SoundLibrary
    {
        public const string MasterVolumeKey = "Setting.MasterVolume";
        public const string SfxVolumeKey = "Setting.SFXVolume";
        private const string LegacyMuteKeyPrefix = "SoundTest.Mute.";
        private const string MuteListResource = "Sound/muted";  // Assets/Resources/Sound/muted.txt, 한 줄에 경로 하나

        private static readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();
        private static readonly Dictionary<string, AudioClip> overrides = new Dictionary<string, AudioClip>();
        private static HashSet<string> muted;

        /// <summary>전체 음량 × 효과음 음량.</summary>
        public static float SfxVolume => Mathf.Clamp01(PlayerPrefs.GetFloat(MasterVolumeKey, 1f))
            * Mathf.Clamp01(PlayerPrefs.GetFloat(SfxVolumeKey, 1f));

        public static AudioClip Load(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            if (IsMuted(resourcePath)) return null;
            if (overrides.TryGetValue(resourcePath, out AudioClip chosen)) return chosen;
            if (!cache.TryGetValue(resourcePath, out AudioClip clip))
            {
                clip = Resources.Load<AudioClip>(resourcePath);
                cache[resourcePath] = clip;
            }
            return clip;
        }

        /// <summary>테스트룸 전용: 실행 중 이 경로의 소리를 바로 바꿔 들려줍니다. 파일 교체는 테스트룸이 합니다.</summary>
        public static void SetOverride(string resourcePath, AudioClip clip)
        {
            if (clip == null) overrides.Remove(resourcePath);
            else overrides[resourcePath] = clip;
        }

        public static AudioClip GetOverride(string resourcePath)
            => overrides.TryGetValue(resourcePath, out AudioClip clip) ? clip : null;

        /// <summary>꺼진 소리 목록. Assets/Resources/Sound/muted.txt 에 저장돼 프로젝트 전체(빌드 포함)에 적용됩니다.</summary>
        private static HashSet<string> Muted
        {
            get
            {
                if (muted != null) return muted;
                muted = new HashSet<string>();
                TextAsset list = Resources.Load<TextAsset>(MuteListResource);
                if (list != null)
                    foreach (string line in list.text.Split('\n'))
                    {
                        string path = line.Trim();
                        if (path.Length > 0) muted.Add(path);
                    }
                return muted;
            }
        }

        public static bool IsMuted(string resourcePath)
        {
#if UNITY_EDITOR
            // 예전에 PC(PlayerPrefs)에만 저장했던 끄기를 프로젝트 파일로 옮깁니다.
            if (PlayerPrefs.GetInt(LegacyMuteKeyPrefix + resourcePath, 0) == 1)
            {
                PlayerPrefs.DeleteKey(LegacyMuteKeyPrefix + resourcePath);
                SetMuted(resourcePath, true);
            }
#endif
            return Muted.Contains(resourcePath);
        }

        public static void SetMuted(string resourcePath, bool value)
        {
            bool changed = value ? Muted.Add(resourcePath) : Muted.Remove(resourcePath);
            if (!changed) return;
#if UNITY_EDITOR
            var lines = new List<string>(Muted);
            lines.Sort(string.CompareOrdinal);
            string file = System.IO.Path.Combine(Application.dataPath, "Resources", "Sound", "muted.txt");
            System.IO.File.WriteAllText(file, lines.Count > 0 ? string.Join("\n", lines) + "\n" : string.Empty);
#endif
        }
    }
}
