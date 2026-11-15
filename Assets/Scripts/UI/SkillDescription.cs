using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using TheLastArk.Battle;
using TheLastArk.Skills;
using UnityEngine;

namespace TheLastArk.UI
{
    internal static class SkillDescription
    {
        private static readonly Regex Field = new Regex(@"\{(amount|value|grant|chance)(\d+)\}|\{pages\}");

        internal static string Render(SkillLevelData level, BattleCharacter actor = null, Vector2Int? dice = null,
            BattleManager battle = null, SkillLevelData resolved = null)
        {
            if (level == null) return "";
            string body = level.description?.Replace("\r", "").Trim();
            if (string.IsNullOrEmpty(body))
            {
                var lines = new List<string>();
                for (int i = 0; i < (level.effects?.Count ?? 0); i++)
                {
                    var effect = level.effects[i];
                    if (effect == null) continue;
                    string name = ActiveStatusEffect.GetDisplayName(effect.type);
                    if (effect.type == EffectType.Damage)
                        name = effect.damageType == DamageType.Magical ? "마법 피해" : effect.damageType == DamageType.True ? "고정 피해" : "물리 피해";
                    bool hasAmount = effect.type == EffectType.Damage || effect.type == EffectType.Shield || effect.type == EffectType.Heal
                        || effect.type == EffectType.MentalDamage || effect.type == EffectType.MentalHeal;
                    lines.Add(hasAmount ? name + " {amount" + i + "}" : name);
                }
                body = string.Join("\n", lines);
            }
            if (actor != null && resolved != null)
            {
                // Authored descriptions refer to the original effect indices, even for a staged cast.
                var paragraphs = body.Split(new[] { "\n\n" }, System.StringSplitOptions.None);
                if (level.special == SkillSpecial.MagicLand && paragraphs.Length >= 2)
                {
                    bool shield = resolved.effects.Contains(level.effects[0]);
                    bool damage = resolved.effects.Contains(level.effects[1]);
                    body = shield && damage && paragraphs.Length >= 3 ? paragraphs[2] : paragraphs[shield ? 0 : 1];
                }
                if (level.special == SkillSpecial.PreparedShot && paragraphs.Length == 2)
                    body = paragraphs[resolved.targetType == TargetType.Self ? 0 : 1];
                if (level.special == SkillSpecial.ElectromagneticField && paragraphs.Length == 3)
                    body = paragraphs[0] + "\n\n" + paragraphs[resolved.targetType == TargetType.Self ? 1 : 2];
            }
            bool multipleDice = level.diceInput?.diceCount > 1;
            return Field.Replace(body, match =>
            {
                if (match.Value == "{pages}")
                    return actor == null ? "(눈금 − 1)" : dice.HasValue
                        ? Range(Mathf.Max(0, dice.Value.x - 1), Mathf.Max(0, dice.Value.y - 1)) : "—";
                int i = int.Parse(match.Groups[2].Value);
                if (level.effects == null || i >= level.effects.Count || level.effects[i] == null) return "—";
                var effect = level.effects[i];
                string kind = match.Groups[1].Value;
                if (actor?.status == null) return Formula(effect, kind, multipleDice);
                bool grant = kind == "grant";
                if (grant) kind = "value";
                bool needsDie = kind == "chance" ? effect.chancePerDie != 0 : kind == "value" ? effect.valuePerDieDivisor > 0
                    : effect.multiplierPerDie != 0 || effect.fixedPerDie != 0;
                if (needsDie && !dice.HasValue) return grant ? "— 부여" : "—";
                var input = dice ?? Vector2Int.zero;
                float Value(int d) => Evaluate(effect, kind, actor, d, resolved ?? level, battle);
                return Range(Value(input.x), Value(input.y)) + (grant ? "씩 부여" : kind == "chance" ? "%" : "");
            });
        }

        private static string Number(float n) => n.ToString("0.##", CultureInfo.InvariantCulture);
        private static string Range(float a, float b) => Mathf.Approximately(a,b) ? Number(a) : Number(Mathf.Min(a,b)) + "~" + Number(Mathf.Max(a,b));
        private static string Term(string name, float factor) => Mathf.Approximately(factor, 1) ? name
            : Mathf.Approximately(factor, .5f) ? name + " ÷ 2" : name + " × " + Number(factor);
        private static EffectStatSource Stat(EffectEntry e) => e.statSource != EffectStatSource.Auto ? e.statSource
            : EffectEngine.UsesSpellPower(e) ? EffectStatSource.SpellPower : EffectStatSource.Attack;
        private static float StatusBase(EffectEntry e) => e.type == EffectType.Evasion ? e.charges : e.value;

        private static string Formula(EffectEntry e, string kind, bool multipleDice)
        {
            var parts = new List<string>();
            string die = multipleDice ? "눈금 합계" : "눈금";
            string perPip = multipleDice ? "합산 눈금당 " : "눈금당 ";
            if (kind == "chance")
                return e.chancePerDie == 0 ? Number(e.chance) + "%" : "(" + Number(e.chance) + "% + " + perPip + Number(e.chancePerDie) + "%p)";
            if (kind == "grant")
            {
                if (e.prophecyPageScaling != 0) return Formula(e, "value", multipleDice) + "씩 부여";
                string baseValue = Number(StatusBase(e));
                if (e.valuePerDieDivisor <= 0) return baseValue + "씩 부여";
                string increment = (multipleDice ? "합산 눈금 " : "눈금 ") + e.valuePerDieDivisor + "당 1씩";
                return StatusBase(e) == 0 ? increment + " 부여" : baseValue + " 부여하고, " + increment + " 추가";
            }
            if (kind == "value")
            {
                if (e.valuePerDieDivisor == 1) parts.Add(die);
                if (StatusBase(e) != 0) parts.Add(Number(StatusBase(e)));
                if (e.valuePerDieDivisor > 1) parts.Add(die + " ÷ " + e.valuePerDieDivisor + ", 버림");
            }
            else
            {
                string stat = Stat(e) switch {
                    EffectStatSource.SpellPower => "주문력", EffectStatSource.AllyShieldTotal => "아군 보호막 합계",
                    EffectStatSource.SelfShield => "자신의 보호막", EffectStatSource.CurrentSelfShield => "현재 보호막", _ => "공격력" };
                if (e.multiplierPerDie != 0)
                {
                    if (Stat(e) == EffectStatSource.SelfShield) stat = "자신이 가진 보호막";
                    string gain = Number(e.multiplierPerDie * 100) + "%";
                    parts.Add(e.multiplier == 0 ? perPip + stat + "의 " + gain
                        : stat + "의 (" + Number(e.multiplier * 100) + "% + " + perPip + gain + ")");
                }
                else if (e.multiplier != 0) parts.Add(stat + " " + Number(e.multiplier * 100) + "%");
                if (e.additionalSpellPowerMultiplier != 0) parts.Add("주문력 " + Number(e.additionalSpellPowerMultiplier * 100) + "%");
                if (e.fixedValue != 0) parts.Add(Number(e.fixedValue));
                if (e.fixedPerDie != 0) parts.Add(e.fixedPerDie > 1 ? perPip + Number(e.fixedPerDie) : Term(die, e.fixedPerDie));
                if (e.primalManaScaling != 0) parts.Add(Term("현재 마력", e.primalManaScaling));
                if (e.spentPrimalManaScaling != 0) parts.Add(Term("소모한 마력", e.spentPrimalManaScaling));
                if (e.capacitorScaling != 0) parts.Add(Term("현재 축전", e.capacitorScaling));
                if (e.spentCapacitorScaling != 0) parts.Add(Term("소모한 축전", e.spentCapacitorScaling));
            }
            if (e.prophecyPageScaling != 0) parts.Add(Term("현재 장 수", e.prophecyPageScaling));
            if (parts.Count == 1 && kind == "amount" && (e.multiplierPerDie != 0 || e.fixedPerDie > 1)) return parts[0];
            return parts.Count == 0 ? "0" : "(" + string.Join(" + ", parts) + ")";
        }

        private static float Evaluate(EffectEntry e, string kind, BattleCharacter actor, int die, SkillLevelData level, BattleManager battle)
        {
            var s = actor.status;
            if (kind == "chance")
            {
                float chance = e.chance + e.chancePerDie * die;
                if (chance < 100 && RelicRules.IsAlly(actor) && RelicRules.Has(TheLastArk.Data.RelicEffectType.UncertainScales))
                    chance += RelicRules.Value(TheLastArk.Data.RelicEffectType.UncertainScales) * 100;
                return Mathf.Clamp(chance, 0, 100);
            }
            float page = s.ProphecyPage * e.prophecyPageScaling;
            if (kind == "value") return EffectEngine.ScaledStatusValue(StatusBase(e), e, die) + page;
            float stat;
            switch (Stat(e))
            {
                case EffectStatSource.SpellPower: stat = s.FinalSpellPower; break;
                case EffectStatSource.SelfShield:
                case EffectStatSource.CurrentSelfShield: stat = s.GetStatusValue(EffectType.Shield); break;
                case EffectStatSource.AllyShieldTotal:
                    stat = 0;
                    if (battle?.playerParty != null)
                        foreach (var ally in battle.playerParty)
                            if (ally?.status != null && ally.status.currentHp > 0) stat += ally.status.GetStatusValue(EffectType.Shield);
                    break;
                default: stat = s.FinalAttack; break;
            }
            int charge = Mathf.Min(s.MaxCapacitor, s.CapacitorCharge + level.capacitorGain);
            int spent = CapacitorRules.SpendAmount(charge, level);
            int spentMana = level.consumeAllPrimalMana ? s.PrimalMana : Mathf.Min(s.PrimalMana, level.primalManaCost);
            int mana = s.PrimalMana - (level.primalManaCostAfterShield ? 0 : spentMana);
            if (level.primalManaGainBeforeEffects)
                mana = Mathf.Min(s.PrimalManaCapacity, mana + level.primalManaGain + (level.primalManaGainFromDie ? die : 0)
                    + (die <= 2 ? level.primalManaLowDieBonus : 0));
            if (level.primalManaCostAfterShield && e.type != EffectType.Shield) mana -= spentMana;
            return ValueModifier.Floor(EffectEngine.ScaledAmount(e, die, stat, s.FinalSpellPower, mana, spentMana, charge - spent, spent) + page);
        }
    }
}
