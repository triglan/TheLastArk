using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using TheLastArk.Battle;
using TheLastArk.Skills;
using UnityEngine;

namespace TheLastArk.UI
{
    internal static class SkillDescription
    {
        private const string PhysicalColor = "#F29B74";
        private const string MagicalColor = "#7FC8F8";
        private const string MentalColor = "#C9A6F2";
        private const string TrueColor = "#F5F0E1";
        private const string HealColor = "#8EE0A6";
        private const string ShieldColor = "#8FD8E8";
        private const string DiceColor = "#F2D27A";
        private const string BuffColor = "#7CE89A";
        private const string DebuffColor = "#F27B7B";
        private const string MutedColor = "#9DA7B4";
        private const string KeywordColor = "#E5CB93";

        private static readonly Regex Field = new Regex(@"\{(amount|value|grant|chance)(\d+)\}(?:(의|만큼)(?=\s))?|\{pages\}");
        private static readonly Regex TagSplit = new Regex(@"(<[^>]+>)");
        private static readonly Regex GuardKeyword = new Regex(@"보호(?!막)");

        private static readonly EffectType[] GlossaryOrder =
        {
            EffectType.Bleed, EffectType.Poison, EffectType.Burn, EffectType.Fear, EffectType.Pressure, EffectType.Despair,
            EffectType.Frost, EffectType.Stun, EffectType.Confusion, EffectType.Blockade, EffectType.Fatigue,
            EffectType.Focus, EffectType.Pierce, EffectType.Evasion, EffectType.Guard, EffectType.Taunt,
            EffectType.Counter, EffectType.Reflect, EffectType.HuntMark, EffectType.DiceBoost,
            EffectType.Strength, EffectType.Weakness, EffectType.Amplification, EffectType.Frailty,
            EffectType.Protection, EffectType.Vulnerable, EffectType.MagicGuard, EffectType.Corrosion
        };

        internal static string Render(SkillLevelData level, BattleCharacter actor = null, Vector2Int? dice = null,
            BattleManager battle = null, SkillLevelData resolved = null, float forgeBonus = 0f)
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
                    body = shield && damage
                        ? paragraphs[0] + "\n\n" + paragraphs[1]
                        : paragraphs[shield ? 0 : 1];
                }
                if (level.special == SkillSpecial.PreparedShot && paragraphs.Length == 2)
                    body = paragraphs[resolved.targetType == TargetType.Self ? 0 : 1];
                if (level.special == SkillSpecial.Tackle && paragraphs.Length == 2)
                    body = paragraphs[resolved.special == SkillSpecial.TackleReturn ? 1 : 0];
                if (level.special == SkillSpecial.FullBloom || level.special == SkillSpecial.DeathGarden)
                    body += $"\n현재 해로운 상태이상 {WhisperCultRules.HarmfulCount(actor.status)}종 · 주문력 {actor.status.FinalSpellPower}";
                if (level.special == SkillSpecial.SoulAltar && battle != null)
                    body += battle.TurnNumber % 2 == 1 ? "\n이번 턴 · 주사위 2개 합치기" : "\n이번 턴 · 주사위 1개 조정";
                if (level.special == SkillSpecial.SoulAltar || level.special == SkillSpecial.SoulPledge)
                    body += $"\n현재 정신력 소모량 {WhisperCultRules.MentalCost(actor.status, level)}";
                if (level.special == SkillSpecial.StokeEmbers)
                    body += $"\n현재 단조 {actor.ForgeCount}회 · 피해 +{actor.ForgeCount * level.specialCount}%";
                if (level.special == SkillSpecial.Masterpiece && battle != null)
                    body += $"\n현재 턴 시작 주사위 +{battle.MasterpieceDice} / +{BattleManager.MasterpieceLimit}";
                if (level.special == SkillSpecial.ElectromagneticField && paragraphs.Length == 3)
                    body = paragraphs[0] + "\n\n" + paragraphs[resolved.targetType == TargetType.Self ? 1 : 2];
            }

            bool multipleDice = level.diceInput?.diceCount > 1;
            bool singleDie = dice.HasValue && dice.Value.x == dice.Value.y;
            var liveCoefficients = new List<string>();

            string rendered = Field.Replace(body, match =>
            {
                string trailingParticle = match.Groups[3].Success ? match.Groups[3].Value : "";
                if (match.Value == "{pages}")
                {
                    if (actor == null || !singleDie)
                        return $"<color={DiceColor}>{DieToken(multipleDice)}-1</color>";
                    return $"<color={DiceColor}>{Number(Mathf.Max(0, dice.Value.x - 1))}</color>";
                }
                int i = int.Parse(match.Groups[2].Value);
                if (level.effects == null || i >= level.effects.Count || level.effects[i] == null) return "—";
                var effect = level.effects[i];
                string kind = match.Groups[1].Value;
                bool grant = kind == "grant";
                string evalKind = grant ? "value" : kind;
                bool needsDie = evalKind == "chance" ? effect.chancePerDie != 0
                    : evalKind == "value" ? effect.valuePerDieDivisor > 0
                    : effect.multiplierPerDie != 0 || effect.fixedPerDie != 0;
                if (needsDie && actor != null && !dice.HasValue) return grant ? "— 부여" : "—";

                // Slay-the-Spire rule: show concise inline-icon formula unless a specific die (or die-independent skill) gives one exact number.
                if (actor?.status == null || (needsDie && !singleDie))
                {
                    string formula = Formula(effect, kind, multipleDice);
                    return string.IsNullOrEmpty(trailingParticle) || kind == "amount" ? formula : formula + trailingParticle;
                }

                int dieVal = dice.HasValue ? dice.Value.x : 0;
                float live = Evaluate(effect, evalKind, actor, dieVal, resolved ?? level, battle, forgeBonus);
                float baseline = EvaluateBaseline(effect, evalKind, actor, dieVal, resolved ?? level, battle);
                string numColor = EffectColor(effect);
                if (live > baseline + 0.01f) numColor = BuffColor;
                else if (live < baseline - 0.01f) numColor = DebuffColor;

                string suffix = grant ? "씩 부여" : evalKind == "chance" ? "%" : "";
                string coef = Formula(effect, kind, multipleDice);
                if (!string.IsNullOrEmpty(coef) && coef != Number(live) && !liveCoefficients.Contains(coef))
                    liveCoefficients.Add(coef);

                return $"<color={numColor}>{Number(live)}</color>{suffix}{trailingParticle}";
            });

            rendered = HighlightKeywords(rendered, out var foundStatuses);
            CollectEffectStatuses(resolved ?? level, foundStatuses);

            var sb = new StringBuilder(rendered);
            if (liveCoefficients.Count > 0)
                sb.Append($"\n<size=84%><color={MutedColor}>계수  ").Append(string.Join(" · ", liveCoefficients)).Append("</color></size>");

            string footnotes = BuildFootnotes(foundStatuses);
            if (!string.IsNullOrEmpty(footnotes))
                sb.Append("\n<line-height=45%>\n</line-height>").Append(footnotes);

            return sb.ToString();
        }

        private static string Number(float n) => n.ToString("0.##", CultureInfo.InvariantCulture);
        private static string Range(float a, float b) => Mathf.Approximately(a,b) ? Number(a) : Number(Mathf.Min(a,b)) + "~" + Number(Mathf.Max(a,b));

        private static string DieToken(bool multipleDice)
        {
            string icon = TooltipSymbolAtlas.Inline("die", "눈금", DiceColor);
            return multipleDice ? icon + "합" : icon;
        }

        private static string StatToken(EffectStatSource source) => source switch
        {
            EffectStatSource.SpellPower => TooltipSymbolAtlas.Inline("spell", "주문력", MagicalColor),
            EffectStatSource.AllyShieldTotal => TooltipSymbolAtlas.Inline("shield", "아군 보호막", ShieldColor),
            EffectStatSource.SelfShield => TooltipSymbolAtlas.Inline("shield", "보호막", ShieldColor),
            EffectStatSource.CurrentSelfShield => TooltipSymbolAtlas.Inline("shield", "현재 보호막", ShieldColor),
            EffectStatSource.MissingHealth => "잃은 체력",
            _ => TooltipSymbolAtlas.Inline("atk", "공격력", PhysicalColor)
        };

        private static string StatColor(EffectStatSource source) => source switch
        {
            EffectStatSource.SpellPower => MagicalColor,
            EffectStatSource.AllyShieldTotal => ShieldColor,
            EffectStatSource.SelfShield => ShieldColor,
            EffectStatSource.CurrentSelfShield => ShieldColor,
            _ => PhysicalColor
        };

        private static string EffectColor(EffectEntry e)
        {
            if (e == null) return TrueColor;
            return e.type switch
            {
                EffectType.Damage => e.damageType == DamageType.Magical ? MagicalColor
                    : e.damageType == DamageType.True ? TrueColor : PhysicalColor,
                EffectType.MentalDamage => MentalColor,
                EffectType.Heal => HealColor,
                EffectType.MentalHeal => ShieldColor,
                EffectType.Shield => ShieldColor,
                _ => KeywordColor
            };
        }

        private static string Term(string label, float factor, string colorHex)
        {
            string expr = Mathf.Approximately(factor, 1f) ? label
                : $"{label}×{Number(factor)}";
            return $"<color={colorHex}>{expr}</color>";
        }

        private static EffectStatSource Stat(EffectEntry e) => e.statSource != EffectStatSource.Auto ? e.statSource
            : EffectEngine.UsesSpellPower(e) ? EffectStatSource.SpellPower : EffectStatSource.Attack;

        private static float StatusBase(EffectEntry e) => e.type == EffectType.Evasion ? e.charges : e.value;

        private static string Formula(EffectEntry e, string kind, bool multipleDice)
        {
            var parts = new List<string>();
            string die = DieToken(multipleDice);
            if (kind == "chance")
                return e.chancePerDie == 0
                    ? $"<color={DiceColor}>{Number(e.chance)}%</color>"
                    : $"<color={DiceColor}>{Number(e.chance)}% + {die}×{Number(e.chancePerDie)}%</color>";

            if (kind == "grant")
            {
                if (e.prophecyPageScaling != 0) return Formula(e, "value", multipleDice) + "씩 부여";
                string baseValue = Number(StatusBase(e));
                if (e.valuePerDieDivisor <= 0) return $"<color={KeywordColor}>{baseValue}</color>씩 부여";
                string increment = $"<color={DiceColor}>{die} {e.valuePerDieDivisor}당 1</color>";
                return StatusBase(e) == 0
                    ? increment + "씩 부여"
                    : $"<color={KeywordColor}>{baseValue}</color> + {increment} 부여";
            }

            if (kind == "value")
            {
                if (e.valuePerDieDivisor == 1) parts.Add($"<color={DiceColor}>{die}</color>");
                if (StatusBase(e) != 0) parts.Add($"<color={KeywordColor}>{Number(StatusBase(e))}</color>");
                if (e.valuePerDieDivisor > 1) parts.Add($"<color={DiceColor}>{die} {e.valuePerDieDivisor}당 1</color>");
            }
            else
            {
                EffectStatSource statSource = Stat(e);
                string statToken = StatToken(statSource);
                string statColor = StatColor(statSource);
                if (e.multiplierPerDie != 0)
                {
                    string gain = Number(e.multiplierPerDie * 100) + "%";
                    if (e.multiplier == 0)
                        parts.Add($"<color={statColor}>{statToken}</color> <color={DiceColor}>{die}×{gain}</color>");
                    else
                        parts.Add($"<color={statColor}>{statToken} {Number(e.multiplier * 100)}%</color> + <color={DiceColor}>{die}×{gain}</color>");
                }
                else if (e.multiplier != 0)
                {
                    parts.Add($"<color={statColor}>{statToken} {Number(e.multiplier * 100)}%</color>");
                }
                if (e.additionalSpellPowerMultiplier != 0)
                    parts.Add($"<color={MagicalColor}>{StatToken(EffectStatSource.SpellPower)} {Number(e.additionalSpellPowerMultiplier * 100)}%</color>");
                if (e.fixedValue != 0)
                    parts.Add($"<color={EffectColor(e)}>{Number(e.fixedValue)}</color>");
                if (e.fixedPerDie != 0)
                    parts.Add(Term(die, e.fixedPerDie, DiceColor));
                if (e.selfMissingHealthPercent > 0f)
                    parts.Add($"<color={PhysicalColor}>자신이 잃은 체력 {Number(e.selfMissingHealthPercent)}%</color>");
                if (e.primalManaScaling != 0)
                    parts.Add(Term("마력", e.primalManaScaling, MentalColor));
                if (e.spentPrimalManaScaling != 0)
                    parts.Add(Term("소모 마력", e.spentPrimalManaScaling, MentalColor));
                if (e.capacitorScaling != 0)
                    parts.Add(Term("축전", e.capacitorScaling, DiceColor));
                if (e.spentCapacitorScaling != 0)
                    parts.Add(Term("소모 축전", e.spentCapacitorScaling, DiceColor));
            }
            if (e.prophecyPageScaling != 0) parts.Add(Term("장 수", e.prophecyPageScaling, MentalColor));
            return parts.Count == 0 ? "0" : string.Join(" + ", parts);
        }

        private static string HighlightKeywords(string text, out List<EffectType> found)
        {
            found = new List<EffectType>();
            if (string.IsNullOrEmpty(text)) return text;

            string[] segments = TagSplit.Split(text);
            var sb = new StringBuilder(text.Length + 32);
            foreach (string seg in segments)
            {
                if (seg.Length == 0) continue;
                if (seg[0] == '<' && seg[seg.Length - 1] == '>')
                {
                    sb.Append(seg);
                    continue;
                }
                string updated = seg;
                foreach (var type in GlossaryOrder)
                {
                    string word = ActiveStatusEffect.GetDisplayName(type);
                    if (string.IsNullOrEmpty(word) || word.Length < 2) continue;
                    if (type == EffectType.Guard ? GuardKeyword.IsMatch(updated) : updated.Contains(word))
                    {
                        if (!found.Contains(type)) found.Add(type);
                        var replacement = $"<color={KeywordColor}>{word}</color>";
                        updated = type == EffectType.Guard ? GuardKeyword.Replace(updated, replacement) : updated.Replace(word, replacement);
                    }
                }
                sb.Append(updated);
            }
            return sb.ToString();
        }

        private static void CollectEffectStatuses(SkillLevelData level, List<EffectType> found)
        {
            if (level?.effects == null) return;
            foreach (var e in level.effects)
            {
                if (e == null) continue;
                if (IsGlossaryStatus(e.type) && !found.Contains(e.type))
                    found.Add(e.type);
            }
        }

        private static bool IsGlossaryStatus(EffectType type)
        {
            foreach (var g in GlossaryOrder)
                if (g == type) return true;
            return false;
        }

        private static string BuildFootnotes(List<EffectType> statuses)
        {
            if (statuses == null || statuses.Count == 0) return "";
            var lines = new List<string>();
            int limit = Mathf.Min(statuses.Count, 3);
            for (int i = 0; i < limit; i++)
            {
                EffectType type = statuses[i];
                string desc = ActiveStatusEffect.GetDescription(type);
                if (string.IsNullOrEmpty(desc)) continue;
                string name = ActiveStatusEffect.GetDisplayName(type);
                lines.Add($"<color={KeywordColor}>{name}</color>  {desc}");
            }
            if (lines.Count == 0) return "";
            return $"<size=82%><color={MutedColor}>" + string.Join("\n", lines) + "</color></size>";
        }

        private static float Evaluate(EffectEntry e, string kind, BattleCharacter actor, int die, SkillLevelData level, BattleManager battle, float forgeBonus)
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
            float stat = ResolveLiveStat(e, s, battle);
            float amount = ComputeScaled(e, die, stat, s.FinalSpellPower, s, level, page);
            if (level.special == SkillSpecial.StokeEmbers && e.type == EffectType.Damage)
                amount *= 1f + level.specialCount * .01f * actor.ForgeCount;
            if (kind == "amount") amount *= 1f + forgeBonus;
            return ValueModifier.Floor(amount);
        }

        private static float EvaluateBaseline(EffectEntry e, string kind, BattleCharacter actor, int die, SkillLevelData level, BattleManager battle)
        {
            var s = actor.status;
            if (kind == "chance") return Mathf.Clamp(e.chance + e.chancePerDie * die, 0, 100);
            float page = s.ProphecyPage * e.prophecyPageScaling;
            if (kind == "value") return EffectEngine.ScaledStatusValue(StatusBase(e), e, die) + page;
            float baseAtk = s.origin != null ? s.origin.baseAttack : s.FinalAttack;
            float baseSpell = s.origin != null ? s.origin.spellPower : s.FinalSpellPower;
            float stat = Stat(e) switch
            {
                EffectStatSource.SpellPower => baseSpell,
                EffectStatSource.SelfShield => s.GetStatusValue(EffectType.Shield),
                EffectStatSource.CurrentSelfShield => s.GetStatusValue(EffectType.Shield),
                EffectStatSource.AllyShieldTotal => ResolveLiveStat(e, s, battle),
                EffectStatSource.MissingHealth => Mathf.Max(0f, s.FinalMaxHp - s.currentHp),
                _ => baseAtk
            };
            return ValueModifier.Floor(ComputeScaled(e, die, stat, baseSpell, s, level, page));
        }

        private static float ResolveLiveStat(EffectEntry e, CharacterStatus s, BattleManager battle)
        {
            switch (Stat(e))
            {
                case EffectStatSource.SpellPower: return s.FinalSpellPower;
                case EffectStatSource.MissingHealth: return Mathf.Max(0f, s.FinalMaxHp - s.currentHp);
                case EffectStatSource.SelfShield:
                case EffectStatSource.CurrentSelfShield: return s.GetStatusValue(EffectType.Shield);
                case EffectStatSource.AllyShieldTotal:
                    float total = 0f;
                    if (battle?.playerParty != null)
                        foreach (var ally in battle.playerParty)
                            if (ally?.status != null && ally.status.currentHp > 0) total += ally.status.GetStatusValue(EffectType.Shield);
                    return total;
                default: return s.FinalAttack;
            }
        }

        private static float ComputeScaled(EffectEntry e, int die, float stat, float spellPower, CharacterStatus s, SkillLevelData level, float page)
        {
            int charge = Mathf.Min(s.MaxCapacitor, s.CapacitorCharge + level.capacitorGain);
            int spent = CapacitorRules.SpendAmount(charge, level);
            int spentMana = level.consumeAllPrimalMana ? s.PrimalMana : Mathf.Min(s.PrimalMana, level.primalManaCost);
            int mana = s.PrimalMana - (level.primalManaCostAfterShield ? 0 : spentMana);
            if (level.primalManaGainBeforeEffects)
                mana = Mathf.Min(s.PrimalManaCapacity, mana + level.primalManaGain + (level.primalManaGainFromDie ? die : 0)
                    + (die <= 2 ? level.primalManaLowDieBonus : 0));
            if (level.primalManaCostAfterShield && e.type != EffectType.Shield) mana -= spentMana;
            float missing = Mathf.Max(0f, s.FinalMaxHp - s.currentHp + GladiatorRules.HealthCost(s, level));
            return EffectEngine.ScaledAmount(e, die, stat, spellPower, mana, spentMana, charge - spent, spent)
                + missing * e.selfMissingHealthPercent * .01f + page;
        }
    }
}
