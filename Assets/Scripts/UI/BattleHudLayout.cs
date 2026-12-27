using UnityEngine;

namespace TheLastArk.UI
{
    /// <summary>Battle-only spacing; the shared exploration HUD keeps its map layout.</summary>
    public static class BattleHudLayout
    {
        public const float TrayHeight = 360f;
        public const float TrayWidth = 1320f;
        public const float SkillSize = 110f;

        public static void Apply(Transform canvas, bool diceMode)
        {
            if (canvas == null) return;
            var hud = canvas.Find("ExplorationHUD");
            if (hud != null) StyleHeader(hud);

            var tray = canvas.Find("BattleSkillTray") as RectTransform;
            if (tray == null) return;
            var trayImage = tray.GetComponent<UnityEngine.UI.Image>();
            if (trayImage != null)
            {
                trayImage.color = ManagementTheme.Background;
                trayImage.raycastTarget = true;
                CommonMenuSkin.Frame(tray);
            }
            tray.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, TrayWidth);
            tray.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, diceMode ? TrayHeight : 272f);
            FitTrayToCanvas(tray, canvas as RectTransform);
            ApplySkillGrid(tray, diceMode);
            // The battle tray displays the dice themselves; the old AP/count card is redundant.
            tray.Find("ActionPoints")?.gameObject.SetActive(false);
            Set(tray, "CommandDivider", new Vector2(-140f, 0f), height: diceMode ? 324f : 240f);
            Set(tray, "TurnEndButton", new Vector2(-70f, 97f), scale: 0.85f);
            var clock = canvas.GetComponentInChildren<BattleTurnClock>(true);
            if (clock != null) clock.DockToTray(tray);
            var accent = tray.Find("TrayAccent") as RectTransform;
            if (accent != null) accent.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, TrayWidth);
            var turn = tray.Find("TurnEndButton");
            if (turn != null && turn.Find("TurnEndLabel") == null)
            {
                var label = new GameObject("TurnEndLabel", typeof(RectTransform), typeof(TMPro.TextMeshProUGUI));
                label.transform.SetParent(turn, false);
                var text = label.GetComponent<TMPro.TextMeshProUGUI>();
                text.rectTransform.anchorMin = text.rectTransform.anchorMax = new Vector2(0.5f, 0f);
                text.rectTransform.sizeDelta = new Vector2(110f, 26f);
                text.rectTransform.anchoredPosition = new Vector2(0f, -10f);
                text.text = "턴 종료"; text.fontSize = 20f;
                text.alignment = TMPro.TextAlignmentOptions.Center;
                text.color = new Color(0.88f, 0.82f, 0.66f); text.raycastTarget = false;
                TMPFontManager.ApplyFont(text);
            }
        }

        private static void StyleHeader(Transform hud)
        {
            hud.Find("BattleTopFrame")?.gameObject.SetActive(false);
            hud.Find("MapFrame")?.gameObject.SetActive(false);
            if (hud.Find("BattleHeader") == null)
            {
                var header = CommonMenuSkin.FramedPanel("BattleHeader", hud, ManagementTheme.Background);
                ManagementTheme.Top(header, 10, 78, 18, 18);
                header.SetAsFirstSibling();
                var title = ManagementTheme.Label(header, "전투", 31, ManagementTheme.Text);
                ManagementTheme.Place(title.rectTransform, Vector2.zero, Vector2.up, new Vector2(22, 2), new Vector2(104, -2));
                var coin = ManagementTheme.Rect("Coin", header).gameObject.AddComponent<UnityEngine.UI.Image>();
                coin.sprite = Resources.Load<Sprite>("UI/icon_gold");
                coin.preserveAspect = true; coin.raycastTarget = false;
                ManagementTheme.Place(coin.rectTransform, new Vector2(0,.5f), new Vector2(0,.5f),
                    new Vector2(110,-16), new Vector2(142,16));
                BattleEnemyInspection.Create(header);
            }
            Set(hud, "GoldText", new Vector2(168f, -49f));
            Set(hud, "ResourcePanel", new Vector2(306f, -14f), height: 68f);
            Set(hud, "ResourcePanel/TrainHpTrack", new Vector2(0f, 8f), height: 8f);
            Set(hud, "Consumables", new Vector2(572f, -48f), scale: .72f);
            var slots = hud.Find("Consumables");
            if (slots != null)
            {
                foreach (Transform slot in slots)
                {
                    var background = slot.GetComponent<UnityEngine.UI.Image>();
                    if (background != null) CommonMenuSkin.Sliced(background, CommonMenuSkin.Slot);
                }
            }
            Set(hud, "ManagementIcons", new Vector2(-40f, -49f), scale: .70f);
        }

        public static void FitTrayToCanvas(RectTransform tray, RectTransform canvas)
        {
            if (tray == null || canvas == null || canvas.rect.height <= 0f) return;
            // Preserve the ally column when a narrower viewport has less horizontal space.
            float scale = Mathf.Min(1f, (canvas.rect.width / canvas.rect.height) / (16f / 9f));
            tray.localScale = Vector3.one * scale;
        }

        public static void ApplySkillGrid(Transform tray, bool diceMode)
        {
            var grid = tray.Find("SkillGrid") as RectTransform;
            if (grid == null) return;
            grid.anchorMin = grid.anchorMax = Vector2.zero;
            grid.pivot = Vector2.zero;
            grid.anchoredPosition = new Vector2(18f, 6f);
            grid.sizeDelta = new Vector2(1152f, 256f);
            var row = grid.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            if (row != null) row.spacing = 12f;
            foreach (var group in grid.GetComponentsInChildren<UnityEngine.UI.GridLayoutGroup>(true))
            {
                float width = 279f;
                var rect = group.transform as RectTransform;
                rect.sizeDelta = new Vector2(width, 256f);
                group.cellSize = Vector2.one * SkillSize;
                group.spacing = Vector2.one * 8f;
                group.padding.top = 28;
                group.padding.left = Mathf.RoundToInt((width - SkillSize * 2f - 8f) * 0.5f);
                group.constraint = UnityEngine.UI.GridLayoutGroup.Constraint.FixedColumnCount;
                group.constraintCount = 2;
                var surface = group.GetComponent<UnityEngine.UI.Image>() ?? group.gameObject.AddComponent<UnityEngine.UI.Image>();
                surface.color = new Color(0.035f, 0.065f, 0.09f, 0.8f);
                surface.raycastTarget = false;
                var name = group.transform.Find("CharacterName") as RectTransform;
                if (name != null)
                {
                    name.anchoredPosition = new Vector2(0f, -12f);
                    name.sizeDelta = new Vector2(width - 8f, 24f);
                    var label = name.GetComponent<TMPro.TextMeshProUGUI>();
                    if (label != null) { label.fontSize = 18f; label.enableAutoSizing = false; label.overflowMode = TMPro.TextOverflowModes.Ellipsis; }
                }
                var accent = group.transform.Find("GroupAccent") as RectTransform;
                if (accent != null)
                {
                    accent.anchoredPosition = new Vector2(width * 0.5f, -25f);
                    accent.sizeDelta = new Vector2(width - 8f, 1f);
                }
                foreach (var slot in group.GetComponentsInChildren<global::UI.SkillSlotUI>(true)) StyleSkillSlot(slot);
            }
        }

        private static void StyleSkillSlot(global::UI.SkillSlotUI slot)
        {
            var background = slot.transform.Find("CostBackground") as RectTransform;
            if (background == null) return;
            background.anchorMin = Vector2.zero; background.anchorMax = new Vector2(1f, 0f);
            background.pivot = new Vector2(0.5f, 0f);
            background.sizeDelta = new Vector2(0f, 28f);
            background.anchoredPosition = Vector2.zero;
            var image = background.GetComponent<UnityEngine.UI.Image>();
            if (image != null) { image.sprite = null; image.color = new Color(0.025f, 0.055f, 0.08f, 0.94f); image.raycastTarget = false; }
            var text = background.Find("CostText") as RectTransform;
            if (text != null)
            {
                text.anchorMin = Vector2.zero; text.anchorMax = Vector2.one;
                text.offsetMin = new Vector2(2f, 1f); text.offsetMax = new Vector2(-2f, -1f);
                var label = text.GetComponent<TMPro.TextMeshProUGUI>();
                if (label != null) { label.fontSize = 14f; label.fontSizeMax = 14f; label.fontSizeMin = 12f; label.enableAutoSizing = true; label.raycastTarget = false; }
            }
        }

        private static void Set(Transform parent, string path, Vector2 position, float height = -1f, float scale = 1f)
        {
            var rect = parent.Find(path) as RectTransform;
            if (rect == null) return;
            rect.anchoredPosition = position;
            rect.localScale = Vector3.one * scale;
            if (height >= 0f) rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
        }
    }
}
