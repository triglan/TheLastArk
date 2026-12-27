using System.Collections.Generic;
using TheLastArk.Battle;
using UnityEngine;

namespace TheLastArk.Skills
{
    public static class GladiatorRules
    {
        public const int CriticalRecast = 3;
        public const int DrainRecast = 5;

        public static void StartDuel(BattleCharacter actor, List<BattleCharacter> enemies)
        {
            if (actor?.status?.GetPassiveEntry(PassiveTrait.GrandDuel) == null) return;
            BattleCharacter strongest = null;
            foreach (var enemy in enemies)
                if (enemy?.status != null && enemy.status.currentHp > 0f
                    && (!strongest || enemy.status.currentHp > strongest.status.currentHp))
                    strongest = enemy;
            actor.DuelTarget = strongest;
            actor.DuelRounds = 0;
            if (!strongest) return;
            strongest.status.ApplyStatusEffect(EffectType.DuelTarget, 0, 0, 0, 0, -1, actor, StatusDurationType.Marker);
            strongest.view?.UpdateVisual(strongest.status);
        }

        public static void StartTurn(BattleCharacter actor, int completedRounds)
        {
            if (actor?.status == null) return;
            actor.DuelRounds = completedRounds;
            float scale = actor.NextStrengthScale;
            actor.NextStrengthScale = 0f;
            if (actor.status.currentHp <= 0f) return;
            var duel = actor.status.GetPassiveEntry(PassiveTrait.GrandDuel);
            if (duel != null && completedRounds >= 4)
                actor.status.ApplyStatusEffect(EffectType.Strength, duel.charges, 0, StatusDurationType.Permanent);
            if (scale > 1f) actor.status.ApplyStatusEffect(EffectType.StrengthScale, scale, 1, StatusDurationType.Turns);
            if (duel != null || scale > 1f) actor.view?.UpdateVisual(actor.status);
        }

        public static void ApplyDuelDamage(BattleCharacter attacker, BattleCharacter defender, ValueModifier modifier)
        {
            if (!attacker) return;
            if (attacker.DuelTarget == defender)
                modifier.AddIncrease(attacker.status.GetPassiveEntry(PassiveTrait.GrandDuel).value * .01f);
            if (defender.DuelTarget == attacker)
                modifier.AddIncrease(defender.status.GetPassiveEntry(PassiveTrait.GrandDuel).secondaryValue * .01f);
        }

        public static void DrainDuelTarget(BattleCharacter attacker, BattleCharacter defender, float damage)
        {
            if (!attacker || attacker.DuelTarget != defender || attacker.DuelRounds < 2
                || damage <= 0f || attacker.status.currentHp <= 0f) return;
            attacker.ReceiveHeal(damage * attacker.status.GetPassiveEntry(PassiveTrait.GrandDuel).multiplier, attacker);
        }

        public static float HealthCost(CharacterStatus actor, SkillLevelData level)
        {
            if (level.special != SkillSpecial.DownwardCleave && level.special != SkillSpecial.Execution) return 0f;
            return ValueModifier.Floor(actor.currentHp * level.specialCount * .01f);
        }

        public static void BeforeSkill(BattleCharacter actor, SkillLevelData level, SkillCast cast)
        {
            if (level.special == SkillSpecial.TackleReturn)
            {
                actor.NextStrengthScale = level.specialCount * .01f;
                if (!CrewCombatEffects.ShowSpecial(actor, level))
                    BattlePortraitReaction.Support(actor.view?.displayImage, EffectType.Strength);
            }
            float cost = HealthCost(actor.status, level);
            if (cost <= 0f) return;
            if (cast != null) cast.HealthSpent = cost;
            actor.status.currentHp -= cost;
            actor.view?.UpdateVisual(actor.status);
        }

        public static bool GuaranteedCrit(SkillLevelData level, CharacterStatus target)
        {
            if (level?.special == SkillSpecial.Execution) return level.recastCount >= CriticalRecast;
            return level?.special == SkillSpecial.GladiatorSwing
                && target.currentHp * 100f >= target.FinalMaxHp * level.specialCount;
        }

        public static void AfterHit(BattleCharacter actor, SkillLevelData level, SkillCast cast, DamageResult hit)
        {
            if (actor.status.currentHp <= 0f || hit.HealthDamage <= 0f || level == null) return;
            float beforeHeal = actor.status.currentHp;
            if (level.special == SkillSpecial.DownwardCleave && hit.FinalTarget != null
                && hit.HealthDamage >= hit.FinalTarget.status.FinalMaxHp * .30f)
                actor.ReceiveHeal((cast?.HealthSpent ?? 0f) * .5f, actor);
            if (level.special == SkillSpecial.Execution && level.recastCount >= DrainRecast)
                actor.ReceiveHeal(hit.HealthDamage * .30f, actor);
            if (Application.isPlaying && actor.status.currentHp > beforeHeal && level.visualEffect?.IsConfigured != true
                && string.IsNullOrEmpty(level.customVfxName) && actor.status.origin?.passiveSkill?.passiveTrait == PassiveTrait.GrandDuel
                && level.effects?.Exists(e => e?.type == EffectType.Damage &&
                    (e.visualEffect?.IsConfigured == true || !string.IsNullOrEmpty(e.customVfxName))) != true)
                BattleEffectLayer.Show(CombatStamp.BloodReturn, actor, Color.white, false);
        }
    }
}
