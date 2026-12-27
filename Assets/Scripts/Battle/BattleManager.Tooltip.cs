using System.Collections.Generic;
using TheLastArk.Battle;
using TheLastArk.Skills;
using TheLastArk.UI;
using UnityEngine;

public partial class BattleManager
{
    // Read the same input and effect values as a cast without spending dice or status charges.
    public Vector2Int? PreviewSkillDice(BattleCharacter actor, SkillInfo skill)
        => PreviewSkillDice(actor, skill, out _);

    internal Vector2Int? PreviewSkillDice(BattleCharacter actor, SkillInfo skill, out float forgeBonus)
    {
        forgeBonus = 0f;
        if (!UsesDice) return Vector2Int.zero;
        var level = GetSkillLevel(skill, actor);
        var rule = GetDiceRule(skill, actor);
        if (rule.IsCharge)
        {
            if (chargedForgers.TryGetValue((actor, skill), out var forger))
                forgeBonus = SkillCast.BrandBonus(forger);
            if (level?.chargeUsesLastDie != true) return Vector2Int.zero;
            if (IsChargeReady(actor, skill) && _lastChargeDie.TryGetValue((actor, skill), out int last))
                return new Vector2Int(last, last);
        }

        int needed = Mathf.Max(1, rule.diceCount);
        var fixedDice = new List<int>();
        if (_pendingDiceSkill == skill && _pendingDiceActor == actor) fixedDice.AddRange(_selectedDiceIds);
        int held = DiceDragSource.HeldDieId;
        if (held >= 0 && fixedDice.Count < needed && !fixedDice.Contains(held)) fixedDice.Add(held);
        var bonuses = new int[needed];
        int index = 0;
        foreach (var status in actor.status.activeStatusEffects)
        {
            if (status == null || !status.IsActive || status.effectType != EffectType.DiceBoost) continue;
            for (int i = 0; i < status.remainingCharges && index < needed; i++)
                bonuses[index++] = Mathf.FloorToInt(status.damagePerTurn);
        }
        bool maxValue = actor == _arcadiaMaxActor;
        int sum = 0;
        for (int i = 0; i < fixedDice.Count; i++)
        {
            var die = _dicePool.Find(fixedDice[i]);
            if (i >= needed || die == null || !die.IsAvailable || !rule.AcceptsValue(GetDieInputValue(actor, die))) return null;
            if (die.IsForged) forgeBonus = SkillCast.BrandBonus(die.Forger);
            sum += GetDieEffectValue(actor, die, bonuses[i], maxValue);
        }

        var available = new List<ActionDie>();
        int ordinary = 0;
        BattleCharacter availableForger = null;
        foreach (var die in _dicePool.Dice)
            if (die.IsAvailable && !fixedDice.Contains(die.Id) && rule.AcceptsValue(GetDieInputValue(actor, die)))
            {
                available.Add(die);
                if (die.IsForged) availableForger = die.Forger;
                else ordinary++;
            }
        if (available.Count + fixedDice.Count < needed) return null;
        // Without a held die, only promise the bonus if every legal selection includes a forged die.
        if (forgeBonus == 0f && ordinary + fixedDice.Count < needed)
            forgeBonus = SkillCast.BrandBonus(availableForger);
        int low = int.MaxValue, high = int.MinValue;
        void Complete(int slot, int total)
        {
            if (slot == needed)
            {
                low = Mathf.Min(low, total);
                high = Mathf.Max(high, total);
                return;
            }
            var seen = new HashSet<(int, int)>();
            for (int i = 0; i < available.Count; i++)
            {
                var die = available[i];
                if (die == null || !seen.Add((die.Value, maxValue ? die.Faces : 0))) continue;
                available[i] = null;
                Complete(slot + 1, total + GetDieEffectValue(actor, die, bonuses[slot], maxValue));
                available[i] = die;
            }
        }
        Complete(fixedDice.Count, sum);
        return new Vector2Int(low, high);
    }
}
