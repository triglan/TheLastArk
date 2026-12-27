using UnityEngine;
using UnityEngine.UI;

namespace TheLastArk.UI
{
    /// <summary>Size the scroll content to whole rows, keeping the chosen leader in view.</summary>
    [ExecuteAlways]
    [RequireComponent(typeof(GridLayoutGroup))]
    public sealed class CrewPortraitGridLayout : MonoBehaviour
    {
        [SerializeField] private RectTransform viewport;
        [SerializeField] private ScrollRect scroll;
        private const int Columns = 5;
        private const float Gap = 10f;
        private const float CardHeightRatio = 1.42f; // Square portrait and two lines of text
        private bool applying;

        private void OnEnable() => ApplyLayout();
        private void OnRectTransformDimensionsChange() => ApplyLayout();
        private void OnTransformChildrenChanged() => ApplyLayout();

        public void Configure(RectTransform view, ScrollRect scroller)
        {
            viewport = view;
            scroll = scroller;
            scroll.viewport = viewport;
            scroll.content = (RectTransform)transform;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 55;
            scroll.inertia = true;
            scroll.enabled = true;

            // Older scene previews hid every card beyond the first page.
            foreach (Transform child in transform)
            {
                if (child.TryGetComponent<LayoutElement>(out var element)) element.ignoreLayout = false;
                if (!child.TryGetComponent<CanvasGroup>(out var group)) continue;
                group.alpha = 1;
                group.interactable = group.blocksRaycasts = true;
            }
            ApplyLayout();
        }

        public void EnsureVisible(RectTransform card)
        {
            if (card == null || card.parent != transform || !card.gameObject.activeSelf || viewport == null) return;
            int index = 0;
            foreach (Transform child in transform)
            {
                if (child == card) break;
                if (child.gameObject.activeSelf) index++;
            }
            // The grid may not have positioned newly added cards yet.
            float height = GetComponent<GridLayoutGroup>().cellSize.y;
            float top = (index / Columns) * (height + Gap);
            var content = (RectTransform)transform;
            float offset = Mathf.Clamp(content.anchoredPosition.y, top + height - viewport.rect.height, top);
            if (scroll != null) scroll.StopMovement();
            content.anchoredPosition = new Vector2(0, Mathf.Max(0, offset));
        }

        public void ApplyLayout()
        {
            if (applying || viewport == null) return;
            var rect = transform as RectTransform;
            var grid = GetComponent<GridLayoutGroup>();
            if (rect == null || grid == null || viewport.rect.width <= 0 || viewport.rect.height <= 0) return;
            applying = true;
            int count = 0;
            foreach (Transform child in transform) if (child.gameObject.activeSelf) count++;
            int rows = Mathf.CeilToInt(count / (float)Columns);
            float width = Mathf.Max(1, (viewport.rect.width - Gap * (Columns - 1)) / Columns);
            float height = Mathf.Min(width * CardHeightRatio, viewport.rect.height);
            float contentHeight = Mathf.Max(viewport.rect.height, rows * (height + Gap) - Gap);
            float offset = Mathf.Clamp(rect.anchoredPosition.y, 0, contentHeight - viewport.rect.height);
            grid.padding = new RectOffset();
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = Columns;
            grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
            grid.startAxis = GridLayoutGroup.Axis.Horizontal;
            grid.childAlignment = TextAnchor.UpperLeft;
            grid.spacing = new Vector2(Gap, Gap);
            grid.cellSize = new Vector2(width, height);
            rect.anchorMin = Vector2.up;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(.5f, 1);
            rect.sizeDelta = new Vector2(0, contentHeight);
            rect.anchoredPosition = new Vector2(0, offset);
            applying = false;
        }
    }
}
