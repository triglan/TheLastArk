using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using TheLastArk.Battle;
using TheLastArk.Data;
using TheLastArk.Skills;
using TheLastArk.Managers;
using UnityEngine;

public class DoomsayerSkillTests
{
    private readonly List<Object> owned = new List<Object>();
    private BattleManager battle;
    private BattleManager priorBattle;
    private object priorResources, priorTrain;
    private static FieldInfo Singleton(System.Type type) => type.GetField("instance", BindingFlags.NonPublic | BindingFlags.Static);
    private BattleCharacter numen;
    private BattleCharacter first;
    private BattleCharacter second;
    private static FieldInfo ActiveBattle => typeof(BattleManager).GetField("<Active>k__BackingField", BindingFlags.NonPublic | BindingFlags.Static);
    private T Own<T>(T obj) where T : Object { owned.Add(obj); return obj; }

    [SetUp]
    public void SetUp()
    {
        priorResources = Singleton(typeof(ResourceManager)).GetValue(null);
        priorTrain = Singleton(typeof(TrainManager)).GetValue(null);
        Singleton(typeof(ResourceManager)).SetValue(null, Own(new GameObject("Book test resources")).AddComponent<ResourceManager>());
        var train = Own(new GameObject("Book test train")).AddComponent<TrainManager>();
        train.nexusCar = new TrainCar("넥서스", TrainCarType.Nexus, 0);
        Singleton(typeof(TrainManager)).SetValue(null, train);
        priorBattle = BattleManager.Active;
        battle = Own(new GameObject("Book test")).AddComponent<BattleManager>();
        ActiveBattle.SetValue(null, battle);
        battle.playerParty = new List<BattleCharacter>();
        battle.enemyParty = new List<BattleCharacter>();
        var data = Own(Object.Instantiate(Resources.Load<CharacterData>("Characters/Player/Data/Doomsayer_Data")));
        data.synergies.Clear();
        numen = Member(data);
        numen.status.skillUpgradeOverride = 0;
        numen.status.traitBloomOverride = 0;
        var enemy = Own(ScriptableObject.CreateInstance<CharacterData>());
        enemy.isEnemy = true; enemy.maxHp = 100; enemy.maxMental = 40; enemy.magicResist = 0;
        first = Member(enemy); second = Member(enemy);
    }

    private BattleCharacter Member(CharacterData data)
    {
        var member = Own(new GameObject()).AddComponent<BattleCharacter>();
        member.status = new CharacterStatus(data);
        (data.isEnemy ? battle.enemyParty : battle.playerParty).Add(member);
        return member;
    }

    [TearDown]
    public void TearDown()
    {
        for (int i = owned.Count - 1; i >= 0; i--) Object.DestroyImmediate(owned[i]);
        owned.Clear();
        ActiveBattle.SetValue(null, priorBattle);
        Singleton(typeof(ResourceManager)).SetValue(null, priorResources);
        Singleton(typeof(TrainManager)).SetValue(null, priorTrain);
    }

    private void Turn() => ProphecyBookRules.OnTurnStart(battle.playerParty, battle.enemyParty);
    private SkillLevelData Level(int slot) => numen.status.origin.activeSkills[slot].levels[numen.status.SkillLevelIndex];
    private void Use(int slot, int die)
    {
        var level = Level(slot);
        var targets = level.targetType == TargetType.AllEnemy ? battle.enemyParty : new List<BattleCharacter> { first };
        var cast = new SkillCast();
        cast.EffectValues.Add(die);
        var sequence = EffectEngine.ProcessSkillSequence(numen, targets, level, first, cast, animate: false);
        while (sequence.MoveNext()) { }
    }

    [Test]
    public void OmenTooltipChangesFromCoefficientsToActualDamageWithoutSpendingDice()
    {
        var skill = numen.status.origin.activeSkills[0];
        var describe = typeof(TheLastArk.UI.SkillTooltipUI).GetMethod("DescribeLevel", BindingFlags.Static | BindingFlags.NonPublic);
        string Describe(BattleCharacter actor) => System.Text.RegularExpressions.Regex.Replace(
            (string)describe.Invoke(null, new object[] { Level(0), skill, actor }), "<[^>]+>", "");
        StringAssert.Contains("80%", Describe(null));

        var rolls = new Queue<int>(new[] { 2, 4 });
        var pool = new ActionDicePool(faces => rolls.Dequeue());
        pool.BeginTurn(2);
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        typeof(BattleManager).GetField("_dicePool", flags).SetValue(battle, pool);
        var range = battle.PreviewSkillDice(numen, skill);
        Assert.AreEqual(new Vector2Int(2, 4), range);
        int low = Mathf.FloorToInt(numen.status.FinalSpellPower * .8f + 2.0001f);
        StringAssert.Contains("80%", Describe(numen));
        StringAssert.DoesNotContain("~", Describe(numen));
        typeof(BattleManager).GetField("_pendingDiceActor", flags).SetValue(battle, numen);
        typeof(BattleManager).GetField("_pendingDiceSkill", flags).SetValue(battle, skill);
        ((List<int>)typeof(BattleManager).GetField("_selectedDiceIds", flags).GetValue(battle)).Add(pool.Dice[1].Id);
        string preview = Describe(numen);
        Assert.IsTrue(pool.Dice[1].IsAvailable);
        numen.status.AdvanceProphecy(1); // Page two adds Fear, keeping the primary hit measurable.
        float before = first.status.currentMental;
        Use(0, 4);
        StringAssert.Contains((before - first.status.currentMental) + "의 정신 피해", preview);
        StringAssert.Contains("계수", preview);
    }

    [Test]
    public void ChaptersTargetLivingUnitsByCurrentMentalAndLoop()
    {
        var allyData = Own(Object.Instantiate(numen.status.origin));
        allyData.passiveSkill = null;
        var ally = Member(allyData);
        var dead = Member(ally.status.origin); dead.status.currentHp = 0; dead.status.currentMental = 0;
        ally.status.currentMental = 1; numen.status.currentMental = 16;
        first.status.currentMental = 31; second.status.currentMental = 21;
        Turn();
        Assert.AreEqual(30, first.status.currentMental); Assert.AreEqual(20, second.status.currentMental);
        Turn(); Assert.AreEqual(2, first.status.GetStatusValue(EffectType.Fear)); Assert.AreEqual(0, second.status.GetStatusValue(EffectType.Fear));
        Turn(); Assert.AreEqual(11, ally.status.currentMental); Assert.AreEqual(0, dead.status.currentMental);
        Turn(); Assert.AreEqual(2, second.status.GetStatusValue(EffectType.Fear));
        Turn(); Assert.AreEqual(24, first.status.currentMental); Assert.AreEqual(22, numen.status.currentMental);
        Turn(); Assert.AreEqual(4, second.status.GetStatusValue(EffectType.Fear));
        Assert.AreEqual(1, numen.status.ProphecyPage);
        Turn(); Assert.AreEqual(2, numen.status.ProphecyPage); Assert.AreEqual(23, first.status.currentMental);
    }

    [TestCase(false)] [TestCase(true)]
    public void TurnEndReadsOnlyForAwakenedNumen(bool awakened)
    {
        numen.status.traitBloomOverride = awakened ? 1 : 0;
        Assert.AreEqual(1, numen.status.ProphecyPage);
        Turn();
        Assert.AreEqual(39, first.status.currentMental);
        Assert.AreEqual(2, numen.status.ProphecyPage);
        bool activated = ProphecyBookRules.OnTurnEnd(battle.playerParty, battle.enemyParty);
        Assert.AreEqual(awakened, activated);
        Assert.AreEqual(awakened ? 2 : 0, first.status.GetStatusValue(EffectType.Fear));
        Assert.AreEqual(awakened ? 3 : 2, numen.status.ProphecyPage);
        Turn();
        Assert.AreEqual(awakened ? 4 : 3, numen.status.ProphecyPage);
    }

    [Test]
    public void FinalChapterChecksSanityAfterFirstHitAndConvertsBonusOnce()
    {
        numen.status.traitBloomOverride = 1;
        numen.status.AdvanceProphecy(6);
        first.status.currentMental = 6;
        second.status.currentMental = 0;
        Assert.AreEqual(7, numen.status.ProphecyPage);
        Assert.IsTrue(ProphecyBookRules.OnTurnEnd(battle.playerParty, battle.enemyParty));
        Assert.AreEqual(1, numen.status.ProphecyPage);
        // The first hit can roll Agitation when it depletes sanity, amplifying the converted follow-up.
        float converted = first.status.panic.Type == PanicType.Agitation ? 18f * PanicState.AgitationDamageMultiplier : 18f;
        Assert.AreEqual(100f - converted, first.status.currentHp);
        Assert.AreEqual(79, second.status.currentHp);
        Turn(); Assert.AreEqual(2, numen.status.ProphecyPage);
        numen.status.CloseProphecyBook(); Assert.AreEqual(1, numen.status.ProphecyPage);
        Turn(); Assert.AreEqual(2, numen.status.ProphecyPage);
    }

    [TestCase(0, 3, 8, 0)]
    [TestCase(0, 4, 9, 2)]
    [TestCase(1, 3, 10, 0)]
    [TestCase(1, 4, 11, 2)]
    [TestCase(2, 1, 8, 0)]
    [TestCase(2, 2, 9, 2)]
    public void OmenReplaysCurrentChapterOnlyAtThreshold(int rank, int die, int mentalHit, int fear)
    {
        numen.status.skillUpgradeOverride = rank;
        numen.status.AdvanceProphecy(1);
        Use(0, die);
        Assert.AreEqual(40 - mentalHit, first.status.currentMental);
        Assert.AreEqual(fear, second.status.GetStatusValue(EffectType.Fear));
        Assert.AreEqual(2, numen.status.ProphecyPage);
    }

    [TestCase(0, 2)] [TestCase(1, 3)]
    public void BrandSkipsWithoutReadingAndWraps(int rank, int limit)
    {
        numen.status.skillUpgradeOverride = rank;
        numen.status.AdvanceProphecy(5);
        Assert.IsTrue(Level(1).diceInput.AcceptsValue(limit));
        Assert.IsFalse(Level(1).diceInput.AcceptsValue(limit + 1));
        Use(1, limit);
        Assert.AreEqual(limit - 1, numen.status.ProphecyPage);
        Assert.AreEqual(40, second.status.currentMental);
        Assert.AreEqual(0, second.status.GetStatusValue(EffectType.Fear));
        Assert.Less(first.status.currentHp, 100);
    }

    [TestCase(0, 6, 40, 0)]
    [TestCase(1, 6, 40, 0)]
    [TestCase(2, 1, 39, 0)]
    [TestCase(3, 2, 39, 2)]
    public void UpgradedBrandReadsEachNewPageOnce(int die, int page, int mental, int fear)
    {
        numen.status.skillUpgradeOverride = 2;
        numen.status.AdvanceProphecy(5);
        Assert.IsTrue(Level(1).diceInput.AcceptsValue(3));
        Assert.IsFalse(Level(1).diceInput.AcceptsValue(4));
        Use(1, die);
        Assert.Less(first.status.currentHp, 100);
        Assert.AreEqual(page, numen.status.ProphecyPage);
        Assert.AreEqual(mental, second.status.currentMental);
        Assert.AreEqual(fear, second.status.GetStatusValue(EffectType.Fear));
    }

    [TestCase(0, 1)] [TestCase(1, 2)] [TestCase(2, 4)]
    public void RiftUsesPageBeforeRewindingAndDoesNotReadIt(int rank, int bonus)
    {
        numen.status.skillUpgradeOverride = rank;
        numen.status.AdvanceProphecy(4);
        Assert.AreEqual(18, Level(2).diceInput.chargeTarget);
        Use(2, 0);
        foreach (var target in battle.enemyParty)
        {
            Assert.AreEqual(5 + bonus, target.status.GetStatusValue(EffectType.Fear));
            Assert.AreEqual(40, target.status.currentMental);
        }
        Assert.AreEqual(1, numen.status.ProphecyPage);
        Turn(); Assert.AreEqual(2, numen.status.ProphecyPage);
    }

    [Test]
    public void LethargyBlocksDirectMentalAttacksButAllowsFear()
    {
        numen.status.panic.Begin(PanicType.Lethargy);
        Assert.IsNotNull(battle.GetPanicSkillUnavailableReason(numen, numen.status.origin.activeSkills[0]));
        Assert.IsNull(battle.GetPanicSkillUnavailableReason(numen, numen.status.origin.activeSkills[2]));
    }

    [Test]
    public void ChargingRiftDoesNotRewindUntilFired()
    {
        var skill = numen.status.origin.activeSkills[2];
        numen.status.dynamicActiveSkill.Add(skill);
        numen.status.AdvanceProphecy(3);
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
        var manager = typeof(BattleManager);
        manager.GetField("_currentPhase", flags).SetValue(battle, BattlePhase.PlayerTurn);
        var pool = new ActionDicePool(faces => 6);
        pool.BeginTurn(4);
        manager.GetField("_dicePool", flags).SetValue(battle, pool);
        var ids = (List<int>)manager.GetField("_selectedDiceIds", flags).GetValue(battle);
        var dice = new List<ActionDie>(pool.Dice);
        for (int i = 0; i < 3; i++)
        {
            ids.Add(dice[i].Id);
            Assert.IsTrue((bool)manager.GetMethod("TryInsertChargeDice", flags).Invoke(battle, new object[] { numen, skill }));
        }
        Assert.IsTrue(battle.IsChargeReady(numen, skill));
        Assert.AreEqual(4, numen.status.ProphecyPage);
        Assert.AreEqual(0, first.status.GetStatusValue(EffectType.Fear));
        var selection = (BattleSelectionState)manager.GetField("_selection", flags).GetValue(battle);
        selection.Set(skill, numen);
        manager.GetMethod("PerformSkillOnTarget", flags).Invoke(battle, new object[] { first });
        Assert.AreEqual(5, first.status.GetStatusValue(EffectType.Fear));
        Assert.AreEqual(1, numen.status.ProphecyPage);
        Assert.IsFalse(battle.IsChargeReady(numen, skill));
    }

    [TestCase(0, 26, 12)] [TestCase(1, 26, 14)] [TestCase(2, 20, 14)]
    public void ApocalypseChecksEachTargetsStartingMental(int rank, int charge, int damage)
    {
        numen.status.skillUpgradeOverride = rank;
        numen.status.AdvanceProphecy(3);
        first.status.currentMental = 1; second.status.currentMental = 0;
        Assert.AreEqual(charge, Level(3).diceInput.chargeTarget);
        Use(3, 0);
        Assert.AreEqual(0, first.status.currentMental); Assert.AreEqual(100, first.status.currentHp);
        Assert.AreEqual(100 - damage, second.status.currentHp);
        Assert.AreEqual(4, numen.status.ProphecyPage);
    }
}
