using System.Collections.Generic;
using TheLastArk.Battle;
using UnityEngine;

namespace TheLastArk.Skills
{
    public static class WhisperCultRules
    {
        private static readonly EffectType[] Transferable =
        {
            EffectType.Poison, EffectType.Bleed, EffectType.Burn, EffectType.Fear,
            EffectType.Pressure, EffectType.Despair, EffectType.Weakness
        };

        public static int HarmfulCount(CharacterStatus owner)
        {
            ulong seen = 0;
            int count = 0;
            foreach (var status in owner.activeStatusEffects)
            {
                if (status == null || !status.IsActive || !EffectEngine.IsNegativeStatus(status.effectType)) continue;
                ulong bit = 1UL << (int)status.effectType;
                if ((seen & bit) != 0) continue;
                seen |= bit;
                count++;
            }
            return count;
        }

        public static float GardenPower(CharacterStatus owner)
        {
            var garden = owner.GetPassiveEntry(PassiveTrait.PoisonGarden);
            return garden == null ? 0 : garden.value * HarmfulCount(owner);
        }

        private static List<EffectType> Candidates(CharacterStatus owner)
        {
            var result = new List<EffectType>();
            foreach (var type in Transferable)
                if (owner.GetStatus(type) != null) result.Add(type);
            return result;
        }

        internal static void Absorb(BattleCharacter actor, BattleCharacter ally, int count)
        {
            if (!ally || ally == actor || ally.status.currentHp <= 0f) return;
            var candidates = Candidates(ally.status);
            var effects = ally.status.activeStatusEffects;
            while (count-- > 0 && candidates.Count > 0)
            {
                int index = Random.Range(0, candidates.Count);
                var type = candidates[index];
                candidates.RemoveAt(index);
                foreach (var effect in effects)
                    if (effect != null && effect.IsActive && effect.effectType == type)
                        actor.status.activeStatusEffects.Add(effect);
                effects.RemoveAll(e => e != null && e.IsActive && e.effectType == type);
            }
            actor.view?.UpdateVisual(actor.status);
            ally.view?.UpdateVisual(ally.status);
        }

        // Copy each stack separately. Rounding, merging or re-applying would reset the original timers.
        internal static int Spread(BattleCharacter actor, List<BattleCharacter> enemies)
        {
            var types = Candidates(actor.status);
            if (types.Count == 0) return 0;
            bool spread = false;
            foreach (var enemy in enemies)
            {
                if (!enemy || enemy == actor || enemy.status.currentHp <= 0f) continue;
                foreach (var effect in actor.status.activeStatusEffects)
                    if (effect != null && effect.IsActive && types.Contains(effect.effectType))
                        enemy.status.activeStatusEffects.Add(effect.Copy());
                enemy.view?.UpdateVisual(enemy.status);
                spread = true;
            }
            if (!spread) return 0;
            actor.status.activeStatusEffects.RemoveAll(e => e != null && e.IsActive && types.Contains(e.effectType));
            actor.view?.UpdateVisual(actor.status);
            return types.Count;
        }

        internal static void Amplify(BattleCharacter target, int dice, int percent)
        {
            if (!target || target.status.currentHp <= 0f) return;
            foreach (var effect in target.status.activeStatusEffects)
                if (effect != null && effect.IsActive && (effect.effectType == EffectType.Poison || effect.effectType == EffectType.Fear))
                    effect.damagePerTurn *= 1f + percent * dice * .01f;
            target.view?.UpdateVisual(target.status);
        }

        public static SkillLevelData ResolveAltar(SkillLevelData level, int turn)
        {
            if (level?.special != SkillSpecial.SoulAltar) return level;
            var resolved = level.RuntimeCopy();
            resolved.diceInput = new DiceInputRule { diceCount = turn % 2 == 1 ? 2 : 1 };
            return resolved;
        }

        public static float MentalCost(CharacterStatus owner, SkillLevelData level)
            => ValueModifier.Floor(owner.FinalMaxMental * level.specialCount * .01f);

        public static string UnavailableReason(BattleCharacter actor, SkillLevelData level)
        {
            if (actor?.status == null || level == null) return null;
            if (level.special == SkillSpecial.Eternity && level.specialCount > 0 && actor.EternityUsed)
                return "이번 전투에서 이미 사용";
            if (level.special == SkillSpecial.SoulPledge || level.special == SkillSpecial.SoulAltar)
            {
                float cost = MentalCost(actor.status, level);
                if (actor.status.currentMental < cost) return $"정신력 {cost} 필요";
            }
            return null;
        }

        internal static float PayCost(BattleCharacter actor, SkillLevelData level, BattleManager battle)
        {
            float cost = MentalCost(actor.status, level);
            if (!actor.TrySpendMental(cost)) return 0;
            var ledger = actor.status.GetPassiveEntry(PassiveTrait.SoulLedger);
            if (ledger == null || actor.LedgerTriggers >= ledger.charges || battle?.enemyParty == null) return cost;
            BattleCharacter highest = null;
            foreach (var enemy in battle.enemyParty)
                if (enemy && enemy.status != null && enemy.status.currentHp > 0f
                    && (!highest || enemy.status.currentMental > highest.status.currentMental)) highest = enemy;
            if (!highest) return cost;
            actor.LedgerTriggers++;
            highest.status.ApplyStatusEffect(EffectType.Poison, ledger.value, ledger.duration, 0f, 0, -1, actor);
            highest.status.ApplyStatusEffect(EffectType.Fear, highest.status.GetStatusValue(EffectType.Fear) + ledger.value,
                ledger.duration, 0f, 0, -1, actor);
            highest.view?.UpdateVisual(highest.status);
            if (Application.isPlaying) BattleEffectLayer.Show(CombatStamp.SoulLedger, highest, Color.white, false);
            return cost;
        }

        public static void RestoreLedgers(List<BattleCharacter> combatants)
        {
            foreach (var owner in combatants)
            {
                if (!owner || owner.status == null || owner.status.currentHp <= 0f) continue;
                var ledger = owner.status.GetPassiveEntry(PassiveTrait.SoulLedger);
                if (ledger != null) owner.ReceiveMentalHeal(ledger.secondaryValue);
            }
        }
    }
}
