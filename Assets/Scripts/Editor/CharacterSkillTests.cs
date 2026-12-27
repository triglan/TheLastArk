using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using TheLastArk.Battle;
using TheLastArk.Data;
using TheLastArk.Managers;
using TheLastArk.Skills;
using UnityEngine;

/// <summary>Player skills exercised with the same character assets used by battles.</summary>
public partial class CharacterSkillTests
{
    private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
    private const string Alex = "Temp_Data", Aegis = "Guardian_Data", Kaede = "Assassin_Data", Ceres = "Pathfinder_Data";
    private readonly List<Object> _owned = new List<Object>();
    private object _priorTrain, _priorResources;
    private BattleManager _battle;
    private TrainManager _train;

    private T Own<T>(T item) where T : Object { _owned.Add(item); return item; }
    private static FieldInfo StaticField(System.Type type, string name) => type.GetField(name, BindingFlags.Static | BindingFlags.NonPublic);

    [SetUp]
    public void Setup()
    {
        AttackContext.ResetAll();
        _priorResources = StaticField(typeof(ResourceManager), "instance").GetValue(null);
        StaticField(typeof(ResourceManager), "instance").SetValue(null, Own(new GameObject("SkillTestResources")).AddComponent<ResourceManager>());
        _priorTrain = StaticField(typeof(TrainManager), "instance").GetValue(null);
        _train = Own(new GameObject("SkillTestTrain")).AddComponent<TrainManager>();
        StaticField(typeof(TrainManager), "instance").SetValue(null, _train);
        _train.nexusCar = new TrainCar("넥서스 칸", TrainCarType.Nexus, 0);
        _battle = Own(new GameObject("SkillTestBattle")).AddComponent<BattleManager>();
        _battle.playerParty = new List<BattleCharacter>();
        _battle.enemyParty = new List<BattleCharacter>();
        typeof(BattleManager).GetField("_currentPhase", Private).SetValue(_battle, BattlePhase.PlayerTurn);
    }

    [TearDown]
    public void Cleanup()
    {
        AttackContext.ResetAll();
        EffectEngine.CurrentCast = null;
        for (int i = _owned.Count - 1; i >= 0; i--) if (_owned[i] != null) Object.DestroyImmediate(_owned[i]);
        _owned.Clear();
        StaticField(typeof(TrainManager), "instance").SetValue(null, _priorTrain);
        StaticField(typeof(ResourceManager), "instance").SetValue(null, _priorResources);
    }

    // ── helpers ─────────────────────────────────────────────────────────────

    private BattleCharacter Hero(string asset, int upgrade = 0, bool bloom = false)
    {
        var source = Resources.Load<CharacterData>($"Characters/Player/Data/{asset}");
        Assert.IsNotNull(source, asset);
        var data = Own(Object.Instantiate(source));
        data.critRate = 0f; // deterministic damage
        var hero = Own(new GameObject(asset)).AddComponent<BattleCharacter>();
        hero.status = new CharacterStatus(data) { skillUpgradeOverride = upgrade, traitBloomOverride = bloom ? 1 : 0 };
        hero.status.dynamicActiveSkill.AddRange(data.activeSkills);
        _battle.playerParty.Add(hero);
        return hero;
    }

    private BattleCharacter Enemy(float hp = 100f, float armor = 0f)
    {
        var data = Own(ScriptableObject.CreateInstance<CharacterData>());
        data.isEnemy = true; data.maxHp = hp; data.maxMental = 100f; data.armor = armor; data.baseAttack = 10f;
        var enemy = Own(new GameObject("Enemy")).AddComponent<BattleCharacter>();
        enemy.status = new CharacterStatus(data);
        _battle.enemyParty.Add(enemy);
        return enemy;
    }

    private ActionDicePool Dice(params int[] values)
    {
        int index = 0;
        var pool = new ActionDicePool(f => values[index++ % values.Length]);
        typeof(BattleManager).GetField("_dicePool", Private).SetValue(_battle, pool);
        pool.BeginTurn(values.Length);
        return pool;
    }

    private static SkillInfo Skill(BattleCharacter hero, string name) => hero.status.origin.activeSkills[System.Array.FindIndex(hero.status.origin.activeSkills, s => s.skillName == name)];
    private static SkillLevelData Level(BattleCharacter hero, string name) => Skill(hero, name).levels[hero.status.SkillLevelIndex];

    private void Select(params int[] ids)
    {
        var selected = (List<int>)typeof(BattleManager).GetField("_selectedDiceIds", Private).GetValue(_battle);
        selected.Clear();
        selected.AddRange(ids);
    }

    private void Fire(BattleCharacter hero, string skillName, BattleCharacter target, params int[] dieIds)
    {
        Select(dieIds);
        var selection = (BattleSelectionState)typeof(BattleManager).GetField("_selection", Private).GetValue(_battle);
        selection.Set(Skill(hero, skillName), hero);
        typeof(BattleManager).GetMethod("PerformSkillOnTarget", Private).Invoke(_battle, new object[] { target });
    }

    private void Insert(BattleCharacter hero, string skillName, params int[] dieIds)
    {
        Select(dieIds);
        _battle.SelectSkill(Skill(hero, skillName), hero);
    }

    private void NewTurn()
    {
        foreach (var hero in _battle.playerParty) hero.status.TickSideTurnEnd();
        typeof(BattleManager).GetMethod("ApplyPlayerTurnStartAP", Private).Invoke(_battle, null);
    }

    private bool Accepts(BattleCharacter hero, string skillName, int value) => Level(hero, skillName).diceInput.AcceptsValue(value);

    private const string Smith = "Forgemaster_Data", Gladiator = "Gladiator_Data";

    [Test]
    public void ForgeRequiresTwoAvailableDiceAndOnlySpendsTheMaterial()
    {
        var smith = Hero(Smith);
        var forge = Skill(smith, "단조");
        var pool = Dice(1, 6);
        pool.SetLocked(1, true);
        Assert.IsFalse(_battle.CanUseDiceSkill(smith, forge));
        Assert.IsFalse(_battle.TryForgeDie(smith, forge, 0, 1));
        pool.SetLocked(1, false);
        Assert.IsFalse(_battle.TryForgeDie(smith, forge, 1, 1));
        Assert.AreEqual(2, pool.Dice.Count);
        Assert.IsTrue(_battle.TryForgeDie(smith, forge, 0, 1));
        Assert.AreEqual(1, pool.Dice.Count);
        Assert.AreEqual(12, pool.Find(1).Value);
        Assert.IsTrue(pool.Find(1).IsForged);
        Assert.IsFalse(Accepts(smith, "불씨 두드리기", 12));
        Assert.IsTrue(new DiceInputRule { condition = DiceCondition.AtLeast, value = 6 }.AcceptsValue(12));
        Assert.IsFalse(new DiceInputRule { condition = DiceCondition.Exact, value = 6 }.AcceptsValue(12));
        pool.AddFixedDie(6, 1);
        Assert.IsFalse(_battle.TryForgeDie(smith, forge, 2, 1));
    }

    [TestCase(false, 23f, 0f)]
    [TestCase(true, 26f, 3f)]
    public void ForgedDieEnhancesAlliedDamageHealingAndShields(bool bloom, float result, float bonusShield)
    {
        var smith = Hero(Smith, 2, bloom);
        var ally = Hero(Alex);
        var enemy = Enemy(1000);
        var pool = Dice(1, 1, 3);
        var forge = Skill(smith, "단조");
        Assert.IsTrue(_battle.TryForgeDie(smith, forge, 0, 2));
        Assert.AreEqual(7, pool.Find(2).Value);
        Assert.IsTrue(_battle.TryForgeDie(smith, forge, 1, 2));
        Assert.AreEqual(17, pool.Find(2).Value);
        var attack = Level(ally, "가르기");
        attack.diceInput = new DiceInputRule();
        attack.effects = new List<EffectEntry> {
            new EffectEntry { type = EffectType.Damage, fixedValue = 20, multiplier = 0 },
            new EffectEntry { type = EffectType.Heal, fixedValue = 20, multiplier = 0, targetScope = EffectTargetScope.Self },
            new EffectEntry { type = EffectType.Shield, fixedValue = 20, multiplier = 0, targetScope = EffectTargetScope.Self }
        };
        ally.status.origin.passiveSkill.passiveTrait = PassiveTrait.None;
        ally.status.currentHp = 1;
        Fire(ally, "가르기", enemy, 2);
        Assert.AreEqual(1000 - result, enemy.status.currentHp);
        Assert.AreEqual(1 + result, ally.status.currentHp);
        Assert.AreEqual(result + bonusShield, ally.status.GetStatusValue(EffectType.Shield));
    }

    [Test]
    public void ForgemasterUpgradesScaleEmbersAndSharpenEvenUnderLethargy()
    {
        var smith = Hero(Smith, 2);
        var enemy = Enemy();
        var pool = Dice(1, 2, 6, 3);
        smith.status.panic.Begin(PanicType.Lethargy);
        var forge = Skill(smith, "단조");
        Assert.IsTrue(_battle.TryForgeDie(smith, forge, 0, 2));
        Assert.IsTrue(_battle.TryForgeDie(smith, forge, 1, 2));
        Assert.AreEqual(18, pool.Find(2).Value);
        Assert.IsFalse(_battle.CanUseDiceSkill(smith, Skill(smith, "불씨 두드리기")));
        Assert.IsTrue(_battle.CanUseDiceSkill(smith, Skill(smith, "걸작")));
        Fire(smith, "날 벼리기", smith, 2);
        Assert.AreEqual(11, smith.status.GetStatusValue(EffectType.Strength));
        Assert.AreEqual(11, smith.status.GetStatusValue(EffectType.Amplification));
        NewTurn();
        Dice(3);
        smith.status.panic.Clear();
        Fire(smith, "불씨 두드리기", enemy, 0);
        Assert.AreEqual(88, enemy.status.currentHp);
        Assert.AreEqual(1, enemy.status.GetStatusValue(EffectType.Vulnerable));
    }

    [Test]
    public void MaximumForgeKeepsAllEighteenPipsOnUpgradedCleave()
    {
        var smith = Hero(Smith, 2, true);
        var alex = Hero(Alex, 2);
        var enemy = Enemy();
        var pool = Dice(1, 2, 6);
        var forge = Skill(smith, "단조");
        Assert.IsTrue(_battle.TryForgeDie(smith, forge, 0, 2));
        Assert.IsTrue(_battle.TryForgeDie(smith, forge, 1, 2));
        Assert.AreEqual(18, pool.Find(2).Value);
        Fire(alex, "가르기", enemy, 2);
        Assert.AreEqual(73, enemy.status.currentHp, "5 × (0.7 + 18 × 0.2) × 1.3");
        Assert.AreEqual(16, alex.status.GetStatusValue(EffectType.Shield), "공방일체 13 + 명장의 낙인 3");
    }

    [Test]
    public void ChargedSkillKeepsOneBrandThroughNextTurnAndConsumesItOnFire()
    {
        var smith = Hero(Smith, 0, true);
        var alex = Hero(Alex);
        Enemy();
        alex.status.currentHp = 10f;
        Dice(1, 6, 3);
        Assert.IsTrue(_battle.TryForgeDie(smith, Skill(smith, "단조"), 0, 1));
        Insert(alex, "재정비", 1);
        Assert.AreEqual(0, alex.status.GetStatusValue(EffectType.Shield));
        NewTurn();
        Dice(3, 6, 6, 6);
        Insert(alex, "재정비", 0);
        Fire(alex, "재정비", alex);
        Assert.AreEqual(15, alex.status.currentHp);
        Assert.AreEqual(8, alex.status.GetStatusValue(EffectType.Shield));
        NewTurn();
        Dice(6, 6, 6);
        for (int i = 0; i < 3; i++) Insert(alex, "재정비", i);
        Fire(alex, "재정비", alex);
        Assert.AreEqual(19, alex.status.currentHp);
    }

    [Test]
    public void MasterpieceAddsStartDiceAtMostTwiceAndStopsTakingCharge()
    {
        var smith = Hero(Smith, 2);
        Enemy();
        var pool = Dice(6);
        var skill = Skill(smith, "걸작");
        NewTurn();
        int initial = pool.GeneratedThisTurn;
        pool = Dice(6, 6, 6, 6, 6);
        Insert(smith, "걸작", 0);
        Assert.AreEqual(6, _battle.GetDiceCharge(smith, skill));
        Insert(smith, "걸작", 1);
        Assert.AreEqual(4, pool.Dice.Count);
        Assert.AreEqual(1, _battle.MasterpieceDice);
        Insert(smith, "걸작", 2);
        Insert(smith, "걸작", 3);
        Assert.AreEqual(2, _battle.MasterpieceDice);
        NewTurn();
        Assert.AreEqual(initial + 2, pool.GeneratedThisTurn);
        Assert.IsFalse(_battle.CanUseDiceSkill(smith, skill));
        Insert(smith, "걸작", pool.Dice[0].Id);
        Assert.AreEqual(0, _battle.GetDiceCharge(smith, skill));
    }

    [TestCase(false, 13, 3, 1)]
    [TestCase(true, 11, 5, 2)]
    public void DuelOnlyAffectsChosenEnemyAndGainsStagesAfterCompletedTurns(bool bloom, int taken, int heal, int power)
    {
        var actor = Hero(Gladiator, 0, bloom);
        var other = Enemy(99);
        var target = Enemy(100);
        GladiatorRules.StartDuel(actor, _battle.enemyParty);
        Assert.AreSame(target, actor.DuelTarget);
        Assert.IsNotNull(target.status.GetStatus(EffectType.DuelTarget));
        Assert.AreEqual(10, other.ReceiveDamage(10, actor, DamageType.True));
        Assert.AreEqual(taken, actor.ReceiveDamage(10, target, DamageType.True));
        Assert.AreEqual(13, target.ReceiveDamage(10, actor, DamageType.True));
        Assert.AreEqual(40 - taken, actor.status.currentHp);
        GladiatorRules.StartTurn(actor, 2);
        Assert.AreEqual(26, target.ReceiveDamage(20, actor, DamageType.True));
        Assert.AreEqual(40 - taken + heal, actor.status.currentHp);
        Assert.AreEqual(0, actor.status.AttackStatusModifier);
        GladiatorRules.StartTurn(actor, 4);
        target.status.currentHp = 0;
        GladiatorRules.StartTurn(actor, 5);
        Assert.AreEqual(power * 2, actor.status.AttackStatusModifier);
    }

    [TestCase(0, 80f, 0f, true)]
    [TestCase(0, 79f, 0f, false)]
    [TestCase(2, 50f, 100f, true)]
    public void SwingChecksHealthAndRewardsNaturalCriticalHits(int rank, float hp, float crit, bool guaranteed)
    {
        var actor = Hero(Gladiator, rank);
        actor.status.origin.critRate = crit;
        var enemy = Enemy();
        enemy.status.currentHp = hp;
        Dice(4);
        float raw = 6 * (rank == 0 ? .6f : .9f) + 4;
        if (guaranteed) raw *= TheLastArk.Character.SynergyEffects.CritDamagePercent(actor.status) * .01f;
        if (crit == 100) raw *= 1.2f;
        Fire(actor, "휘두르기", enemy, 0);
        Assert.AreEqual(hp - ValueModifier.Floor(raw), enemy.status.currentHp);
    }

    [TestCase(40, 38)]
    [TestCase(100, 36)]
    public void CleavePaysBeforeMissingHealthAndRefundsOnlyOnLargeHit(int maxHp, int remaining)
    {
        var actor = Hero(Gladiator, 2);
        var target = Enemy(maxHp);
        Dice(3);
        Fire(actor, "내려가르기", target, 0);
        Assert.AreEqual(maxHp - 15, target.status.currentHp);
        Assert.AreEqual(remaining, actor.status.currentHp);
    }

    [TestCase(EnemyIntentVisualType.Attack, 2, 6)]
    [TestCase(EnemyIntentVisualType.Defend, 0, 0)]
    public void TackleReadsIntentAndOnlyScalesStrengthNextTurn(EnemyIntentVisualType intent, int weakness, int shield)
    {
        var actor = Hero(Gladiator, 2);
        actor.status.currentHp = 20;
        var enemy = Enemy();
        var ai = enemy.gameObject.AddComponent<EnemyAI>();
        typeof(EnemyAI).GetField("_preparedIntent", Private).SetValue(ai, new EnemyIntentData { VisualType = intent });
        Dice(3, 4, 5);
        Fire(actor, "태클", enemy, 0);
        Assert.AreEqual(95, enemy.status.currentHp);
        Assert.AreEqual(weakness, enemy.status.GetStatusValue(EffectType.Weakness));
        Assert.AreEqual(shield, actor.status.GetStatusValue(EffectType.Shield));
        Fire(actor, "태클", actor, 1);
        Assert.IsFalse(_battle.CanUseDiceSkill(actor, Skill(actor, "태클")));
        actor.status.ApplyStatusEffect(EffectType.Strength, 2, 0, StatusDurationType.Permanent);
        Assert.AreEqual(2, actor.status.AttackStatusModifier);
        NewTurn();
        GladiatorRules.StartTurn(actor, 1);
        Assert.AreEqual(5, actor.status.AttackStatusModifier);
        NewTurn();
        Assert.AreEqual(2, actor.status.AttackStatusModifier);
    }

    [Test]
    public void ExecutionRequiresAscendingInputsAndResetsEveryTurn()
    {
        var actor = Hero(Gladiator);
        var enemy = Enemy(1000);
        var pool = Dice(1, 2, 3, 4, 5, 6, 7);
        var skill = Skill(actor, "참수");
        Fire(actor, "참수", enemy, 1);
        Assert.AreEqual(7, pool.Dice.Count);
        for (int i = 0; i < 7; i++)
        {
            Assert.AreEqual(i + 1, _battle.GetDiceRule(skill, actor).value);
            float cost = ValueModifier.Floor(actor.status.currentHp * .15f);
            float paidHp = actor.status.currentHp - cost;
            float expected = 6 * 1.2f + i + 1 + (40 - paidHp) * .4f;
            if (i >= 3) expected *= TheLastArk.Character.SynergyEffects.CritDamagePercent(actor.status) * .01f;
            float before = enemy.status.currentHp;
            Fire(actor, "참수", enemy, i);
            Assert.AreEqual(ValueModifier.Floor(expected), before - enemy.status.currentHp);
            Assert.AreEqual(paidHp + (i >= 5 ? ValueModifier.Floor(expected * .3f) : 0), actor.status.currentHp);
        }
        NewTurn();
        Assert.AreEqual(1, _battle.GetDiceRule(skill, actor).value);
    }

    // ── 알렉스 ──────────────────────────────────────────────────────────────

    [TestCase(0, 93f)]
    [TestCase(1, 91f)]
    public void AlexCleaveScalesWithDie(int upgrade, float expectedHp)
    {
        var alex = Hero(Alex, upgrade); var enemy = Enemy();
        Dice(6);
        Fire(alex, "가르기", enemy, 0);
        Assert.AreEqual(expectedHp, enemy.status.currentHp, "A5 × (30/70 + 6×20)%");
    }

    [Test]
    public void AlexCleaveUpgrade2SplashesNeighbours()
    {
        var alex = Hero(Alex, 2); var left = Enemy(); var mid = Enemy(); var right = Enemy();
        Dice(6);
        Fire(alex, "가르기", mid, 0);
        Assert.AreEqual(91f, mid.status.currentHp);
        Assert.AreEqual(96f, left.status.currentHp, "50% of 9.5 → 4");
        Assert.AreEqual(96f, right.status.currentHp);
    }

    [Test]
    public void AlexShieldBashStunChanceCapsAt100()
    {
        var alex = Hero(Alex, 2); var enemy = Enemy();
        Dice(6);
        Fire(alex, "방패치기", enemy, 0);
        Assert.AreEqual(96f, enemy.status.currentHp, "A5 × (20 + 60)% = 4");
        Assert.IsNotNull(enemy.status.GetStatus(EffectType.Stun), "50 + 6×10 ≥ 100%");
    }

    [Test]
    public void AlexCounterStanceInputRangeAndCounts()
    {
        var alex = Hero(Alex, 0);
        Assert.IsFalse(Accepts(alex, "반격태세", 0));
        Assert.IsTrue(Accepts(alex, "반격태세", 1));
        Assert.IsTrue(Accepts(alex, "반격태세", 2));
        Assert.IsFalse(Accepts(alex, "반격태세", 3));
        alex.status.skillUpgradeOverride = 1;
        Assert.IsTrue(Accepts(alex, "반격태세", 3));
        Assert.IsFalse(Accepts(alex, "반격태세", 4));
        alex.status.skillUpgradeOverride = 2;
        Assert.IsTrue(Accepts(alex, "반격태세", 4));
        Assert.IsFalse(Accepts(alex, "반격태세", 5));

        Enemy(); Dice(4);
        Fire(alex, "반격태세", alex, 0);
        Assert.AreEqual(2, alex.status.GetStatus(EffectType.Taunt).remainingCharges);
        Assert.AreEqual(2, alex.status.GetStatus(EffectType.Counter).remainingCharges);
    }

    [Test]
    public void AlexRegroupChargesThenHealsAndShields()
    {
        var alex = Hero(Alex, 0); Enemy();
        Assert.AreEqual(15, Level(alex, "재정비").diceInput.chargeTarget);
        alex.status.currentHp = 20f;
        Dice(6, 6, 6);
        Insert(alex, "재정비", 0); Insert(alex, "재정비", 1); Insert(alex, "재정비", 2);
        var skill = Skill(alex, "재정비");
        Assert.IsTrue(_battle.IsChargeReady(alex, skill));
        Assert.AreEqual(Vector2Int.zero, _battle.PreviewSkillDice(alex, skill));
        Fire(alex, "재정비", alex);
        Assert.IsFalse(_battle.IsChargeReady(alex, skill));
        Assert.AreEqual(24f, alex.status.currentHp, "Heal A × 80% = 4");
        Assert.AreEqual(4f, alex.status.GetStatusValue(EffectType.Shield));
        alex.status.skillUpgradeOverride = 2;
        Assert.AreEqual(12, Level(alex, "재정비").diceInput.chargeTarget);
    }

    [Test]
    public void OffenseDefenseShieldsOnlyFirstAttackUnlessBloomed()
    {
        var alex = Hero(Alex, 0); var enemy = Enemy();
        Dice(6, 6);
        Fire(alex, "가르기", enemy, 0);
        Assert.AreEqual(3f, alex.status.GetStatusValue(EffectType.Shield), "50% of 7 HP damage");
        Fire(alex, "방패치기", enemy, 1);
        Assert.AreEqual(3f, alex.status.GetStatusValue(EffectType.Shield), "Only the first attack of the turn");

        alex.status.RemoveAllStatusEffects();
        alex.status.traitBloomOverride = 1;
        NewTurn();
        Dice(6, 6);
        Fire(alex, "가르기", enemy, 0);
        Fire(alex, "방패치기", enemy, 1);
        Assert.AreEqual(7f + 4f, alex.status.GetStatusValue(EffectType.Shield), "Bloom: 100% on every attack (7 + 4)");
    }

    // ── 이지스 ──────────────────────────────────────────────────────────────

    [Test]
    public void AegisSilverWedgeUsesOwnOrPartyShield()
    {
        var aegis = Hero(Aegis, 0); var ally = Hero(Kaede); var enemy = Enemy();
        aegis.status.ApplyStatusEffect(EffectType.Shield, 10f, 1);
        ally.status.ApplyStatusEffect(EffectType.Shield, 6f, 1);
        Dice(4, 4);
        Fire(aegis, "은빛 쐐기", enemy, 0);
        Assert.AreEqual(96f, enemy.status.currentHp, "S10 × 4 × 10%");
        aegis.status.skillUpgradeOverride = 2;
        NewTurn(); Dice(4);
        Fire(aegis, "은빛 쐐기", enemy, 0);
        Assert.AreEqual(87f, enemy.status.currentHp, "T16 × 4 × 15% = 9.6 → 9");
    }

    [Test]
    public void AegisGuardShieldConditionAndOtherAllyOnly()
    {
        var aegis = Hero(Aegis, 0); var ally = Hero(Kaede); Enemy();
        Assert.IsTrue(Accepts(aegis, "수호 방패", 3));
        Assert.IsFalse(Accepts(aegis, "수호 방패", 4));
        Assert.IsTrue(Level(aegis, "수호 방패").excludeSelf, "Other allies only");
        Dice(3);
        Fire(aegis, "수호 방패", ally, 0);
        Assert.AreEqual(2, ally.status.GetStatus(EffectType.Guard).remainingCharges);
        Assert.AreSame(aegis, ally.status.GetStatus(EffectType.Guard).source);
        Assert.AreEqual(15f, aegis.status.GetStatusValue(EffectType.Shield), "D3 × 5 on self");
        aegis.status.skillUpgradeOverride = 2;
        Assert.IsTrue(Accepts(aegis, "수호 방패", 4));
    }

    [Test]
    public void AegisVanguardCondition()
    {
        var aegis = Hero(Aegis, 0);
        Assert.IsFalse(Accepts(aegis, "선봉자", 3));
        Assert.IsTrue(Accepts(aegis, "선봉자", 4));
        aegis.status.skillUpgradeOverride = 1;
        Assert.IsTrue(Accepts(aegis, "선봉자", 3));
    }

    [Test]
    public void AegisGrandChargeConsumesOwnShield()
    {
        var aegis = Hero(Aegis, 0); var ally = Hero(Kaede); var a = Enemy(); var b = Enemy();
        Dice(6, 6, 6, 2);
        aegis.status.ApplyStatusEffect(EffectType.Shield, 20f, 1);
        for (int i = 0; i < 4; i++) Insert(aegis, "대돌진", i);
        var skill = Skill(aegis, "대돌진");
        Assert.IsTrue(_battle.IsChargeReady(aegis, skill));
        Assert.AreEqual(Vector2Int.zero, _battle.PreviewSkillDice(aegis, skill));
        Fire(aegis, "대돌진", a);
        Assert.IsFalse(_battle.IsChargeReady(aegis, skill));
        Assert.AreEqual(80f, a.status.currentHp, "S20 × 100% to every enemy");
        Assert.AreEqual(80f, b.status.currentHp);
        Assert.AreEqual(5f, ally.status.GetStatusValue(EffectType.Shield), "S20 × 25% to every ally");
        Assert.AreEqual(5f, aegis.status.GetStatusValue(EffectType.Shield), "Own shield consumed, then gets the ally share");
    }

    [Test]
    public void GuardianOathReducesProtectedDamage()
    {
        var aegis = Hero(Aegis, 0); var ally = Hero(Kaede); var enemy = Enemy();
        ally.status.ApplyStatusEffect(EffectType.Guard, 0f, 0, 0f, 1, -1, aegis);
        float before = aegis.status.currentHp;
        EffectEngine.ProcessSkill(enemy, new List<BattleCharacter> { ally }, new SkillLevelData { effects = new List<EffectEntry> {
            new EffectEntry { type = EffectType.Damage, damageType = DamageType.Physical, multiplier = 0f, fixedValue = 20f } } });
        float armor = aegis.status.FinalArmor;
        Assert.AreEqual(Mathf.Floor((20f - armor) * 0.75f), before - aegis.status.currentHp, "25% protect reduction after the protector's defense");
    }

    // ── 카에데 ──────────────────────────────────────────────────────────────

    [Test]
    public void KaedeStabLimitsInputUsesAndExtraHits()
    {
        var kaede = Hero(Kaede, 1); var enemy = Enemy();
        Assert.IsTrue(Accepts(kaede, "단검 찌르기", 0));
        Assert.IsTrue(Accepts(kaede, "단검 찌르기", 2));
        Assert.IsFalse(Accepts(kaede, "단검 찌르기", 3));
        Dice(2, 2, 2, 2);
        Fire(kaede, "단검 찌르기", enemy, 0);
        Assert.AreEqual(92f, enemy.status.currentHp, "5 + 2 physical damage, then the second hit triggers the first hit's bleed");
        Assert.AreEqual(1f, enemy.status.GetStatusValue(EffectType.Bleed));
        Fire(kaede, "단검 찌르기", enemy, 1);
        Fire(kaede, "단검 찌르기", enemy, 2);
        Assert.AreEqual(3, _battle.GetSkillUsesThisTurn(kaede, Skill(kaede, "단검 찌르기")));
        float hpBefore = enemy.status.currentHp;
        Fire(kaede, "단검 찌르기", enemy, 3);
        Assert.AreEqual(hpBefore, enemy.status.currentHp, "+1: 3 uses per turn, the 4th is refused");
        Assert.AreEqual(3, _battle.GetSkillUsesThisTurn(kaede, Skill(kaede, "단검 찌르기")));
    }

    [TestCase(0, 0, 1, 95)]
    [TestCase(1, 1, 1, 89)]
    [TestCase(2, 3, 6, 73)]
    public void StabAppliesBleedOnlyOnHitsThatDealHealthDamage(int rank, int firstBleed, int finalBleed, int finalHp)
    {
        var actor = Hero(Kaede, rank);
        var enemy = Enemy();
        Dice(2, 2);
        enemy.status.ApplyStatusEffect(EffectType.Shield, 5f, 1);
        Fire(actor, "단검 찌르기", enemy, 0);
        Assert.AreEqual(firstBleed, enemy.status.GetStatusValue(EffectType.Bleed));
        Fire(actor, "단검 찌르기", enemy, 1);
        Assert.AreEqual(finalBleed, enemy.status.GetStatusValue(EffectType.Bleed));
        Assert.AreEqual(finalHp, enemy.status.currentHp);
    }

    [Test]
    public void BlackDeathMakesZeroDieEveryThreeAttacks()
    {
        var kaede = Hero(Kaede, 0); var enemy = Enemy(1000f);
        var pool = Dice(1, 1, 1, 1, 6);
        Fire(kaede, "단검 찌르기", enemy, 0);
        Fire(kaede, "단검 찌르기", enemy, 1);
        Assert.IsFalse(System.Linq.Enumerable.Any(pool.Dice, d => d.Value == 0));
        Fire(kaede, "절개", enemy, 2, 3);
        Assert.IsTrue(System.Linq.Enumerable.Any(pool.Dice, d => d.Value == 0 && d.OriginalRoll == 0), "3rd actual attack fire generates a 0 die");
    }

    [Test]
    public void SplitDieKeepsTotalAndModifierButCannotExceedTenDice()
    {
        var kaede = Hero(Kaede, 0);
        var pool = Dice(3);
        pool.AddModifier(0, 2);
        var split = Skill(kaede, "연운·안개");
        Assert.IsTrue(_battle.TrySplitDie(kaede, split, 0, 1));
        Assert.AreEqual(2, pool.Dice.Count);
        Assert.AreEqual(2, pool.Dice[0].Value); Assert.AreEqual(0, pool.Dice[0].Modifier);
        Assert.AreEqual(3, pool.Dice[1].Value); Assert.AreEqual(2, pool.Dice[1].Modifier, "Modifier moves to the chosen die");
        Assert.AreEqual(BattleManager.DiceReasonUsed, _battle.GetDiceSkillUnavailableReason(kaede, split));

        NewTurn();
        pool = Dice(1, 1, 1, 1, 1, 1, 1, 1, 1, 6);
        Assert.IsNotNull(_battle.GetDiceSkillUnavailableReason(kaede, split));
        Assert.IsFalse(_battle.TrySplitDie(kaede, split, 9));
        Assert.AreEqual(10, pool.Dice.Count);
        Assert.AreEqual(0, _battle.GetSkillUsesThisTurn(kaede, split));
        pool.AddDie(new DieSpec(6)); Assert.AreEqual(11,pool.Dice.Count,"The shared pool remains unlimited");
        NewTurn();pool=Dice(1,1,1,1,1,1,1,1,6);
        Assert.IsTrue(_battle.TrySplitDie(kaede, split, 8)); Assert.AreEqual(10, pool.Dice.Count);
    }

    [TestCase(0)]
    [TestCase(1)]
    [TestCase(2)]
    public void MistSplitsIntoTwoAndRefreshesUsesEachTurn(int rank)
    {
        var kaede = Hero(Kaede, rank);
        var skill = Skill(kaede, "연운·안개");
        var pool = Dice(6);
        for (int i = 0; i <= rank; i++)
        {
            var die = pool.Dice[0];
            int value = die.Value;
            Assert.IsTrue(_battle.TrySplitDie(kaede, skill, die.Id));
            Assert.AreEqual(value / 2, pool.Dice[0].Value);
            Assert.AreEqual(value - value / 2, pool.Dice[1].Value);
        }
        Assert.IsFalse(_battle.TrySplitDie(kaede, skill, pool.Dice[0].Id));
        Assert.AreEqual(rank + 2, pool.Dice.Count);
        NewTurn();
        pool = Dice(1);
        Assert.IsTrue(_battle.TrySplitDie(kaede, skill, pool.Dice[0].Id));
        Assert.AreEqual(0, pool.Dice[0].Value);
        Assert.AreEqual(1, pool.Dice[1].Value);
    }

    [Test]
    public void IncisionScalesWithTargetBleed()
    {
        var kaede = Hero(Kaede, 0); var enemy = Enemy();
        enemy.status.ApplyStatusEffect(EffectType.Bleed, 4f, 3);
        Dice(3, 3);
        Fire(kaede, "절개", enemy, 0, 1);
        Assert.AreEqual(76f, enemy.status.currentHp, "20 physical damage based on the original four bleed, plus four bleed damage");
        Assert.AreEqual(5f, enemy.status.GetStatusValue(EffectType.Bleed), "4 − 1 + 2");
    }

    [Test]
    public void AmbushMatchesSecondUseInputValue()
    {
        var kaede = Hero(Kaede, 0); var enemy = Enemy(1000f);
        Dice(3, 3, 3, 4);
        Fire(kaede, "암습·구름", enemy, 0);
        Assert.AreEqual(996f, enemy.status.currentHp, "One hit of 7×70% = 4");
        Fire(kaede, "암습·구름", enemy, 1);
        Assert.AreEqual(988f, enemy.status.currentHp, "Matched second use: two hits");

        NewTurn(); Dice(3, 4);
        Fire(kaede, "암습·구름", enemy, 0);
        Fire(kaede, "암습·구름", enemy, 1);
        Assert.AreEqual(988f - 4f - 5f, enemy.status.currentHp, "Mismatch: one hit each (D3 → 4, D4 → 7×80% = 5)");
    }

    [Test]
    public void AmbushUpgrade2MatchedHitsIgnoreHalfArmor()
    {
        var kaede = Hero(Kaede, 2); var enemy = Enemy(1000f, armor: 4f);
        Dice(3, 3);
        Fire(kaede, "암습·구름", enemy, 0);
        Assert.AreEqual(1000f - 3f, enemy.status.currentHp, "7×110% = 7.7 − 4 = 3");
        Fire(kaede, "암습·구름", enemy, 1);
        Assert.AreEqual(997f - 5f - 5f, enemy.status.currentHp, "Matched: 7.7 − 2 = 5 per hit");
    }

    // ── 세레스 ──────────────────────────────────────────────────────────────

    [Test]
    public void CeresChanceCaptureMarksAndDebuffs()
    {
        var ceres = Hero(Ceres, 1); var enemy = Enemy();
        Dice(5);
        Fire(ceres, "기회 포착", enemy, 0);
        Assert.AreEqual(93f, enemy.status.currentHp, "M6 × 120% = 7 physical");
        Assert.IsNotNull(enemy.status.GetStatus(EffectType.HuntMark));
        Assert.AreEqual(3f, enemy.status.GetStatusValue(EffectType.Vulnerable), "⌊5÷2⌋ + 1");
        Assert.AreEqual(3f, enemy.status.GetStatusValue(EffectType.Corrosion));
        Assert.IsNull(ceres.status.GetStatus(EffectType.Focus), "+1 focus lasts only for this attack");
    }

    [Test]
    public void SicEmBoostsEffectNotInputAndStacksThenExpires()
    {
        var ceres = Hero(Ceres, 0); var kaede = Hero(Kaede, 0); Enemy();
        Dice(1, 2, 2);
        Fire(ceres, "저쪽을 공격해!", kaede, 0);
        Fire(ceres, "저쪽을 공격해!", kaede, 1);
        Assert.AreEqual(2, kaede.status.activeStatusEffects.FindAll(e => e.effectType == EffectType.DiceBoost).Count, "Re-use on the same ally stacks");
        Assert.AreEqual(1, _battle.GetDiceOnUseBonus(kaede, Skill(kaede, "단검 찌르기")));
        Assert.IsTrue(Accepts(kaede, "단검 찌르기", 2), "Input condition unchanged by the bonus");
        Fire(ceres, "저쪽을 공격해!", kaede, 2);
        Assert.AreEqual(2, kaede.status.activeStatusEffects.FindAll(e => e.effectType == EffectType.DiceBoost).Count, "Third use exceeds 2/turn: nothing applied");

        kaede.status.TickSideTurnEnd();
        Assert.AreEqual(0, _battle.GetDiceOnUseBonus(kaede, null), "Unused bonuses vanish at turn end");
    }

    [TestCase(0, 0, 0, 1)]
    [TestCase(0, 3, 3, 1)]
    [TestCase(1, 0, 2, 1)]
    [TestCase(1, 3, 5, 1)]
    [TestCase(2, 1, 3, 2)]
    [TestCase(2, 3, 5, 2)]
    public void SicEmBonusConsumedPerDieOnSuccessOnly(int rank, int castDie, int bonus, int charges)
    {
        var ceres = Hero(Ceres, rank); var kaede = Hero(Kaede, 0); var enemy = Enemy();
        var pool = Dice(castDie, 2, 3, 1);
        Fire(ceres, "저쪽을 공격해!", kaede, 0);
        Assert.AreEqual(bonus, _battle.GetDiceOnUseBonus(kaede, null));
        Fire(kaede, "단검 찌르기", enemy, 2);
        Assert.AreEqual(3, pool.Dice.Count, "Die 3 fails 0~2: nothing consumed");
        Assert.AreEqual(charges, kaede.status.GetStatus(EffectType.DiceBoost).remainingCharges);
        Fire(kaede, "단검 찌르기", enemy, 1);
        Assert.AreEqual(100f - Mathf.Floor(7f * (0.6f + 0.1f * (2 + bonus))), enemy.status.currentHp);
        Assert.AreEqual(charges - 1, kaede.status.GetStatus(EffectType.DiceBoost)?.remainingCharges ?? 0);
        var secondTarget = Enemy();
        Fire(kaede, "단검 찌르기", secondTarget, 3);
        int secondBonus = charges == 2 ? bonus : 0;
        Assert.AreEqual(100f - Mathf.Floor(7f * (0.6f + 0.1f * (1 + secondBonus))), secondTarget.status.currentHp);
        Assert.IsNull(kaede.status.GetStatus(EffectType.DiceBoost));
    }

    [Test]
    public void FrostTrapStunsOnlyFromTwoAtUpgrade2()
    {
        var ceres = Hero(Ceres, 2); var a = Enemy(); var b = Enemy();
        Dice(1, 2);
        Fire(ceres, "빙결 함정", a, 0);
        Assert.IsNull(a.status.GetStatus(EffectType.Stun));
        Assert.AreEqual(2f, a.status.GetStatusValue(EffectType.Weakness), "2 + ⌊1÷2⌋");
        NewTurn(); Dice(2);
        Fire(ceres, "빙결 함정", b, 0);
        Assert.IsNotNull(b.status.GetStatus(EffectType.Stun));
        Assert.AreEqual(3f, b.status.GetStatusValue(EffectType.Frailty));
    }

    [Test]
    public void HowlingBuffsEveryAlly()
    {
        var ceres = Hero(Ceres, 2); var kaede = Hero(Kaede, 0); Enemy();
        Dice(6);
        Fire(ceres, "하울링", ceres, 0);
        foreach (var hero in new[] { ceres, kaede })
        {
            Assert.AreEqual(4f, hero.status.GetStatusValue(EffectType.Strength), "2 + ⌊6÷3⌋");
            Assert.AreEqual(4f, hero.status.GetStatusValue(EffectType.Amplification));
            Assert.AreEqual(2f, hero.status.GetStatusValue(EffectType.Protection));
            Assert.AreEqual(2f, hero.status.GetStatusValue(EffectType.MagicGuard));
        }
    }

    [Test]
    public void HuntMarkRefreshOnASingleEnemyDoesNotStack()
    {
        Hero(Ceres);
        var target = Enemy();
        var refresh = typeof(BattleManager).GetMethod("RefreshHuntMarks", Private);
        refresh.Invoke(_battle, null);
        refresh.Invoke(_battle, null);
        Assert.AreEqual(20, target.status.GetStatusValue(EffectType.HuntMark));
        Assert.AreEqual(1, target.status.activeStatusEffects.FindAll(e => e.effectType == EffectType.HuntMark).Count);
    }

    [Test]
    public void FangPreviewFollowsBoostedAllyAndDoesNotConsumeACharge()
    {
        var ceres = Hero(Ceres);
        var ally = Hero(Kaede);
        var foe = Enemy();
        Dice(2, 1, 2);
        Fire(ceres, "저쪽을 공격해!", ally, 0);
        var preview = typeof(BattleManager).GetMethod("WillUseHuntBoost", Private);
        bool Marked(BattleCharacter member, int slot) =>
            (bool)preview.Invoke(_battle, new object[] { member, member.status.origin.activeSkills[slot] });
        Assert.IsFalse(Marked(ceres, 0));
        Assert.IsFalse(Marked(ally, 1), "Split does not spend on-use boosts.");
        Assert.IsTrue(Marked(ally, 0));
        Assert.AreEqual(1, ally.status.GetStatus(EffectType.DiceBoost).remainingCharges);
        Fire(ally, "단검 찌르기", foe, 1);
        Assert.IsFalse(Marked(ally, 0));
    }

    [Test]
    public void HuntMarkReplacesOldestAndBoostsAllyDamage()
    {
        var ceres = Hero(Ceres, 0); var a = Enemy(); var b = Enemy();
        _battle.ApplyHuntMark(ceres, a);
        _battle.ApplyHuntMark(ceres, b);
        Assert.IsNull(a.status.GetStatus(EffectType.HuntMark), "Cap 1: the oldest mark is replaced");
        Assert.AreEqual(20f, b.status.GetStatusValue(EffectType.HuntMark));
        b.ReceiveDamage(10f, ceres, DamageType.True);
        Assert.AreEqual(88f, b.status.currentHp, "+20% direct HP damage");

        ceres.status.traitBloomOverride = 1;
        _battle.ApplyHuntMark(ceres, a);
        Assert.IsNotNull(a.status.GetStatus(EffectType.HuntMark));
        Assert.IsNotNull(b.status.GetStatus(EffectType.HuntMark), "Bloom keeps 2 marks");
    }
}
