#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TheLastArk.Skills;

public partial class BattleManager
{
    public SkillLevelData DebugSkillLevel(BattleCharacter actor, int index, int rank, bool repeatStage)
    {
        var skills = actor?.status?.origin?.activeSkills;
        if (skills == null || index < 0 || index >= skills.Length) return null;
        var levels = skills[index]?.levels;
        if (levels == null || rank < 0 || rank >= levels.Length || levels[rank] == null) return null;
        return PrimordialManaRules.Resolve(SkillStageRules.Resolve(levels[rank], repeatStage ? 1 : 0), actor.status);
    }

    public string DebugSkillReason(BattleCharacter actor, int index, int rank, bool repeatStage, BattleCharacter target, bool effects)
    {
        if (!IsPlayerTurn) return "플레이어 턴에만 실행할 수 있습니다. 연출 중에는 기다려 주세요.";
        if (!DebugLiving(actor) || !playerParty.Contains(actor)) return "살아 있는 아군을 선택하세요.";
        var level = DebugSkillLevel(actor, index, rank, repeatStage);
        if (level == null) return "스킬 데이터가 없습니다.";
        if (level.targetType == TargetType.Self) target = actor;
        if (!DebugLiving(target)) return "살아 있는 대상을 선택하세요.";
        if (level.excludeSelf && target == actor) return "자신에게 사용할 수 없는 스킬입니다.";
        if (level.targetType != TargetType.Self && !TargetResolver.IsValid(target, level.targetType, playerParty, enemyParty, actor, true))
            return "이 스킬에 맞는 적 또는 아군을 선택하세요.";
        if (!effects) return null;
        if (level.special == SkillSpecial.SoulAltar) return "영혼 제단은 보관함의 주사위로 사용하세요. 이펙트만 재생은 가능합니다.";
        var reason = WhisperCultRules.UnavailableReason(actor, level);
        if (reason != null) return reason;
        if (level.special == SkillSpecial.ForgeDie) return "보관함에서 재료 주사위를 단조에 놓고 대상을 선택하세요.";
        if (level.special == SkillSpecial.Masterpiece && (!UsesDice || MasterpieceDice >= MasterpieceLimit))
            return "걸작은 주사위 전투에서 최대 2회까지 사용할 수 있습니다.";
        if (level.special == SkillSpecial.SplitDie) return "주사위 분할은 보관함에서 테스트하세요. 이펙트만 재생은 가능합니다.";
        return PrimordialManaRules.UnavailableReason(actor.status, level);
    }

    private static bool DebugLiving(BattleCharacter actor) => actor?.status != null
        && actor.gameObject.activeInHierarchy && actor.status.currentHp > 0f;

    public bool DebugPlaySkill(BattleCharacter actor, int index, int rank, bool repeatStage, BattleCharacter target, int dieValue, bool effects)
    {
        if (DebugSkillReason(actor, index, rank, repeatStage, target, effects) != null) return false;
        var skill = actor.status.origin.activeSkills[index];
        var level = DebugSkillLevel(actor, index, rank, repeatStage);
        if (level.special == SkillSpecial.Execution && repeatStage) level.recastCount = Mathf.Max(1, dieValue - 1);
        if (level.targetType == TargetType.Self) target = actor;
        var targets = TargetResolver.Resolve(target, level.targetType, playerParty, enemyParty, actor, true);
        targets.RemoveAll(c => !DebugLiving(c));
        if (!effects)
        {
            DebugPreviewVisuals(actor, skill, level, targets, playerParty.FindAll(DebugLiving), dieValue, repeatStage);
            return true;
        }
        // Use the actual effect timeline (including repeats and resource branches), without
        // changing the equipped skill list, consuming pool dice, or advancing the turn.
        var cast = new SkillCast { IgnoreTaunt = true, SelfShield = actor.status.GetStatusValue(EffectType.Shield) };
        cast.MatchedSecondUse = repeatStage && level.special == SkillSpecial.MatchSecondUse;
        foreach (var ally in playerParty)
            if (DebugLiving(ally)) cast.AllyShieldTotal += ally.status.GetStatusValue(EffectType.Shield);
        int diceCount = Mathf.Max(1, level.diceInput?.diceCount ?? 1);
        for (int i = 0; i < diceCount; i++)
        {
            cast.EffectValues.Add(Mathf.Max(0, dieValue));
            cast.InputValues.Add(Mathf.Max(0, dieValue));
        }
        CancelPendingSelection();
        var execution = DebugRunSkill(actor, skill, level, target, targets, cast);
        if (Application.isPlaying) StartCoroutine(execution);
        else
        {
            try { while (execution.MoveNext()) { } }
            finally { (execution as System.IDisposable)?.Dispose(); }
        }
        return true;
    }

    internal static void DebugPreviewVisuals(BattleCharacter actor, SkillInfo skill, SkillLevelData level,
        List<BattleCharacter> targets, List<BattleCharacter> allies, int dieValue = 5, bool repeatStage = false)
    {
        if (!Application.isPlaying) return;
        int forged = level.special == SkillSpecial.ForgeDie && level.effects?.Count > 0
            ? ForgedValue(dieValue, level) : 0;
        if (CrewCombatEffects.ShowSpecial(actor, level, forged)) return;
        if (level.special == SkillSpecial.SplitDie)
        {
            int value = Mathf.Max(0, dieValue);
            if (BattleEffectLayer.ShowMist(actor, skill, level, value / 2, value - value / 2)) return;
        }
        float windup = SkillVfxPlayback.BeginAttackWindup(level, actor, targets.Find(DebugLiving), skill.skillName, targets);
        bool matched = repeatStage && level.special == SkillSpecial.MatchSecondUse;
        if (windup > 0f) actor.StartCoroutine(PreviewAfterWindup(actor, skill, level, targets, allies, windup, matched));
        else PlayPreviewVisuals(actor, skill, level, targets, allies, matched);
    }

    private static IEnumerator PreviewAfterWindup(BattleCharacter actor, SkillInfo skill, SkillLevelData level,
        List<BattleCharacter> targets, List<BattleCharacter> allies, float windup, bool matched)
    {
        yield return new WaitForSeconds(windup);
        targets.RemoveAll(c => !DebugLiving(c));
        if (DebugLiving(actor) && targets.Count > 0) PlayPreviewVisuals(actor, skill, level, targets, allies, matched, true);
    }

    private static void PlayPreviewVisuals(BattleCharacter actor, SkillInfo skill, SkillLevelData level,
        List<BattleCharacter> targets, List<BattleCharacter> allies, bool matched = false, bool afterWindup = false)
    {
        var playback = new SkillVfxPlayback(level.visualEffect, level.effects, level.customVfxName, afterWindup, level.recastCount);
        if (level.visualEffect?.IsConfigured != true && !string.IsNullOrEmpty(level.customVfxName))
            foreach (var target in targets) VFXManager.Instance.SpawnVFX(level.customVfxName, SkillVfxSettings.Anchor(target));
        if (level.effects == null || level.effects.Count == 0)
        {
            if (level.visualEffect?.IsConfigured == true)
                foreach (var target in targets) VFXManager.Instance.PlayConfigured(level.visualEffect, level.visualEffect.Recipient(actor, target));
            else if ((level.special == SkillSpecial.SplitDie || level.special == SkillSpecial.Masterpiece
                || level.special == SkillSpecial.TackleReturn) && string.IsNullOrEmpty(level.customVfxName))
                BattlePortraitReaction.Support(actor.view?.displayImage, EffectType.Evasion);
            return;
        }
        foreach (var effect in level.effects)
        {
            if (effect == null || effect.minCurrentCapacitor > actor.status.CapacitorCharge) continue;
            if (effect.targetScope == EffectTargetScope.Self) playback.Play(effect, actor, actor, skill.skillName);
            else foreach (var target in effect.targetScope == EffectTargetScope.AllAllies ? allies : targets)
            {
                int count = matched && effect.type == EffectType.Damage ? Mathf.Max(1, effect.matchedHitCount) : 1;
                for (int i = 0; i < count; i++) playback.Play(effect, actor, target, skill.skillName);
                if (effect.splashOtherEnemiesPercent > 0f && Active != null &&
                    CrewCombatEffects.Attack(actor.status.origin, skill.skillName, effect.type) == CombatStamp.Starfall)
                    foreach (var other in Active.enemyParty)
                        if (other != target && DebugLiving(other)) playback.Play(effect, actor, other, skill.skillName);
                if (effect.splashAdjacentPercent > 0f && Active != null &&
                    CrewCombatEffects.Attack(actor.status.origin, skill.skillName, effect.type) == CombatStamp.Blast)
                {
                    var party = Active.enemyParty;
                    int index = party.IndexOf(target);
                    if (index > 0 && DebugLiving(party[index - 1]))
                        playback.Play(effect, actor, party[index - 1], skill.skillName);
                    if (index >= 0 && index + 1 < party.Count && DebugLiving(party[index + 1]))
                        playback.Play(effect, actor, party[index + 1], skill.skillName);
                }
            }
        }
    }

    private IEnumerator DebugRunSkill(BattleCharacter actor, SkillInfo skill, SkillLevelData level,
        BattleCharacter target, List<BattleCharacter> targets, SkillCast cast)
    {
        DebugActionRunning = true;
        UpdateTurnEndButtonState();
        try
        {
            var sequence = EffectEngine.ProcessSkillSequence(actor, targets, level, target, cast, skill.skillName);
            try { while (sequence.MoveNext()) yield return sequence.Current; }
            finally { (sequence as System.IDisposable)?.Dispose(); }
            CompleteMasterpiece(actor, level);
        }
        finally
        {
            DebugActionRunning = false;
            UpdateTurnEndButtonState();
            RefreshSkillSlots();
            if (UsesDice) RefreshDiceUI();
        }
        if (!TryEndBattleIfPartyWiped()) DebugRefreshCombatants();
    }

    public bool DebugFillSkillResources(BattleCharacter actor, bool empty = false)
    {
        if (!IsPlayerTurn || !DebugLiving(actor) || !playerParty.Contains(actor)) return false;
        if (empty) { actor.status.ResetPrimalMana(); actor.status.ResetCapacitor(); }
        else { actor.status.GainPrimalMana(actor.status.PrimalManaCapacity); actor.status.GainCapacitor(actor.status.MaxCapacitor); }
        actor.view?.UpdateVisual(actor.status);
        RefreshSkillSlots();
        return true;
    }
}
#endif
