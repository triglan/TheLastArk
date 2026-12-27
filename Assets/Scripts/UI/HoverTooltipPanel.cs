using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TheLastArk.UI
{
    // One non-interactive overlay for camera-space HUDs and overlay menus alike.
    internal sealed class HoverTooltipPanel : MonoBehaviour
    {
        private static HoverTooltipPanel instance;
        private Object owner;
        private RectTransform host, panel;
        private TextMeshProUGUI label;
        private Image headerDivider;
        private Vector2 measuredCanvas;
        private bool hasHeaderDivider;

        internal static RectTransform Show(Object source, string title, string body, string headerMeta = null)
        {
            if (string.IsNullOrWhiteSpace(title) && string.IsNullOrWhiteSpace(body))
            {
                Hide(source);
                return null;
            }
            if (instance == null)
            {
                var root = new GameObject("Battle Tooltip Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
                root.layer = LayerMask.NameToLayer("UI");
                var canvas = root.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 500;
                var scaler = root.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                scaler.matchWidthOrHeight = .5f;
                instance = root.AddComponent<HoverTooltipPanel>();
                instance.Build();
            }
            instance.owner = source;
            instance.panel.gameObject.SetActive(true);
            bool hasTitle = !string.IsNullOrEmpty(title);
            bool hasBody = !string.IsNullOrWhiteSpace(body);
            string header = hasTitle
                ? "<size=122%><color=#E5CB93><b>" + title + "</b></color></size>"
                  + (string.IsNullOrWhiteSpace(headerMeta) ? "" : "   <size=82%><color=#B8AE94>" + headerMeta + "</color></size>")
                : "";
            string text = !hasTitle ? body
                : !hasBody ? header
                : header + "\n<line-height=55%>\n</line-height>" + body.Trim();
            instance.hasHeaderDivider = hasTitle && hasBody;
            if (instance.label.text != text || instance.measuredCanvas != instance.host.rect.size)
            {
                instance.label.text = text;
                instance.Measure();
            }
            instance.Follow(Input.mousePosition);
            return instance.panel;
        }

        internal static bool IsShowing(Object source) => instance != null && instance.owner == source && instance.panel.gameObject.activeSelf;

        internal static void Hide(Object source)
        {
            if (instance == null || instance.owner != source) return;
            instance.owner = null;
            instance.panel.gameObject.SetActive(false);
        }

        private void Build()
        {
            host = (RectTransform)transform;
            panel = CommonMenuSkin.FramedPanel("Battle Detail Tooltip", host, ManagementTheme.Background);
            panel.GetComponent<Image>().raycastTarget = false;
            panel.anchorMin = panel.anchorMax = Vector2.one * .5f;
            panel.pivot = Vector2.up;
            label = ManagementTheme.Label(panel, "", 18, ManagementTheme.Text, TextAlignmentOptions.TopLeft);
            label.margin = Vector4.zero;
            label.lineSpacing = 6;
            label.rectTransform.offsetMin = new Vector2(18, 14);
            label.rectTransform.offsetMax = new Vector2(-18, -14);
            var symbols = TooltipSymbolAtlas.GetSpriteAsset();
            if (symbols != null) label.spriteAsset = symbols;
            var dividerObj = new GameObject("HeaderDivider", typeof(RectTransform), typeof(Image));
            dividerObj.transform.SetParent(panel, false);
            headerDivider = dividerObj.GetComponent<Image>();
            headerDivider.color = new Color(0.84f, 0.74f, 0.50f, 0.28f);
            headerDivider.raycastTarget = false;
            var divRect = headerDivider.rectTransform;
            divRect.anchorMin = new Vector2(0f, 1f);
            divRect.anchorMax = new Vector2(1f, 1f);
            divRect.pivot = new Vector2(0.5f, 1f);
            divRect.offsetMin = new Vector2(18f, -44f);
            divRect.offsetMax = new Vector2(-18f, -43f);
            headerDivider.gameObject.SetActive(false);
            SceneManager.activeSceneChanged += SceneChanged;
            Canvas.ForceUpdateCanvases();
        }

        private void Measure()
        {
            measuredCanvas = host.rect.size;
            float maxWidth = Mathf.Max(1, measuredCanvas.x - 16);
            float maxHeight = Mathf.Max(1, measuredCanvas.y - 16);
            label.enableAutoSizing = false;
            label.fontSize = 18;
            float natural = Mathf.Ceil(label.GetPreferredValues(label.text, Mathf.Infinity, Mathf.Infinity).x) + 38;
            float width = Mathf.Min(natural, 430, maxWidth);
            float height = TextHeight(width);
            if (height > maxHeight)
            {
                width = Mathf.Min(natural, maxWidth);
                height = TextHeight(width);
            }
            panel.sizeDelta = new Vector2(width, Mathf.Min(height, maxHeight));
            if (height > maxHeight)
            {
                label.enableAutoSizing = true;
                label.fontSizeMin = 8;
                label.fontSizeMax = 18;
            }
            label.ForceMeshUpdate();
            UpdateHeaderDivider();
            // TMP creates separate graphics for fallback fonts as new characters appear.
            foreach (var subMesh in label.GetComponentsInChildren<TMP_SubMeshUI>(true))
                subMesh.raycastTarget = false;
        }

        private void UpdateHeaderDivider()
        {
            if (headerDivider == null) return;
            if (!hasHeaderDivider || label.textInfo.lineCount < 2)
            {
                headerDivider.gameObject.SetActive(false);
                return;
            }
            float lineBottom = label.textInfo.lineInfo[0].descender;
            float yFromTop = -14f + lineBottom - 5f;
            var divRect = headerDivider.rectTransform;
            divRect.offsetMin = new Vector2(18f, yFromTop - 1f);
            divRect.offsetMax = new Vector2(-18f, yFromTop);
            headerDivider.gameObject.SetActive(true);
        }

        private float TextHeight(float width) =>
            Mathf.Ceil(label.GetPreferredValues(label.text, Mathf.Max(1, width - 36), Mathf.Infinity).y) + 30;

        private void Follow(Vector2 screenPoint)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(host, screenPoint, null, out var p);
            Rect bounds = host.rect;
            Vector2 size = panel.rect.size;
            float x = p.x + 15;
            if (x + size.x > bounds.xMax - 8) x = p.x - 15 - size.x;
            float y = p.y - 12;
            if (y - size.y < bounds.yMin + 8) y = p.y + 12 + size.y;
            panel.anchoredPosition = new Vector2(Mathf.Clamp(x, bounds.xMin + 8, bounds.xMax - 8 - size.x),
                Mathf.Clamp(y, bounds.yMin + 8 + size.y, bounds.yMax - 8));
        }

        private void LateUpdate()
        {
            if (!panel.gameObject.activeSelf) return;
            if (owner == null || owner is Behaviour b && !b.isActiveAndEnabled) { Hide(owner); return; }
            if (measuredCanvas != host.rect.size) Measure();
            Follow(Input.mousePosition);
        }

        private void SceneChanged(Scene previous, Scene next) => Hide(owner);
        private void OnDestroy()
        {
            SceneManager.activeSceneChanged -= SceneChanged;
            if (instance == this) instance = null;
        }
    }
}
