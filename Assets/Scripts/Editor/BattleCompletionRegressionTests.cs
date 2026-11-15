using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using TheLastArk.Battle;
using UnityEngine;
using UnityEngine.UI;

public class BattleCompletionRegressionTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private readonly List<Object> owned = new List<Object>();
    private BattleManager manager;
    private BattleCharacter actor, enemy;
    private UI.BattleResultUIManager results, previousResults;
    private RunManager previousRun;
    private TheLastArk.Managers.ResourceManager previousResources;
    private T Own<T>(T value) where T : Object { owned.Add(value); return value; }

    [SetUp] public void Setup()
    {
        previousRun = Object.FindObjectOfType<RunManager>();
        previousResources = Object.FindObjectOfType<TheLastArk.Managers.ResourceManager>();
        // Supply the scene service so Edit Mode never takes its runtime-only singleton bootstrap path.
        if (previousResources == null)
            Own(new GameObject("Completion test resources")).AddComponent<TheLastArk.Managers.ResourceManager>();
        previousResults = UI.BattleResultUIManager.Instance;
        results = Own(new GameObject("Result test manager")).AddComponent<UI.BattleResultUIManager>();
        typeof(UI.BattleResultUIManager).GetProperty("Instance").GetSetMethod(true).Invoke(null, new object[] { results });
        manager = Own(new GameObject("Completion test manager")).AddComponent<BattleManager>();
        manager.enabled = false;
        actor = Character(false); enemy = Character(true);
        manager.playerParty = new List<BattleCharacter> { actor };
        manager.enemyParty = new List<BattleCharacter> { enemy };
        typeof(BattleManager).GetField("_currentPhase", Private).SetValue(manager, BattlePhase.PlayerTurn);
    }

    private BattleCharacter Character(bool isEnemy)
    {
        var data = Own(ScriptableObject.CreateInstance<CharacterData>());
        data.isEnemy = isEnemy; data.maxHp = 10; data.maxMental = 30;
        data.activeSkills = new[] { new SkillInfo { skillName = "Finish", levels = new[] {
            new SkillLevelData { targetType = TargetType.SingleEnemy, effects = new List<EffectEntry> {
                new EffectEntry { type = EffectType.Damage, damageType = DamageType.True, multiplier = 0, fixedValue = 20 }
            } }
        } } };
        var character = Own(new GameObject(isEnemy ? "Test enemy" : "Test ally")).AddComponent<BattleCharacter>();
        character.status = new CharacterStatus(data);
        return character;
    }

    [TearDown] public void Cleanup()
    {
        if (results != null) typeof(UI.BattleResultUIManager).GetMethod("OnDestroy", Private).Invoke(results, null);
        foreach (var name in new[] { "BattleDebugCanvas", "BattleResultCanvas" })
        {
            var root = GameObject.Find(name);
            if (root != null) Object.DestroyImmediate(root);
        }
        for (int i = owned.Count - 1; i >= 0; i--) if (owned[i] != null) Object.DestroyImmediate(owned[i]);
        owned.Clear();
        if (previousRun == null)
        {
            var run = Object.FindObjectOfType<RunManager>();
            if (run != null) Object.DestroyImmediate(run.gameObject);
        }
        if (previousResources == null)
        {
            var resources = Object.FindObjectOfType<TheLastArk.Managers.ResourceManager>();
            if (resources != null) Object.DestroyImmediate(resources.gameObject);
        }
        typeof(UI.BattleResultUIManager).GetProperty("Instance").GetSetMethod(true).Invoke(null, new object[] { previousResults });
        EffectEngine.CurrentCast = null;
        AttackContext.ResetAll();
    }

    [TestCase(true)]
    [TestCase(false)]
    public void BattleResultClearsMerlinsMana(bool victory)
    {
        var merlin = Resources.Load<CharacterData>("Characters/Player/Data/Archmage_Data");
        actor.status = new CharacterStatus(merlin);
        actor.status.GainPrimalMana(12);
        Assert.AreEqual(12, actor.status.PrimalMana);
        (victory ? enemy : actor).status.currentHp = 0;
        manager.DebugCheckBattleEnd();
        Assert.IsFalse(manager.IsBattleOngoing);
        Assert.AreEqual(0, actor.status.PrimalMana);
    }

    [Test] public void OpeningAndClosingDebuggerDoesNotEnablePractice()
    {
        var owner = manager.gameObject.AddComponent<GameManager>(); owner.enabled = false;
        owner.battleManager = manager; owner.allCharacters = new List<BattleCharacter> { actor, enemy };
        var panel = owner.gameObject.AddComponent<BattleDebugPanel>();
        panel.Initialize(owner);
        panel.TogglePanel(); panel.TogglePanel();
        Assert.IsFalse(manager.DebugHoldsBattleOpen);
    }

    [Test] public void LethalDebugSkillEndsBattleOnceWithoutEnablingPractice()
    {
        Assert.IsTrue(manager.DebugPlaySkill(actor, 0, 0, false, enemy, 1, true));
        Assert.AreEqual(0, enemy.status.currentHp);
        Assert.IsFalse(manager.IsBattleOngoing);
        Assert.IsFalse(manager.DebugHoldsBattleOpen);
        var canvas = GameObject.Find("BattleResultCanvas");
        Assert.NotNull(canvas.transform.Find("VictoryOverlay"));
        manager.DebugCheckBattleEnd(); manager.DebugCheckBattleEnd();
        Assert.AreEqual(1, canvas.transform.childCount);
    }

    [Test] public void ExplicitPracticeWaitsUntilDisabledThenShowsVictory()
    {
        manager.DebugSetPracticeMode(true);
        Assert.IsTrue(manager.DebugPlaySkill(actor, 0, 0, false, enemy, 1, true));
        Assert.IsTrue(manager.IsBattleOngoing);
        Assert.IsTrue(manager.DebugHoldsBattleOpen);
        manager.DebugSetPracticeMode(false);
        Assert.IsFalse(manager.IsBattleOngoing);
        Assert.NotNull(GameObject.Find("BattleResultCanvas").transform.Find("VictoryOverlay"));
    }

    [Test] public void ResultsDoNotReuseCharacterOrNonInteractiveTooltipCanvases()
    {
        var character = Own(new GameObject("Character canvas", typeof(Canvas))).GetComponent<Canvas>();
        character.renderMode = RenderMode.ScreenSpaceCamera;
        var tooltip = Own(new GameObject("Battle Tooltip Canvas", typeof(Canvas))).GetComponent<Canvas>();
        tooltip.renderMode = RenderMode.ScreenSpaceOverlay; tooltip.sortingOrder = 500;
        var result = (Canvas)typeof(UI.BattleResultUIManager).GetMethod("GetCanvas", Private).Invoke(results, null);
        Assert.AreNotSame(character, result); Assert.AreNotSame(tooltip, result);
        Assert.AreEqual(RenderMode.ScreenSpaceOverlay, result.renderMode);
        Assert.Greater(result.sortingOrder, 100);
        Assert.NotNull(result.GetComponent<GraphicRaycaster>());
        Assert.AreEqual(new Vector2(1920, 1080), result.GetComponent<CanvasScaler>().referenceResolution);
    }
}
