using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TheLastArk.UI
{
    /// <summary>
    /// 전투 밖에서도 쓰는 효과음 재생기. 씬을 넘어 유지되며, 누를 수 있는 버튼·토글을 클릭하면 클릭음을 냅니다.
    /// </summary>
    public sealed class SfxPlayer : MonoBehaviour
    {
        public const string UiClick = "Sound/UI/ui_click";
        public const string UiError = "Sound/UI/ui_error";
        public const string Transition = "Sound/UI/transition";
        public const string MapMove = "Sound/UI/map_move";
        public const string ShopBuy = "Sound/UI/shop_buy";
        public const string RewardGain = "Sound/UI/reward_gain";
        public const string ForgeCraft = "Sound/UI/forge_craft";
        public const string TrainRepair = "Sound/UI/train_repair";
        public const string EquipItem = "Sound/UI/equip_item";
        public const string BattleVictory = "Sound/Battle/battle_victory";
        public const string BattleDefeat = "Sound/Battle/battle_defeat";
        private const int SourcePoolSize = 3;
        private const float UiClickPitchVariance = 0.025f;
        private const float UiClickVolumeMinScale = 0.95f;

        private static SfxPlayer instance;
        private readonly List<RaycastResult> hits = new List<RaycastResult>();
        private PointerEventData pointer;
        private EventSystem pointerOwner;
        private AudioSource[] sources;
        private int nextSourceIndex;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot() => EnsureInstance();

        public static void Play(string resourcePath)
        {
            AudioClip clip = SoundLibrary.Load(resourcePath);
            if (clip == null) return;
            if (resourcePath == UiClick)
            {
                float pitch = 1f + Random.Range(-UiClickPitchVariance, UiClickPitchVariance);
                float volScale = Random.Range(UiClickVolumeMinScale, 1f);
                PlayClip(clip, pitch, volScale);
                return;
            }
            PlayClip(clip);
        }

        public static void PlayClip(AudioClip clip, float pitch = 1f, float volumeScale = 1f)
        {
            if (clip == null) return;
            SfxPlayer player = EnsureInstance();
            if (player == null) return;
            float volume = SoundLibrary.SfxVolume * Mathf.Clamp01(volumeScale);
            if (volume <= 0f) return;

            AudioSource src = player.sources[player.nextSourceIndex];
            player.nextSourceIndex = (player.nextSourceIndex + 1) % player.sources.Length;
            src.pitch = Mathf.Clamp(pitch, 0.5f, 2f);
            src.PlayOneShot(clip, volume);
        }

        private static SfxPlayer EnsureInstance()
        {
            if (instance != null) return instance;
            if (!Application.isPlaying) return null;

            var root = new GameObject("SFX Player");
            DontDestroyOnLoad(root);
            instance = root.AddComponent<SfxPlayer>();
            instance.sources = new AudioSource[SourcePoolSize];
            for (int i = 0; i < SourcePoolSize; i++)
            {
                AudioSource s = root.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 0f;
                // 전체 음량은 BattleSound·BgmPlayer와 같은 방식으로 직접 곱합니다.
                s.ignoreListenerVolume = true;
                instance.sources[i] = s;
            }
            return instance;
        }

        private void Update()
        {
            if (Input.GetMouseButtonDown(0) && IsPointerOverClickable()) Play(UiClick);
        }

        private bool IsPointerOverClickable()
        {
            EventSystem events = EventSystem.current;
            if (events == null) return false;
            if (pointerOwner != events)
            {
                pointer = new PointerEventData(events);
                pointerOwner = events;
            }
            pointer.position = Input.mousePosition;
            hits.Clear();
            events.RaycastAll(pointer, hits);
            if (hits.Count == 0) return false;
            var selectable = hits[0].gameObject.GetComponentInParent<Selectable>();
            return selectable != null && selectable.IsInteractable() && (selectable is Button || selectable is Toggle);
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }
    }
}
