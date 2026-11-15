using TMPro;
using UnityEngine;

namespace TheLastArk.UI
{
    public sealed class ManagementInventoryLayout : MonoBehaviour
    {
        private RectTransform grid;
        private RectTransform details;
        private TextMeshProUGUI description;
        private float bonusHeight;

        public void FitBonuses(float height)
        {
            bonusHeight = height;
            Fit();
        }

        public void Initialize(RectTransform gridArea, RectTransform detailsArea, TextMeshProUGUI bodyText)
        {
            grid = gridArea;
            details = detailsArea;
            description = bodyText;
            Fit();
        }

        private void OnRectTransformDimensionsChange() => Fit();

        public void Fit()
        {
            if (grid == null || details == null || description == null) return;
            const float toolbarHeight = 108f;
            const float sideBySideWidth = 720f;
            var area = ((RectTransform)transform).rect;
            if (area.width >= sideBySideWidth)
            {
                ManagementTheme.Place(grid, Vector2.zero, new Vector2(.60f, 1), Vector2.zero, new Vector2(-6, -toolbarHeight));
                // The description viewport reserves 32 for insets and 12 for its scrollbar.
                float textWidth = area.width * .40f - 6f - 32f - 12f;
                float textHeight = description.GetPreferredValues(description.text, textWidth, Mathf.Infinity).y;
                float cardHeight = Mathf.Min(Mathf.Max(184f, 100f + bonusHeight + textHeight), Mathf.Max(0, area.height - toolbarHeight));
                ManagementTheme.Place(details, new Vector2(.60f, 1), Vector2.one,
                    new Vector2(6, -toolbarHeight - cardHeight), new Vector2(0, -toolbarHeight));
            }
            else
            {
                ManagementTheme.Place(grid, Vector2.zero, Vector2.one, new Vector2(0, 188), new Vector2(0, -toolbarHeight));
                ManagementTheme.Place(details, Vector2.zero, new Vector2(1, 0), Vector2.zero, new Vector2(0, 176));
            }
        }
    }
}
