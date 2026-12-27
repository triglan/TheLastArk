using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TheLastArk.UI
{
    public sealed class BattleMapPopupUI : MonoBehaviour
    {
        private static BattleMapPopupUI instance;
        private static int closedFrame = -1;
        private MapManager map;
        private GameObject previousFocus;

        public static bool BlocksBattleInput => (instance != null && instance.isActiveAndEnabled)
            || (instance != null && closedFrame == Time.frameCount);

        public static void Show()
        {
            if (instance != null && instance.isActiveAndEnabled) return;
            if (instance == null)
            {
                var host = HudCanvasUtility.FindOverlayCanvas();
                if (host == null) return;
                var root = ManagementTheme.Panel("BattleMapPopupPanel", host.transform, ManagementTheme.Background);
                var overlay = root.gameObject.AddComponent<Canvas>();
                overlay.overrideSorting = true;
                overlay.sortingOrder = 3000;
                root.gameObject.AddComponent<GraphicRaycaster>();
                instance = root.gameObject.AddComponent<BattleMapPopupUI>();
                instance.Build(root);
            }
            instance.previousFocus = EventSystem.current?.currentSelectedGameObject;
            instance.gameObject.SetActive(true);
            Canvas.ForceUpdateCanvases();
            instance.map?.ScrollToCurrentNode();
            EventSystem.current?.SetSelectedGameObject(null);
        }

        private void Build(RectTransform root)
        {
            var run = RunManager.Instance;
            if (run.CurrentMap?.currentNode != null)
            {
                var board = ManagementTheme.Rect("Route", root);
                map = board.gameObject.AddComponent<MapManager>();
                map.customCanvasTransform = board;
                map.isReadOnly = true;
            }
            else
            {
                ManagementTheme.Label(root, "진행 중인 항로가 없습니다.", 26, ManagementTheme.Text, TextAlignmentOptions.Center);
            }

            var header = CommonMenuSkin.FramedPanel("RouteHeader", root, ManagementTheme.Background);
            ManagementTheme.Top(header, 16, 84, 24, 24);
            var title = ManagementTheme.Label(header, "항로 지도", 31, ManagementTheme.Text);
            ManagementTheme.Top(title.rectTransform, 5, 47, 26, 230);
            var node = run.CurrentMap?.currentNode;
            string floor = node != null ? $"{node.floor} / {run.CurrentMap.totalFloors}층   ·   " : "";
            var detail = ManagementTheme.Label(header, floor + "전투 중 열람", 19, ManagementTheme.Cyan);
            ManagementTheme.Top(detail.rectTransform, 46, 30, 26, 230);
            var close = CommonMenuSkin.CommandButton(header, "CloseButton", "전투로 돌아가기", Hide, true);
            ManagementTheme.Place((RectTransform)close.transform, Vector2.one, Vector2.one,
                new Vector2(-246, -66), new Vector2(-18, -16));
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape)) Hide();
        }

        public static void Hide()
        {
            if (instance == null || !instance.gameObject.activeSelf) return;
            closedFrame = Time.frameCount;
            instance.gameObject.SetActive(false);
            var previous = instance.previousFocus;
            EventSystem.current?.SetSelectedGameObject(previous != null && previous.activeInHierarchy ? previous : null);
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }
    }
}
