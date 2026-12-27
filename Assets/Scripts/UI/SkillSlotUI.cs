using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using TheLastArk.UI;

namespace UI
{
    public class SkillSlotUI : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IDropHandler
    {
        [Header("UI Component References")]
        public Image iconImage;
        public TextMeshProUGUI costText;
        public TextMeshProUGUI nameText;
        public Button button;

        private static readonly Color ReadyColor = new Color(0.55f, 0.95f, 1f);
        private static readonly Color UsedColor = new Color(0.62f, 0.64f, 0.68f);
        private static readonly Color NotEnoughDiceColor = new Color(1f, 0.78f, 0.4f);
        private static readonly Color BlockedColor = new Color(1f, 0.6f, 0.55f);

        private SkillInfo currentSkill;
        private BattleCharacter currentActor;
        private BattleManager _battle;
        private GameObject _diceBorder;
        private TextMeshProUGUI _frostPreview;
        private TextMeshProUGUI _fallbackLabel;
        internal bool HasFangPreview { get; private set; }

        private static Color ReasonColor(string reason)
        {
            return reason == BattleManager.DiceReasonUsed ? UsedColor
                : reason == BattleManager.DiceReasonNotEnoughDice ? NotEnoughDiceColor
                : BlockedColor;
        }

        private void OnEnable()
        {
            DiceDragSource.HeldDieChanged += UpdateDiceHighlight;
            UpdateDiceHighlight(DiceDragSource.HeldDieId);
        }

        private void UpdateDiceHighlight(int dieId)
        {
            bool visible = dieId >= 0 && _battle != null && _battle.CanAcceptDieOnSkill(dieId, currentActor, currentSkill);
            HasFangPreview = visible && _battle.WillUseHuntBoost(currentActor, currentSkill);
            if (visible && _diceBorder == null)
            {
                _diceBorder = new GameObject("UsableDieBorder", typeof(RectTransform), typeof(LayoutElement));
                _diceBorder.transform.SetParent(transform, false);
                _diceBorder.GetComponent<LayoutElement>().ignoreLayout = true;
                var root = _diceBorder.GetComponent<RectTransform>();
                root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one;
                root.offsetMin = new Vector2(-3, -3); root.offsetMax = new Vector2(3, 3);
                for (int i = 0; i < 4; i++)
                {
                    var edge = new GameObject("Edge", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                    edge.transform.SetParent(root, false);
                    var rect = edge.GetComponent<RectTransform>();
                    rect.anchorMin = i == 0 ? new Vector2(0, 1) : i == 3 ? new Vector2(1, 0) : Vector2.zero;
                    rect.anchorMax = i == 1 ? new Vector2(1, 0) : i == 2 ? new Vector2(0, 1) : Vector2.one;
                    rect.sizeDelta = i < 2 ? new Vector2(0, 3) : new Vector2(3, 0);
                    rect.anchoredPosition = Vector2.zero;
                    var image = edge.GetComponent<UnityEngine.UI.Image>();
                    image.color = new Color(1f, 0.84f, 0.12f);
                    image.raycastTarget = false;
                }
            }
            if (_diceBorder != null) _diceBorder.SetActive(visible);
            UpdateFrostPreview(dieId);
        }

        /// <summary>냉기: the held die shows its reduced input value on this character's slot (storage keeps the original).</summary>
        private void UpdateFrostPreview(int dieId)
        {
            string preview = dieId >= 0 && _battle != null ? _battle.GetDiePreviewText(dieId, currentActor) : null;
            bool show = preview != null;
            if (show && _frostPreview == null)
            {
                var labelObject = new GameObject("FrostPreview", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
                labelObject.transform.SetParent(transform, false);
                labelObject.GetComponent<LayoutElement>().ignoreLayout = true;
                _frostPreview = labelObject.GetComponent<TextMeshProUGUI>();
                var rect = _frostPreview.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
                rect.sizeDelta = new Vector2(140f, 22f);
                rect.anchoredPosition = new Vector2(0f, 12f);
                _frostPreview.fontSize = 15f;
                _frostPreview.alignment = TextAlignmentOptions.Center;
                _frostPreview.color = new Color(0.6f, 0.86f, 1f);
                _frostPreview.raycastTarget = false;
                _frostPreview.font = TMPFontManager.MainKoreanFont;
            }
            if (_frostPreview == null) return;
            _frostPreview.gameObject.SetActive(show);
            if (show) _frostPreview.text = preview;
        }

        private void AutoFindComponents()
        {
            if (button == null) button = GetComponent<Button>();

            if (iconImage == null)
            {
                Image[] imgs = GetComponentsInChildren<Image>(true);
                foreach (var img in imgs)
                {
                    if (img.gameObject != gameObject) { iconImage = img; break; }
                }
                if (iconImage == null) iconImage = GetComponent<Image>();
            }

            TextMeshProUGUI[] tmps = GetComponentsInChildren<TextMeshProUGUI>(true);
            if (tmps.Length > 0)
            {
                foreach (var tmp in tmps)
                {
                    if (tmp.name.ToLower().Contains("cost")) costText = tmp;
                    else if (tmp.name.ToLower().Contains("name") || tmp.name.ToLower().Contains("title")) nameText = tmp;
                }

                // Icon-only slots have a cost label but no visible skill name.
                if (costText == null && tmps.Length == 1) costText = tmps[0];
                if (nameText == costText) nameText = null;
            }
        }

        public void SetupSlot(SkillInfo skill, BattleCharacter actor)
        {
            currentSkill = skill;
            currentActor = actor;
            if (_battle == null) _battle = FindObjectOfType<BattleManager>();

            AutoFindComponents();
            UpdateDiceHighlight(DiceDragSource.HeldDieId);

            if (button != null)
            {
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(OnClickSlot);
                BattleManager manager = FindObjectOfType<BattleManager>();
                button.interactable = manager == null || manager.CanUseDiceSkill(actor, skill) || manager.CanRestoreSkill(actor, skill);
            }

            if (skill != null)
            {
                int skillLevelIdx = (actor != null && actor.status != null) ? actor.status.SkillLevelIndex : 0;
                int cost = skill.baseCost;
                if (skill.levels != null && skill.levels.Length > skillLevelIdx && skill.levels[skillLevelIdx] != null && skill.levels[skillLevelIdx].overrideCost >= 0)
                {
                    cost = skill.levels[skillLevelIdx].overrideCost;
                }

                if (nameText != null)
                {
                    nameText.text = skill.skillName;
                    nameText.font = TMPFontManager.MainKoreanFont;
                    BattleManager manager = FindObjectOfType<BattleManager>();
                    nameText.color = manager != null && manager.GetDiceSkillUnavailableReason(actor, skill) != null
                        ? new Color(1f, 0.6f, 0.55f) : Color.white;
                }

                if (costText != null)
                {
                    BattleManager manager = FindObjectOfType<BattleManager>();
                    var rule = skill.levels != null && skill.levels.Length > skillLevelIdx
                        ? (manager != null ? manager.GetDiceRule(skill, actor) : skill.levels[skillLevelIdx]?.diceInput) : null;
                    if (manager != null && manager.UsesDice)
                    {
                        bool chargeReady = rule != null && rule.IsCharge && manager.IsChargeReady(actor, skill);
                        string condition = CompactSlotCondition(rule, chargeReady,
                            rule != null && rule.IsCharge ? manager.GetDiceCharge(actor, skill) : 0);
                        var special = skill.levels[skillLevelIdx].special;
                        if (special == SkillSpecial.PreparedShot || special == SkillSpecial.ElectromagneticField)
                            condition += manager.GetSkillUsesThisTurn(actor, skill) == 0 ? " · 준비" : " · 공격";
                        int usesPerTurn = manager.GetSkillUsesPerTurn(actor, skill);
                        bool complete = special == SkillSpecial.Masterpiece && manager.MasterpieceDice >= BattleManager.MasterpieceLimit;
                        if (special == SkillSpecial.Execution) condition += " · 연속";
                        else if (special == SkillSpecial.Masterpiece)
                        {
                            if (complete)
                                condition = $"걸작 완료 +{manager.MasterpieceDice}";
                            else if (manager.MasterpieceDice > 0)
                                condition = $"{manager.GetDiceCharge(actor, skill)}/{rule.chargeTarget} · +{manager.MasterpieceDice}";
                        }
                        else if (special == SkillSpecial.Tackle && manager.GetSkillUsesThisTurn(actor, skill) == 1)
                            condition = "자유 · 재시전";
                        else if (usesPerTurn > 1) condition += $" · {manager.GetSkillUsesThisTurn(actor, skill)}/{usesPerTurn}";
                        string reason = manager.GetDiceSkillUnavailableReason(actor, skill);
                        string shortReason = reason;
                        int separator = reason?.IndexOf('·') ?? -1;
                        if (separator >= 0) shortReason = reason.Substring(0, separator).Trim();
                        // Keep the next required pip visible when no matching die is currently available.
                        if (reason == null || complete || special == SkillSpecial.Execution)
                            costText.text = condition;
                        else if (reason == BattleManager.DiceReasonUsed)
                            costText.text = usesPerTurn > 1 ? $"사용 {usesPerTurn}/{usesPerTurn}" : reason;
                        else if (special == SkillSpecial.ForgeDie)
                            costText.text = shortReason;
                        else
                            costText.text = $"{condition}\n{shortReason}";
                        if (manager.IsRestorableSkillUsed(actor, skill))
                        {
                            int restoreCost = manager.SkillRestoreCost(actor, skill);
                            costText.text = manager.CanRestoreSkill(actor, skill)
                                ? $"복구 (마력 {restoreCost})"
                                : $"마력 {restoreCost} 필요";
                        }
                        costText.color = complete ? UsedColor : reason == null ? (chargeReady ? ReadyColor : Color.white) : ReasonColor(reason);
                        costText.enableAutoSizing = true;
                        costText.fontSizeMin = 12;
                        costText.fontSizeMax = 14;
                        costText.overflowMode = TextOverflowModes.Ellipsis;
                    }
                    else
                    {
                        string reason = manager != null ? manager.GetDiceSkillUnavailableReason(actor, skill) : null;
                        costText.text = reason == null ? $"{cost}" : $"{cost}\n{reason}";
                        costText.color = reason == null ? Color.white : new Color(1f, 0.6f, 0.55f);
                    }
                    costText.font = TMPFontManager.MainKoreanFont;
                }

                if (iconImage != null)
                {
                    if (skill.skillIcon != null)
                    {
                        iconImage.sprite = skill.skillIcon;
                        iconImage.color = Color.white;
                    }
                    else
                    {
                        iconImage.sprite = null;
                        iconImage.color = new Color(0.2f, 0.4f, 0.65f, 0.9f); // 아이콘 없을 시 깔끔한 파란 배경
                    }
                    if (skill.skillIcon == null && nameText == null && _fallbackLabel == null)
                    {
                        var labelObject=new GameObject("FallbackLabel",typeof(RectTransform),typeof(TextMeshProUGUI));
                        labelObject.transform.SetParent(iconImage.transform,false);
                        _fallbackLabel=labelObject.GetComponent<TextMeshProUGUI>();
                        _fallbackLabel.rectTransform.anchorMin=new Vector2(.04f,.24f);
                        _fallbackLabel.rectTransform.anchorMax=new Vector2(.96f,.92f);
                        _fallbackLabel.rectTransform.offsetMin=_fallbackLabel.rectTransform.offsetMax=Vector2.zero;
                        TMPFontManager.ApplyFont(_fallbackLabel);_fallbackLabel.fontSize=18;
                        _fallbackLabel.enableAutoSizing=true;_fallbackLabel.fontSizeMin=12;_fallbackLabel.fontSizeMax=18;
                        _fallbackLabel.alignment=TextAlignmentOptions.Center;_fallbackLabel.raycastTarget=false;
                    }
                    if (_fallbackLabel != null)
                    {
                        _fallbackLabel.gameObject.SetActive(skill.skillIcon == null && nameText == null);
                        _fallbackLabel.text=skill.skillName;
                    }
                }
            }
        }

        public void OnClickSlot()
        {
            if (currentSkill != null && currentActor != null)
            {
                SkillTooltipUI.Instance.HideTooltip(transform as RectTransform);

                var bm = FindObjectOfType<BattleManager>();
                if (bm != null)
                {
                    if (bm.UsesDice)
                    {
                        if (bm.IsRestorableSkillUsed(currentActor, currentSkill)) bm.TryRestoreSkill(currentActor, currentSkill);
                        else if (bm.IsChargeReady(currentActor, currentSkill)) bm.SelectSkill(currentSkill, currentActor);
                        return;
                    }
                    if (BattleManager.SkillFirstTargeting && button != null) button.Select();
                    bm.SelectSkill(currentSkill, currentActor);
                }
            }
        }

        public void OnDrop(PointerEventData eventData)
        {
            if (currentSkill == null || currentActor == null || eventData.pointerDrag == null) return;
            var source = eventData.pointerDrag.GetComponent<DiceDragSource>();
            var battle = FindObjectOfType<BattleManager>();
            if (source != null && battle != null)
                battle.DropDieOnSkill(source.DieId, currentSkill, currentActor);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (currentSkill != null)
            {
                SkillTooltipUI.Instance.ShowTooltip(currentSkill, currentActor, GetComponent<RectTransform>());
            }
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            SkillTooltipUI.Instance.HideTooltip(transform as RectTransform);
        }

        private static string CompactSlotCondition(TheLastArk.Skills.DiceInputRule rule, bool chargeReady, int currentCharge)
        {
            if (rule == null) return "자유";
            if (rule.IsCharge)
            {
                string charge = chargeReady ? "발동" : $"충전 {currentCharge}/{rule.chargeTarget}";
                return rule.condition == TheLastArk.Skills.DiceCondition.Any ? charge : $"{ShortCondition(rule)} · {charge}";
            }
            string cond = ShortCondition(rule);
            return rule.diceCount > 1 ? $"{rule.diceCount}개 · {cond}" : cond;
        }

        private static string ShortCondition(TheLastArk.Skills.DiceInputRule rule) => rule.condition switch
        {
            TheLastArk.Skills.DiceCondition.Even => "짝수",
            TheLastArk.Skills.DiceCondition.Odd => "홀수",
            TheLastArk.Skills.DiceCondition.AtLeast => $"{rule.value}+",
            TheLastArk.Skills.DiceCondition.AtMost => $"{rule.value}-",
            TheLastArk.Skills.DiceCondition.Range => $"{rule.value}~{rule.maxValue}",
            TheLastArk.Skills.DiceCondition.Exact => $"{rule.value}",
            TheLastArk.Skills.DiceCondition.Either => $"{rule.value}/{rule.maxValue}",
            _ => "자유"
        };

        private void OnDisable()
        {
            DiceDragSource.HeldDieChanged -= UpdateDiceHighlight;
            if (_diceBorder != null) _diceBorder.SetActive(false);
            if (SkillTooltipUI.HasInstance)
            {
                SkillTooltipUI.Instance.HideTooltip(transform as RectTransform);
            }
        }
    }
}
