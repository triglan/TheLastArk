using UnityEngine;
using System.Collections.Generic;
using System.Collections;
using TheLastArk.Data;
using TheLastArk.Managers;
using TheLastArk.UI;
using TheLastArk.Skills;

public static class EffectEngine
{
    // 이번 턴 동안 각 적에게 부여된 화상 횟수 추적 (화염 망치용)
    private static Dictionary<BattleCharacter, int> _turnBurnCounts = new Dictionary<BattleCharacter, int>();
    private static int _lastTrackedTurn = -1;

    public static void ResetTurnBurnCounts(int currentTurn)
    {
        if (_lastTrackedTurn != currentTurn)
        {
            _lastTrackedTurn = currentTurn;
            _turnBurnCounts.Clear();
        }
    }

    /// <summary>Dice / shield inputs of the skill being fired (set by BattleManager around one fire; null for enemies).</summary>
    public static TheLastArk.Skills.SkillCast CurrentCast { get; set; }

    private static int CastDiceSum => CurrentCast?.DiceSum ?? 0;

    public static void ProcessSkill(BattleCharacter actor, List<BattleCharacter> targets, SkillLevelData data, string skillName = "", System.Action<DamageResult> onDamage = null)
    {
        ProcessSkill(actor, targets, data, null, skillName, onDamage);
    }

    /// <summary>Targets of one effect: the skill's targets, the caster, or every living ally of the caster.</summary>
    private static List<BattleCharacter> ScopedTargets(EffectEntry effect, BattleCharacter actor, List<BattleCharacter> targets)
    {
        switch (effect.targetScope)
        {
            case EffectTargetScope.Self:
                return new List<BattleCharacter> { actor };
            case EffectTargetScope.AllAllies:
                var bm = Object.FindObjectOfType<BattleManager>();
                bool enemySide = actor.status.origin != null && actor.status.origin.isEnemy;
                var party = bm == null ? null : enemySide ? bm.enemyParty : bm.playerParty;
                return party == null ? new List<BattleCharacter> { actor }
                    : party.FindAll(c => c != null && c.status != null && c.status.currentHp > 0f);
            default:
                return targets;
        }
    }

    /// <summary>Effective multiplier / fixed amount after dice scaling.</summary>
    public static float ScaledMultiplier(EffectEntry effect, int dice) => effect.multiplier + effect.multiplierPerDie * dice;
    public static float ScaledFixed(EffectEntry effect, int dice) => effect.fixedValue + effect.fixedPerDie * dice;
    public static float ScaledAmount(EffectEntry effect, int dice, float baseStat, float spellPower,
        int mana, int spentMana, int capacitor, int spentCapacitor)
        => baseStat * ScaledMultiplier(effect, dice) + ScaledFixed(effect, dice)
           + mana * effect.primalManaScaling + spentMana * effect.spentPrimalManaScaling
           + spellPower * effect.additionalSpellPowerMultiplier + capacitor * effect.capacitorScaling
           + spentCapacitor * effect.spentCapacitorScaling;

    public static bool UsesSpellPower(EffectEntry effect) =>
        (effect.type == EffectType.Damage && effect.damageType == DamageType.Magical)
        || effect.type == EffectType.MentalDamage || effect.type == EffectType.MentalHeal;

    public static float ScaledStatusValue(float baseValue, EffectEntry effect, int dice)
        => baseValue + (effect.valuePerDieDivisor > 0 ? Mathf.Floor(dice / (float)effect.valuePerDieDivisor) : 0f);

    /// <summary>
    /// Runs one skill / pattern as a single attack: taunt lock, once-per-skill protect, and 반격/반사 after all hits.
    /// </summary>
    public static void ProcessSkill(BattleCharacter actor, List<BattleCharacter> targets, SkillLevelData data, BattleCharacter primaryTarget, string skillName = "", System.Action<DamageResult> onDamage = null)
    {
        var sequence = ProcessSkillSequence(actor, targets, data, primaryTarget, CurrentCast, skillName, onDamage, false);
        try { while (sequence.MoveNext()) { } }
        finally { (sequence as System.IDisposable)?.Dispose(); }
    }

    /// <summary>Player skill timeline. Cast/attack contexts exist only during a hit, never across a wait.</summary>
    public static IEnumerator ProcessSkillSequence(BattleCharacter actor, List<BattleCharacter> targets, SkillLevelData data,
        BattleCharacter primaryTarget, TheLastArk.Skills.SkillCast cast, string skillName = "",
        System.Action<DamageResult> onDamage = null, bool animate = true)
    {
        if (actor == null || actor.status == null || targets == null || data?.effects == null) yield break;
        if (data.excludeSelf && data.targetType == TargetType.Friendly && targets.Contains(actor)) yield break;
        if (WhisperCultRules.UnavailableReason(actor, data) != null) yield break;
        bool magicLand = data.special == SkillSpecial.MagicLand;
        data = TheLastArk.Skills.PrimordialManaRules.Resolve(data, actor.status);
        if (TheLastArk.Skills.PrimordialManaRules.UnavailableReason(actor.status, data) != null) yield break;
        if (magicLand)
        {
            if (data.targetType == TargetType.Self) targets = new List<BattleCharacter> { actor };
            else
            {
                var battle = Object.FindObjectOfType<BattleManager>();
                if (battle != null)
                    targets = TargetResolver.Resolve(primaryTarget, data.targetType, battle.playerParty, battle.enemyParty, actor);
            }
        }
        float windup = animate ? TheLastArk.Skills.SkillVfxPlayback.BeginAttackWindup(data, actor,
            primaryTarget ?? InferPrimary(targets, data.targetType), skillName, targets) : 0f;
        if (windup > 0f)
        {
            yield return new WaitForSeconds(windup);
            if (actor == null || actor.status == null || actor.status.currentHp <= 0f
                || !targets.Exists(t => t != null && t.status != null && t.status.currentHp > 0f)) yield break;
        }
        if (cast == null && (actor.status.UsesPrimalMana || actor.status.UsesCapacitor || data.consumeAllPrimalMana || data.primalManaCost > 0
            || data.special == SkillSpecial.DownwardCleave || data.special == SkillSpecial.SoulPledge))
            cast = new TheLastArk.Skills.SkillCast();
        int die = cast?.DiceSum ?? 0;
        bool repeat = data.primalManaRepeatThreshold > 0 && actor.status.PrimalMana >= data.primalManaRepeatThreshold;
        int spent = data.primalManaCostAfterShield ? 0
            : actor.status.SpendPrimalMana(data.consumeAllPrimalMana ? actor.status.PrimalMana : data.primalManaCost);
        if (cast != null) cast.SpentPrimalMana = spent;
        TheLastArk.Skills.CapacitorRules.BeforeSkill(actor.status, data, cast);
        GladiatorRules.BeforeSkill(actor, data, cast);
        if (data.special == SkillSpecial.SoulPledge)
            cast.MentalSpent = WhisperCultRules.PayCost(actor, data, BattleManager.Active ?? Object.FindObjectOfType<BattleManager>());
        if (data.special == SkillSpecial.Eternity && data.specialCount > 0) actor.EternityUsed = true;
        var previousCast = CurrentCast;
        CurrentCast = cast;
        try
        {
            if (data.primalManaGainBeforeEffects) TheLastArk.Skills.PrimordialManaRules.GainActiveMana(actor.status, data, die);
            foreach (var wait in ProcessSkillCore(actor, targets, data, primaryTarget, skillName, onDamage, windup > 0f))
            {
                CurrentCast = previousCast;
                try { yield return wait; }
                finally { CurrentCast = cast; }
            }
        }
        finally { CurrentCast = previousCast; }

        if (repeat && CanRepeat(actor, targets, data))
        {
            if (animate && data.primalManaRepeatDelay > 0f)
                yield return new WaitForSeconds(data.primalManaRepeatDelay);
            // Recheck after the gap: never charge mana for a dead caster/target or reroll a target.
            if (CanRepeat(actor, targets, data))
            {
                int repeatSpent = actor.status.SpendPrimalMana(data.primalManaRepeatCost);
                if (cast != null) cast.SpentPrimalMana += repeatSpent;
                previousCast = CurrentCast;
                CurrentCast = cast;
                try
                {
                    foreach (var wait in ProcessSkillCore(actor, targets, data, primaryTarget, skillName, onDamage))
                        yield return wait;
                }
                finally { CurrentCast = previousCast; }
            }
        }
        if (actor != null && actor.status != null)
        {
            if (!data.primalManaGainBeforeEffects) TheLastArk.Skills.PrimordialManaRules.GainActiveMana(actor.status, data, die);
            TheLastArk.Skills.PrimordialManaRules.AfterSkill(actor.status, cast);
            TheLastArk.Skills.CapacitorRules.AfterSkill(actor.status, data, cast);
            TheLastArk.Skills.ProphecyBookRules.AfterSkill(actor, data, die);
            if ((actor.status.UsesPrimalMana || actor.status.UsesCapacitor) && actor.view != null) actor.view.UpdateVisual(actor.status);
        }
    }

    private static bool CanRepeat(BattleCharacter actor, List<BattleCharacter> targets, SkillLevelData data)
        => actor != null && actor.status != null && actor.status.currentHp > 0f && actor.status.PrimalMana >= data.primalManaRepeatCost
            && targets.Exists(t => t != null && t.status != null && t.status.currentHp > 0f);

    private static IEnumerable<WaitUntil> ProcessSkillCore(BattleCharacter actor, List<BattleCharacter> targets, SkillLevelData data, BattleCharacter primaryTarget, string skillName, System.Action<DamageResult> onDamage, bool afterWindup = false)
    {
        var current = TheLastArk.Battle.AttackContext.Current;
        if (current != null && current.IsPatternScope && current.Attacker == actor)
        {
            current.Retarget(primaryTarget ?? InferPrimary(targets, data.targetType), data.targetType);
            foreach (var wait in ProcessSkillEffects(actor, targets, data, skillName, onDamage, false))
                yield return wait;
            yield break;
        }
        var context = TheLastArk.Battle.AttackContext.Begin(actor, primaryTarget ?? InferPrimary(targets, data.targetType), data.targetType);
        if (CurrentCast != null && CurrentCast.IgnoreTaunt) context.IgnoreTaunt = true;
        try
        {
            foreach (var wait in ProcessSkillEffects(actor, targets, data, skillName, onDamage, afterWindup))
            {
                context.Suspend();
                try { yield return wait; }
                finally { context.Resume(); }
            }
        }
        finally { context.End(); }
    }

    /// <summary>마법·폭발 공격 스킬: 단일 마법 시전 또는 광역/폭발음을 냅니다. (물리 스킬의 전용 VFX 음향과 겹치지 않게 분리)</summary>
    private static void PlayMagicOrExplosionSound(SkillLevelData data, int targetCount)
    {
        if (!Application.isPlaying || data?.effects == null) return;
        bool hasMagicalDamage = false;
        bool isExplosion = !string.IsNullOrEmpty(data.customVfxName)
            && data.customVfxName.IndexOf("Explosion", System.StringComparison.OrdinalIgnoreCase) >= 0;

        foreach (EffectEntry effect in data.effects)
        {
            if (effect == null) continue;
            if (!isExplosion && !string.IsNullOrEmpty(effect.customVfxName)
                && effect.customVfxName.IndexOf("Explosion", System.StringComparison.OrdinalIgnoreCase) >= 0)
                isExplosion = true;
            if (effect.type == EffectType.Damage && effect.damageType == DamageType.Magical)
                hasMagicalDamage = true;
        }

        if (isExplosion) TheLastArk.Battle.BattleSound.Play("explosion");
        else if (hasMagicalDamage) TheLastArk.Battle.BattleSound.Play(targetCount >= 2 ? "explosion" : "magic_cast");
    }

    /// <summary>Main target of a single-primary attack: the middle of a full adjacent hit, otherwise the first.</summary>
    private static BattleCharacter InferPrimary(List<BattleCharacter> targets, TargetType type)
    {
        if (targets.Count == 0) return null;
        return type == TargetType.AdjacentEnemy && targets.Count == 3 ? targets[1] : targets[0];
    }

    private static IEnumerable<WaitUntil> ProcessSkillEffects(BattleCharacter actor, List<BattleCharacter> targets, SkillLevelData data, string skillName, System.Action<DamageResult> onDamage, bool afterWindup)
    {
        // 스킬 또는 패턴의 효과를 대상들에게 순서대로 적용합니다.

        float lastCalculatedValue = 0f;
        bool hadFocus = actor.status.GetStatus(EffectType.Focus) != null;
        var visuals = new TheLastArk.Skills.SkillVfxPlayback(data.visualEffect, data.effects, data.customVfxName, afterWindup, data.recastCount);
        if (data.special == SkillSpecial.PainPerfume && targets.Count > 0)
            WhisperCultRules.Absorb(actor, targets[0], data.specialCount);

        // 스킬 레벨에 지정된 커스텀 VFX가 있으면 대상들에게 재생
        if (Application.isPlaying && data.visualEffect?.IsConfigured != true && !string.IsNullOrEmpty(data.customVfxName))
        {
            foreach (BattleCharacter target in targets)
            {
                if (target != null)
                {
                    VFXManager.Instance?.SpawnVFX(data.customVfxName, target.transform.position);
                }
            }
        }

        foreach (EffectEntry effect in data.effects)
        {
            if (effect == null) continue;
            if (effect.type == EffectType.Taunt)
            {
                foreach (var target in ScopedTargets(effect, actor, targets))
                    if (target?.status != null) ExecuteEffect(effect, actor, target, skillName, ref lastCalculatedValue, null, visuals);
                continue;
            }

            if (effect.type != EffectType.Focus) continue;
            ExecuteEffect(effect, actor, actor, skillName, ref lastCalculatedValue, null, visuals);
        }

        bool focusOnlyThisSkill = false;
        bool tackleAttack = data.special == SkillSpecial.Tackle && targets.Count > 0
            && targets[0] && targets[0].GetComponent<EnemyAI>()?.PreparedIntent?.VisualType == EnemyIntentVisualType.Attack;
        bool deferredManaPaid = false;
        var onHitBleed = data.special == SkillSpecial.BleedOnHit ? data.effects.Find(e => e?.type == EffectType.Bleed) : null;
        if (onHitBleed != null)
        {
            var reportDamage = onDamage;
            onDamage = hit =>
            {
                if (hit.HealthDamage > 0f && hit.FinalTarget != null && hit.FinalTarget.status.currentHp > 0f)
                {
                    float applied = 0f;
                    ExecuteEffect(onHitBleed, actor, hit.FinalTarget, skillName, ref applied, null, visuals);
                }
                reportDamage?.Invoke(hit);
            };
        }
        foreach (EffectEntry effect in data.effects)
        {
            if (effect == null || effect == onHitBleed || effect.type == EffectType.Taunt) continue;
            if (data.special == SkillSpecial.Tackle && effect.type != EffectType.Damage && !tackleAttack) continue;
            if (effect.type == EffectType.Focus) { focusOnlyThisSkill |= effect.focusOnlyThisSkill; continue; }
            if (data.primalManaCostAfterShield && !deferredManaPaid && effect.type == EffectType.Damage)
            {
                int paid = actor.status.SpendPrimalMana(data.primalManaCost);
                if (CurrentCast != null) CurrentCast.SpentPrimalMana += paid;
                deferredManaPaid = true;
            }
            foreach (BattleCharacter target in ScopedTargets(effect, actor, targets))
            {
                if (target == null || target.status == null) continue;
                int hits = CurrentCast != null && CurrentCast.MatchedSecondUse && effect.matchedHitCount > 0
                    ? effect.matchedHitCount : effect.hitCount;
                int executions = effect.type == EffectType.Damage || effect.type == EffectType.MentalDamage
                    ? Mathf.Max(1, hits)
                    : 1;
                for (int i = 0; i < executions; i++)
                {
                    if ((effect.type == EffectType.Damage || effect.type == EffectType.MentalDamage)
                        && (target.status.currentHp <= 0f || actor.status.currentHp <= 0f)) break;
                    if (i == 1 && visuals.BeginFollowup(effect) is WaitUntil contact)
                    {
                        yield return contact;
                        if (!actor || !target || actor.status.currentHp <= 0f || target.status.currentHp <= 0f) break;
                    }
                    ExecuteEffect(effect, actor, target, skillName, ref lastCalculatedValue, onDamage, visuals, data);
                }
            }
        }
        if (data.special == SkillSpecial.DeathGarden)
        {
            float power = actor.status.FinalSpellPower;
            int count = WhisperCultRules.Spread(actor, targets);
            if (data.specialCount > 0 && count > 0)
            {
                // Use the garden's pre-cleanse spell power and resolve each extra hit separately.
                var thorn = new EffectEntry { type = EffectType.Damage, damageType = DamageType.Magical,
                    multiplier = 0, fixedValue = power * data.effects[0].multiplier * data.specialCount * .01f };
                for (int i = 0; i < count; i++)
                    foreach (var enemy in targets)
                        if (enemy && enemy.status.currentHp > 0f)
                            ExecuteEffect(thorn, actor, enemy, skillName, ref lastCalculatedValue, onDamage, visuals, data);
            }
        }
        if (data.special == SkillSpecial.Eternity)
            foreach (var target in targets) WhisperCultRules.Amplify(target, CastDiceSum, 10);
        // 집중 that lasts only for this skill.
        if (focusOnlyThisSkill && !hadFocus) actor.status.activeStatusEffects.RemoveAll(e => e != null && e.effectType == EffectType.Focus);
    }

    // A passive page uses normal resistances, panic and damage conversion without firing another skill.
    internal static void ApplyPageEffect(EffectEntry effect, BattleCharacter actor, BattleCharacter target)
    {
        float applied = 0f;
        ExecuteEffect(effect, actor, target, "예언서", ref applied);
    }

    private static void ExecuteEffect(EffectEntry effect, BattleCharacter actor, BattleCharacter target, string skillName, ref float lastCalculatedValue, System.Action<DamageResult> onDamage = null, TheLastArk.Skills.SkillVfxPlayback visuals = null, SkillLevelData level = null)
    {
        if ((CurrentCast?.SpentCapacitor ?? 0) < effect.minSpentCapacitor || actor.status.CapacitorCharge < effect.minCurrentCapacitor) return;
        int dice = CastDiceSum;
        if (effect.minDie > 0 && dice < effect.minDie) return;
        if (ResistedByFortress(effect.type, actor, target)) return;
        float chance = effect.chance + effect.chancePerDie * dice;
        // 불확실한 천칭: skill chance effects +25%p for allies (crit excluded).
        if (chance < 100f && TheLastArk.Battle.RelicRules.IsAlly(actor) && TheLastArk.Battle.RelicRules.Has(RelicEffectType.UncertainScales))
            chance += TheLastArk.Battle.RelicRules.Value(RelicEffectType.UncertainScales) * 100f;
        if (chance < 100f && Random.value * 100f >= Mathf.Max(0f, chance)) return;
        float multiplier = ScaledMultiplier(effect, dice);

        // 기본값은 시전자의 최종 공격력이고, 옵션에 따라 직전 결과를 다시 씁니다.
        bool usesSpellPower = UsesSpellPower(effect);
        bool usesActorStat = effect.type == EffectType.Damage ||
                             effect.type == EffectType.Heal ||
                             effect.type == EffectType.Shield ||
                             effect.type == EffectType.MentalDamage ||
                             effect.type == EffectType.MentalHeal ||
                             effect.type == EffectType.Bleed ||
                             effect.type == EffectType.Poison;
        float baseValue = effect.useActualResult
            ? lastCalculatedValue
            : !usesActorStat || Mathf.Approximately(multiplier, 0f)
                ? 0f
                : StatFor(effect, actor, usesSpellPower);
        float calculatedValue = ScaledAmount(effect, dice, baseValue, actor.status.FinalSpellPower,
            actor.status.PrimalMana, CurrentCast?.SpentPrimalMana ?? 0, actor.status.CapacitorCharge, CurrentCast?.SpentCapacitor ?? 0);
        if (effect.type == EffectType.Damage && actor.status.origin != null && actor.status.origin.isEnemy
            && Mathf.Approximately(multiplier, 0f))
        {
            if (effect.damageType == DamageType.Physical)
                calculatedValue += actor.status.AttackStatusModifier;
            else if (effect.damageType == DamageType.Magical)
                calculatedValue += actor.status.SpellPowerStatusModifier;
        }

        if (effect.selfMissingHealthPercent > 0f)
            calculatedValue += Mathf.Max(0f, actor.status.FinalMaxHp - actor.status.currentHp) * effect.selfMissingHealthPercent * .01f;
        if (level?.special == SkillSpecial.StokeEmbers && effect.type == EffectType.Damage)
            calculatedValue *= 1f + level.specialCount * .01f * actor.ForgeCount;
        if (level?.special == SkillSpecial.FullBloom && effect.type == EffectType.Damage)
            calculatedValue += actor.status.FinalSpellPower * WhisperCultRules.HarmfulCount(actor.status) * level.specialCount * .01f;
        if (level?.special == SkillSpecial.SoulPledge && effect.type == EffectType.MentalHeal)
            calculatedValue = CurrentCast.MentalSpent * effect.multiplier + ScaledFixed(effect, dice);
        if (CurrentCast?.Forger != null && (effect.type == EffectType.Damage || effect.type == EffectType.MentalDamage
            || effect.type == EffectType.Heal || effect.type == EffectType.MentalHeal || effect.type == EffectType.Shield))
            calculatedValue *= 1f + CurrentCast.ForgedBonus;
        if (effect.type != EffectType.Damage) visuals?.Play(effect, actor, target, skillName);
        switch (effect.type)
        {
            case EffectType.Damage:
                calculatedValue *= 1f + (CurrentCast?.SpentCapacitor ?? 0) * effect.damageBonusPercentPerSpentCapacitor * .01f;
                List<BattleCharacter> otherEnemies = effect.splashOtherEnemiesPercent > 0f || effect.loneTargetDamageBonusPercent > 0f
                    ? OtherLivingEnemies(actor, target) : null;
                if (otherEnemies != null && otherEnemies.Count == 0)
                    calculatedValue *= 1f + effect.loneTargetDamageBonusPercent * .01f;
                if (!effect.spentManaBonusIsFinalDamage && effect.spentPrimalManaBonusThreshold > 0 && (CurrentCast?.SpentPrimalMana ?? 0) >= effect.spentPrimalManaBonusThreshold)
                    calculatedValue *= 1f + effect.spentPrimalManaDamageBonusPercent * .01f;
                calculatedValue += Mathf.Max(0f, target.status.FinalMaxHp-target.status.currentHp) * effect.targetMissingHealthPercent * .01f;
                if (target.status.currentHp >= target.status.FinalMaxHp)
                    calculatedValue *= 1f + effect.fullHealthDamageBonusPercent * .01f;
                if (target.status.currentHp * 2f < target.status.FinalMaxHp)
                    calculatedValue *= 1f + effect.belowHalfHealthDamageBonusPercent * .01f;
                if (target.status.currentHp * 4f < target.status.FinalMaxHp)
                    calculatedValue *= 1f + effect.belowQuarterHealthDamageBonusPercent * .01f;
                // 치명타 판정
                bool isCrit = Random.value < (actor.status.FinalCritRate * 0.01f);
                if (GladiatorRules.GuaranteedCrit(level, target.status))
                {
                    if (isCrit) calculatedValue *= 1.2f;
                    isCrit = true;
                }
                float critScale = 1f;
                if (isCrit)
                {
                    float critMultiplier = (TheLastArk.Character.SynergyEffects.CritDamagePercent(actor.status) + actor.status.PassiveCritDamageBonus) * 0.01f;
                    // [저격수의 눈] 사수 아군의 치명타 피해량 +25%
                    if (actor.status.HasSynergy(SynergyType.Ranger) &&
                        ResourceManager.Instance != null && ResourceManager.Instance.HasRelicEffect(RelicEffectType.SniperEye))
                    {
                        critMultiplier += 0.25f;
                    }
                    if (target != null && actor.status.HasEquipment("Odachi")) critMultiplier += OdachiCritDamage;
                    calculatedValue = new TheLastArk.Battle.ValueModifier().AddMultiplier(critMultiplier).Raw(calculatedValue);
                    if (CurrentCast != null) CurrentCast.HadCrit = true;
                    critScale = critMultiplier;
                    Debug.Log($"[치명타!] {actor.characterName}의 공격이 치명타로 적중! (배율: {critMultiplier}x)");
                }

                if (effect.bonusPercentPerTargetBleed > 0f)
                    calculatedValue = new TheLastArk.Battle.ValueModifier()
                        .AddIncrease(target.status.GetStatusValue(EffectType.Bleed) * effect.bonusPercentPerTargetBleed * 0.01f)
                        .Raw(calculatedValue);
                if (TheLastArk.Battle.RelicRules.IsEnemy(actor) && actor.status.panic != null
                    && actor.status.panic.Type == TheLastArk.Battle.PanicType.Depression)
                    calculatedValue = new TheLastArk.Battle.ValueModifier().AddDecrease(TheLastArk.Battle.PanicState.DepressionEnemyDamageDecrease).Raw(calculatedValue);
                if (CurrentCast != null)
                    calculatedValue = new TheLastArk.Battle.ValueModifier()
                        .AddIncrease(effect.damageType == DamageType.Physical ? CurrentCast.PhysicalDamageBonus : 0f)
                        .AddIncrease(CurrentCast.DamageBonus).Raw(calculatedValue);
                if (CurrentCast != null && target.status.origin != null && target.status.origin.isEnemy) CurrentCast.HitTargets.Add(target);
                var attack = TheLastArk.Battle.AttackContext.Current;
                float previousIgnore = attack?.ArmorIgnore ?? 0f;
                float previousFinal = attack?.FinalDamageMultiplier ?? 1f;
                if (attack != null)
                {
                    if (effect.noAdjacentFinalDamageBonusPercent > 0f && !HasLivingNeighbour(target))
                        attack.FinalDamageMultiplier *= 1f + effect.noAdjacentFinalDamageBonusPercent * .01f;
                    if (effect.spentManaBonusIsFinalDamage && effect.spentPrimalManaBonusThreshold > 0
                        && (CurrentCast?.SpentPrimalMana ?? 0) >= effect.spentPrimalManaBonusThreshold)
                        attack.FinalDamageMultiplier *= 1f + effect.spentPrimalManaDamageBonusPercent * .01f;
                }
                if (attack != null && CurrentCast != null && CurrentCast.MatchedSecondUse && effect.matchedArmorIgnorePercent > 0f)
                    attack.ArmorIgnore = effect.matchedArmorIgnorePercent * 0.01f;
                if (attack != null) attack.ArmorIgnore = Mathf.Max(attack.ArmorIgnore, effect.armorIgnorePercent * .01f);
                float hitValue = calculatedValue;
                if (CurrentCast != null && CurrentCast.FirstHitBonus > 0f && !CurrentCast.FirstHitDone && attack != null && target == attack.PrimaryTarget)
                {
                    // 배반자: one bonus on the primary target's first hit (defense and crit applied once with it).
                    hitValue += CurrentCast.FirstHitBonus * critScale;
                    CurrentCast.FirstHitDone = true;
                }
                DamageResult damageResult = target.ReceiveDamageDetailed(hitValue, actor, effect.damageType,
                    playHitFeedback: visuals?.DefersHitFeedback(effect) != true);
                visuals?.Play(effect, actor, damageResult.FinalTarget ?? target, skillName, damageResult);
                GladiatorRules.AfterHit(actor, level, CurrentCast, damageResult);
                if (attack != null) attack.ArmorIgnore = previousIgnore;
                lastCalculatedValue = damageResult.HealthDamage;
                if (CurrentCast != null)
                {
                    CurrentCast.HealthDamageDealt += damageResult.HealthDamage;
                    var receiver = damageResult.FinalTarget != null ? damageResult.FinalTarget : target;
                    if (isCrit && receiver.status.currentHp > 0f && TheLastArk.Battle.RelicRules.IsAlly(actor)
                        && TheLastArk.Battle.RelicRules.Has(RelicEffectType.GlassBlade) && CurrentCast.Once.Add((receiver, "glass")))
                        receiver.status.ApplyStatusEffect(EffectType.Bleed, TheLastArk.Battle.RelicRules.Value(RelicEffectType.GlassBlade), 0, 0f, 0, -1, actor);
                    if (effect.damageType == DamageType.Magical) TheLastArk.Skills.SkillCast.Add(CurrentCast.MagicHealthDamage, receiver, damageResult.HealthDamage);
                    if (effect.damageType == DamageType.Physical) TheLastArk.Skills.SkillCast.Add(CurrentCast.PhysicalHealthDamage, receiver, damageResult.HealthDamage);
                    // [날카로운 못] 물리 피해 대상에게 고정 피해 1, 대상별 스킬당 1회 (방어·치명 미적용, 보호막 흡수 가능)
                    if (effect.damageType == DamageType.Physical && TheLastArk.Battle.RelicRules.IsAlly(actor)
                        && TheLastArk.Battle.RelicRules.Has(RelicEffectType.SharpNail) && receiver.status.currentHp > 0f
                        && CurrentCast.Once.Add((receiver, "nail")))
                        CurrentCast.HealthDamageDealt += receiver.ReceiveDamage(SharpNailDamage, null, DamageType.True, false);
                }
                onDamage?.Invoke(damageResult);
                if (effect.splashAdjacentPercent > 0f)
                    SplashAdjacent(effect, actor, effect.noAdjacentFinalDamageBonusPercent > 0f ? target : damageResult.FinalTarget ?? target,
                        (effect.splashUsesActualDamage ? damageResult.HealthDamage : calculatedValue) * effect.splashAdjacentPercent * .01f, visuals, skillName);
                if (effect.splashAllPercent > 0f)
                    SplashAll(effect, actor, damageResult.HealthDamage * effect.splashAllPercent * .01f, visuals, skillName);
                if (effect.splashOtherEnemiesPercent > 0f && otherEnemies != null)
                    SplashOthers(effect, actor, otherEnemies, calculatedValue * effect.splashOtherEnemiesPercent * .01f, onDamage, visuals, skillName);
                if (attack != null) attack.FinalDamageMultiplier = previousFinal;

                break;

            case EffectType.Heal:
                bool isPlayerActor = actor.status.origin != null && !actor.status.origin.isEnemy;
                // [기도실] 주고 받는 치유량 증가 배율
                float prayerRoomBonus = isPlayerActor && TrainManager.IsInitialized
                    ? TrainManager.Instance.GetPrayerRoomHealMultiplier()
                    : 0f;
                float finalHealValue = calculatedValue * (1f + prayerRoomBonus);

                // [타락 모듈] 적 대상 치유 시 치유량의 50%만큼 마법 피해
                bool convertsEnemyHealToDamage = isPlayerActor
                    && target?.status?.origin != null
                    && target.status.origin.isEnemy
                    && TrainManager.IsInitialized
                    && TrainManager.Instance.HasPartEffectInAnyCar(TrainPartEffectType.CorruptionModule);
                if (convertsEnemyHealToDamage)
                {
                    float corruptDmg = finalHealValue * 0.5f;
                    lastCalculatedValue = target.ReceiveDamage(corruptDmg, actor, DamageType.Magical);
                    NotificationManager.Instance?.ShowMessage($"[타락 모듈] {target.characterName}에게 마법 피해 {corruptDmg:F0}!", Color.magenta);
                    break;
                }

                lastCalculatedValue = target.ReceiveHeal(calculatedValue, actor, prayerRoomBonus);
                SupportRecipient(actor, target);

                // [하늘 가호 프로토콜] 치유로 아군 체력 100% 달성 시 해당 턴 공/주 +20%
                if (isPlayerActor && TrainManager.IsInitialized && TrainManager.Instance.HasPartEffectInAnyCar(TrainPartEffectType.SkyBlessingProtocol))
                {
                    if (target != null && target.status != null && target.status.currentHp >= target.status.FinalMaxHp)
                    {
                        target.status.bonusAttack += target.status.FinalAttack * 0.20f;
                        if (target.view != null) target.view.UpdateVisual(target.status);
                        NotificationManager.Instance?.ShowMessage($"[하늘 가호] {target.characterName} 풀피 달성! 이번 턴 공/주 +20%!", Color.yellow);
                    }
                }

                // [빛의 분수대] 단일 치유 시 50%만큼 최저 체력 아군 치유
                if (isPlayerActor && TrainManager.IsInitialized && TrainManager.Instance.HasPartEffectInAnyCar(TrainPartEffectType.FountainOfLight))
                {
                    var bm = Object.FindObjectOfType<BattleManager>();
                    if (bm != null && bm.playerParty != null)
                    {
                        BattleCharacter lowestAlly = null;
                        float lowestHpRatio = float.MaxValue;
                        foreach (var ally in bm.playerParty)
                        {
                            if (ally != null && ally.status != null && ally.status.currentHp > 0 && ally != target)
                            {
                                float ratio = ally.status.currentHp / ally.status.FinalMaxHp;
                                if (ratio < lowestHpRatio)
                                {
                                    lowestHpRatio = ratio;
                                    lowestAlly = ally;
                                }
                            }
                        }
                        if (lowestAlly != null)
                        {
                            float splashHeal = finalHealValue * 0.5f;
                            lowestAlly.ReceiveHeal(splashHeal, actor);
                            NotificationManager.Instance?.ShowMessage($"[빛의 분수대] {lowestAlly.characterName} 연쇄 치유 {splashHeal:F0}!", Color.cyan);
                        }
                    }
                }

                // [물고기와 빵 모듈] 시전자 본인 치유 시 20%만큼 모든 아군 광역 치유
                if (isPlayerActor && TrainManager.IsInitialized && TrainManager.Instance.HasPartEffectInAnyCar(TrainPartEffectType.LoavesAndFishesModule))
                {
                    if (actor != null && target == actor)
                    {
                        var bm = Object.FindObjectOfType<BattleManager>();
                        if (bm != null && bm.playerParty != null)
                        {
                            float aoeHeal = finalHealValue * 0.20f;
                            foreach (var ally in bm.playerParty)
                            {
                                if (ally != null && ally != actor && ally.status != null && ally.status.currentHp > 0)
                                {
                                    ally.ReceiveHeal(aoeHeal, actor);
                                }
                            }
                            NotificationManager.Instance?.ShowMessage($"[물고기와 빵] 전 아군 추가 광역 치유 {aoeHeal:F0}!", Color.cyan);
                        }
                    }
                }
                break;

            case EffectType.MentalDamage:
                calculatedValue += actor.status.ProphecyPage * effect.prophecyPageScaling;
                if (target.status.currentMental <= 0f)
                    calculatedValue *= 1f + effect.depletedMentalBonusPercent * .01f;
                calculatedValue = new TheLastArk.Battle.ValueModifier()
                    .AddIncrease(TheLastArk.Character.SynergyEffects.LowSanityMentalBonus(actor.status, target.status)).Raw(calculatedValue);
                lastCalculatedValue = target.TakeMentalDamage(calculatedValue, TheLastArk.Battle.RelicRules.IsAlly(actor), out var convertedHit);
                if (convertedHit.HasValue)
                {
                    if (CurrentCast != null) CurrentCast.HealthDamageDealt += convertedHit.Value.HealthDamage;
                    onDamage?.Invoke(convertedHit.Value);
                }
                break;

            case EffectType.MentalHeal:
                lastCalculatedValue = target.ReceiveMentalHeal(calculatedValue);
                break;

            case EffectType.Bleed:
                float bleedDmg = TheLastArk.Battle.ValueModifier.Floor((effect.value > 0 ? effect.value : baseValue * effect.multiplier) * DotScale(actor, target));
                ApplyBleed(target, bleedDmg, actor);
                CheckMageRuneOfCycle(actor, target);
                lastCalculatedValue = bleedDmg;
                break;

            case EffectType.Poison:
                int poisonTurns = Mathf.Max(1, effect.duration > 0 ? effect.duration : 3);
                float poisonBase = level?.special == SkillSpecial.PoisonScent ? ScaledStatusValue(effect.value, effect, dice)
                    : effect.value > 0 ? effect.value : baseValue * effect.multiplier;
                float poisonDmg = TheLastArk.Battle.ValueModifier.Floor(poisonBase * (actor == target && level?.special == SkillSpecial.PoisonScent ? 1f : DotScale(actor, target)));
                if (poisonDmg <= 0f && level?.special == SkillSpecial.PoisonScent) break;
                if (actor == target && level?.special == SkillSpecial.PoisonScent)
                    target.status.ApplyStatusEffect(EffectType.Poison, poisonDmg, poisonTurns, 0f, 0, -1, actor, effect.durationType);
                else ApplyPoison(target, poisonDmg, poisonTurns, actor, effect.durationType);
                CheckMageRuneOfCycle(actor, target);
                lastCalculatedValue = poisonDmg;
                break;

            case EffectType.Burn:
                int burnTurns = Mathf.Max(1, effect.duration > 0 ? effect.duration : 3);
                float burnDmg = TheLastArk.Battle.ValueModifier.Floor((effect.value > 0 ? effect.value : effect.multiplier * 100f) * DotScale(actor, target));
                ApplyBurn(target, burnDmg, burnTurns, actor, effect.durationType);
                CheckMageRuneOfCycle(actor, target);
                lastCalculatedValue = burnDmg;
                break;

            case EffectType.Stun:
                int stunTurns = Mathf.Max(1, effect.duration > 0 ? effect.duration : 3);
                target.status.ApplyStatusEffect(effect.type, 0f, stunTurns,
                    0f, 0, -1, actor, effect.durationType);
                CheckMageRuneOfCycle(actor, target);
                lastCalculatedValue = 0f;
                break;

            case EffectType.Strength:
            case EffectType.Weakness:
            case EffectType.Amplification:
            case EffectType.Frailty:
            case EffectType.Protection:
            case EffectType.Vulnerable:
            case EffectType.MagicGuard:
            case EffectType.Corrosion:
                float statValue = ScaledStatusValue(!Mathf.Approximately(effect.value, 0f)
                    ? effect.value
                    : !Mathf.Approximately(effect.fixedValue, 0f) ? effect.fixedValue : effect.multiplier, effect, dice);
                if (IsDebuffStat(effect.type)) statValue = TheLastArk.Battle.ValueModifier.Floor(statValue * DebuffScale(actor, target));
                else SupportRecipient(actor, target);
                target.status.ApplyStatusEffect(effect.type, statValue,
                    effect.duration > 0 ? effect.duration : TheLastArk.Battle.StatusRules.DefaultStatTurns,
                    0f, 0, -1, actor, effect.durationType);
                lastCalculatedValue = statValue;
                break;

            case EffectType.Focus:
                int focusTurns = Mathf.Max(1, effect.duration);
                actor.status.ApplyStatusEffect(effect.type, 0f, focusTurns, 0f, 0, -1, actor, effect.durationType);
                lastCalculatedValue = 0f;
                break;

            case EffectType.Taunt:
                int tauntCharges = Mathf.Max(1, effect.charges);
                RemoveOtherPartyTaunts(target);
                target.status.ApplyStatusEffect(effect.type, 0f, 0, 0f, tauntCharges, -1, actor, StatusDurationType.Charges);
                lastCalculatedValue = tauntCharges;
                break;

            case EffectType.Counter:
                int counterCharges = Mathf.Max(1, effect.charges);
                target.status.ApplyStatusEffect(effect.type, effect.value, 0, 0f, counterCharges, -1, actor,
                    effect.durationType == StatusDurationType.Default ? StatusDurationType.Charges : effect.durationType);
                lastCalculatedValue = counterCharges;
                break;

            case EffectType.Reflect:
                int reflectCharges = Mathf.Max(1, effect.charges);
                float reflectPercent = Mathf.Max(0f, effect.value);
                target.status.ApplyStatusEffect(effect.type, reflectPercent, 0, 0f,
                    reflectCharges, -1, actor, effect.durationType);
                lastCalculatedValue = reflectCharges;
                break;

            case EffectType.Shield:
                int shieldTurns = Mathf.Max(1, effect.duration);
                calculatedValue = TheLastArk.Battle.ValueModifier.Floor(calculatedValue);
                calculatedValue = target.GainShield(calculatedValue, actor, shieldTurns, effect.durationType);
                SupportRecipient(actor, target);
                lastCalculatedValue = calculatedValue;
                Debug.Log($"[보호막] {target.characterName} 보호막 {calculatedValue} 획득!");

                // [연인] 보호(보호막) 효과 아군 전체 동시 공유
                if (target.status.origin != null && !target.status.origin.isEnemy)
                {
                    var bm = Object.FindObjectOfType<BattleManager>();
                    if (bm != null && bm._arcanaState != null && bm._arcanaState.isLoversActiveThisTurn && bm.playerParty != null)
                    {
                        foreach (var ally in bm.playerParty)
                        {
                            if (ally != null && ally != target && ally.status != null && ally.status.currentHp > 0)
                            {
                                ally.status.ApplyStatusEffect(effect.type, calculatedValue, shieldTurns,
                                    0f, 0, -1, actor, effect.durationType);
                                if (ally.view != null) ally.view.UpdateVisual(ally.status);
                            }
                        }
                    }
                }
                break;

            case EffectType.Resurrection:
                target.TryTriggerResurrectionTrait();
                lastCalculatedValue = 1f;
                break;

            case EffectType.Blockade:
            case EffectType.Fatigue:
            case EffectType.Confusion:
            case EffectType.Frost:
            case EffectType.Fear:
            case EffectType.Pressure:
            case EffectType.Despair:
            case EffectType.Pierce:
                // 봉쇄·피로·냉기 are player-only limits.
                if (TheLastArk.Battle.StatusRules.IsPlayerOnly(effect.type) && target.status.origin != null && target.status.origin.isEnemy)
                {
                    lastCalculatedValue = 0f;
                    break;
                }
                float limitValue = ScaledStatusValue(effect.value, effect, dice);
                if (level?.special == SkillSpecial.CrawlingSerpent && effect.type == EffectType.Fear)
                {
                    float existing = target.status.GetStatusValue(EffectType.Fear);
                    if (existing <= 0 && target.status.GetStatusValue(EffectType.Poison) <= 0) break;
                    if (existing > 0) limitValue += effect.secondaryValue;
                }
                if (effect.type == EffectType.Fear)
                    limitValue += actor.status.ProphecyPage * effect.prophecyPageScaling;
                if (effect.type == EffectType.Fear || effect.type == EffectType.Pressure)
                    limitValue = TheLastArk.Battle.ValueModifier.Floor(limitValue * DebuffScale(actor, target));
                if (level?.special == SkillSpecial.CrawlingSerpent && effect.type == EffectType.Fear)
                    limitValue += target.status.GetStatusValue(EffectType.Fear);
                target.status.ApplyStatusEffect(effect.type, limitValue,
                    Mathf.Max(1, effect.duration > 0 ? effect.duration : 3),
                    effect.secondaryValue, 0, effect.skillSlot, actor, effect.durationType);
                if (effect.type == EffectType.Blockade)
                    Object.FindObjectOfType<BattleManager>()?.RefreshDiceBlockade();
                lastCalculatedValue = effect.value;
                break;

            case EffectType.HuntMark:
                Object.FindObjectOfType<BattleManager>()?.ApplyHuntMark(actor, target);
                lastCalculatedValue = 0f;
                break;

            case EffectType.DiceBoost:
                // Bonus to this ally's next dice uses this turn; each instance covers `charges` dice.
                float dieBonus = ScaledStatusValue(effect.value, effect, dice);
                target.status.ApplyStatusEffect(EffectType.DiceBoost, dieBonus, 1, 0f, Mathf.Max(1, effect.charges), -1, actor, StatusDurationType.Turns);
                SupportRecipient(actor, target);
                lastCalculatedValue = dieBonus;
                break;

            case EffectType.Guard:
                // secondaryValue = protect damage reduction (%) applied after the protector's defense.
                target.status.ApplyStatusEffect(effect.type, 0f, 0, effect.secondaryValue,
                    Mathf.Max(1, effect.charges), -1, actor, StatusDurationType.Charges);
                lastCalculatedValue = effect.charges;
                break;
            case EffectType.Evasion:
                int evades=Mathf.Max(0, Mathf.FloorToInt(ScaledStatusValue(effect.charges, effect, dice)));
                if (evades>0) target.status.ApplyStatusEffect(EffectType.Evasion, 0f, 1, effect.secondaryValue,
                    evades, -1, actor, StatusDurationType.UntilOwnerPhase);
                lastCalculatedValue=evades;
                break;
        }

        if (CurrentCast != null && TheLastArk.Battle.RelicRules.IsEnemy(target) && IsStatusEffectType(effect.type)
            && target.status.GetStatus(effect.type) != null)
            CurrentCast.AppliedStatusToEnemy = true;

        if (effect.statusIcon != null)
        {
            ActiveStatusEffect activeEffect = target.status.GetStatus(effect.type);
            if (activeEffect != null) activeEffect.displayIcon = effect.statusIcon;
        }

        if (target?.view != null)
            target.view.UpdateVisual(target.status);
    }

    private const float SharpNailDamage = 1f;

    private static bool IsStatusEffectType(EffectType type)
        => type != EffectType.Damage && type != EffectType.Heal && type != EffectType.Shield && type != EffectType.MentalDamage
           && type != EffectType.MentalHeal && type != EffectType.Resurrection && type != EffectType.DiceBoost && type != EffectType.HuntMark;

    private const float OdachiCritDamage = 0.25f;
    private const float ElementalAmplify = 1.5f;
    private const float FortressResistChance = 0.25f;

    private static float DebuffScale(BattleCharacter actor, BattleCharacter target)
        => TheLastArk.Character.SynergyEffects.DebuffMultiplier(actor?.status, target?.status);

    /// <summary>원소 증폭: the wearer's skill DoTs on enemies +50% (relic / gear auto effects excluded).</summary>
    private static float DotScale(BattleCharacter actor, BattleCharacter target)
        => DebuffScale(actor, target) * (CurrentCast != null && TheLastArk.Battle.RelicRules.IsEnemy(target)
            && actor.status.HasEquipment("ElementalStaff") ? ElementalAmplify : 1f);

    internal static bool IsNegativeStatus(EffectType type)
        => type == EffectType.Stun || type == EffectType.Bleed || type == EffectType.Poison || type == EffectType.Burn
           || type == EffectType.Weakness || type == EffectType.Frailty || type == EffectType.Vulnerable || type == EffectType.Corrosion
           || type == EffectType.Blockade || type == EffectType.Fatigue || type == EffectType.Confusion || type == EffectType.Frost
           || type == EffectType.Fear || type == EffectType.Pressure || type == EffectType.Despair;

    /// <summary>요새의 반지: an enemy's negative status on the wearer is resisted 25% (first roll per type per attack is kept).</summary>
    private static bool ResistedByFortress(EffectType type, BattleCharacter actor, BattleCharacter target)
    {
        if (!IsNegativeStatus(type) || !TheLastArk.Battle.RelicRules.IsEnemy(actor) || !TheLastArk.Battle.RelicRules.IsAlly(target)
            || !target.status.HasEquipment("FortressRing")) return false;
        var attack = TheLastArk.Battle.AttackContext.Current;
        if (attack == null) return Random.value < FortressResistChance;
        if (!attack.ResistRolls.TryGetValue((target, type), out bool resisted))
            attack.ResistRolls[(target, type)] = resisted = Random.value < FortressResistChance;
        return resisted;
    }

    private static bool IsDebuffStat(EffectType type)
        => type == EffectType.Weakness || type == EffectType.Frailty || type == EffectType.Vulnerable || type == EffectType.Corrosion;

    /// <summary>지원가: an ally that actually received heal / shield / buff / dice bonus from a 지원가's active.</summary>
    private static void SupportRecipient(BattleCharacter actor, BattleCharacter target)
    {
        if (CurrentCast == null || actor?.status == null || target?.status?.origin == null || target.status.origin.isEnemy) return;
        if (!TheLastArk.Character.SynergyEffects.IsMember(actor.status, SynergyType.Support)) return;
        Object.FindObjectOfType<BattleManager>()?.GrantSupportMental(target);
    }

    /// <summary>Base stat for a scaled effect: explicit source, or ATK / SP by damage type.</summary>
    private static float StatFor(EffectEntry effect, BattleCharacter actor, bool usesSpellPower)
    {
        switch (effect.statSource)
        {
            case EffectStatSource.Attack: return actor.status.FinalAttack;
            case EffectStatSource.SpellPower: return actor.status.FinalSpellPower;
            case EffectStatSource.SelfShield: return CurrentCast?.SelfShield ?? actor.status.GetStatusValue(EffectType.Shield);
            case EffectStatSource.AllyShieldTotal: return CurrentCast?.AllyShieldTotal ?? 0f;
            case EffectStatSource.CurrentSelfShield: return actor.status.GetStatusValue(EffectType.Shield);
            case EffectStatSource.MissingHealth: return Mathf.Max(0f, actor.status.FinalMaxHp - actor.status.currentHp);
            default: return usesSpellPower ? actor.status.FinalSpellPower : actor.status.FinalAttack;
        }
    }

    /// <summary>Extra attack on each living neighbour of the target (each takes its own defense).</summary>
    private static bool HasLivingNeighbour(BattleCharacter target)
    {
        var battle = Object.FindObjectOfType<BattleManager>();
        if (battle == null || target?.status?.origin == null) return false;
        var party = target.status.origin.isEnemy ? battle.enemyParty : battle.playerParty;
        int i = party.IndexOf(target);
        return i >= 0 && ((i > 0 && party[i - 1]?.status?.currentHp > 0f)
            || (i + 1 < party.Count && party[i + 1]?.status?.currentHp > 0f));
    }

    private static void SplashAdjacent(EffectEntry effect, BattleCharacter actor, BattleCharacter target, float amount, TheLastArk.Skills.SkillVfxPlayback visuals, string skillName)
    {
        var bm = Object.FindObjectOfType<BattleManager>();
        if (bm == null || amount <= 0f || target?.status?.origin == null) return;
        var party = target.status.origin.isEnemy ? bm.enemyParty : bm.playerParty;
        int index = party.IndexOf(target);
        if (index < 0) return;
        foreach (int neighbour in new[] { index - 1, index + 1 })
        {
            if (neighbour < 0 || neighbour >= party.Count) continue;
            BattleCharacter side = party[neighbour];
            if (side?.status == null || side.status.currentHp <= 0f) continue;
            DamageResult result = side.ReceiveDamageDetailed(amount, actor, effect.damageType);
            visuals?.Play(effect, actor, result.FinalTarget ?? side, skillName);
            if (CurrentCast != null) CurrentCast.HealthDamageDealt += result.HealthDamage;
        }
    }

    // Follow-up damage uses the primary hit's actual HP loss; it does not roll another critical hit.
    private static void SplashAll(EffectEntry effect, BattleCharacter actor, float amount, TheLastArk.Skills.SkillVfxPlayback visuals, string skillName)
    {
        var bm = Object.FindObjectOfType<BattleManager>();
        if (bm == null || amount <= 0f) return;
        var party=actor.status.origin != null && actor.status.origin.isEnemy ? bm.playerParty : bm.enemyParty;
        foreach (var target in party)
        {
            if (target?.status == null || target.status.currentHp <= 0f) continue;
            var result=target.ReceiveDamageDetailed(amount,actor,effect.damageType);
            visuals?.Play(effect, actor, result.FinalTarget ?? target, skillName);
            if (CurrentCast != null) CurrentCast.HealthDamageDealt+=result.HealthDamage;
        }
    }

    private static List<BattleCharacter> OtherLivingEnemies(BattleCharacter actor, BattleCharacter primary)
    {
        var result = new List<BattleCharacter>();
        var battle = Object.FindObjectOfType<BattleManager>();
        if (battle == null) return result;
        var enemies = actor.status.origin != null && actor.status.origin.isEnemy ? battle.playerParty : battle.enemyParty;
        foreach (var enemy in enemies)
            if (enemy != primary && enemy?.status != null && enemy.status.currentHp > 0f) result.Add(enemy);
        return result;
    }

    private static void SplashOthers(EffectEntry effect, BattleCharacter actor, List<BattleCharacter> targets, float amount, System.Action<DamageResult> onDamage, TheLastArk.Skills.SkillVfxPlayback visuals, string skillName)
    {
        foreach (var target in targets)
        {
            if (target == null || target.status.currentHp <= 0f) continue;
            var result = target.ReceiveDamageDetailed(amount, actor, effect.damageType);
            visuals?.Play(effect, actor, result.FinalTarget ?? target, skillName);
            if (CurrentCast != null)
            {
                CurrentCast.HitTargets.Add(target);
                CurrentCast.HealthDamageDealt += result.HealthDamage;
                var receiver = result.FinalTarget != null ? result.FinalTarget : target;
                if (effect.damageType == DamageType.Magical) TheLastArk.Skills.SkillCast.Add(CurrentCast.MagicHealthDamage, receiver, result.HealthDamage);
                if (effect.damageType == DamageType.Physical) TheLastArk.Skills.SkillCast.Add(CurrentCast.PhysicalHealthDamage, receiver, result.HealthDamage);
            }
            onDamage?.Invoke(result);
        }
    }

    private static void RemoveOtherPartyTaunts(BattleCharacter target)
    {
        var bm = Object.FindObjectOfType<BattleManager>();
        if (bm == null || target?.status?.origin == null) return;
        var party = target.status.origin.isEnemy ? bm.enemyParty : bm.playerParty;
        if (party == null) return;

        foreach (var character in party)
        {
            if (character != null && character != target && character.status != null)
                character.status.activeStatusEffects.RemoveAll(effect => effect.effectType == EffectType.Taunt);
        }
    }

    private static void ApplyBleed(BattleCharacter target, float dmg, BattleCharacter actor)
    {
        target.status.ApplyStatusEffect(EffectType.Bleed, dmg, 0, 0f, 0, -1, actor);

        // [피안개] 아군 스킬로 출혈 부여·갱신 후 출혈 6 이상이면 현재 출혈만큼 즉시 피해, 대상별 아군 턴당 1회
        if (TheLastArk.Battle.RelicRules.IsAlly(actor) && TheLastArk.Battle.RelicRules.Has(RelicEffectType.BloodMist))
        {
            float bleedValue = target.status.GetStatusValue(EffectType.Bleed);
            var bm = Object.FindObjectOfType<BattleManager>();
            if (bleedValue >= BattleManager.BloodMistMinimum && bm != null && bm.TryBloodMist(target))
                target.ReceiveDamage(TheLastArk.Battle.ValueModifier.Floor(bleedValue), null, DamageType.True, false);
        }
    }

    private static void ApplyPoison(BattleCharacter target, float dmg, int turns, BattleCharacter actor, StatusDurationType durationType = StatusDurationType.Default)
    {
        bool isActorAlly = actor != null && actor.status.origin != null && !actor.status.origin.isEnemy;

        // [맹독 버섯] 아군 스킬 독 부여량 +1, 같은 스킬·대상 1회
        if (isActorAlly && CurrentCast != null && TheLastArk.Battle.RelicRules.Has(RelicEffectType.PoisonMushroom) && CurrentCast.Once.Add((target, "mushroom")))
        {
            dmg += TheLastArk.Battle.RelicRules.Value(RelicEffectType.PoisonMushroom);
        }

        // [늪지의 액체] 중독된 적에게 독을 부여할 때, 무작위 적 1명에게 대상 독 수치의 20%만큼 독을 부여
        bool wasPoisoned = target.status.activeStatusEffects.Exists(e => e.effectType == EffectType.Poison);
        target.status.ApplyStatusEffect(EffectType.Poison, dmg, turns,
            0f, 0, -1, actor, durationType);

        // [늪지의 액체] 이미 중독된 적에게 아군 스킬로 독 → 부여 후 독 20%(버림)를 다른 무작위 적에게 3라운드 전파, 스킬당 1회 (전파 독은 재발동 없음)
        if (wasPoisoned && isActorAlly && CurrentCast != null && TheLastArk.Battle.RelicRules.Has(RelicEffectType.SwampLiquid) && CurrentCast.Once.Add((null, "swamp")))
        {
            var bm = Object.FindObjectOfType<BattleManager>();
            if (bm != null && bm.enemyParty != null)
            {
                List<BattleCharacter> otherEnemies = new List<BattleCharacter>();
                foreach (var enemy in bm.enemyParty)
                {
                    if (enemy != null && enemy != target && enemy.status != null && enemy.status.currentHp > 0)
                        otherEnemies.Add(enemy);
                }
                if (otherEnemies.Count > 0)
                {
                    var extraTarget = otherEnemies[Random.Range(0, otherEnemies.Count)];
                    float spreadPoison = Mathf.Floor(target.status.GetStatusValue(EffectType.Poison) * TheLastArk.Battle.RelicRules.Value(RelicEffectType.SwampLiquid));
                    if (spreadPoison >= 1f) extraTarget.status.ApplyStatusEffect(EffectType.Poison, spreadPoison, 3);
                    Debug.Log($"[늪지의 액체] {extraTarget.characterName}에게 독 {spreadPoison} 전이!");
                }
            }
        }
    }

    private static void ApplyBurn(BattleCharacter target, float dmg, int turns, BattleCharacter actor, StatusDurationType durationType = StatusDurationType.Default)
    {
        bool isActorAlly = actor != null && actor.status.origin != null && !actor.status.origin.isEnemy;

        // [불나방] 화상이 시전자에게도 부여됨. 적에게 부여하는 화상 수치가 100% 증가
        if (isActorAlly && TheLastArk.Battle.RelicRules.IsEnemy(target) && TheLastArk.Battle.RelicRules.Has(RelicEffectType.FireMoth))
        {
            dmg = Mathf.Floor(dmg * (1f + TheLastArk.Battle.RelicRules.Value(RelicEffectType.FireMoth)));
            if (CurrentCast == null || CurrentCast.Once.Add((actor, "firemoth")))
                actor.status.ApplyStatusEffect(EffectType.Burn, 3f, 3);
        }

        target.status.ApplyStatusEffect(EffectType.Burn, dmg, turns,
            0f, 0, -1, actor, durationType);

        // [화염 망치] 이번 턴에 화상을 3번 이상 같은 적에게 부여하면 즉시 화상이 발동(수치 미감소)
        // [화염 망치] 같은 적에게 아군 턴 동안 스킬 3회로 화상 부여 시 현재 화상 피해 즉시 1회 (대상별 턴당 1회, 기간 차감 없음)
        if (isActorAlly && CurrentCast != null && TheLastArk.Battle.RelicRules.Has(RelicEffectType.FlameHammer) && CurrentCast.Once.Add((target, "flamehammer")))
        {
            var bm = Object.FindObjectOfType<BattleManager>();
            if (bm != null && bm.RegisterBurnSkill(target))
                target.ReceiveDamage(Mathf.Floor(target.status.FinalMaxHp * target.status.GetStatusValue(EffectType.Burn) * 0.01f), null, DamageType.True, false);
        }
    }

    private static void CheckMageRuneOfCycle(BattleCharacter actor, BattleCharacter target)
    {
        // 순환의 룬 resolves once per skill in BattleManager (AppliedStatusToEnemy).
    }

    public static void RestoreRandomAllyMental(float amount)
    {
        var bm = Object.FindObjectOfType<BattleManager>();
        if (bm == null || bm.playerParty == null || bm.playerParty.Count == 0) return;

        List<BattleCharacter> aliveAllies = new List<BattleCharacter>();
        foreach (var ally in bm.playerParty)
        {
            if (ally != null && ally.status != null && ally.status.currentHp > 0)
            {
                aliveAllies.Add(ally);
            }
        }

        if (aliveAllies.Count > 0)
        {
            var target = aliveAllies[Random.Range(0, aliveAllies.Count)];
            target.ReceiveMentalHeal(amount);
            Debug.Log($"[정신력 회복] {target.characterName} 정신력 {amount} 회복! (현재: {target.status.currentMental})");
        }
    }
}
