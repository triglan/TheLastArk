using System.Collections.Generic;
using TheLastArk.Skills;
using UnityEngine;

namespace TheLastArk.UI
{
    public class SkillTooltipUI : MonoBehaviour
    {
        private static SkillTooltipUI instance;
        private RectTransform slot;
        private SkillInfo shownSkill;
        private BattleCharacter shownActor;
        private float nextRefresh;

        public static bool HasInstance => instance != null;
        public static SkillTooltipUI Instance
        {
            get
            {
                if (instance == null) instance = FindObjectOfType<SkillTooltipUI>();
                if (instance == null && Application.isPlaying)
                    instance = new GameObject("SkillTooltipUI").AddComponent<SkillTooltipUI>();
                return instance;
            }
        }

        private void Awake()
        {
            if (instance != null && instance != this) { Destroy(gameObject); return; }
            instance = this;
            DontDestroyOnLoad(gameObject);
        }

        internal static string DescribeLevel(SkillLevelData level, SkillInfo skill = null, BattleCharacter actor = null)
        {
            if (level == null) return "";
            var battle = actor == null ? null : BattleManager.Active;
            bool active = skill != null && skill.passiveTrait == PassiveTrait.None;
            if (!active) return SkillDescription.Render(level);
            var dice = battle != null ? battle.PreviewSkillDice(actor, skill) : null;
            var resolved = battle != null ? battle.GetSkillLevel(skill, actor) : null;
            string body = SkillDescription.Render(level, battle == null ? null : actor, dice, battle, resolved);
            var conditions = new List<string>();
            if (battle == null || battle.UsesDice)
            {
                var rule = SkillStageRules.DiceRule(level, actor?.status);
                if (rule.condition != DiceCondition.Any) conditions.Add("제한: " + rule.Requirement());
                if (rule.diceCount > 1) conditions.Add($"주사위: {rule.diceCount}개");
                if (rule.IsCharge)
                {
                    string target = rule.chargeTarget.ToString();
                    if (battle == null && level.chargeReducedByCapacitor) target += " − 현재 축전";
                    if (rule.chargeByDiceCount) target += "개";
                    if (battle != null) target += $" (현재 {battle.GetDiceCharge(actor, skill)})";
                    conditions.Add("충전: " + target);
                }
                int uses = battle == null ? level.usesPerTurn : battle.GetSkillUsesPerTurn(actor, skill);
                if (level.special == SkillSpecial.ElectromagneticField) conditions.Add($"제한: 턴당 {uses}회");
                else if (uses > 1) conditions.Add($"재사용: {uses}");
            }
            else
            {
                int cost = level.overrideCost >= 0 ? level.overrideCost : skill.baseCost;
                conditions.Add($"기본 AP: {cost}");
                if (level.special == SkillSpecial.ElectromagneticField) conditions.Add($"제한: 턴당 {level.usesPerTurn}회");
            }
            int requiredMana = Mathf.Max(level.primalManaRequired, level.primalManaCost);
            if (requiredMana > 0) conditions.Add($"원초 마력: {requiredMana} 이상");

            string subtitle = conditions.Count == 0 ? "" :
                "<size=90%><color=#CCBF9E>" + string.Join("\n", conditions) + "</color></size>";
            if (battle != null && battle.UsesDice)
            {
                string reason = battle.GetDiceSkillUnavailableReason(actor, skill);
                if (!dice.HasValue && string.IsNullOrEmpty(reason)) reason = "투입할 주사위 조건 불일치";
                if (!string.IsNullOrEmpty(reason))
                    subtitle += (subtitle.Length == 0 ? "" : "\n") + "<size=90%><color=#EBA997>상태: " + reason + "</color></size>";
            }
            if (subtitle.Length == 0) return body;
            return string.IsNullOrEmpty(body) ? subtitle : subtitle + "\n<line-height=40%>\n</line-height>" + body;
        }

        private static SkillLevelData Level(SkillInfo skill, CharacterStatus status)
        {
            if (skill?.levels == null || skill.levels.Length == 0) return null;
            int rank = skill.passiveTrait == PassiveTrait.None ? status?.SkillLevelIndex ?? 0 : (status?.IsTraitAwakened == true ? 1 : 0);
            return skill.levels[Mathf.Clamp(rank, 0, skill.levels.Length - 1)];
        }

        public void ShowTooltip(SkillInfo skill, CharacterStatus status, string charName, RectTransform slotTransform = null)
        {
            if (skill == null) { HideTooltip(); return; }
            slot = slotTransform;
            shownActor = null;
            shownSkill = skill;
            HoverTooltipPanel.Show(this, skill.skillName, DescribeLevel(Level(skill, status), skill));
        }

        public void ShowTooltip(SkillInfo skill, BattleCharacter actor, RectTransform slotTransform = null)
        {
            if (skill == null) { HideTooltip(); return; }
            slot = slotTransform;
            shownSkill = skill;
            shownActor = actor;
            Refresh();
        }

        private void Refresh()
        {
            nextRefresh = Time.unscaledTime + .2f;
            HoverTooltipPanel.Show(this, shownSkill.skillName, DescribeLevel(Level(shownSkill, shownActor?.status), shownSkill, shownActor));
        }

        private void Update()
        {
            if (shownActor != null && HoverTooltipPanel.IsShowing(this) && Time.unscaledTime >= nextRefresh) Refresh();
        }

        public void HideTooltip(RectTransform source = null)
        {
            if (source != null && source != slot) return;
            HoverTooltipPanel.Hide(this);
            shownSkill = null;
            shownActor = null;
            slot = null;
        }

        private void OnDisable() => HideTooltip();
    }
}
