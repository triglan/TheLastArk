using UnityEngine;
using TheLastArk.UI;

namespace TheLastArk.Map.UI
{
    public sealed class MapAnnotationToolbar : MonoBehaviour
    {
        private MapAnnotationController controller;
        private readonly UnityEngine.UI.Image[] selectionMarks = new UnityEngine.UI.Image[2];
        private readonly MapAnnotationToolIcon[] icons = new MapAnnotationToolIcon[3];

        public void Initialize(MapAnnotationController owner)
        {
            controller = owner;
            var rect = (RectTransform)transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
            rect.anchoredPosition = new Vector2(-24, -30);
            rect.sizeDelta = new Vector2(174, 56);
            var panel = gameObject.AddComponent<UnityEngine.UI.Image>();
            panel.color = Color.clear;

            string[] names = { "Pen", "Eraser", "ClearMine" };
            string[] hints = { "펜 · 우클릭 드래그로 그리기", "지우개 · 우클릭 드래그로 지우기", "내가 그린 선 모두 지우기" };
            for (int i = 0; i < 3; i++)
            {
                int index = i;
                var obj = new GameObject(names[i], typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
                var buttonRect = obj.GetComponent<RectTransform>();
                buttonRect.SetParent(transform, false);
                buttonRect.anchorMin = buttonRect.anchorMax = new Vector2(0, 0.5f);
                buttonRect.pivot = new Vector2(0, 0.5f);
                buttonRect.anchoredPosition = new Vector2(8 + i * 54, 0);
                buttonRect.sizeDelta = new Vector2(50, 42);
                obj.GetComponent<UnityEngine.UI.Image>().color = Color.clear;
                var button = obj.GetComponent<UnityEngine.UI.Button>();
                obj.AddComponent<BattleHoverTooltip>().SetContent(hints[i]);
                button.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
                button.onClick.AddListener(() =>
                {
                    if (index == 2) controller.ClearOwnStrokes();
                    else controller.SelectTool((MapAnnotationController.Tool)index);
                });
                var iconObject = new GameObject("Icon", typeof(RectTransform));
                var iconRect = iconObject.GetComponent<RectTransform>();
                iconRect.SetParent(buttonRect, false);
                iconRect.anchorMin = iconRect.anchorMax = new Vector2(0.5f, 0.5f);
                iconRect.sizeDelta = new Vector2(30, 30);
                icons[i] = iconObject.AddComponent<MapAnnotationToolIcon>();
                icons[i].Kind = i;
                icons[i].raycastTarget = false;
                button.targetGraphic = icons[i];
                if (i < selectionMarks.Length)
                {
                    var mark = ManagementTheme.Rect("ActiveTool", buttonRect);
                    mark.anchorMin = mark.anchorMax = new Vector2(.5f, 0);
                    mark.sizeDelta = new Vector2(14, 2);
                    mark.anchoredPosition = new Vector2(0, 2);
                    selectionMarks[i] = mark.gameObject.AddComponent<UnityEngine.UI.Image>();
                    selectionMarks[i].raycastTarget = false;
                }
            }
            Refresh();
        }

        public void Refresh()
        {
            if (controller == null) return;
            for (int i = 0; i < icons.Length; i++)
            {
                if (icons[i] == null) continue;
                bool selected = i == (int)controller.SelectedTool;
                // Dark ink stays legible directly on parchment.
                icons[i].color = selected && i == 0
                    ? Color.Lerp(MapAnnotationController.GetPlayerColor(controller.LocalPlayerSlot), Color.black, .25f)
                    : new Color32(58, 51, 47, 255);
                if (i < selectionMarks.Length)
                {
                    selectionMarks[i].color = icons[i].color;
                    selectionMarks[i].enabled = selected;
                }
            }
        }
    }
}
