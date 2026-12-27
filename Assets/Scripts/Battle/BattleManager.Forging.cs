using System.Collections.Generic;
using TheLastArk.Battle;
using TheLastArk.Skills;
using UnityEngine;

public partial class BattleManager
{
    public const int MasterpieceLimit = 2;
    public int MasterpieceDice { get; private set; }
    private readonly Dictionary<(BattleCharacter, SkillInfo), BattleCharacter> chargedForgers =
        new Dictionary<(BattleCharacter, SkillInfo), BattleCharacter>();

    public static int ForgedValue(int value, SkillLevelData level)
        => Mathf.Min(level.specialCount, Mathf.FloorToInt(value * level.effects[0].multiplier));

    private void ChooseForgeTarget(BattleCharacter actor, SkillInfo skill, ActionDie material)
    {
        if (material == null || !material.IsAvailable) return;
        EnsureDiceUI();
        _diceUI?.ShowForgeDialog(material, GetSkillLevel(skill, actor), _dicePool.Dice,
            targetId => TryForgeDie(actor, skill, material.Id, targetId));
    }

    public bool TryForgeDie(BattleCharacter actor, SkillInfo skill, int materialId, int targetId)
    {
        if (!UsesDice || !IsPlayerTurn || materialId == targetId || actor?.status == null
            || !playerParty.Contains(actor) || !CanUseDiceSkill(actor, skill)) return false;
        var level = GetSkillLevel(skill, actor);
        var material = _dicePool.Find(materialId);
        var target = _dicePool.Find(targetId);
        if (level?.special != SkillSpecial.ForgeDie || level.effects.Count == 0 || target?.IsAvailable != true
            || material?.IsAvailable != true || !level.diceInput.AcceptsValue(GetDieInputValue(actor, material))) return false;
        int result = ForgedValue(target.Value, level);
        if (!_dicePool.TrySpend(new[] { materialId })) return false;
        // Keep the target's identity, die kind and any existing external modifiers.
        target.OriginalRoll = result - target.Modifier;
        target.Forger = actor;
        actor.ForgeCount++;
        GrantBrandShield(actor, material.Forger);
        if (!CrewCombatEffects.ShowSpecial(actor, level, target.Value))
        {
            BattleSound.Play("complete");
            BattlePortraitReaction.Support(actor.view?.displayImage, EffectType.ForgedDie);
        }
        FinishStoredDieSkill(actor, skill);
        return true;
    }

    private void FinishStoredDieSkill(BattleCharacter actor, SkillInfo skill)
    {
        MarkSkillUsed(actor, skill);
        CountActualSkillUse(actor);
        LockCompulsion(actor, skill);
        actor.status.lastUsedSkill = skill;
        actor.ResolveActionStatusEffects();
        _selectedDiceIds.Clear();
        _pendingDiceSkill = null;
        _pendingDiceActor = null;
        RefreshDiceUI();
        RefreshSkillSlots();
    }

    private static void GrantBrandShield(BattleCharacter actor, BattleCharacter forger)
    {
        if (!forger || actor.status.currentHp <= 0f) return;
        var brand = forger.status.GetPassiveEntry(PassiveTrait.MastersBrand);
        if (brand?.secondaryValue > 0f)
            actor.GainShield(forger.status.FinalAttack * brand.secondaryValue * .01f, forger);
    }

    private void CompleteMasterpiece(BattleCharacter actor, SkillLevelData level)
    {
        if (level.special != SkillSpecial.Masterpiece || MasterpieceDice >= MasterpieceLimit || !UsesDice) return;
        MasterpieceDice++;
        if (level.specialCount > 0)
        {
            _dicePool.Roll(level.specialCount);
            BattleSound.Play("dice_roll");
        }
        if (!CrewCombatEffects.ShowSpecial(actor, level))
            BattlePortraitReaction.Support(actor.view?.displayImage, EffectType.DiceBoost);
        Notify($"걸작 · 턴 시작 주사위 +{MasterpieceDice}", Color.cyan);
    }
}
