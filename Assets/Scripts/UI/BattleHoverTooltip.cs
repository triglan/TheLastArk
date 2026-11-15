using UnityEngine;
using UnityEngine.EventSystems;

namespace TheLastArk.UI
{
    public sealed class BattleHoverTooltip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private string content;
        private bool hovered;
        private RectTransform panel;
        private System.Func<string> description;
        private float nextRefresh;

        public void SetContent(string value)
        {
            if (content == value && description == null) return;
            description = null;
            content = value;
            if (hovered) Show();
        }

        public void SetDescription(System.Func<string> value) => description = value;

        public void OnPointerEnter(PointerEventData e)
        {
            if (e != null && e.dragging) return;
            hovered = true;
            Show();
        }

        private void Show()
        {
            nextRefresh = Time.unscaledTime + .2f;
            string text = description != null ? description() : content;
            int split = text?.IndexOf('\n') ?? -1;
            string title = split < 0 ? text : text.Substring(0, split).Trim();
            panel = HoverTooltipPanel.Show(this, title, split < 0 ? null : text.Substring(split + 1));
        }

        private void Update()
        {
            if (hovered && description != null && HoverTooltipPanel.IsShowing(this) && Time.unscaledTime >= nextRefresh) Show();
        }

        public void OnPointerExit(PointerEventData e) => OnDisable();
        private void OnDisable()
        {
            hovered = false;
            HoverTooltipPanel.Hide(this);
        }
    }
}
