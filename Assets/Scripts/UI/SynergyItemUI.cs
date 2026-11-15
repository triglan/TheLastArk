using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using TheLastArk.Data;
using TheLastArk.Character;

namespace TheLastArk.UI
{
    public class SynergyItemUI : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public TextMeshProUGUI iconText;
        public TextMeshProUGUI badgeText;
        public Image bgImage;

        private Image art;
        private CrewSynergyGlyph glyph;
        private bool initialized;
        private SynergyType currentType;
        private int currentCount;

        public void SetupItem(SynergyType type, int count)
        {
            if (initialized && type == currentType && count == currentCount) return;
            if (!initialized || currentType != type) SetArtwork(type);
            initialized = true;
            currentType = type;
            currentCount = count;

            SynergyInfo info = SynergyDatabase.GetInfo(type);
            int nextThresh = info.GetNextThreshold(count);
            bool isActive = info.GetCurrentActiveTier(count) != null;

            if (badgeText != null)
            {
                string countColor = isActive ? "#79FF5B" : "#CCCCCC";
                badgeText.text = $"<color={countColor}>{count}</color>" + (nextThresh > 0 ? $"/{nextThresh}" : "");
                badgeText.font = TMPFontManager.MainKoreanFont;
                badgeText.fontSize = 13;
                badgeText.alignment = TextAlignmentOptions.Center;
            }
        }

        private void SetArtwork(SynergyType type)
        {
            if (art == null)
            {
                if (iconText != null) iconText.enabled = false;
                if (bgImage != null)
                {
                    bgImage.color = Color.clear;
                    bgImage.raycastTarget = true;
                }
                var area = ManagementTheme.Rect("Emblem", transform);
                art = ManagementTheme.Rect("Sprite", area).gameObject.AddComponent<Image>();
                art.preserveAspect = true;
                art.raycastTarget = false;
                glyph = ManagementTheme.Rect("Glyph", area).gameObject.AddComponent<CrewSynergyGlyph>();
                glyph.color = ManagementTheme.Cyan;
                glyph.raycastTarget = false;
                if (badgeText != null)
                {
                    const float countHeight = 16;
                    area.offsetMin = new Vector2(0, countHeight);
                    ManagementTheme.Place(badgeText.rectTransform, Vector2.zero, Vector2.right,
                        Vector2.zero, new Vector2(0, countHeight));
                    badgeText.margin = Vector4.zero;
                    badgeText.raycastTarget = false;
                    badgeText.transform.SetAsLastSibling();
                }
            }
            art.sprite = SynergyDatabase.GetIcon(type);
            art.enabled = art.sprite != null;
            glyph.enabled = !art.enabled;
            if (glyph.enabled) glyph.SetSynergy(type);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (SynergyTooltipUI.Instance != null)
            {
                SynergyTooltipUI.Instance.ShowTooltip(currentType, currentCount, this);
            }
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (SynergyTooltipUI.HasInstance)
            {
                SynergyTooltipUI.Instance.HideTooltip(this);
            }
        }

        private void OnDisable()
        {
            if (SynergyTooltipUI.HasInstance)
            {
                SynergyTooltipUI.Instance.HideTooltip(this);
            }
        }
    }
}
