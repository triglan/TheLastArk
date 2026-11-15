using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace TheLastArk.UI
{
    internal static class CommonMenuSkin
    {
        private static Sprite button, panel, slot, selection;

        private static Sprite Load(ref Sprite sprite, string name)
        {
            if (sprite == null) sprite = Resources.Load<Sprite>("UI/Common/" + name);
            return sprite;
        }

        public static Sprite Command => Load(ref button, "CommandButton");
        public static Sprite Slot => Load(ref slot, "ItemSlot");

        public static RectTransform FramedPanel(string name, Transform parent, Color color)
        {
            var rect = ManagementTheme.Panel(name, parent, color);
            Frame(rect);
            return rect;
        }

        public static RectTransform SlotPanel(string name, Transform parent)
        {
            var rect = ManagementTheme.Rect(name, parent);
            var image = rect.gameObject.AddComponent<Image>();
            Sliced(image, Slot);
            image.pixelsPerUnitMultiplier = 1.5f;
            return rect;
        }

        public static Button CommandButton(Transform parent, string name, string label, UnityAction action, bool active = false)
        {
            var result = ManagementTheme.Button(parent, name, label, action, active, Command);
            result.GetComponent<Image>().pixelsPerUnitMultiplier = 1.5f;
            return result;
        }

        public static void Sliced(Image image, Sprite sprite)
        {
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.color = Color.white;
        }

        public static void StyleCommand(Button target)
        {
            Sliced(target.GetComponent<Image>(), Command);
            var oldOutline = target.GetComponent<Outline>();
            if (oldOutline != null) oldOutline.enabled = false;
            ManagementTheme.StyleButton(target);
        }

        public static void Frame(Transform target)
        {
            Overlay(target, "CommonFrame", Load(ref panel, "PanelFrame"));
        }

        public static void Selected(Transform target, bool selected)
        {
            var marker = target.Find("SelectionCorners");
            if (selected) Overlay(target, "SelectionCorners", Load(ref selection, "SelectionCorners"));
            else if (marker != null) marker.gameObject.SetActive(false);
        }

        private static void Overlay(Transform parent, string name, Sprite sprite)
        {
            var rect = parent.Find(name) as RectTransform;
            if (rect == null)
            {
                rect = ManagementTheme.Rect(name, parent);
                rect.gameObject.layer = parent.gameObject.layer;
                rect.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                var image = rect.gameObject.AddComponent<Image>();
                Sliced(image, sprite);
                image.fillCenter = false;
                image.raycastTarget = false;
            }
            rect.gameObject.SetActive(true);
            rect.SetAsLastSibling();
        }
    }
}
