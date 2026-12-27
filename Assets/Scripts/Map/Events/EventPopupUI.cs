using System;
using System.Collections.Generic;
using TheLastArk.Map.Events;
using TheLastArk.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class EventPopupUI : MonoBehaviour
{
    private const float IllustrationShare = .59f;
    private const float ChoiceHeight = 90;
    private const float RowSpacing = 10;

    private GameEventData currentEvent;
    private Action onClose;
    private Action<EventOption> payCost;
    private RectTransform story;
    private RectTransform choiceList;
    private RectTransform resultFooter;
    private ScrollRect readingScroll;
    private TextMeshProUGUI selectedAction;
    private TextMeshProUGUI narrative;
    private TextMeshProUGUI rewardText;
    private bool resolved;
    private bool closed;

    public static EventPopupUI Show(GameEventData eventData, Action closeCallback = null)
    {
        return Show(eventData, closeCallback, option =>
        {
            if (option.requirementType == EventRequirementType.RequireGold)
                TheLastArk.Managers.ResourceManager.Instance.SpendGold(option.requirementValue);
        });
    }

    internal static EventPopupUI Show(GameEventData eventData, Action closeCallback, Action<EventOption> payCost)
    {
        var popup = new GameObject("EventPopup").AddComponent<EventPopupUI>();
        popup.onClose = closeCallback;
        popup.payCost = payCost;
        popup.Build(eventData);
        return popup;
    }

    private void Build(GameEventData data)
    {
        currentEvent = data;
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = .5f;
        gameObject.AddComponent<GraphicRaycaster>();

        ManagementTheme.Panel("ModalBackdrop", transform, new Color(0.025f, .045f, .06f, .78f));
        var panel = CommonMenuSkin.FramedPanel("EventPanel", transform, ManagementTheme.Background);
        ManagementTheme.Place(panel, new Vector2(.045f, .095f), new Vector2(.955f, .905f));
        var inside = ManagementTheme.Rect("Interior", panel);
        inside.offsetMin = new Vector2(36, 32);
        inside.offsetMax = new Vector2(-36, -32);

        story = ManagementTheme.Rect("Story", inside);
        bool hasImage = data.eventImage != null;
        if (hasImage)
        {
            var gallery = ManagementTheme.Rect("Illustration", story);
            ManagementTheme.Place(gallery, Vector2.zero, new Vector2(IllustrationShare, 1));
            var art = ManagementTheme.Rect("EventImage", gallery);
            var image = art.gameObject.AddComponent<Image>();
            image.sprite = data.eventImage;
            image.preserveAspect = true;
            image.raycastTarget = false;
            var fit = art.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = image.sprite.rect.width / image.sprite.rect.height;
            CommonMenuSkin.Frame(art);
        }

        var reading = ManagementTheme.Scroll(story, "Reading", out var copy);
        ManagementTheme.Place(reading, new Vector2(hasImage ? IllustrationShare : 0, 0), Vector2.one,
            new Vector2(hasImage ? 36 : 0, 0), Vector2.zero);
        readingScroll = reading.GetComponent<ScrollRect>();
        copy.anchorMin = new Vector2(0, .5f);
        copy.anchorMax = new Vector2(1, .5f);
        copy.pivot = new Vector2(.5f, .5f);
        copy.anchoredPosition = Vector2.zero;
        Stack(copy, 18);
        var title = FlowLabel(copy, data.eventTitle, 43, ManagementTheme.Text);
        title.fontStyle = FontStyles.Bold;
        var divider = ManagementTheme.Panel("Divider", copy, ManagementTheme.Gold);
        divider.GetComponent<Image>().raycastTarget = false;
        ManagementTheme.Height(divider, 2);
        selectedAction = FlowLabel(copy, "", 23, ManagementTheme.Gold);
        selectedAction.gameObject.SetActive(false);
        narrative = FlowLabel(copy, data.eventDescription, 24, new Color32(209, 217, 216, 255));
        narrative.lineSpacing = 22;
        rewardText = FlowLabel(copy, "", 22, ManagementTheme.Cyan);
        rewardText.gameObject.SetActive(false);

        choiceList = ManagementTheme.Scroll(inside, "Choices", out var rows);
        Stack(rows, RowSpacing);
        int count = data.options == null ? 0 : data.options.Count;
        for (int i = 0; i < count; i += 2)
        {
            var row = ManagementTheme.Rect("Row", rows);
            ManagementTheme.RowLayout(row, 14);
            AddChoice(row, i);
            if (i + 1 < count)
                AddChoice(row, i + 1);
            else
                EqualColumn(ManagementTheme.Rect("Spacer", row));
        }

        resultFooter = ManagementTheme.Rect("ResultFooter", inside);
        var proceed = CommonMenuSkin.CommandButton(resultFooter, "Continue", "계속하기", Close);
        ManagementTheme.Place((RectTransform)proceed.transform, new Vector2(.68f, 0), Vector2.one);
        proceed.GetComponentInChildren<TMP_Text>().fontSize = 26;
        if (count == 0)
            ShowFooter(resultFooter, ChoiceHeight);
        else
            ShowFooter(choiceList, count > 2 ? ChoiceHeight * 2 + RowSpacing : ChoiceHeight);
        ReadFromStart();
    }

    private static void Stack(RectTransform parent, float spacing)
    {
        var layout = parent.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = spacing;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
    }

    private static TextMeshProUGUI FlowLabel(Transform parent, string value, float size, Color color)
    {
        var label = ManagementTheme.Label(parent, value, size, color, TextAlignmentOptions.TopLeft);
        label.overflowMode = TextOverflowModes.Overflow;
        return label;
    }

    private static LayoutElement EqualColumn(RectTransform column)
    {
        var element = column.gameObject.AddComponent<LayoutElement>();
        element.minWidth = element.preferredWidth = 0;
        element.flexibleWidth = 1;
        return element;
    }

    private void AddChoice(RectTransform row, int index)
    {
        var option = currentEvent.options[index];
        var button = CommonMenuSkin.CommandButton(row, "Choice_" + index, option.optionText,
            () => OnOptionSelected(index));
        var rect = (RectTransform)button.transform;
        EqualColumn(rect).minHeight = ChoiceHeight;
        Stack(rect, 1);
        var layout = rect.GetComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(30, 30, 9, 9);
        layout.childAlignment = TextAnchor.MiddleLeft;

        var label = button.GetComponentInChildren<TextMeshProUGUI>();
        label.fontSize = 27;
        label.overflowMode = TextOverflowModes.Overflow;
        label.alignment = TextAlignmentOptions.MidlineLeft;
        string requirement = GetRequirementText(option);
        string preview = GetOptionRewardPreviewText(option);
        if (requirement.Length > 0 || preview.Length > 0)
        {
            string separator = requirement.Length > 0 && preview.Length > 0 ? "   /   " : "";
            FlowLabel(rect, requirement + separator + preview, 20, ManagementTheme.Muted);
        }
    }

    private static string GetRequirementText(EventOption option)
    {
        switch (option.requirementType)
        {
            case EventRequirementType.RequireGold: return $"골드 {option.requirementValue} 필요";
            case EventRequirementType.RequireHP: return $"체력 {option.requirementValue} 필요";
            case EventRequirementType.RequireSense: return $"감각 {option.requirementValue} 필요";
            case EventRequirementType.RequireRelic: return $"{option.requirementDataID} 보유 필요";
            default: return "";
        }
    }

    private void ShowFooter(RectTransform footer, float height)
    {
        choiceList.gameObject.SetActive(footer == choiceList);
        resultFooter.gameObject.SetActive(footer == resultFooter);
        ManagementTheme.Place(footer, Vector2.zero, Vector2.right, Vector2.zero, new Vector2(0, height));
        story.offsetMin = new Vector2(0, height + 28);
    }

    private void OnOptionSelected(int index)
    {
        if (resolved || !Application.isPlaying) return;
        resolved = true;
        var option = currentEvent.options[index];
        payCost?.Invoke(option);
        var manager = EventManager.Instance;
        var outcome = manager.ResolveOutcome(option);
        manager.ApplyRewards(outcome);

        selectedAction.text = option.optionText;
        selectedAction.gameObject.SetActive(true);
        narrative.text = outcome.outcomeText;
        rewardText.text = GetRewardSummary(outcome);
        rewardText.gameObject.SetActive(rewardText.text.Length > 0);
        ShowFooter(resultFooter, ChoiceHeight);
        ReadFromStart();
    }

    private void ReadFromStart()
    {
        Canvas.ForceUpdateCanvases();
        readingScroll.StopMovement();
        readingScroll.verticalNormalizedPosition = 1;
    }

    private void Close()
    {
        if (closed || !Application.isPlaying) return;
        closed = true;
        onClose?.Invoke();
        Destroy(gameObject);
    }

    private string GetOptionRewardPreviewText(EventOption option)
    {
        if (option.outcomes == null || option.outcomes.Count == 0) return "";
        
        List<string> goodRewards = new List<string>();
        List<string> badRewards = new List<string>();

        foreach (var outcome in option.outcomes)
        {
            if (outcome.rewards == null) continue;
            foreach (var r in outcome.rewards)
            {
                string text = "";
                bool isGood = true;
                switch (r.rewardType)
                {
                    case EventRewardType.GainGold: text = $"골드 +{r.rewardValue}"; isGood = true; break;
                    case EventRewardType.LoseGold: text = $"골드 -{r.rewardValue}"; isGood = false; break;
                    case EventRewardType.HealHP: text = "체력 회복"; isGood = true; break;
                    case EventRewardType.TakeDamage: text = "체력 피해"; isGood = false; break;
                    case EventRewardType.TakeMentalDamage: text = "정신력 감소"; isGood = false; break;
                    case EventRewardType.GainCard: text = "카드 획득"; isGood = true; break;
                    case EventRewardType.GainRelic: text = "유물 획득"; isGood = true; break;
                    case EventRewardType.LoseRelic: text = "유물 소실"; isGood = false; break;
                    case EventRewardType.GainConsumable: text = "소모품 획득"; isGood = true; break;
                    case EventRewardType.UpgradeTrainCar: text = "기차 강화"; isGood = true; break;
                    case EventRewardType.DamageTrainCar: text = "기차 손상"; isGood = false; break;
                    case EventRewardType.UpgradeNextBattles: text = "강적 조우"; isGood = false; break;
                    case EventRewardType.GainActionPoints: text = "주사위 보너스"; isGood = true; break;
                }
                
                if (!string.IsNullOrEmpty(text))
                {
                    if (isGood) { if (!goodRewards.Contains(text)) goodRewards.Add(text); }
                    else { if (!badRewards.Contains(text)) badRewards.Add(text); }
                }
            }
        }

        List<string> allRewards = new List<string>();
        foreach (var b in badRewards) allRewards.Add($"<color=#F2ACA0>{b}</color>");
        foreach (var g in goodRewards) allRewards.Add($"<color=#A9D7DC>{g}</color>");

        if (allRewards.Count > 0)
        {
            return string.Join("  ·  ", allRewards);
        }
        return "";
    }

    private string GetRewardSummary(EventOutcome o)
    {
        if (o.rewards == null || o.rewards.Count == 0) return "";

        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        foreach (var r in o.rewards)
        {
            switch (r.rewardType)
            {
                case EventRewardType.HealHP:           sb.Append($"<color=#A6D4B6>모든 아군 체력 +{r.rewardValue}</color>\n"); break;
                case EventRewardType.TakeDamage:       sb.Append($"<color=#F2ACA0>모든 아군 체력 -{r.rewardValue}</color>\n"); break;
                case EventRewardType.GainGold:         sb.Append($"<color=#E5C78A>골드 +{r.rewardValue}</color>\n"); break;
                case EventRewardType.LoseGold:         sb.Append($"<color=#F2ACA0>골드 -{r.rewardValue}</color>\n"); break;
                case EventRewardType.GainRelic:        sb.Append($"<color=#C9BAE4>{FormatNamedReward("유물 획득", r.rewardDataID, r.rewardValue, "개")}</color>\n"); break;
                case EventRewardType.GainCard:         sb.Append($"<color=#ABD6DB>{FormatNamedReward("카드 획득", r.rewardDataID, r.rewardValue, "장")}</color>\n"); break;
                case EventRewardType.GainConsumable:   sb.Append($"<color=#ABD6DB>{FormatNamedReward("소모품 획득", r.rewardDataID, r.rewardValue, "개")}</color>\n"); break;
                case EventRewardType.UpgradeTrainCar:  sb.Append("<color=#E5C78A>기차 칸 강화</color>\n"); break;
                case EventRewardType.TakeMentalDamage: sb.Append($"<color=#E4AECD>모든 아군 정신력 -{r.rewardValue}</color>\n"); break;
                case EventRewardType.UpgradeNextBattles:sb.Append($"<color=#F2ACA0>다음 {r.rewardValue}회 전투 강적 조우</color>\n"); break;
                case EventRewardType.LoseRelic:        sb.Append($"<color=#F2ACA0>{FormatNamedReward("유물 소실", r.rewardDataID, 0, "")}</color>\n"); break;
                case EventRewardType.DamageTrainCar:   sb.Append("<color=#F2ACA0>기차 칸 손상</color>\n"); break;
                case EventRewardType.GainActionPoints: sb.Append($"<color=#ABD6DB>다음 {r.rewardValue}회 전투 보너스</color>\n"); break;
            }
        }
        return sb.ToString().TrimEnd();
    }

    private static string FormatNamedReward(string label, string dataId, int count, string unit)
    {
        if (string.IsNullOrWhiteSpace(dataId)) return count > 0 ? $"{label} +{count}{unit}" : label;
        bool hasCount = count > 1 && !dataId.Contains(count.ToString());
        return hasCount ? $"{label} · {dataId} ×{count}" : $"{label} · {dataId}";
    }

#if UNITY_EDITOR
    public static void PreviewInEditor(GameEventData eventData)
    {
        var existing = GameObject.Find("EventPopup_Preview");
        if (existing != null) DestroyImmediate(existing);

        GameObject popupObj = new GameObject("EventPopup_Preview");
        EventPopupUI popup = popupObj.AddComponent<EventPopupUI>();
        popup.Build(eventData);
    }
#endif
}
