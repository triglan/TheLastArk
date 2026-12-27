using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TheLastArk.UI
{
    /// <summary>
    /// 배경음 재생기. Resources/Sound/BGM 의 곡을 이름순으로 불러와,
    /// 장면별 자동 전환(메인 메뉴·마을·탐험·일반 전투·보스 전투) 또는 설정에서 고른 한 곡을 부드럽게 크로스페이드하며 반복 재생합니다.
    /// </summary>
    public sealed class BgmPlayer : MonoBehaviour
    {
        private const string ResourceFolder = "Sound/BGM";
        private const string TrackKey = "Setting.BGMTrack";
        private const string AutoSwitchKey = "Setting.BGMAutoSwitch";
        private const string MasterVolumeKey = "Setting.MasterVolume";
        private const string BgmVolumeKey = "Setting.BGMVolume";
        private const float CrossfadeSeconds = 0.85f;
        private const float MuffleFadeSeconds = 0.85f;
        private const float ClearCutoffHz = 22000f;
        private const float MuffledCutoffHz = 850f;
        private const float MuffledVolumeScale = 0.55f;

        private const string TrackExploration = "01_Rails_In_Fog";
        private const string TrackBattle = "02_Iron_Pulse";
        private const string TrackMainMenu = "03_Last_Departure";
        private const string TrackVillage = "04_Carriage_Lights";
        private const string TrackBoss = "05_The_Last_Grade";

        private static BgmPlayer instance;
        private AudioSource activeSource;
        private AudioSource fadeOutSource;
        private AudioLowPassFilter activeFilter;
        private AudioLowPassFilter fadeOutFilter;
        private AudioClip[] tracks = Array.Empty<AudioClip>();
        private string[] trackNames = Array.Empty<string>();
        private int activeIndex = -1;
        private float activeBlend = 1f;
        private float fadeOutBlend;
        private float muffleAmount;
        private Coroutine crossfadeRoutine;
        private Coroutine muffleRoutine;
        private bool previewing;

        public static string[] TrackNames => EnsureInstance() != null ? instance.trackNames : Array.Empty<string>();

        public static bool AutoSwitch
        {
            get => PlayerPrefs.GetInt(AutoSwitchKey, 1) != 0;
            set
            {
                PlayerPrefs.SetInt(AutoSwitchKey, value ? 1 : 0);
                var player = EnsureInstance();
                if (player != null)
                {
                    player.previewing = false;
                    if (value) player.PlayForScene(SceneManager.GetActiveScene().name);
                    else
                    {
                        player.SetMuffled(false);
                        player.PlayTrackIndex(CurrentIndex);
                    }
                }
            }
        }

        public static int CurrentIndex
        {
            get
            {
                var player = EnsureInstance();
                if (player == null || player.tracks.Length == 0) return 0;
                if (player.activeIndex >= 0 && player.activeIndex < player.tracks.Length)
                    return player.activeIndex;
                return Mathf.Clamp(PlayerPrefs.GetInt(TrackKey, 0), 0, player.tracks.Length - 1);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot() => EnsureInstance();

        /// <summary>곡을 수동으로 바꾸고 저장합니다. 수동 선택 시 장면별 자동 전환을 끕니다.</summary>
        public static void Select(int index)
        {
            var player = EnsureInstance();
            if (player == null || player.tracks.Length == 0) return;
            int clamped = Mathf.Clamp(index, 0, player.tracks.Length - 1);
            player.previewing = false;
            PlayerPrefs.SetInt(AutoSwitchKey, 0);
            PlayerPrefs.SetInt(TrackKey, clamped);
            player.SetMuffled(false);
            player.PlayTrackIndex(clamped);
        }

        /// <summary>Resources/Sound/BGM 곡 목록을 다시 불러옵니다(개발/테스트용).</summary>
        public static void ReloadTracks(bool replay = true)
        {
            var player = EnsureInstance();
            if (player == null) return;
            player.LoadTracks();
            if (!replay) return;
            if (AutoSwitch) player.PlayForScene(SceneManager.GetActiveScene().name);
            else player.PlayTrackIndex(CurrentIndex);
        }

        /// <summary>파일 교체 전 재생 중인 배경음과 미리듣기를 멈춰 파일 잠금을 해제합니다(개발/테스트용).</summary>
        public static void StopForReload()
        {
            if (instance == null) return;
            instance.previewing = false;
            instance.StopAll();
        }

        /// <summary>전체 음량 × 배경음 음량.</summary>
        public static float Volume => TargetVolume;

        /// <summary>지금 재생 중인 곡. 없으면 null.</summary>
        public static AudioClip PlayingClip => instance != null && instance.activeSource.isPlaying ? instance.activeSource.clip : null;

        /// <summary>지금 재생 중인 곡의 위치(초).</summary>
        public static float PlayingTime
        {
            get => PlayingClip != null ? instance.activeSource.time : 0f;
            set
            {
                AudioClip clip = PlayingClip;
                if (clip != null) instance.activeSource.time = Mathf.Clamp(value, 0f, Mathf.Max(0f, clip.length - 0.1f));
            }
        }

        /// <summary>테스트룸 전용: 저장된 설정을 바꾸지 않고 곡을 반복 재생합니다. StopPreview 전까지 장면이 바뀌어도 유지됩니다.</summary>
        public static void Preview(AudioClip clip)
        {
            if (clip == null) return;
            var player = EnsureInstance();
            if (player == null) return;
            player.previewing = true;
            player.SetMuffled(false, immediate: true);
            player.PlayClip(clip);
        }

        /// <summary>미리듣기를 끝내고 원래 게임 배경음으로 돌아갑니다.</summary>
        public static void StopPreview()
        {
            if (instance == null || !instance.previewing) return;
            instance.previewing = false;
            if (instance.tracks.Length == 0) instance.StopAll();
            else if (AutoSwitch) instance.PlayForScene(SceneManager.GetActiveScene().name);
            else
            {
                instance.SetMuffled(false);
                instance.PlayTrackIndex(CurrentIndex);
            }
        }

        /// <summary>전체 음량·배경음 음량 설정을 다시 적용합니다.</summary>
        public static void RefreshVolume()
        {
            if (instance != null) instance.ApplyVolumes();
        }

        private static BgmPlayer EnsureInstance()
        {
            if (instance != null) return instance;
            if (!Application.isPlaying) return null;

            var root = new GameObject("BGM Player");
            DontDestroyOnLoad(root);
            instance = root.AddComponent<BgmPlayer>();
            instance.activeSource = CreateBgmSource(root, "Source A", out instance.activeFilter);
            instance.fadeOutSource = CreateBgmSource(root, "Source B", out instance.fadeOutFilter);
            instance.LoadTracks();

            SceneManager.sceneLoaded += instance.OnSceneLoaded;
            if (AutoSwitch) instance.PlayForScene(SceneManager.GetActiveScene().name, immediateMuffle: true);
            else
            {
                instance.SetMuffled(false, immediate: true);
                instance.PlayTrackIndex(Mathf.Clamp(PlayerPrefs.GetInt(TrackKey, 0), 0, Mathf.Max(0, instance.tracks.Length - 1)));
            }
            return instance;
        }

        private static AudioSource CreateBgmSource(GameObject root, string childName, out AudioLowPassFilter filter)
        {
            var child = new GameObject(childName);
            child.transform.SetParent(root.transform, false);
            var src = child.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = true;
            src.spatialBlend = 0f;
            // 전체 음량은 효과음(BattleSound)과 같은 방식으로 직접 곱합니다.
            src.ignoreListenerVolume = true;
            filter = child.AddComponent<AudioLowPassFilter>();
            filter.cutoffFrequency = ClearCutoffHz;
            filter.lowpassResonanceQ = 1f;
            filter.enabled = false;
            return src;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!AutoSwitch) return;
            PlayForScene(scene.name);
        }

        private void LoadTracks()
        {
            tracks = Resources.LoadAll<AudioClip>(ResourceFolder);
            Array.Sort(tracks, (a, b) => string.CompareOrdinal(a.name, b.name));
            trackNames = new string[tracks.Length];
            for (int i = 0; i < tracks.Length; i++) trackNames[i] = DisplayName(tracks[i].name);
        }

        // "01_Voyage" → "Voyage": 파일 이름 앞의 정렬용 번호를 표시에서 뺍니다.
        private static string DisplayName(string clipName)
        {
            int underscore = clipName.IndexOf('_');
            bool numbered = underscore > 0 && int.TryParse(clipName.Substring(0, underscore), out _);
            return numbered ? clipName.Substring(underscore + 1).Replace('_', ' ') : clipName;
        }

        private void PlayForScene(string sceneName, bool immediateMuffle = false)
        {
            if (tracks.Length == 0) return;

            int resolved = ResolveTrackIndexForScene(sceneName);
            if (resolved < 0) resolved = 0;

            bool shouldMuffle = !previewing
                && IsExplorationScene(sceneName)
                && FindFirstExisting(TrackExploration) < 0;
            SetMuffled(shouldMuffle, immediateMuffle);
            PlayTrackIndex(resolved);
        }

        private static bool IsExplorationScene(string sceneName)
        {
            return string.Equals(sceneName, "MapScene", StringComparison.OrdinalIgnoreCase)
                || string.Equals(sceneName, "EventScene", StringComparison.OrdinalIgnoreCase);
        }

        private int ResolveTrackIndexForScene(string sceneName)
        {
            if (string.Equals(sceneName, "MainMenu", StringComparison.OrdinalIgnoreCase))
                return FindFirstExisting(TrackMainMenu, TrackExploration);

            if (string.Equals(sceneName, "VillageScene", StringComparison.OrdinalIgnoreCase))
                return FindFirstExisting(TrackVillage, TrackExploration);

            if (string.Equals(sceneName, "BattleScene", StringComparison.OrdinalIgnoreCase))
            {
                bool isBoss = IsBossBattleActive();
                return isBoss
                    ? FindFirstExisting(TrackBoss, TrackBattle, TrackExploration)
                    : FindFirstExisting(TrackBattle, TrackExploration);
            }

            return FindFirstExisting(TrackExploration, TrackBattle);
        }

        private static bool IsBossBattleActive()
        {
            RunManager run = FindObjectOfType<RunManager>();
            return run != null && run.CurrentNode != null && run.CurrentNode.nodeType == NodeType.Boss;
        }

        private int FindFirstExisting(params string[] preferredNames)
        {
            for (int p = 0; p < preferredNames.Length; p++)
            {
                string target = preferredNames[p];
                for (int i = 0; i < tracks.Length; i++)
                {
                    if (string.Equals(tracks[i].name, target, StringComparison.OrdinalIgnoreCase))
                        return i;
                }
            }
            return -1;
        }

        private void PlayTrackIndex(int index)
        {
            if (tracks.Length == 0) return;
            int clamped = Mathf.Clamp(index, 0, tracks.Length - 1);
            activeIndex = clamped;
            if (!previewing) PlayClip(tracks[clamped]);
        }

        private void StopAll()
        {
            if (crossfadeRoutine != null) StopCoroutine(crossfadeRoutine);
            crossfadeRoutine = null;
            activeSource.Stop();
            fadeOutSource.Stop();
            activeSource.clip = null;
            fadeOutSource.clip = null;
        }

        private void PlayClip(AudioClip nextClip)
        {
            if (activeSource.clip == nextClip && activeSource.isPlaying)
            {
                ApplyVolumes();
                return;
            }

            if (crossfadeRoutine != null)
            {
                StopCoroutine(crossfadeRoutine);
                crossfadeRoutine = null;
            }

            if (!activeSource.isPlaying || activeSource.clip == null)
            {
                fadeOutSource.Stop();
                fadeOutBlend = 0f;
                activeSource.clip = nextClip;
                activeBlend = 1f;
                ApplyVolumes();
                activeSource.Play();
                return;
            }

            // 현재 재생 중인 소스를 fadeOut으로 넘기고 새 트랙을 크로스페이드 인
            AudioSource prev = activeSource;
            activeSource = fadeOutSource;
            fadeOutSource = prev;

            AudioLowPassFilter prevFilter = activeFilter;
            activeFilter = fadeOutFilter;
            fadeOutFilter = prevFilter;

            activeSource.clip = nextClip;
            activeBlend = 0f;
            fadeOutBlend = 1f;
            ApplyVolumes();
            activeSource.Play();
            crossfadeRoutine = StartCoroutine(CrossfadeRoutine());
        }

        private IEnumerator CrossfadeRoutine()
        {
            float elapsed = 0f;
            while (elapsed < CrossfadeSeconds)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / CrossfadeSeconds);
                activeBlend = t;
                fadeOutBlend = 1f - t;
                ApplyVolumes();
                yield return null;
            }

            activeBlend = 1f;
            fadeOutBlend = 0f;
            fadeOutSource.Stop();
            fadeOutSource.clip = null;
            ApplyVolumes();
            crossfadeRoutine = null;
        }

        private void SetMuffled(bool muffled, bool immediate = false)
        {
            float target = muffled ? 1f : 0f;
            if (muffleRoutine != null)
            {
                StopCoroutine(muffleRoutine);
                muffleRoutine = null;
            }

            if (immediate || Mathf.Abs(muffleAmount - target) <= 0.001f)
            {
                muffleAmount = target;
                ApplyMuffleFilters();
                ApplyVolumes();
                return;
            }

            muffleRoutine = StartCoroutine(MuffleRoutine(target));
        }

        private IEnumerator MuffleRoutine(float target)
        {
            float start = muffleAmount;
            float elapsed = 0f;
            while (elapsed < MuffleFadeSeconds)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / MuffleFadeSeconds);
                muffleAmount = Mathf.Lerp(start, target, t);
                ApplyMuffleFilters();
                ApplyVolumes();
                yield return null;
            }

            muffleAmount = target;
            ApplyMuffleFilters();
            ApplyVolumes();
            muffleRoutine = null;
        }

        private void ApplyMuffleFilters()
        {
            bool enabled = muffleAmount > 0.001f;
            float cutoff = enabled
                ? ClearCutoffHz * Mathf.Pow(MuffledCutoffHz / ClearCutoffHz, muffleAmount)
                : ClearCutoffHz;
            ApplyFilter(activeFilter, enabled, cutoff);
            ApplyFilter(fadeOutFilter, enabled, cutoff);
        }

        private static void ApplyFilter(AudioLowPassFilter filter, bool enabled, float cutoff)
        {
            if (filter == null) return;
            filter.enabled = enabled;
            if (enabled) filter.cutoffFrequency = cutoff;
        }

        private static float TargetVolume => Mathf.Clamp01(PlayerPrefs.GetFloat(MasterVolumeKey, 1f))
            * Mathf.Clamp01(PlayerPrefs.GetFloat(BgmVolumeKey, 1f));

        private void ApplyVolumes()
        {
            float muffleScale = Mathf.Lerp(1f, MuffledVolumeScale, muffleAmount);
            float baseVol = TargetVolume * muffleScale;
            if (activeSource != null) activeSource.volume = baseVol * activeBlend;
            if (fadeOutSource != null) fadeOutSource.volume = baseVol * fadeOutBlend;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (instance == this) instance = null;
        }
    }
}
