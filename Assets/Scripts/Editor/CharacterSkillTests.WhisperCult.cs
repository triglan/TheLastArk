using System.Collections.Generic;
using NUnit.Framework;
using TheLastArk.Skills;
using TheLastArk.Data;
using UnityEngine;

public partial class CharacterSkillTests
{
    private const string Violet = "Poisoner_Data", Binder = "Soulbinder_Data";

    [TestCase(Violet, "11", 7, 35, 30, 3, 10, SynergyType.Mage)]
    [TestCase(Binder, "12", 6, 25, 40, 5, 0, SynergyType.Support)]
    public void WhisperCultCrew(string file, string id, int spell, int hp, int mental, int resist, int crit, SynergyType role)
    {
        var d = Resources.Load<CharacterData>("Characters/Player/Data/" + file);
        Assert.AreEqual(id, d.DataId);
        Assert.AreEqual(0, d.baseAttack);
        Assert.AreEqual(spell, d.spellPower);
        Assert.AreEqual(hp, d.maxHp);
        Assert.AreEqual(mental, d.maxMental);
        Assert.AreEqual(2, d.armor);
        Assert.AreEqual(resist, d.magicResist);
        Assert.AreEqual(crit, d.critRate);
        CollectionAssert.AreEquivalent(new[] { SynergyType.WhisperCult, role }, d.synergies);
        Assert.IsNotNull(d.standingSprite);
        Assert.IsNotNull(d.PortraitSprite);
        Assert.IsNotNull(d.passiveSkill.skillIcon);
        Assert.AreEqual(4, d.activeSkills.Length);
        var names = new HashSet<CombatStamp>();
        foreach (var skill in d.activeSkills)
        {
            Assert.IsNotNull(skill.skillIcon);
            Assert.AreEqual(3, skill.levels.Length);
            foreach (var rank in skill.levels)
            {
                Assert.AreEqual(1, rank.usesPerTurn);
                Assert.IsNotEmpty(rank.description);
            }
            var level = skill.levels[0];
            var stamp = level.special == SkillSpecial.SoulAltar ? CombatStamp.SoulAltar :
                level.targetType == TargetType.Friendly ? CrewCombatEffects.Ward(d, skill.skillName)
                : CrewCombatEffects.Attack(d, skill.skillName, level.effects[0].type);
            Assert.AreEqual(level.special.ToString(), stamp.ToString());
            Assert.IsTrue(names.Add(stamp));
        }
    }

    [TestCase(false, 5, 9)]
    [TestCase(true, 0, 11)]
    public void WhisperCultGardenCountsKindsAndPreservesPoison(bool bloom, int damage, int power)
    {
        var v = Hero(Violet, 0, bloom);
        var j = Hero(Binder);
        j.status.currentMental = 10;
        v.status.ApplyStatusEffect(EffectType.Poison, 6, 3);
        v.status.ApplyStatusEffect(EffectType.Poison, 4, 2);
        v.status.ApplyStatusEffect(EffectType.Weakness, 2, 2);
        Assert.AreEqual(power, v.status.FinalSpellPower);
        StatusEffectPhaseHandler.ProcessAll(_battle.playerParty);
        Assert.AreEqual(35 - damage, v.status.currentHp);
        Assert.AreEqual(9f, v.status.GetStatusValue(EffectType.Poison), .001f);
        Assert.AreEqual(bloom ? 10 : 12, j.status.currentMental);
    }

    [TestCase(0, 5, 7f)]
    [TestCase(1, 5, 9.8f)]
    [TestCase(2, 8, 9.8f)]
    public void WhisperCultScent(int rank, int poison, float magic)
    {
        var v = Hero(Violet, rank);
        var e = Enemy();
        e.status.origin.magicResist = 0;
        Dice(5, 1);
        Fire(v, "독향", e, 0);
        Assert.AreEqual(poison, e.status.GetStatusValue(EffectType.Poison));
        Assert.AreEqual(1, v.status.GetStatusValue(EffectType.Poison));
        AssertMagicHit(e, magic);
        Assert.IsFalse(_battle.CanUseDiceSkill(v, Skill(v,"독향")));
        Assert.IsTrue(Accepts(v, "고통의 향수", 3));
        Assert.IsFalse(Accepts(v, "고통의 향수", 4));
        Assert.IsTrue(Accepts(v, "만개", 5));
        Assert.IsFalse(Accepts(v, "만개", 2));
    }

    [TestCase(0, 1, 4)]
    [TestCase(1, 2, 5)]
    [TestCase(2, 2, 10)]
    public void WhisperCultPerfumeBeforeHealing(int rank, int kinds, int heal)
    {
        var v = Hero(Violet, rank);
        var a = Hero(Binder);
        a.status.currentHp = 5;
        a.status.ApplyStatusEffect(EffectType.Poison, 3, 1);
        a.status.ApplyStatusEffect(EffectType.Poison, 6, 3);
        a.status.ApplyStatusEffect(EffectType.Fear, 2, 2);
        a.status.ApplyStatusEffect(EffectType.Blockade, 1, 2);
        Enemy();
        Dice(3);
        Assert.IsTrue(Level(v, "고통의 향수").excludeSelf);
        Fire(v, "고통의 향수", a, 0);
        Assert.AreEqual(kinds, WhisperCultRules.HarmfulCount(v.status));
        Assert.IsNotNull(a.status.GetStatus(EffectType.Blockade));
        Assert.AreEqual(5+heal, a.status.currentHp);
        var owner = v.status.GetStatus(EffectType.Poison) != null ? v : a;
        Assert.AreEqual(9, owner.status.GetStatusValue(EffectType.Poison));
        Assert.AreEqual(1, owner.status.GetStatus(EffectType.Poison).remainingTurns);
    }

    private static void AssertMagicHit(BattleCharacter victim, float magic)
    {
        float hp = Mathf.Floor(magic * .75f);
        Assert.AreEqual(100 - hp, victim.status.currentHp);
        Assert.AreEqual(100 - Mathf.Floor(hp * .3f), victim.status.currentMental);
    }

    [TestCase(0, 18f)]
    [TestCase(1, 22.5f)]
    [TestCase(2, 27.9f)]
    public void WhisperCultBloomFormula(int rank, float magic)
    {
        var v = Hero(Violet, rank);
        var e = Enemy();
        e.status.origin.magicResist = 0;
        v.status.ApplyStatusEffect(EffectType.Fear, 1, 3);
        v.status.ApplyStatusEffect(EffectType.Fear, 5, 1);
        v.status.ApplyStatusEffect(EffectType.Weakness, 1, 2);
        Dice(5);
        Fire(v, "만개", e, 0);
        AssertMagicHit(e, magic);
    }

    [Test]
    public void WhisperCultGardenCopiesOnlySevenTypesAndHitsPerKind()
    {
        var v = Hero(Violet, 2);
        var a = Enemy(500); var b = Enemy(500);
        a.status.origin.magicResist = b.status.origin.magicResist = 0;
        foreach (var type in new[] { EffectType.Poison, EffectType.Bleed, EffectType.Burn, EffectType.Fear,
            EffectType.Pressure, EffectType.Despair, EffectType.Weakness, EffectType.Stun, EffectType.Blockade, EffectType.HuntMark })
            v.status.ApplyStatusEffect(type, 2, 2);
        v.status.ApplyStatusEffect(EffectType.Poison, 3, 3);
        Assert.AreEqual(16, v.status.FinalSpellPower);
        int hits = 0;
        EffectEngine.ProcessSkill(v, _battle.enemyParty, Level(v, "죽음의 정원"), "죽음의 정원", h => hits++);
        Assert.AreEqual(16, hits);
        foreach (var e in _battle.enemyParty)
        {
            Assert.AreEqual(5, e.status.GetStatusValue(EffectType.Poison));
            Assert.AreEqual(7, WhisperCultRules.HarmfulCount(e.status));
            Assert.IsNull(e.status.GetStatus(EffectType.HuntMark));
            // 24 magic plus seven hits of 7.2 magic, each resolved independently.
            Assert.AreEqual(500 - 18 - 7*5, e.status.currentHp);
            Assert.AreEqual(100 - 5 - 7, e.status.currentMental);
        }
        Assert.IsNull(v.status.GetStatus(EffectType.Poison));
        Assert.IsNotNull(v.status.GetStatus(EffectType.Stun));
        Assert.IsNotNull(v.status.GetStatus(EffectType.Blockade));
        Assert.IsNotNull(v.status.GetStatus(EffectType.HuntMark));
        a.status.GetStatus(EffectType.Poison).remainingTurns--;
        Assert.AreEqual(2, b.status.GetStatus(EffectType.Poison).remainingTurns);
    }

    [TestCase(0, 5, 5)]
    [TestCase(1, 6, 5)]
    [TestCase(2, 6, 7)]
    public void WhisperCultPledge(int rank, int heal, int shield)
    {
        var j = Hero(Binder, rank);
        var v = Hero(Violet);
        v.status.currentMental = 10;
        var a = Enemy(); var b = Enemy();
        a.status.currentMental = 10;
        Dice(3);
        Fire(j, "예속의 서약", v, 0);
        Assert.AreEqual(36, j.status.currentMental);
        Assert.AreEqual(10+heal, v.status.currentMental);
        Assert.AreEqual(shield, v.status.GetStatusValue(EffectType.Shield));
        Assert.IsNull(a.status.GetStatus(EffectType.Fear));
        Assert.AreEqual(1, b.status.GetStatusValue(EffectType.Fear));
        Assert.AreEqual(1, b.status.GetStatusValue(EffectType.Poison));
    }

    [Test]
    public void WhisperCultLedgerCapAndRecovery()
    {
        var j = Hero(Binder, 0, true);
        var v = Hero(Violet);
        var e = Enemy();
        for (int i = 0; i < 3; i++)
            EffectEngine.ProcessSkill(j, new List<BattleCharacter> { v }, Level(j,"예속의 서약"));
        Assert.AreEqual(28, j.status.currentMental);
        Assert.AreEqual(4, e.status.GetStatusValue(EffectType.Fear));
        Assert.AreEqual(4, e.status.GetStatusValue(EffectType.Poison));
        StatusEffectPhaseHandler.ProcessAll(new List<BattleCharacter> { e, j });
        Assert.AreEqual(36, j.status.currentMental);
        NewTurn();
        Assert.AreEqual(0, j.LedgerTriggers);
    }

    [TestCase(0, 8)]
    [TestCase(1, 7)]
    [TestCase(2, 6)]
    public void WhisperCultAltar(int rank, int cost)
    {
        var j = Hero(Binder, rank); Enemy();
        var s = Skill(j,"영혼 제단");
        var pool = Dice(6, 5);
        Assert.AreEqual(2, _battle.GetDiceRule(s,j).diceCount);
        Assert.IsFalse(_battle.TrySoulAltar(j,s,0,0,0));
        Assert.IsTrue(_battle.TrySoulAltar(j,s,0,1,0));
        Assert.AreEqual(1, pool.Dice.Count);
        Assert.AreEqual(11, pool.Dice[0].Value);
        Assert.AreEqual(40-cost, j.status.currentMental);
        NewTurn();
        typeof(BattleManager).GetField("_turnCount", Private).SetValue(_battle,2);
        pool = Dice(5);
        Assert.AreEqual(1, _battle.GetDiceRule(s,j).diceCount);
        Assert.IsFalse(_battle.TrySoulAltar(j,s,0,-1,0));
        Assert.IsTrue(_battle.TrySoulAltar(j,s,0,-1,-1));
        Assert.AreEqual(4, pool.Find(0).Value);
        Assert.AreEqual(2, Level(j,"영혼 제단").diceInput.diceCount);
    }

    [Test]
    public void WhisperCultAltarLowMentalDoesNotSpendDice()
    {
        var j = Hero(Binder); Enemy(); j.status.currentMental = 3;
        var pool = Dice(6, 5);
        Assert.IsFalse(_battle.TrySoulAltar(j, Skill(j,"영혼 제단"),0,1,0));
        Assert.IsFalse(_battle.CanUseDiceSkill(j, Skill(j,"예속의 서약")));
        Assert.AreEqual(2, pool.Dice.Count);
        Assert.AreEqual(3, j.status.currentMental);
    }

    [TestCase(0, 26, 3)]
    [TestCase(1, 28, 3)]
    [TestCase(2, 28, 5)]
    public void WhisperCultSerpentChargesAcrossInsertions(int rank, int damage, int fear)
    {
        var j = Hero(Binder,rank); var clean = Enemy(); var poison = Enemy(); var afraid = Enemy();
        poison.status.ApplyStatusEffect(EffectType.Poison, 2, 3);
        afraid.status.ApplyStatusEffect(EffectType.Fear, 1, 3);
        Dice(5,5,5,4,3);
        for (int i = 0; i < 4; i++) Insert(j, "기어다니는 뱀", i);
        Assert.AreEqual(new Vector2Int(19,19), _battle.PreviewSkillDice(j, Skill(j,"기어다니는 뱀")));
        Fire(j, "기어다니는 뱀", clean);
        Assert.AreEqual(100-damage, clean.status.currentMental);
        Assert.AreEqual(3, clean.status.GetStatusValue(EffectType.Poison));
        Assert.IsNull(clean.status.GetStatus(EffectType.Fear));
        Assert.AreEqual(2, poison.status.GetStatusValue(EffectType.Fear));
        Assert.AreEqual(fear, afraid.status.GetStatusValue(EffectType.Fear));
    }

    [TestCase(0, 8)]
    [TestCase(1, 10)]
    [TestCase(2, 10)]
    public void WhisperCultEternity(int rank, int damage)
    {
        var j = Hero(Binder,rank); var e = Enemy();
        e.status.ApplyStatusEffect(EffectType.Poison, 4, 3);
        e.status.ApplyStatusEffect(EffectType.Fear, 2, 2);
        Dice(5);
        Fire(j,"영원",e,0);
        Assert.AreEqual(100-damage,e.status.currentMental);
        Assert.AreEqual(6,e.status.GetStatusValue(EffectType.Poison));
        Assert.AreEqual(3,e.status.GetStatusValue(EffectType.Fear));
        NewTurn(); Dice(5);
        Assert.AreEqual(rank==2, _battle.CanUseDiceSkill(j, Skill(j,"영원")));
    }
}
