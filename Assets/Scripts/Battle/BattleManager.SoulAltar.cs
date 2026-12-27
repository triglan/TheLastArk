using System.Collections.Generic;
using TheLastArk.Battle;
using TheLastArk.Skills;

public partial class BattleManager
{
    private void ChooseAltar(BattleCharacter actor, SkillInfo skill, List<ActionDie> dice)
    {
        if (dice.Count == 2)
        {
            TrySoulAltar(actor, skill, dice[0].Id, dice[1].Id, 0);
            return;
        }
        if (dice.Count != 1) return;
        int turn = TurnNumber;
        EnsureDiceUI();
        _diceUI?.ShowAltarDialog(dice[0], delta =>
            TurnNumber == turn && TrySoulAltar(actor, skill, dice[0].Id, -1, delta));
    }

    public bool TrySoulAltar(BattleCharacter actor, SkillInfo skill, int firstId, int secondId, int delta)
    {
        if (!UsesDice || !IsPlayerTurn || actor?.status == null || !playerParty.Contains(actor)
            || !CanUseDiceSkill(actor, skill)) return false;
        var level = GetSkillLevel(skill, actor);
        var first = _dicePool.Find(firstId);
        if (level?.special != SkillSpecial.SoulAltar || first?.IsAvailable != true) return false;
        int result;
        if (level.diceInput.diceCount == 2)
        {
            var second = _dicePool.Find(secondId);
            if (delta != 0 || firstId == secondId || second?.IsAvailable != true) return false;
            result = first.Value + second.Value;
            if (!_dicePool.TrySpend(new[] { firstId, secondId })) return false;
            _dicePool.AddFixedDie(ActionDicePool.DefaultFaces, result);
        }
        else
        {
            if (secondId != -1 || (delta != 1 && delta != -1) || first.Value + delta < 0) return false;
            result = first.Value + delta;
            first.Modifier = result - first.OriginalRoll;
        }
        WhisperCultRules.PayCost(actor, level, this);
        CrewCombatEffects.ShowSpecial(actor, level, result);
        FinishStoredDieSkill(actor, skill);
        return true;
    }
}
