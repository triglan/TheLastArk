using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using TheLastArk.Skills;

public class BattleDeathAndVfxTests
{
    private readonly List<Object> owned = new List<Object>();
    private T Own<T>(T value) where T : Object { owned.Add(value); return value; }
    [TearDown] public void Cleanup()
    {
        for (int i = owned.Count - 1; i >= 0; i--) if (owned[i] != null) Object.DestroyImmediate(owned[i]);
        owned.Clear(); TheLastArk.Battle.AttackContext.ResetAll(); EffectEngine.CurrentCast = null;
    }
    private EnemyBattleCharacter Enemy()
    {
        var data = Own(ScriptableObject.CreateInstance<CharacterData>());
        data.isEnemy = true; data.maxHp = 10; data.maxMental = 10;
        var root = Own(new GameObject("DeathTestEnemy", typeof(RectTransform)));
        var enemy = root.AddComponent<EnemyBattleCharacter>();
        enemy.AssignAndInitialize(data);
        return enemy;
    }
    private BattleCharacter Ally()
    {
        var data = Own(ScriptableObject.CreateInstance<CharacterData>());data.maxHp=100;
        var actor = Own(new GameObject("VfxRecipient")).AddComponent<BattleCharacter>();
        actor.status = new CharacterStatus(data);return actor;
    }
    [Test] public void LethalHitHidesRootAndChildrenButRetainsSlotData()
    {
        var enemy = Enemy(); var ui = Own(new GameObject("HP and status UI"));ui.transform.SetParent(enemy.transform);
        var status = enemy.CurrentStatus;
        enemy.BattleCharacterComponent.ReceiveDamage(20, null, DamageType.True);
        Assert.AreEqual(0,status.currentHp); Assert.IsFalse(enemy.gameObject.activeSelf);Assert.IsFalse(ui.activeInHierarchy);
        Assert.AreSame(status,enemy.CurrentStatus);Assert.NotNull(enemy.GetComponent<EnemyAI>());
    }
    [Test] public void HealthCostAndDirectZeroAlsoHideWithoutRepeatedRewards()
    {
        var enemy=Enemy();enemy.BattleCharacterComponent.SpendHealth(10);Assert.IsFalse(enemy.gameObject.activeSelf);
        enemy.ClaimDefeatReward();Assert.IsTrue((bool)typeof(EnemyBattleCharacter).GetField("_defeatRewardClaimed",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(enemy));
        enemy.AssignAndInitialize(enemy.enemyData);enemy.CurrentStatus.currentHp=0;enemy.ClaimDefeatReward();Assert.IsFalse(enemy.gameObject.activeSelf);
    }
    [Test] public void DefeatedSlotCanBeReusedAndItsAiStateResets()
    {
        var enemy=Enemy();enemy.BattleCharacterComponent.ReceiveDamage(20,null,DamageType.True);
        enemy.AssignAndInitialize(enemy.enemyData);
        Assert.IsTrue(enemy.gameObject.activeSelf);Assert.AreEqual(10,enemy.CurrentHp);
        Assert.IsFalse((bool)typeof(EnemyBattleCharacter).GetField("_defeatRewardClaimed",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(enemy));
    }
    [Test] public void ShieldAbsorptionDoesNotHideLivingEnemy()
    {
        var enemy=Enemy();enemy.CurrentStatus.ApplyStatusEffect(EffectType.Shield,30,1);
        enemy.BattleCharacterComponent.ReceiveDamage(20,null,DamageType.True);
        Assert.IsTrue(enemy.gameObject.activeSelf);Assert.AreEqual(10,enemy.CurrentHp);
    }
    [Test] public void ConfiguredVisualUsesActualRecipientAndDeduplicatesDamageAndDebuff()
    {
        var caster=Ally();var target=Ally();var settings=new SkillVfxSettings{prefab=Own(new GameObject("TestEffect"))};
        var playback=new SkillVfxPlayback(settings);var damage=new EffectEntry{type=EffectType.Damage};
        Assert.IsTrue(playback.TryResolve(damage,caster,target,out var chosen,out var recipient));Assert.AreSame(target,recipient);Assert.AreSame(settings,chosen);
        Assert.IsFalse(playback.TryResolve(new EffectEntry{type=EffectType.Vulnerable},caster,target,out chosen,out recipient));
        Assert.IsTrue(playback.TryResolve(damage,caster,Ally(),out chosen,out recipient),"AOE gets one visual on each recipient");
    }
    [Test] public void PerEffectOverrideAndCasterPlacementAreIndependent()
    {
        var caster=Ally();var target=Ally();var prefab=Own(new GameObject("TestEffect"));
        var shared=new SkillVfxSettings{prefab=prefab};var self=new SkillVfxSettings{prefab=prefab,placement=SkillVfxPlacement.Caster};
        var effect=new EffectEntry{type=EffectType.Shield,visualEffect=self};var playback=new SkillVfxPlayback(shared);
        Assert.IsTrue(playback.TryResolve(effect,caster,target,out var chosen,out var recipient));Assert.AreSame(caster,recipient);Assert.AreSame(self,chosen);
        Assert.IsFalse(playback.TryResolve(effect,caster,Ally(),out chosen,out recipient));
        Assert.IsTrue(playback.TryResolve(new EffectEntry{type=EffectType.Damage},caster,target,out chosen,out recipient));Assert.AreSame(target,recipient);
    }
    [Test] public void VisualAnchorUsesIllustrationCenterAndCopiedSettingsDoNotShareValues()
    {
        var actor=Ally();
        var image=Own(new GameObject("Standing Illust",typeof(RectTransform),typeof(UnityEngine.UI.Image))).GetComponent<UnityEngine.UI.Image>();
        image.transform.SetParent(actor.transform,false);image.rectTransform.sizeDelta=new Vector2(200,300);image.rectTransform.pivot=Vector2.zero;
        var view=actor.gameObject.AddComponent<CharacterView>();actor.view=view;
        view.displayImage=image;Assert.AreEqual(image.rectTransform.TransformPoint(new Vector3(100,150)),SkillVfxSettings.Anchor(actor));
        var settings=new SkillVfxSettings{prefab=Own(new GameObject("TestEffect")),scale=2,offset=new Vector2(3,4)};
        var copy=settings.Copy();copy.scale=5;Assert.AreEqual(2,settings.scale);Assert.AreSame(settings.prefab,copy.prefab);
    }
    [TestCase("Assassin", CombatStamp.Daggers, CombatStamp.Sparks)]
    [TestCase("Guardian", CombatStamp.Lance, CombatStamp.Parry)]
    [TestCase("Arbalist", CombatStamp.Arrow, CombatStamp.Sparks)]
    [TestCase("Pathfinder", CombatStamp.Claws, CombatStamp.Impact)]
    [TestCase("Archmage", CombatStamp.Mana, CombatStamp.Mana)]
    [TestCase("Temp", CombatStamp.Blade, CombatStamp.Parry)]
    [TestCase("Bulwark", CombatStamp.Arc, CombatStamp.Arc)]
    [TestCase("Doomsayer", CombatStamp.Omen, CombatStamp.Omen)]
    public void CrewHasDistinctAttackAndAppropriateReaction(string key, CombatStamp attack, CombatStamp hurt)
    {
        var data = Resources.Load<CharacterData>("Characters/Player/Data/" + key + "_Data");
        Assert.NotNull(data);
        Assert.AreEqual(attack, CrewCombatEffects.Attack(data, null, EffectType.Damage));
        Assert.AreEqual(hurt, CrewCombatEffects.Hurt(data, false, false, out _));
        Assert.AreEqual(CombatStamp.Parry, CrewCombatEffects.Hurt(data, true, false, out _));
        Assert.AreEqual(CombatStamp.None, CrewCombatEffects.Attack(data, null, EffectType.Heal));
    }

    [TestCase("Temp", 0, EffectType.Damage, CombatStamp.BlueBrushSlash)]
    [TestCase("Temp", 1, EffectType.Damage, CombatStamp.ShieldBash)]
    [TestCase("Assassin", 2, EffectType.Damage, CombatStamp.Crosscut)]
    [TestCase("Assassin", 0, EffectType.Damage, CombatStamp.DaggerThrust)]
    [TestCase("Assassin", 3, EffectType.Damage, CombatStamp.Ambush)]
    [TestCase("Guardian", 0, EffectType.Damage, CombatStamp.SilverThrust)]
    [TestCase("Guardian", 3, EffectType.Damage, CombatStamp.GrandChargeWave)]
    [TestCase("Pathfinder", 0, EffectType.Damage, CombatStamp.HuntStrike)]
    [TestCase("Pathfinder", 0, EffectType.HuntMark, CombatStamp.None)]
    [TestCase("Pathfinder", 2, EffectType.Weakness, CombatStamp.FrostTrap)]
    [TestCase("Pathfinder", 2, EffectType.Frailty, CombatStamp.FrostTrap)]
    [TestCase("Arbalist", 0, EffectType.Damage, CombatStamp.Arrow)]
    [TestCase("Arbalist", 1, EffectType.Damage, CombatStamp.Blast)]
    [TestCase("Arbalist", 2, EffectType.Damage, CombatStamp.Quickshot)]
    [TestCase("Arbalist", 3, EffectType.Damage, CombatStamp.Deadeye)]
    [TestCase("Archmage", 0, EffectType.Damage, CombatStamp.MerlinBolt)]
    [TestCase("Archmage", 2, EffectType.Damage, CombatStamp.Spellfield)]
    [TestCase("Archmage", 3, EffectType.Damage, CombatStamp.Starfall)]
    [TestCase("Bulwark", 1, EffectType.Damage, CombatStamp.Coil)]
    [TestCase("Bulwark", 2, EffectType.Damage, CombatStamp.CapacitorStrike)]
    [TestCase("Doomsayer", 0, EffectType.MentalDamage, CombatStamp.IllOmen)]
    [TestCase("Doomsayer", 1, EffectType.Damage, CombatStamp.Rift)]
    [TestCase("Doomsayer", 2, EffectType.Fear, CombatStamp.Dread)]
    [TestCase("Doomsayer", 3, EffectType.MentalDamage, CombatStamp.Apocalypse)]
    [TestCase("Forgemaster", 1, EffectType.Damage, CombatStamp.StokeEmbers)]
    [TestCase("Gladiator", 0, EffectType.Damage, CombatStamp.Sweep)]
    [TestCase("Gladiator", 1, EffectType.Damage, CombatStamp.DownwardCleave)]
    [TestCase("Gladiator", 2, EffectType.Damage, CombatStamp.Tackle)]
    [TestCase("Gladiator", 3, EffectType.Damage, CombatStamp.Execution)]
    public void OffensiveSkillUsesItsAssignedArtwork(string key, int slot, EffectType effect, CombatStamp expected)
    {
        var data = Resources.Load<CharacterData>("Characters/Player/Data/" + key + "_Data");
        Assert.AreEqual(expected, CrewCombatEffects.Attack(data, data.activeSkills[slot].skillName, effect));
    }

    [TestCase(0, CombatStamp.None)]
    [TestCase(1, CombatStamp.None)]
    [TestCase(2, CombatStamp.CounterStance)]
    [TestCase(3, CombatStamp.RallyWind)]
    public void AlexSelfBuffsUseTheirOwnArtwork(int slot, CombatStamp expected)
    {
        var data = Resources.Load<CharacterData>("Characters/Player/Data/Temp_Data");
        Assert.AreEqual(expected, CrewCombatEffects.SelfSkill(data, data.activeSkills[slot].skillName));
    }

    [Test] public void BlackthornOnlyAimsOnThePreparationStageAndFiresOnRecast()
    {
        var data = Resources.Load<CharacterData>("Characters/Player/Data/Arbalist_Data");
        var aim = data.activeSkills[3];
        Assert.AreEqual(CombatStamp.None, CrewCombatEffects.SelfSkill(data, data.activeSkills[0].skillName));
        Assert.AreEqual(CombatStamp.BlackthornFocus, CrewCombatEffects.SelfSkill(data, aim.skillName));
        foreach (var rank in aim.levels)
        {
            var prepare = SkillStageRules.Resolve(rank, 0);
            var fire = SkillStageRules.Resolve(rank, 1);
            Assert.AreEqual(TargetType.Self, prepare.targetType);
            Assert.IsTrue(prepare.effects.Exists(e => e.type == EffectType.Focus));
            Assert.IsFalse(prepare.effects.Exists(e => e.type == EffectType.Damage));
            Assert.AreEqual(TargetType.SingleEnemy, fire.targetType);
            var hit = fire.effects.Find(e => e.type == EffectType.Damage);
            Assert.NotNull(hit);
            Assert.AreEqual(CombatStamp.Deadeye, CrewCombatEffects.Attack(data, aim.skillName, hit.type));
        }
    }

    [Test] public void BlackthornFlightAndSoundResourcesLoad()
    {
        var bolts = Resources.Load<Texture2D>("Effects/CrewCombat/BlackthornBolts");
        Assert.NotNull(bolts);
        Assert.AreEqual(1024, bolts.width);
        Assert.AreEqual(512, bolts.height);
        Assert.AreEqual(FilterMode.Bilinear, bolts.filterMode);
        foreach (var key in new[] { "blast", "focus", "loose", "retreat", "verdict" })
            Assert.NotNull(Resources.Load<AudioClip>("Sound/Battle/blackthorn_" + key), key);
    }

    [TestCase("Archmage", 1, CombatStamp.ManaGather)]
    [TestCase("Archmage", 2, CombatStamp.LandWard)]
    [TestCase("Bulwark", 0, CombatStamp.HexScreen)]
    [TestCase("Bulwark", 1, CombatStamp.MagneticField)]
    [TestCase("Bulwark", 3, CombatStamp.ArkProtocol)]
    public void WardSkillsHaveRecipientArtAcrossRanks(string key, int index, CombatStamp expected)
    {
        var data = Resources.Load<CharacterData>("Characters/Player/Data/" + key + "_Data");
        var skill = data.activeSkills[index];
        Assert.AreEqual(expected, CrewCombatEffects.Ward(data, skill.skillName));
        Assert.AreEqual(CombatStamp.None, CrewCombatEffects.Ward(data, null));
        foreach (var rank in skill.levels)
            Assert.IsTrue(SkillStageRules.Resolve(rank, 0).effects.Exists(e => e.type == EffectType.Shield));
    }

    [Test] public void SpellAndCapacitorSoundsAreAvailableInPlayerResources()
    {
        foreach (var id in new[]
        {
            "merlin_cast", "merlin_bolt", "merlin_gather", "merlin_ward", "merlin_field", "merlin_origin",
            "cyan_screen", "cyan_magnet", "cyan_coil", "cyan_arc", "cyan_strike", "cyan_ark",
            "numen_omen", "numen_rift", "numen_shard", "numen_eclipse"
        })
            Assert.NotNull(Resources.Load<AudioClip>("Sound/Battle/" + id), id);
    }

    [Test] public void ForgingAndDuelStagesKeepDistinctArtwork()
    {
        var smith = Resources.Load<CharacterData>("Characters/Player/Data/Forgemaster_Data");
        var duel = Resources.Load<CharacterData>("Characters/Player/Data/Gladiator_Data");
        Assert.AreEqual(CombatStamp.HoneBlade, CrewCombatEffects.Ward(smith, smith.activeSkills[2].skillName));
        Assert.AreEqual(CombatStamp.TackleGuard, CrewCombatEffects.Ward(duel, duel.activeSkills[2].skillName));
        foreach (var rank in smith.activeSkills[0].levels) Assert.AreEqual(SkillSpecial.ForgeDie, rank.special);
        foreach (var rank in smith.activeSkills[3].levels) Assert.AreEqual(SkillSpecial.Masterpiece, rank.special);
        foreach (var rank in duel.activeSkills[2].levels)
            Assert.AreEqual(SkillSpecial.TackleReturn, SkillStageRules.Resolve(rank, 1).special);
        var execution = duel.activeSkills[3];
        foreach (var rank in execution.levels)
        {
            for (int count = 0; count <= 5; count++)
            {
                var stage = SkillStageRules.Resolve(rank, count);
                var stamp = CrewCombatEffects.Attack(duel, execution.skillName, EffectType.Damage, stage.recastCount);
                Assert.AreEqual(count < 3 ? CombatStamp.Execution : CombatStamp.FinalExecution, stamp);
                Assert.AreEqual(stamp == CombatStamp.FinalExecution, GladiatorRules.GuaranteedCrit(stage, null));
            }
            Assert.AreEqual(0, rank.recastCount);
        }
    }

    [Test] public void ForgeAndDuelSoundsLoadFromBattleResources()
    {
        foreach (var id in new[]
        {
            "anvil_forge", "anvil_embers", "anvil_hone", "anvil_masterpiece",
            "balthazar_sweep", "balthazar_cleave", "balthazar_ram", "balthazar_guard",
            "balthazar_rally", "balthazar_execute", "balthazar_final", "balthazar_draw"
        })
            Assert.NotNull(Resources.Load<AudioClip>("Sound/Battle/" + id), id);
    }

    [Test] public void CombatFlipbooksHaveSixteenSquareFrames()
    {
        foreach (CombatStamp stamp in System.Enum.GetValues(typeof(CombatStamp)))
        {
            if (stamp == CombatStamp.None) continue;
            var sheet = Resources.Load<Texture2D>("Effects/CrewCombat/" + stamp);
            Assert.NotNull(sheet, stamp.ToString());
            bool painted = stamp == CombatStamp.BlueBrushSlash || stamp == CombatStamp.ShieldBash
                || stamp == CombatStamp.CounterStance || stamp == CombatStamp.RallyWind
                || stamp == CombatStamp.SilverThrust || stamp == CombatStamp.WingedWard
                || stamp == CombatStamp.VanguardWard || stamp == CombatStamp.GrandChargeGather || stamp == CombatStamp.GrandChargeWave
                || stamp == CombatStamp.GrandChargeBurst || stamp == CombatStamp.DaggerThrust || stamp == CombatStamp.CrimsonMist
                || stamp == CombatStamp.Crosscut || stamp == CombatStamp.Ambush || stamp == CombatStamp.AmbushFollowup
                || stamp == CombatStamp.HuntTarget || stamp == CombatStamp.HuntSight || stamp == CombatStamp.HuntStrike
                || stamp == CombatStamp.FangDie || stamp == CombatStamp.FrostTrap || stamp == CombatStamp.WolfHowl
                || stamp == CombatStamp.Arrow || stamp == CombatStamp.Blast || stamp == CombatStamp.Quickshot
                || stamp == CombatStamp.Deadeye || stamp == CombatStamp.BlackthornFocus || stamp == CombatStamp.BlackthornRetreat
                || stamp == CombatStamp.MerlinFlight || stamp == CombatStamp.MerlinBolt || stamp == CombatStamp.ManaGather
                || stamp == CombatStamp.LandWard || stamp == CombatStamp.Spellfield || stamp == CombatStamp.Starfall
                || stamp == CombatStamp.HexScreen || stamp == CombatStamp.MagneticField || stamp == CombatStamp.Coil
                || stamp == CombatStamp.ChargeFlight || stamp == CombatStamp.CapacitorStrike || stamp == CombatStamp.ArkProtocol
                || stamp == CombatStamp.IllOmen || stamp == CombatStamp.Rift || stamp == CombatStamp.Dread || stamp == CombatStamp.Apocalypse
                || stamp == CombatStamp.ForgeDie || stamp == CombatStamp.StokeEmbers || stamp == CombatStamp.HoneBlade
                || stamp == CombatStamp.Masterpiece || stamp == CombatStamp.Sweep || stamp == CombatStamp.DownwardCleave
                || stamp == CombatStamp.Tackle || stamp == CombatStamp.TackleGuard || stamp == CombatStamp.TackleReturn
                || stamp == CombatStamp.Execution || stamp == CombatStamp.FinalExecution || stamp == CombatStamp.BloodReturn
                || stamp == CombatStamp.PoisonScent || stamp == CombatStamp.PainPerfume || stamp == CombatStamp.FullBloom
                || stamp == CombatStamp.DeathGarden || stamp == CombatStamp.SoulPledge || stamp == CombatStamp.CrawlingSerpent
                || stamp == CombatStamp.SoulAltar || stamp == CombatStamp.Eternity
                || stamp == CombatStamp.PoisonGarden || stamp == CombatStamp.SoulLedger;
            int width = stamp == CombatStamp.ShieldBashImpact ? 1024 : painted ? 1536 : 512;
            Assert.AreEqual(width, sheet.width, stamp.ToString());
            if (painted || stamp == CombatStamp.ShieldBashImpact) Assert.AreEqual(FilterMode.Bilinear, sheet.filterMode);
            Assert.AreEqual(sheet.width, sheet.height);
        }
    }

    [Test] public void AttackVisualDoesNotAlsoPlayOnCasterForItsFocusStatus()
    {
        var caster=Ally();var target=Ally();var settings=new SkillVfxSettings{prefab=Own(new GameObject("ArrowEffect"))};
        var focus=new EffectEntry{type=EffectType.Focus};var damage=new EffectEntry{type=EffectType.Damage};
        var playback=new SkillVfxPlayback(settings,new List<EffectEntry>{focus,damage});
        Assert.IsFalse(playback.TryResolve(focus,caster,caster,out var chosen,out var recipient));
        Assert.IsTrue(playback.TryResolve(damage,caster,target,out chosen,out recipient));Assert.AreSame(target,recipient);
        playback=new SkillVfxPlayback(settings,new List<EffectEntry>{focus});
        Assert.IsTrue(playback.TryResolve(focus,caster,caster,out chosen,out recipient),"Pure preparation skill still has a visual");
    }
}
