using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TheLastArk.UI
{
    /// <summary>
    /// 화면 전환 페이드. 검게 어두워진 뒤 전환을 실행하고 다시 밝아집니다.
    /// 씬을 넘어 유지되며, 페이드 중에는 입력을 막습니다.
    /// </summary>
    public sealed class SceneFader : MonoBehaviour
    {
        private const float FadeOutSeconds = 0.35f;
        private const float FadeInSeconds = 0.45f;
        // 씬 로드 직후의 긴 프레임이 페이드를 건너뛰지 않도록 한 프레임의 진행량을 제한합니다.
        private const float MaxStepSeconds = 1f / 30f;
        private const int SortingOrder = 32000;

        private static SceneFader instance;
        private CanvasGroup group;
        private bool busy;

        /// <summary>페이드 아웃 → 씬 로드 → 페이드 인.</summary>
        public static void LoadScene(string sceneName) => Play(() => SceneManager.LoadScene(sceneName));

        /// <summary>같은 씬 안에서 화면이 바뀔 때: 페이드 아웃 → midpoint 실행 → 페이드 인.</summary>
        public static void Transition(Action midpoint) => Play(midpoint);

        private static void Play(Action midpoint)
        {
            if (!Application.isPlaying)
            {
                midpoint?.Invoke();
                return;
            }

            SceneFader fader = EnsureInstance();
            if (fader.busy) return;
            fader.StartCoroutine(fader.Run(midpoint));
        }

        private static SceneFader EnsureInstance()
        {
            if (instance != null) return instance;

            var root = new GameObject("SceneFader", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup), typeof(GraphicRaycaster));
            DontDestroyOnLoad(root);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;

            var veil = new GameObject("Veil", typeof(RectTransform), typeof(Image));
            veil.transform.SetParent(root.transform, false);
            var rect = (RectTransform)veil.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            veil.GetComponent<Image>().color = Color.black;

            instance = root.AddComponent<SceneFader>();
            instance.group = root.GetComponent<CanvasGroup>();
            instance.group.interactable = false;
            instance.group.blocksRaycasts = false;
            instance.SetAlpha(0f);
            return instance;
        }

        private IEnumerator Run(Action midpoint)
        {
            busy = true;
            group.blocksRaycasts = true;
            SfxPlayer.Play(SfxPlayer.Transition);
            yield return Fade(0f, 1f, FadeOutSeconds);

            try { midpoint?.Invoke(); }
            catch (Exception e) { Debug.LogException(e); }

            // SceneManager.LoadScene은 다음 프레임에 완료되므로 새 씬이 한 번 그려진 뒤 밝아집니다.
            yield return null;
            yield return null;
            yield return Fade(1f, 0f, FadeInSeconds);
            group.blocksRaycasts = false;
            busy = false;
        }

        private IEnumerator Fade(float from, float to, float seconds)
        {
            for (float t = 0f; t < seconds; t += Mathf.Min(Time.unscaledDeltaTime, MaxStepSeconds))
            {
                SetAlpha(Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / seconds)));
                yield return null;
            }
            SetAlpha(to);
        }

        private void SetAlpha(float alpha)
        {
            group.alpha = alpha;
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }
    }
}
