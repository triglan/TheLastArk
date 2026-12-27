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
        private RectTransform tierTrack;
        private Image[] tierMarks = new Image[0];
        private TextMeshProUGUI nameLabel;
        private Outline outline;

        public void ShowName()
        {
            if (nameLabel != null) return;
            nameLabel = ManagementTheme.Label(transform, "", 17, ManagementTheme.Text, TextAlignmentOptions.MidlineLeft);
            nameLabel.enableWordWrapping = false;
            nameLabel.enableAutoSizing = true;
            nameLabel.fontSizeMin = 13;
            nameLabel.fontSizeMax = 18;
            ManagementTheme.Place(nameLabel.rectTransform, Vector2.zero, Vector2.one, new Vector2(57,22), new Vector2(-3,-5));
        }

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
            int tier = info.tiers?.FindAll(t => count >= t.threshold).Count ?? 0;
            Color accent = tier == 0 ? ManagementTheme.Line : tier == 1 ? new Color32(215,159,102,255)
                : tier == 2 ? new Color32(191,217,235,255) : ManagementTheme.Gold;
            if (outline != null) outline.effectColor = accent;
            int tiers = info.tiers?.Count ?? 0;
            if (tierMarks.Length < tiers)
            {
                int previous = tierMarks.Length;
                System.Array.Resize(ref tierMarks, tiers);
                for (int i = previous; i < tiers; i++)
                {
                    tierMarks[i] = ManagementTheme.Rect("Tier", tierTrack).gameObject.AddComponent<Image>();
                    tierMarks[i].raycastTarget = false;
                }
            }
            for (int i = 0; i < tierMarks.Length; i++)
            {
                tierMarks[i].gameObject.SetActive(i < tiers);
                if (i >= tiers) continue;
                ManagementTheme.Place(tierMarks[i].rectTransform, new Vector2((float)i / tiers, 0),
                    new Vector2((float)(i+1) / tiers, 1), Vector2.right, Vector2.left);
                tierMarks[i].color = i < tier ? accent : new Color32(68,80,89,255);
            }
            if (nameLabel != null) nameLabel.text = info.displayName;
            if (badgeText != null)
            {
                badgeText.text = nextThresh > count ? $"{count}/{nextThresh}" : $"{count}";
                badgeText.color = tier > 0 ? ManagementTheme.Text : new Color32(194,201,207,255);
                badgeText.font = TMPFontManager.MainKoreanFont;
                badgeText.fontSize = 20;
                badgeText.fontStyle = FontStyles.Bold;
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
                    bgImage.sprite = null;
                    bgImage.color = ManagementTheme.Background;
                    outline = bgImage.GetComponent<Outline>() ?? bgImage.gameObject.AddComponent<Outline>();
                    outline.effectDistance = new Vector2(2,-2);
                    bgImage.raycastTarget = true;
                }
                tierTrack = ManagementTheme.Rect("Tiers", transform);
                ManagementTheme.Place(tierTrack, Vector2.up, Vector2.one, new Vector2(4,-7), new Vector2(-4,-3));
                var area = ManagementTheme.Rect("Emblem", transform);
                area.offsetMin = new Vector2(3,3);
                area.offsetMax = new Vector2(-3,-8);
                var backing = area.gameObject.AddComponent<Image>();
                backing.color = new Color32(89,104,113,255);
                backing.raycastTarget = false;
                art = ManagementTheme.Rect("Sprite", area).gameObject.AddComponent<Image>();
                art.preserveAspect = true;
                art.raycastTarget = false;
                glyph = ManagementTheme.Rect("Glyph", area).gameObject.AddComponent<CrewSynergyGlyph>();
                glyph.color = ManagementTheme.Cyan;
                glyph.raycastTarget = false;
                if (badgeText != null)
                {
                    const float countHeight = 24;
                    area.offsetMin = new Vector2(3, countHeight);
                    if (nameLabel != null)
                        ManagementTheme.Place(area, Vector2.zero, Vector2.up, new Vector2(3,5), new Vector2(55,-8));
                    ManagementTheme.Place(badgeText.rectTransform, Vector2.zero, Vector2.right,
                        new Vector2(nameLabel != null ? 54 : 0, 0), new Vector2(0, countHeight));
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
