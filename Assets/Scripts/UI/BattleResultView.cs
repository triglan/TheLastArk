using System.Collections.Generic;
using System.Linq;
using TheLastArk.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UI
{
    // Drawn once, after the battle manager has settled the encounter.
    internal sealed class BattleResultView
    {
        private static readonly Color Ink = new Color32(20, 32, 38, 255);
        private static readonly Color Brass = new Color32(237, 198, 123, 255);
        private static readonly Color Coral = new Color32(244, 147, 131, 255);
        private readonly RectTransform body;
        private readonly Color accent;
        private readonly RectTransform veil, window;
        private readonly bool victory;
        // Small face crops of the crew illustrations keep a result screen from loading the full-resolution paintings.
        private readonly Dictionary<string, Sprite> crewArt = Resources.LoadAll<Sprite>("UI/BattleResults/CrewCards")
            .ToDictionary(sprite => sprite.name);
        internal Button Exit { get; }
        internal TextMeshProUGUI ExitLabel { get; }

        internal BattleResultView(Canvas canvas, bool won, BattleManager battle)
        {
            victory = won;
            accent = won ? Brass : Coral;
            veil = ManagementTheme.Panel(won ? "VictoryOverlay" : "DefeatOverlay", canvas.transform, new Color(.019f, .033f, .045f, won ? .78f : .93f));
            RectTransform caption;
            if (won)
            {
                var bounds = ManagementTheme.Rect("RewardBounds", veil);
                Place(bounds, .04f, .17f, .96f, .83f);
                window = CommonMenuSkin.FramedPanel("VictoryCard", bounds, Ink);
                FitCard(window);
                body = ManagementTheme.Rect("RewardList", window);
                Place(body, .08f, .055f, .92f, .95f);
                caption = ManagementTheme.Rect("Outcome", body);
                Place(caption, 0, .73f, 1, 1);
                Rule(body, .72f);
            }
            else
            {
                window = CommonMenuSkin.FramedPanel("DefeatCard", veil, Ink);
                Place(window, .065f, .105f, .935f, .895f);
                var poster = ManagementTheme.Rect("OutcomeArt", window);
                Place(poster, 0, 0, .425f, 1);
                Cover(poster, Resources.Load<Sprite>("UI/BattleResults/Defeat"));
                caption = ManagementTheme.Panel("Outcome", poster, new Color(.025f, .05f, .065f, .89f));
                Place(caption, 0, 0, 1, .28f);
                ManagementTheme.Top(ManagementTheme.Panel("Rule", caption, accent), 0, 3);
                body = ManagementTheme.Rect("Report", window);
                ManagementTheme.Place(body, new Vector2(.425f, 0), Vector2.one, new Vector2(42, 32), new Vector2(-42, -30));
                Label(body, "전투 정산", 42, ManagementTheme.Text, 0, .884f, 1, 1).fontStyle = FontStyles.Bold;
                Rule(body, .866f);
            }
            var context = new List<string>();
            var node = RunManager.Instance.CurrentNode;
            if (node != null)
            {
                string kind = node.nodeType == NodeType.Boss ? "보스 전투" : node.nodeType == NodeType.Elite ? "정예 전투" : "일반 전투";
                context.Add($"{node.floor}층  ·  {kind}");
            }
            if (battle != null) context.Add($"{battle.TurnNumber}턴");
            Label(caption, string.Join("    /    ", context), 21, accent, .065f, .70f, .96f, .93f);
            var outcome = Label(caption, won ? "전투 승리" : "전투 패배", 66, ManagementTheme.Text, .06f, .24f, .96f, .72f);
            outcome.fontStyle = FontStyles.Bold;
            var crew = battle?.playerParty;
            if (crew != null)
            {
                int total = crew.Count(c => c?.status != null);
                int alive = crew.Count(c => c?.status != null && c.status.currentHp > 0);
                if (total > 0) Label(caption, $"생존 승무원   {alive} / {total}", 23, ManagementTheme.Text, .065f, .06f, .96f, .27f);
            }

            Exit = CommonMenuSkin.CommandButton(body, "ExitButton", "지도로 돌아가기", null, true);
            Place((RectTransform)Exit.transform, 0, 0, 1, won ? .115f : .095f);
            ExitLabel = Exit.GetComponentInChildren<TextMeshProUGUI>();
            ExitLabel.fontSize = 25;
        }

        private static void FitCard(RectTransform rect)
        {
            var fit = rect.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = .75f;
        }

        internal void ShowGold(int earned, int credited)
        {
            var row = ManagementTheme.Panel("GoldItem", body, ManagementTheme.Surface);
            Place(row, 0, victory ? .51f : .64f, 1, victory ? .67f : .85f);
            var coin = ManagementTheme.Rect("Coin", row).gameObject.AddComponent<Image>();
            Place(coin.rectTransform, .035f, .19f, .16f, .81f);
            coin.sprite = Resources.Load<Sprite>("UI/icon_gold");
            coin.preserveAspect = true;
            coin.raycastTarget = false;
            Label(row, "골드", 25, ManagementTheme.Text, .20f, .18f, .45f, .82f);
            Label(row, $"+{earned + credited:N0} G", 32, Brass, .45f, .18f, .95f, .82f).alignment = TextAlignmentOptions.MidlineRight;
            if (credited > 0 && earned > 0)
                row.gameObject.AddComponent<BattleHoverTooltip>().SetContent($"승리 보상 {earned:N0} G  ·  적 처치 {credited:N0} G");
        }

        internal void CrewReward(List<CharacterData> candidates, int amount, bool afterGold, System.Action<CharacterData> receive)
        {
            float top = afterGold ? .49f : .67f;
            var row = ManagementTheme.Panel("CrewReward", body, ManagementTheme.Raised);
            Place(row, 0, top - .16f, 1, top);
            var crewIcon = ManagementTheme.Rect("CrewIcon", row).gameObject.AddComponent<Image>();
            Place(crewIcon.rectTransform, .035f, .19f, .16f, .81f);
            crewIcon.sprite = Resources.Load<Sprite>("UI/CrewCount");
            crewIcon.preserveAspect = true;
            crewIcon.raycastTarget = false;
            var title = Label(row, "승무원 카드", 25, ManagementTheme.Text, .20f, .18f, .72f, .82f);
            var value = Label(row, $"{amount}장  ›", 24, Brass, .71f, .18f, .96f, .82f);
            value.alignment = TextAlignmentOptions.MidlineRight;
            var open = row.gameObject.AddComponent<Button>();
            ManagementTheme.StyleButton(open);

            var popup = ManagementTheme.Panel("CrewChoicePopup", veil, new Color(.026f, .043f, .055f, .82f));
            var heading = Label(popup, "승무원 선택", 46, ManagementTheme.Text, .1f, .77f, .9f, .89f);
            heading.fontStyle = FontStyles.Bold;
            heading.alignment = TextAlignmentOptions.Center;
            var cards = ManagementTheme.Rect("CrewCards", popup);
            Place(cards, .09f, .275f, .91f, .745f);
            int rows = candidates.Count > 4 ? 2 : 1;
            int cols = Mathf.CeilToInt(candidates.Count / (float)rows);
            bool received = false;
            Button firstChoice = null;
            for (int i = 0; i < candidates.Count; i++)
            {
                var candidate = candidates[i];
                int r = i / cols, c = i % cols;
                int inRow = Mathf.Min(cols, candidates.Count - r * cols);
                float cell = 1f / Mathf.Max(3, cols);
                float left = .5f + (c - inRow * .5f) * cell;
                var slot = ManagementTheme.Rect("Slot", cards);
                ManagementTheme.Place(slot, new Vector2(left, 1f - (r + 1f) / rows), new Vector2(left + cell, 1f - (float)r / rows),
                    new Vector2(8, 4), new Vector2(-8, -4));
                var card = CommonMenuSkin.FramedPanel("Choice_" + candidate.DataId, slot, ManagementTheme.Raised);
                FitCard(card);
                var art = ManagementTheme.Rect("Portrait", card);
                Place(art, .028f, .19f, .972f, .98f);
                crewArt.TryGetValue(candidate.DataId, out var portrait);
                Cover(art, portrait != null ? portrait : candidate.PortraitSprite);
                Label(card, candidate.DisplayName, 27, ManagementTheme.Text, .03f, .012f, .97f, .18f).alignment = TextAlignmentOptions.Center;
                var choose = card.gameObject.AddComponent<Button>();
                ManagementTheme.StyleButton(choose);
                if (firstChoice == null) firstChoice = choose;
                choose.onClick.AddListener(() =>
                {
                    if (received || !popup.gameObject.activeInHierarchy) return;
                    received = true;
                    receive(candidate);
                    title.text = candidate.DisplayName;
                    value.text = $"{amount}장 획득";
                    open.interactable = false;
                    Close();
                });
            }
            var skip = CommonMenuSkin.CommandButton(popup, "SkipCrew", "보상 받지 않기", Close);
            Place((RectTransform)skip.transform, .405f, .15f, .595f, .225f);
            popup.gameObject.SetActive(false);
            open.onClick.AddListener(() =>
            {
                if (received || !window.gameObject.activeInHierarchy) return;
                window.gameObject.SetActive(false);
                popup.gameObject.SetActive(true);
                firstChoice?.Select();
            });
            void Close()
            {
                popup.gameObject.SetActive(false);
                window.gameObject.SetActive(true);
                (received ? Exit : open).Select();
            }
        }

        internal void NoRewards()
        {
            Label(body, "획득한 보상 없음", 34, ManagementTheme.Text, 0, victory ? .44f : .65f, 1, victory ? .66f : .84f);
        }

        private RectTransform PartySection()
        {
            Rule(body, .595f);
            Label(body, "승무원 상태", 28, ManagementTheme.Text, 0, .488f, .65f, .588f);
            var area = ManagementTheme.Rect("CrewCards", body);
            Place(area, 0, .135f, 1, .48f);
            return area;
        }

        private void PartyTile(RectTransform area, CharacterData data, int index, int count, string detail, bool downed)
        {
            int rows = count > 4 ? 2 : 1;
            int columns = Mathf.Max(3, Mathf.CeilToInt((float)count / rows));
            int col = index % columns, row = index / columns;
            var tile = ManagementTheme.Panel("Crew_" + data.DataId, area, ManagementTheme.Surface);
            ManagementTheme.Place(tile, new Vector2((float)col / columns, 1f - (float)(row + 1) / rows),
                new Vector2((float)(col + 1) / columns, 1f - (float)row / rows),
                new Vector2(col == 0 ? 0 : 5, rows == 1 ? 0 : 3), new Vector2(col + 1 == columns ? 0 : -5, rows == 1 ? 0 : -3));
            var art = ManagementTheme.Rect("Portrait", tile);
            if (rows == 1)
            {
                Place(art, 0, .34f, 1, 1);
                Label(tile, data.DisplayName, 24, ManagementTheme.Text, .04f, .145f, .96f, .335f).alignment = TextAlignmentOptions.Center;
                Label(tile, detail, 18, ManagementTheme.Muted, .03f, .01f, .97f, .16f).alignment = TextAlignmentOptions.Center;
            }
            else
            {
                Place(art, 0, 0, .40f, 1);
                Label(tile, data.DisplayName, 19, ManagementTheme.Text, .43f, .45f, .99f, .92f);
                Label(tile, detail, 16, ManagementTheme.Muted, .43f, .08f, .99f, .44f);
            }
            crewArt.TryGetValue(data.DataId ?? "", out var illustration);
            var image = Cover(art, illustration != null ? illustration : data.PortraitSprite);
            if (downed && image != null) image.color = new Color32(167, 177, 186, 255);
        }

        internal void PartyStatus(BattleManager battle)
        {
            var crew = battle?.playerParty?.FindAll(c => c?.status?.origin != null);
            if (crew == null || crew.Count == 0) return;
            var area = PartySection();
            for (int i = 0; i < crew.Count; i++)
            {
                var status = crew[i].status;
                PartyTile(area, status.origin, i, crew.Count, status.currentHp <= 0 ? "전투 불능" : $"체력 {status.currentHp:0} / {status.FinalMaxHp:0}", status.currentHp <= 0);
            }
        }

        private static Image Cover(RectTransform rect, Sprite sprite)
        {
            if (sprite == null) return null;
            rect.gameObject.AddComponent<RectMask2D>();
            var image = ManagementTheme.Rect("Art", rect).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            var fit = image.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = sprite.rect.width / sprite.rect.height;
            return image;
        }

        private static TextMeshProUGUI Label(Transform parent, string text, float size, Color color, float left, float bottom, float right, float top)
        {
            var label = ManagementTheme.Label(parent, text, size, color);
            Place(label.rectTransform, left, bottom, right, top);
            label.enableAutoSizing = true;
            label.fontSizeMin = Mathf.Min(16, size);
            label.fontSizeMax = size;
            return label;
        }

        private static void Rule(RectTransform parent, float y)
        {
            var line = ManagementTheme.Panel("Rule", parent, ManagementTheme.Line);
            ManagementTheme.Place(line, new Vector2(0, y), new Vector2(1, y), Vector2.zero, Vector2.up * 2);
        }

        private static void Place(RectTransform rect, float left, float bottom, float right, float top)
            => ManagementTheme.Place(rect, new Vector2(left, bottom), new Vector2(right, top));
    }
}
