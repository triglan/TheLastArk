using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TheLastArk.Battle;
using TheLastArk.Character;
using TheLastArk.Data;
using TheLastArk.UI;
using UnityEngine;

public class TextQualityAuditTests
{
    private static readonly Regex PlaceholderRegex = new Regex(@"\{(amount|value|grant|chance)(\d+)\}");
    private static readonly string[] BannedFragments =
    {
        "min(", "max(", "공·주", "공/주", "풀피", "0코", "완전 랜덤", "방어막",
        "해당 시너지", "마술사", "✨", "🚆", "💥", "➔"
    };

    [Test]
    public void PlayerCharactersHaveKoreanJobDisplayNames()
    {
        var players = Resources.LoadAll<CharacterData>("Characters/Player/Data");
        Assert.GreaterOrEqual(players.Length, 8);
        foreach (var data in players)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(data.JobDisplayName), $"{data.name} has empty JobDisplayName");
            Assert.IsTrue(Regex.IsMatch(data.JobDisplayName, "[가-힣]"), $"{data.name} JobDisplayName is not Korean: {data.JobDisplayName}");
        }
    }

    [Test]
    public void SkillDescriptionsReferenceValidEffectIndices()
    {
        var players = Resources.LoadAll<CharacterData>("Characters/Player/Data");
        foreach (var data in players)
        {
            if (data.activeSkills == null) continue;
            foreach (var skill in data.activeSkills)
            {
                if (skill?.levels == null) continue;
                for (int lv = 0; lv < skill.levels.Length; lv++)
                {
                    var level = skill.levels[lv];
                    if (level == null || string.IsNullOrEmpty(level.description)) continue;
                    foreach (Match match in PlaceholderRegex.Matches(level.description))
                    {
                        string kind = match.Groups[1].Value;
                        int idx = int.Parse(match.Groups[2].Value);
                        Assert.IsNotNull(level.effects, $"{data.name}/{skill.skillName} Lv{lv} missing effects");
                        Assert.Less(idx, level.effects.Count, $"{data.name}/{skill.skillName} Lv{lv} placeholder {match.Value} out of range");
                        if (kind == "amount")
                        {
                            var type = level.effects[idx].type;
                            bool isAmount = type == EffectType.Damage || type == EffectType.Heal || type == EffectType.Shield
                                || type == EffectType.MentalDamage || type == EffectType.MentalHeal;
                            Assert.IsTrue(isAmount, $"{data.name}/{skill.skillName} Lv{lv} {match.Value} points to non-amount effect {type}");
                        }
                    }
                }
            }
        }
    }

    [Test]
    public void StatusEffectNamesAndDescriptionsAreUnifiedAndComplete()
    {
        var statusTypes = new[]
        {
            EffectType.Strength, EffectType.Weakness, EffectType.Amplification, EffectType.Frailty,
            EffectType.Protection, EffectType.Vulnerable, EffectType.MagicGuard, EffectType.Corrosion,
            EffectType.Reflect, EffectType.Guard, EffectType.Shield, EffectType.Counter,
            EffectType.Taunt, EffectType.Focus, EffectType.Evasion, EffectType.HuntMark,
            EffectType.DiceBoost, EffectType.Bleed, EffectType.Poison, EffectType.Burn,
            EffectType.Stun, EffectType.Frost, EffectType.Fear, EffectType.Pressure,
            EffectType.Confusion, EffectType.Blockade, EffectType.Fatigue, EffectType.Pierce
        };

        foreach (EffectType type in Enum.GetValues(typeof(EffectType)))
            Assert.AreEqual(ActiveStatusEffect.GetDisplayName(type), IconLibrary.GetDisplayName(type), $"Mismatch for {type}");

        foreach (var type in statusTypes)
        {
            string name = ActiveStatusEffect.GetDisplayName(type);
            Assert.AreNotEqual(type.ToString(), name, $"Missing Korean name for {type}");
            Assert.IsFalse(string.IsNullOrWhiteSpace(ActiveStatusEffect.GetDescription(type)), $"Missing description for {type}");
        }

        var intent = new EnemyIntentData { TargetType = TargetType.SingleEnemy };
        intent.Effects.Add(new EnemyIntentEffectData { EffectType = EffectType.Guard, Value = 0f, HitCount = 1 });
        intent.Effects.Add(new EnemyIntentEffectData { EffectType = EffectType.Amplification, Value = 3f, HitCount = 1 });
        intent.Effects.Add(new EnemyIntentEffectData { EffectType = EffectType.Damage, DamageType = DamageType.Physical, Value = 8f, HitCount = 1 });
        string detail = EnemyIntentUI.BuildDetail(intent);
        StringAssert.DoesNotContain("Guard", detail);
        StringAssert.DoesNotContain("Amplification", detail);
        StringAssert.DoesNotContain("× 1", detail);
        StringAssert.DoesNotContain("보호 0", detail);
        StringAssert.Contains("보호", detail);
        StringAssert.Contains("증폭 3", detail);
    }

    [Test]
    public void RelicsEquipmentsAndSynergiesHaveNoFormulaOrSlangLeaks()
    {
        foreach (var relic in Resources.LoadAll<RelicData>("Relics"))
            AssertClean($"Relic/{relic.name}", relic.description);

        foreach (var eq in EquipmentDatabase.GetAllEquipments())
            AssertClean($"Equipment/{eq.equipmentID}", eq.passiveDescription);

        foreach (var type in SynergyDatabase.ActiveTypes)
        {
            var info = SynergyDatabase.GetInfo(type);
            AssertClean($"Synergy/{type}/Summary", info.summaryDescription);
            if (info.tiers == null) continue;
            foreach (var tier in info.tiers)
                AssertClean($"Synergy/{type}/T{tier.threshold}", tier.description);
        }
    }

    [Test]
    public void PanicDescriptionsDifferentiateAllyAndEnemy()
    {
        for (int i = 1; i <= PanicState.TypeCount; i++)
        {
            var type = (PanicType)i;
            string allyDesc = PanicState.Description(type, false);
            string enemyDesc = PanicState.Description(type, true);
            Assert.IsFalse(string.IsNullOrWhiteSpace(allyDesc));
            Assert.IsFalse(string.IsNullOrWhiteSpace(enemyDesc));
            StringAssert.DoesNotContain("패턴", allyDesc, $"Ally panic {type} mentions enemy pattern");
            StringAssert.DoesNotContain("적은", allyDesc, $"Ally panic {type} mentions enemy rule");
            StringAssert.DoesNotContain("주사위", enemyDesc, $"Enemy panic {type} mentions player dice");
            Assert.IsFalse(string.IsNullOrWhiteSpace(PanicState.ShortEffect(type, false)));
            Assert.IsFalse(string.IsNullOrWhiteSpace(PanicState.ShortEffect(type, true)));
        }
    }

    [Test]
    public void KoreanParticleUtilityHandlesBatchimAndNumbers()
    {
        Assert.AreEqual("장비가", KoreanTextUtility.IGa("장비"));
        Assert.AreEqual("유물이", KoreanTextUtility.IGa("유물"));
        Assert.AreEqual("‘여정의 채비’를", KoreanTextUtility.EulReul("‘여정의 채비’"));
        Assert.AreEqual("‘생명의 기억’을", KoreanTextUtility.EulReul("‘생명의 기억’"));
        Assert.AreEqual("알렉스는", KoreanTextUtility.EunNeun("알렉스"));
        Assert.AreEqual("멀린은", KoreanTextUtility.EunNeun("멀린"));
        Assert.AreEqual("3을", KoreanTextUtility.EulReul("3"));
        Assert.AreEqual("2를", KoreanTextUtility.EulReul("2"));
    }

    [Test]
    public void SlayTheSpireSkillTooltipFormatsCleanlyWithHeaderMetaAndFootnotes()
    {
        var alex = Resources.Load<CharacterData>("Characters/Player/Data/Temp_Data");
        var cleave = alex.activeSkills[0];
        var cleaveLv0 = cleave.levels[0];
        string meta = SkillTooltipUI.BuildHeaderMeta(cleaveLv0, cleave);
        string body = Regex.Replace(SkillTooltipUI.DescribeBodyOnly(cleaveLv0, cleave), "<[^>]+>", "");
        StringAssert.Contains("적 1명", meta);
        StringAssert.Contains("자유", meta);
        StringAssert.DoesNotContain("눈금당", body);
        StringAssert.DoesNotContain("공격력의 (", body);
        StringAssert.Contains("30%", body);
        StringAssert.Contains("20%", body);

        var arbalist = Resources.Load<CharacterData>("Characters/Player/Data/Arbalist_Data");
        var aimed = arbalist.activeSkills[3];
        string aimedBody = Regex.Replace(SkillTooltipUI.DescribeBodyOnly(aimed.levels[1], aimed), "<[^>]+>", "");
        StringAssert.Contains("도발·보호·회피를 무시", aimedBody);
        StringAssert.Contains("방어력을 일정 비율 무시", aimedBody);
    }

    private static void AssertClean(string context, string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        foreach (string banned in BannedFragments)
            StringAssert.DoesNotContain(banned, text, $"{context} contains banned fragment '{banned}': {text}");
    }
}
