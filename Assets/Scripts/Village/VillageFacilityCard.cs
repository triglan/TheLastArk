using TMPro;
using UnityEngine;
using UnityEngine.UI;
using TheLastArk.UI;

namespace TheLastArk.Village
{
    public sealed class VillageFacilityCard : Button
    {
        private RectTransform face;
        private CanvasGroup faceGroup;
        private TextMeshProUGUI description;
        private static readonly Color Brass = new Color32(160, 129, 82, 255);

        public static VillageFacilityCard Create(Transform parent, string id, string title, string detail, Sprite illustration)
        {
            var slot = ManagementTheme.Panel("Visit_" + id, parent, Color.clear);
            var size = slot.gameObject.AddComponent<LayoutElement>();
            size.preferredWidth = 216;
            var card = slot.gameObject.AddComponent<VillageFacilityCard>();
            card.BuildFace(title, detail, illustration);
            return card;
        }

        private void BuildFace(string title, string detail, Sprite illustration)
        {
            face = ManagementTheme.Panel("CardFace", transform, Color.white);
            faceGroup = face.gameObject.AddComponent<CanvasGroup>();
            targetGraphic = face.GetComponent<Image>();
            var palette = colors;
            palette.normalColor = Brass;
            palette.highlightedColor = palette.selectedColor = new Color32(255, 222, 144, 255);
            palette.pressedColor = ManagementTheme.Gold;
            palette.disabledColor = ManagementTheme.Line;
            colors = palette;

            var inset = ManagementTheme.Panel("Inset", face, new Color32(28, 35, 38, 255));
            inset.offsetMin = new Vector2(5, 5);
            inset.offsetMax = new Vector2(-5, -5);
            var art = ManagementTheme.Rect("Illustration", inset).gameObject.AddComponent<Image>();
            ManagementTheme.Place(art.rectTransform, new Vector2(0, .401f), Vector2.one,
                new Vector2(4, 0), new Vector2(-4, -4));
            art.sprite = illustration;
            art.raycastTarget = false;
            var name = ManagementTheme.Label(inset, title, 27, ManagementTheme.Text, TextAlignmentOptions.Center);
            ManagementTheme.Place(name.rectTransform, new Vector2(0, .207f), new Vector2(1, .401f));
            description = ManagementTheme.Label(inset, detail, 17, ManagementTheme.Muted, TextAlignmentOptions.Center);
            ManagementTheme.Place(description.rectTransform, Vector2.zero, new Vector2(1, .212f),
                new Vector2(3, 2), new Vector2(-3, 0));
            description.enableAutoSizing = true;
            description.fontSizeMin = 14;
            description.fontSizeMax = 17;

            DoStateTransition(currentSelectionState, true);
        }

        public void SetDescription(string detail) => description.text = detail;

        public void SetVisitState(bool available, bool freeEntry)
        {
            var palette = colors;
            var frame = freeEntry ? ManagementTheme.Cyan : Brass;
            palette.normalColor = frame;
            palette.highlightedColor = palette.selectedColor = Color.Lerp(frame, Color.white, .33f);
            palette.pressedColor = frame;
            colors = palette;
            interactable = available;
            DoStateTransition(currentSelectionState, true);
        }

        protected override void DoStateTransition(SelectionState state, bool instant)
        {
            base.DoStateTransition(state, instant);
            if (face == null || faceGroup == null) return;
            bool focused = state == SelectionState.Highlighted || state == SelectionState.Selected;
            face.anchoredPosition = focused ? Vector2.up * 7 : Vector2.zero;
            faceGroup.alpha = state == SelectionState.Disabled ? .76f : 1;
        }
    }
}
