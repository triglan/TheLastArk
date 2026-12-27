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

        public static string BuildHeaderMeta(SkillLevelData level, SkillInfo skill = null, BattleCharacter actor = null)
        {
            if (level == null) return "";
            bool active = skill != null && skill.passiveTrait == PassiveTrait.None;
            if (!active) return "패시브";
            var battle = actor == null ? null : BattleManager.Active;
            var resolved = battle != null ? battle.GetSkillLevel(skill, actor) : level;
            var tags = new List<string>();
            string target = level.special == SkillSpecial.ForgeDie ? "보관함 주사위 1개" : TargetLabel(resolved ?? level);
            if (!string.IsNullOrEmpty(target)) tags.Add(target);
            if (battle == null || battle.UsesDice)
            {
                var rule = battle != null && (level.special == SkillSpecial.Execution || level.special == SkillSpecial.SoulAltar)
                    ? battle.GetDiceRule(skill, actor) : SkillStageRules.DiceRule(level, actor?.status);
                string cond = rule.condition == DiceCondition.Any ? "자유" : rule.Requirement();
                if (rule.diceCount > 1) cond = $"{rule.diceCount}개 {cond}";
                tags.Add(cond);
                if (rule.IsCharge)
                {
                    string chargeTarget = rule.chargeTarget.ToString() + (rule.chargeByDiceCount ? "개" : "");
                    if (battle != null) tags.Add($"충전 {battle.GetDiceCharge(actor, skill)}/{chargeTarget}");
                    else tags.Add(level.chargeReducedByCapacitor ? $"충전 {chargeTarget} (축전 감소)" : $"충전 {chargeTarget}");
                }
                int uses = battle == null ? level.usesPerTurn : battle.GetSkillUsesPerTurn(actor, skill);
                if (level.special == SkillSpecial.Execution) tags.Add("재시전 무제한");
                else if (level.special == SkillSpecial.Masterpiece) tags.Add("전투당 2회");
                else if (level.special == SkillSpecial.ElectromagneticField || uses > 1) tags.Add($"턴당 {uses}회");
            }
            else
            {
                int cost = level.overrideCost >= 0 ? level.overrideCost : skill.baseCost;
                tags.Add($"행동력 {cost}");
                if (level.special == SkillSpecial.ElectromagneticField) tags.Add($"턴당 {level.usesPerTurn}회");
            }
            int requiredMana = Mathf.Max(level.primalManaRequired, level.primalManaCost);
            if (requiredMana > 0) tags.Add($"마력 {requiredMana}+");
            return string.Join(" · ", tags);
        }

        private static string TargetLabel(SkillLevelData level) => level.targetType switch
        {
            TargetType.SingleEnemy => "적 1명",
            TargetType.LeftEnemy => "좌측 적",
            TargetType.RightEnemy => "우측 적",
            TargetType.AllEnemy => "모든 적",
            TargetType.AdjacentEnemy => "적 1명+인접",
            TargetType.Self => "자신",
            TargetType.Friendly => level.excludeSelf ? "다른 아군" : "아군 1명",
            TargetType.FriendlyLeft => "좌측 아군",
            TargetType.FriendlyRight => "우측 아군",
            TargetType.FriendlyAdjacent => "인접 아군",
            TargetType.AllFriendly => "모든 아군",
            _ => ""
        };

        internal static string DescribeLevel(SkillLevelData level, SkillInfo skill = null, BattleCharacter actor = null)
            => DescribeLevelCore(level, skill, actor, includeMetaInBody: true);

        public static string DescribeBodyOnly(SkillLevelData level, SkillInfo skill = null, BattleCharacter actor = null)
            => DescribeLevelCore(level, skill, actor, includeMetaInBody: false);

        private static string DescribeLevelCore(SkillLevelData level, SkillInfo skill, BattleCharacter actor, bool includeMetaInBody)
        {
            if (level == null) return "";
            var battle = actor == null ? null : BattleManager.Active;
            bool active = skill != null && skill.passiveTrait == PassiveTrait.None;
            if (!active) return SkillDescription.Render(level);
            float forgeBonus = 0f;
            var dice = battle != null ? battle.PreviewSkillDice(actor, skill, out forgeBonus) : null;
            var resolved = battle != null ? battle.GetSkillLevel(skill, actor) : null;
            string body = SkillDescription.Render(level, battle == null ? null : actor, dice, battle, resolved, forgeBonus);

            string subtitle = "";
            if (includeMetaInBody)
            {
                string meta = BuildHeaderMeta(level, skill, actor);
                if (!string.IsNullOrEmpty(meta))
                    subtitle = "<size=88%><color=#CCBF9E>" + meta + "</color></size>";
            }
            if (battle != null && battle.UsesDice)
            {
                string reason = battle.GetDiceSkillUnavailableReason(actor, skill);
                if (!dice.HasValue && string.IsNullOrEmpty(reason)) reason = "주사위 조건 불일치";
                if (!string.IsNullOrEmpty(reason))
                    subtitle += (subtitle.Length == 0 ? "" : "\n") + "<size=88%><color=#EBA997>" + reason + "</color></size>";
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
            var level = Level(skill, status);
            HoverTooltipPanel.Show(this, skill.skillName,
                DescribeLevelCore(level, skill, null, includeMetaInBody: false),
                BuildHeaderMeta(level, skill));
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
            var level = Level(shownSkill, shownActor?.status);
            HoverTooltipPanel.Show(this, shownSkill.skillName,
                DescribeLevelCore(level, shownSkill, shownActor, includeMetaInBody: false),
                BuildHeaderMeta(level, shownSkill, shownActor));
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
