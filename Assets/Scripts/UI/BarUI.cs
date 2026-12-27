using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BarUI : MonoBehaviour
{
    [Header("HP Controls")]
    public Slider hpSlider;
    public TextMeshProUGUI hpText;

    [Header("Mental Controls")]
    public Slider mentalSlider;
    public TextMeshProUGUI mentalText;

    private readonly Gauge health = new Gauge();
    private readonly Gauge mental = new Gauge();
    private CharacterStatus displayedStatus;
    private Coroutine animationLoop;

    public void UpdateAllBars(CharacterStatus status)
    {
        if (displayedStatus != status)
        {
            ResetFeedback();
            displayedStatus = status;
        }
        UpdateAllBars(status.currentHp, status.FinalMaxHp, status.currentMental, status.FinalMaxMental);
    }

    public void UpdateAllBars(float curHp, float maxHp, float curMn, float maxMn)
    {
        bool animate = Application.isPlaying && isActiveAndEnabled;
        health.Set(hpSlider, curHp, maxHp, animate);
        mental.Set(mentalSlider, curMn, maxMn, animate);
        if (hpText) hpText.text = $"{curHp}/{maxHp}";
        if (mentalText) mentalText.text = $"{curMn}/{maxMn}";

        if (animationLoop == null && (health.Moving || mental.Moving))
            animationLoop = StartCoroutine(Animate());
    }

    private IEnumerator Animate()
    {
        while (health.Moving || mental.Moving)
        {
            yield return null;
            health.Advance(Time.deltaTime);
            mental.Advance(Time.deltaTime);
        }
        animationLoop = null;
    }

    private void OnDisable() => ResetFeedback();

    private void ResetFeedback()
    {
        if (animationLoop != null) StopCoroutine(animationLoop);
        animationLoop = null;
        health.Reset();
        mental.Reset();
    }

    // The real Slider always contains the gameplay value. A second fill follows the first edge.
    private sealed class Gauge
    {
        private Image fill, follower;
        private Slider slider;
        private Color baseColor;
        private float target, shown, start, elapsed, hold, duration;
        private bool initialized;
        public bool Moving { get; private set; }

        public void Set(Slider control, float current, float maximum, bool animate)
        {
            if (control == null) return;
            control.normalizedValue = maximum > 0f ? Mathf.Clamp01(current / maximum) : 0f;
            float next = control.normalizedValue;
            if (!animate || !initialized || slider != control)
            {
                Reset();
                if (slider != control && follower != null)
                {
                    Object.Destroy(follower.gameObject);
                    follower = null;
                    fill = null;
                }
                slider = control;
                initialized = true;
                shown = target = next;
                return;
            }
            if (Mathf.Approximately(next, target)) return;
            if (follower == null)
            {
                fill = control.fillRect != null ? control.fillRect.GetComponent<Image>() : null;
                if (fill == null) { shown = target = next; return; }
                baseColor = fill.color;
                follower = Object.Instantiate(fill, fill.transform.parent, false);
                follower.name = "Gauge change";
                follower.raycastTarget = false;
            }

            bool gaining = next > target;
            // Keep the visible solid edge on healing and the visible pale edge on damage, even on a reversal.
            start = shown = gaining ? Mathf.Min(shown, target) : Mathf.Max(shown, target);
            target = next;
            elapsed = 0f;
            hold = gaining ? .085f : .14f;
            duration = Mathf.Lerp(.22f, .42f, Mathf.Sqrt(Mathf.Abs(target - start)));
            Color pale = Color.Lerp(baseColor, Color.white, .64f);
            pale.a = baseColor.a;
            fill.color = gaining ? pale : baseColor;
            follower.color = gaining ? baseColor : pale;
            int fillIndex = fill.transform.GetSiblingIndex();
            if ((follower.transform.GetSiblingIndex() > fillIndex) != gaining)
                follower.transform.SetSiblingIndex(fillIndex);
            follower.enabled = true;
            Moving = true;
            DrawFollower();
        }

        public void Advance(float seconds)
        {
            if (!Moving) return;
            elapsed += seconds;
            if (elapsed <= hold) return;
            float t = Mathf.Clamp01((elapsed - hold) / duration);
            shown = Mathf.SmoothStep(start, target, t);
            if (t < 1f) DrawFollower();
            else Finish();
        }

        private void DrawFollower()
        {
            if (follower.type == Image.Type.Filled)
            {
                follower.fillAmount = shown;
                return;
            }
            Vector2 min = Vector2.zero, max = Vector2.one;
            switch (slider.direction)
            {
                case Slider.Direction.LeftToRight: max.x = shown; break;
                case Slider.Direction.RightToLeft: min.x = 1f - shown; break;
                case Slider.Direction.BottomToTop: max.y = shown; break;
                case Slider.Direction.TopToBottom: min.y = 1f - shown; break;
            }
            follower.rectTransform.anchorMin = min;
            follower.rectTransform.anchorMax = max;
        }

        private void Finish()
        {
            shown = target;
            Moving = false;
            if (fill != null) fill.color = baseColor;
            if (follower != null) follower.enabled = false;
        }

        public void Reset()
        {
            if (Moving) Finish();
            initialized = false;
        }
    }
}
