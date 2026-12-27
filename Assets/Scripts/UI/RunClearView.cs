using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TheLastArk.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UI
{
    /// <summary>
    /// 최종 보스 승리 후 엔딩. 항해 기록 정산 → 기억 정산 순서로 보여줍니다.
    /// 화면을 클릭하면 진행 중인 연출을 바로 끝냅니다.
    /// </summary>
    internal sealed class RunClearView
    {
        private const string EndingArtPath = "UI/BattleResults/Ending";
        private const string FallbackArtPath = "UI/BattleResults/Victory";
        private const string IconFolder = "UI/BattleResults/Icons/";
        private const float RowInterval = 0.15f;
        private const float RowFadeSeconds = 0.25f;
        private const float CountSeconds = 0.4f;
        // 엔딩 그림을 세로 포스터로 자를 때 기관차가 잘리지 않도록 왼쪽으로 치우쳐 자릅니다 (0 = 왼쪽 끝, 0.5 = 가운데).
        private const float EndingArtFocusX = 0.2f;
        private const float TotalCountSeconds = 0.7f;

        private static readonly Color Veil = new Color(.012f, .02f, .028f, 1f);
        private static readonly Color Ink = new Color32(20, 32, 38, 255);
        private static readonly Color Brass = new Color32(237, 198, 123, 255);
        private static readonly Color MemoryBlue = new Color32(120, 190, 255, 255);

        private readonly MonoBehaviour host;
        private readonly RectTransform root;
        private readonly RunClearSummary summary;
        private readonly Action onExit;
        private readonly Sprite endingArt;
        private readonly Dictionary<string, Sprite> crewArt = Resources.LoadAll<Sprite>("UI/BattleResults/CrewCards")
            .ToDictionary(sprite => sprite.name);
        private bool skip;

        internal RunClearView(MonoBehaviour host, Canvas canvas, RunClearSummary summary, Action onExit)
        {
            this.host = host;
            this.summary = summary ?? new RunClearSummary();
            this.onExit = onExit;
            endingArt = Resources.Load<Sprite>(EndingArtPath);
            root = ManagementTheme.Panel("RunClearOverlay", canvas.transform, Veil);
            host.StartCoroutine(Record());
        }

        // ── 항해 기록과 기억 정산 ──────────────────────────────────
        private IEnumerator Record()
        {
            var window = CommonMenuSkin.FramedPanel("RunClearCard", root, Ink);
            Place(window, .065f, .105f, .935f, .895f);

            var poster = ManagementTheme.Rect("Poster", window);
            Place(poster, 0, 0, .425f, 1);
            if (endingArt != null) Cover(poster, endingArt, EndingArtFocusX);
            else Cover(poster, Resources.Load<Sprite>(FallbackArtPath));
            BuildCrew(poster);
            var caption = ManagementTheme.Panel("Outcome", poster, new Color(.025f, .05f, .065f, .89f));
            Place(caption, 0, 0, 1, .25f);
            ManagementTheme.Top(ManagementTheme.Panel("Rule", caption, Brass), 0, 3);
            Label(caption, $"최종 보스 격파    /    {summary.floor}층", 21, Brass, .065f, .70f, .96f, .93f);
            Label(caption, "항해 완료", 66, ManagementTheme.Text, .06f, .24f, .96f, .72f).fontStyle = FontStyles.Bold;
            Label(caption, "방주가 종착지에 닿았습니다", 23, ManagementTheme.Text, .065f, .06f, .96f, .27f);

            var body = ManagementTheme.Rect("Record", window);
            ManagementTheme.Place(body, new Vector2(.425f, 0), Vector2.one, new Vector2(42, 32), new Vector2(-42, -30));
            Label(body, "항해 기록", 42, ManagementTheme.Text, 0, .884f, .6f, 1).fontStyle = FontStyles.Bold;
            Label(body, "획득 기억", 20, ManagementTheme.Muted, .6f, .884f, 1, 1).alignment = TextAlignmentOptions.MidlineRight;
            Rule(body, .866f);

            var rows = new List<(CanvasGroup group, TextMeshProUGUI value, int count, string suffix, TextMeshProUGUI memory, int gain)>();
            void Row(string icon, string label, int count, string suffix, int gain, bool hasMemory = true)
            {
                float top = .845f - rows.Count * .097f;
                var row = ManagementTheme.Panel("Row_" + label, body, ManagementTheme.Surface);
                Place(row, 0, top - .085f, 1, top);
                var group = row.gameObject.AddComponent<CanvasGroup>();
                group.alpha = 0f;
                var image = ManagementTheme.Rect("Icon", row).gameObject.AddComponent<Image>();
                Place(image.rectTransform, .02f, .14f, .09f, .86f);
                image.sprite = RowIcon(icon);
                image.preserveAspect = true;
                image.raycastTarget = false;
                Label(row, label, 24, ManagementTheme.Text, .12f, .15f, .5f, .85f);
                var value = Label(row, count < 0 ? "" : "0" + suffix, 26, ManagementTheme.Text, .5f, .15f, .72f, .85f);
                value.alignment = TextAlignmentOptions.MidlineRight;
                TextMeshProUGUI memory = null;
                if (hasMemory)
                {
                    memory = Label(row, "+0", 26, MemoryBlue, .74f, .15f, .97f, .85f);
                    memory.alignment = TextAlignmentOptions.MidlineRight;
                }
                rows.Add((group, value, count, suffix, memory, gain));
            }

            Row("Floor", "도달한 층", summary.floor, "층", summary.floorMemory);
            Row("Battle", "일반 전투 승리", summary.normalWins, "회", summary.normalMemory);
            Row("Elite", "정예 전투 승리", summary.eliteWins, "회", summary.eliteMemory);
            Row("Boss", "보스 처치", summary.bossWins, "회", summary.bossMemory);
            if (summary.bonusMemory > 0) Row("Bonus", "방주 특전 보너스", -1, "", summary.bonusMemory);
            Row("Gold", "보유 골드", summary.gold, " G", 0, false);

            Rule(body, .255f);
            var totalGroup = ManagementTheme.Rect("Total", body).gameObject.AddComponent<CanvasGroup>();
            var total = (RectTransform)totalGroup.transform;
            Place(total, 0, .115f, 1, .245f);
            totalGroup.alpha = 0f;
            var shard = ManagementTheme.Rect("Shard", total).gameObject.AddComponent<Image>();
            Place(shard.rectTransform, .0f, .35f, .07f, .95f);
            shard.sprite = Resources.Load<Sprite>("Ark/Art/MemoryShard");
            shard.preserveAspect = true;
            shard.raycastTarget = false;
            Label(total, "획득한 기억", 30, ManagementTheme.Text, .09f, .35f, .55f, .95f).fontStyle = FontStyles.Bold;
            var totalValue = Label(total, "+0", 48, Brass, .55f, .3f, .97f, 1f);
            totalValue.alignment = TextAlignmentOptions.MidlineRight;
            totalValue.fontStyle = FontStyles.Bold;
            var balance = Label(total, $"보유 기억  {summary.memoryBefore:N0}", 20, ManagementTheme.Muted, .09f, 0f, .97f, .32f);
            balance.alignment = TextAlignmentOptions.MidlineRight;

            var exit = CommonMenuSkin.CommandButton(body, "ExitButton", "메인 메뉴로", null, true);
            Place((RectTransform)exit.transform, 0, 0, 1, .095f);
            exit.GetComponentInChildren<TextMeshProUGUI>().fontSize = 25;
            var exitGroup = exit.gameObject.AddComponent<CanvasGroup>();
            exitGroup.alpha = 0f;
            exit.interactable = false;
            bool leaving = false;
            exit.onClick.AddListener(() =>
            {
                if (leaving || !exit.interactable) return;
                leaving = true;
                exit.interactable = false;
                onExit?.Invoke();
            });

            // 연출: 줄이 하나씩 나타나며 숫자가 올라가고, 마지막에 기억 합계와 보유 기억이 갱신됩니다.
            skip = false;
            yield return Wait(.35f);
            foreach (var row in rows)
            {
                host.StartCoroutine(RevealRow(row.group, row.value, row.count, row.suffix, row.memory, row.gain));
                yield return Wait(RowInterval);
            }
            yield return Wait(RowFadeSeconds + CountSeconds);
            yield return Fade(totalGroup, RowFadeSeconds);
            yield return Count(TotalCountSeconds, v => totalValue.text = $"+{Mathf.RoundToInt(v * summary.memoryEarned):N0}");
            int after = summary.memoryBefore + summary.memoryEarned;
            balance.text = $"보유 기억  {summary.memoryBefore:N0}  →  <color=#{ColorUtility.ToHtmlStringRGB(MemoryBlue)}>{after:N0}</color>";
            yield return Fade(exitGroup, RowFadeSeconds);
            exit.interactable = true;
            exit.Select();
        }

        private IEnumerator RevealRow(CanvasGroup group, TextMeshProUGUI value, int count, string suffix, TextMeshProUGUI memory, int gain)
        {
            yield return Fade(group, RowFadeSeconds);
            yield return Count(CountSeconds, v =>
            {
                if (count >= 0) value.text = $"{Mathf.RoundToInt(v * count):N0}{suffix}";
                if (memory != null) memory.text = $"+{Mathf.RoundToInt(v * gain):N0}";
            });
        }

        // 런 클리어 전용 아이콘(UI/BattleResults/Icons/<이름>)이 있으면 쓰고, 없으면 기존 아이콘으로 대신합니다.
        private static Sprite RowIcon(string name)
        {
            var own = Resources.Load<Sprite>(IconFolder + name);
            if (own != null) return own;
            switch (name)
            {
                case "Floor": return Resources.Load<Sprite>("UI/Node_Start");
                case "Battle": return Resources.Load<Sprite>("Map/node_battle") ?? Resources.Load<Sprite>("UI/Node_Enemy");
                case "Elite": return Resources.Load<Sprite>("Map/node_elite") ?? Resources.Load<Sprite>("UI/Node_Elite");
                case "Boss": return Resources.Load<Sprite>("UI/Node_Boss_1");
                case "Gold": return Resources.Load<Sprite>("UI/icon_gold");
                default: return Resources.Load<Sprite>("Ark/Art/MemoryShard");
            }
        }

        private void BuildCrew(RectTransform poster)
        {
            var crew = summary.crew.FindAll(c => c?.origin != null);
            if (crew.Count == 0) return;
            var strip = ManagementTheme.Rect("Crew", poster);
            Place(strip, .04f, .80f, .96f, .965f);
            float width = 1f / Mathf.Max(4, crew.Count);
            float start = .5f - crew.Count * width * .5f;
            for (int i = 0; i < crew.Count; i++)
            {
                var status = crew[i];
                bool downed = status.currentHp <= 0;
                var tile = CommonMenuSkin.FramedPanel("Crew_" + status.origin.DataId, strip, Ink);
                ManagementTheme.Place(tile, new Vector2(start + i * width, 0), new Vector2(start + (i + 1) * width, 1), new Vector2(4, 0), new Vector2(-4, 0));
                var art = ManagementTheme.Rect("Portrait", tile);
                Place(art, .04f, .22f, .96f, .97f);
                crewArt.TryGetValue(status.origin.DataId ?? "", out var portrait);
                var image = Cover(art, portrait != null ? portrait : status.origin.PortraitSprite);
                if (downed && image != null) image.color = new Color32(120, 128, 136, 255);
                var name = Label(tile, downed ? "전투 불능" : status.origin.DisplayName, 16, downed ? ManagementTheme.Danger : ManagementTheme.Text, .03f, .01f, .97f, .21f);
                name.alignment = TextAlignmentOptions.Center;
            }
        }

        // ── 연출 보조 ──────────────────────────────────────────────
        private bool SkipRequested()
        {
            if (!skip && Input.GetMouseButtonDown(0)) skip = true;
            return skip;
        }

        private IEnumerator Wait(float seconds)
        {
            for (float t = 0f; t < seconds && !SkipRequested(); t += Time.unscaledDeltaTime) yield return null;
        }

        private IEnumerator Fade(CanvasGroup group, float seconds)
        {
            for (float t = 0f; t < seconds && !SkipRequested(); t += Time.unscaledDeltaTime)
            {
                group.alpha = t / seconds;
                yield return null;
            }
            group.alpha = 1f;
        }

        private IEnumerator Count(float seconds, Action<float> apply)
        {
            for (float t = 0f; t < seconds && !SkipRequested(); t += Time.unscaledDeltaTime)
            {
                apply(1f - Mathf.Pow(1f - t / seconds, 3f));
                yield return null;
            }
            apply(1f);
        }

        private static Image Cover(RectTransform rect, Sprite sprite, float focusX = .5f)
        {
            if (sprite == null) return null;
            rect.gameObject.AddComponent<RectMask2D>();
            var image = ManagementTheme.Rect("Art", rect).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            var fit = image.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = sprite.rect.width / sprite.rect.height;
            // 부모를 넘친 만큼이 pivot 비율로 양쪽에 나뉘므로, pivot이 보이는 영역의 위치를 정합니다.
            image.rectTransform.pivot = new Vector2(focusX, .5f);
            return image;
        }

        private static TextMeshProUGUI Label(Transform parent, string text, float size, Color color, float left, float bottom, float right, float top)
        {
            var label = ManagementTheme.Label(parent, text, size, color);
            Place(label.rectTransform, left, bottom, right, top);
            label.enableAutoSizing = true;
            label.fontSizeMin = Mathf.Min(14, size);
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
