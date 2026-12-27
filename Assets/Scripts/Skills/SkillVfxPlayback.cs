using System.Collections.Generic;
using UnityEngine;

namespace TheLastArk.Skills
{
    /// <summary>One visual per setting and recipient per cast, even for a damage+debuff skill.</summary>
    public sealed class SkillVfxPlayback
    {
        private readonly SkillVfxSettings skill;
        private readonly bool preferImpacts;
        private readonly bool hasAttack;
        private readonly bool namedSkillVisual;
        private readonly bool afterWindup;
        private readonly int recastCount;
        private bool casterMoved;
        private bool howlPlayed;
        private BattleEffectLayer.Clip ambush;
        private EffectEntry ambushDamage;
        internal bool DefersHitFeedback(EffectEntry effect) => ambush != null && effect == ambushDamage;

        internal WaitUntil BeginFollowup(EffectEntry effect)
        {
            if (!afterWindup || !DefersHitFeedback(effect) || !ambush.BeginAmbushFollowup()) return null;
            var clip = ambush;
            float deadline = Time.time + clip.stopTime - clip.elapsed;
            return new WaitUntil(() => clip.ReachedFollowupContact || Time.time >= deadline);
        }
        private readonly HashSet<(SkillVfxSettings, BattleCharacter)> played = new HashSet<(SkillVfxSettings, BattleCharacter)>();
        public SkillVfxPlayback(SkillVfxSettings settings, List<EffectEntry> effects = null, string customVfxName = null,
            bool afterWindup = false, int recastCount = 0)
        {
            skill = settings;
            this.afterWindup = afterWindup;
            this.recastCount = recastCount;
            namedSkillVisual = !string.IsNullOrEmpty(customVfxName);
            hasAttack = effects != null && effects.Exists(e => e != null && (e.type == EffectType.Damage || e.type == EffectType.MentalDamage));
            preferImpacts = effects != null && effects.Exists(e => e != null && IsImpact(e.type));
        }
        private static bool IsImpact(EffectType type) => type == EffectType.Damage || type == EffectType.Shield
            || type == EffectType.Heal || type == EffectType.MentalDamage || type == EffectType.MentalHeal || type == EffectType.Resurrection;

        public bool TryResolve(EffectEntry effect, BattleCharacter actor, BattleCharacter target,
            out SkillVfxSettings settings, out BattleCharacter recipient)
        {
            settings = effect?.visualEffect?.IsConfigured == true ? effect.visualEffect : skill;
            recipient = settings?.Recipient(actor, target);
            if (effect?.visualEffect?.IsConfigured != true && preferImpacts && !IsImpact(effect.type)) return false;
            return settings?.IsConfigured == true && recipient != null && played.Add((settings, recipient));
        }

        internal static float BeginAttackWindup(SkillLevelData data, BattleCharacter actor, BattleCharacter target,
            string skillName, List<BattleCharacter> targets)
        {
            if (!Application.isPlaying || target == null || target.status?.origin?.isEnemy != true
                || actor.status.currentHp <= 0f || target.status.currentHp <= 0f
                || data.visualEffect?.IsConfigured == true || !string.IsNullOrEmpty(data.customVfxName))
                return 0f;
            var hit = data.effects?.Find(e => e?.type == EffectType.Damage);
            if (hit == null && (actor.status.origin?.passiveSkill?.passiveTrait == PassiveTrait.ProphecyBook
                || actor.status.origin?.passiveSkill?.passiveTrait == PassiveTrait.SoulLedger))
                hit = data.effects?.Find(e => e?.type == EffectType.MentalDamage || e?.type == EffectType.Fear);
            if (hit == null || hit.visualEffect?.IsConfigured == true || !string.IsNullOrEmpty(hit.customVfxName)) return 0f;
            var stamp = CrewCombatEffects.Attack(actor.status.origin, skillName, hit.type, data.recastCount);
            int contact = BattleEffectLayer.ContactFrame(stamp);
            if (contact > 0)
            {
                float delay = 0f;
                foreach (var victim in targets)
                {
                    if (!victim || victim.status?.origin?.isEnemy != true || victim.status.currentHp <= 0f) continue;
                    var clip = AttackClip(stamp, actor, victim, 0, contact);
                    if (clip != null) delay = clip.stopTime;
                }
                // Emphasize the first guaranteed crit, then keep both portraits visible for the drain.
                if (stamp == CombatStamp.FinalExecution && data.recastCount == GladiatorRules.CriticalRecast && delay > 0f)
                    AegisChargeCamera.Play(target, delay, focusOnTarget: true);
                return delay;
            }
            if (hit.type != EffectType.Damage) return 0f;
            if (stamp == CombatStamp.MerlinBolt)
                return BattleEffectLayer.Launch(CombatStamp.MerlinFlight, actor, target, 0);
            if (stamp == CombatStamp.CapacitorStrike)
                return BattleEffectLayer.Launch(CombatStamp.ChargeFlight, actor, target, CapacitorRules.SpendAmount(actor.status, data));
            if (stamp != CombatStamp.ShieldBash && stamp != CombatStamp.SilverThrust && stamp != CombatStamp.GrandChargeWave
                && stamp != CombatStamp.Ambush && stamp != CombatStamp.HuntStrike && !BlackthornBolt.IsShot(stamp)) return 0f;
            if (BlackthornBolt.IsShot(stamp)) return BlackthornBolt.Fire(stamp, actor, target);
            if (stamp == CombatStamp.HuntStrike)
            {
                if (!BattleEffectLayer.Show(CombatStamp.HuntSight, target, Color.white, false)) return 0f;
                AegisChargeCamera.Play(target, BattleEffectLayer.HuntWindup, focusOnTarget: true);
                return BattleEffectLayer.HuntWindup;
            }
            if (stamp == CombatStamp.Ambush)
                return BattleEffectLayer.Show(stamp, target, Color.white, false, 0, BattleEffectLayer.AmbushContactFrame)
                    ? BattleEffectLayer.AmbushWindup : 0f;
            if (stamp == CombatStamp.ShieldBash) return ShowShieldWindup(actor, target) ? BattleEffectLayer.ShieldWindup : 0f;
            if (stamp == CombatStamp.SilverThrust)
                return BattleEffectLayer.Show(stamp, target, Color.white, false, 0, BattleEffectLayer.ThrustContactFrame)
                    ? BattleEffectLayer.ThrustWindup : 0f;
            if (!BattleEffectLayer.Show(CombatStamp.GrandChargeGather, actor, Color.white, false)) return 0f;
            AegisChargeCamera.Play(target, BattleEffectLayer.GrandChargeWindup);
            TheLastArk.Battle.BattleSound.Play("aegis_charge_gather");
            return BattleEffectLayer.GrandChargeWindup;
        }

        private static BattleEffectLayer.Clip AttackClip(CombatStamp stamp, BattleCharacter actor, BattleCharacter target,
            int firstFrame, int endFrame = BattleEffectLayer.FrameCount)
        {
            var clip = BattleEffectLayer.ShowClip(stamp, target, Color.white, false, firstFrame, endFrame);
            if (clip != null && stamp == CombatStamp.StokeEmbers)
                clip.image.rectTransform.sizeDelta *= 1f + .04f * Mathf.Min(5, actor.ForgeCount);
            return clip;
        }

        private static bool ShowShieldWindup(BattleCharacter actor, BattleCharacter target)
        {
            if (!BattleEffectLayer.Show(CombatStamp.ShieldBash, target, Color.white, false, 0, BattleEffectLayer.ShieldContactFrame))
                return false;
            BattlePortraitReaction.Play(actor.view?.displayImage, -1f, 1f, Color.white);
            TheLastArk.Battle.BattleSound.Play("shield_bash_windup");
            return true;
        }

        private static void ShieldContact(BattleCharacter actor, BattleCharacter target, bool landed)
        {
            BattleEffectLayer.Show(CombatStamp.ShieldBash, target, Color.white, false, BattleEffectLayer.ShieldContactFrame);
            BattlePortraitReaction.Play(actor.view?.displayImage, 1f, 1.25f, Color.white);
            if (!landed) return;
            TheLastArk.Battle.BattleSound.Play("shield_bash_impact");
            BattleEffectLayer.Show(CombatStamp.ShieldBashImpact, target, Color.white, true);
            BattlePortraitReaction.Play(target.view?.displayImage, 1f, 4.5f, new Color32(166, 209, 255, 255), .045f, .065f);
        }

        public void Play(EffectEntry effect, BattleCharacter actor, BattleCharacter target, string skillName, DamageResult? hit = null)
        {
            if (!Application.isPlaying) return;
            if (effect?.visualEffect?.IsConfigured == true || skill?.IsConfigured == true)
            {
                if (TryResolve(effect, actor, target, out var settings, out var recipient))
                    VFXManager.Instance.PlayConfigured(settings, recipient);
                return;
            }
            var origin = actor?.status?.origin;
            var receiver = target?.status?.origin;
            if (origin == null || receiver == null) return;
            if (origin.isEnemy && !receiver.isEnemy)
            {
                if (!casterMoved)
                {
                    BattlePortraitReaction.Play(actor.view?.displayImage, -1f, 4.8f, Color.white, .17f);
                    casterMoved = true;
                }
                return;
            }
            if (origin.isEnemy) return;
            if (!namedSkillVisual && string.IsNullOrEmpty(effect.customVfxName) && CrewCombatEffects.IsWingedWard(origin, skillName, effect.type))
            {
                if (played.Add((null, target))) BattleEffectLayer.Show(CombatStamp.WingedWard, target, Color.white, false);
                return;
            }
            if (!receiver.isEnemy && !IsHarmful(effect.type))
            {
                if ((hasAttack && !IsImpact(effect.type)) || !played.Add((null, target))) return;
                if (!namedSkillVisual && string.IsNullOrEmpty(effect.customVfxName))
                {
                    var ward = CrewCombatEffects.Ward(origin, skillName);
                    if (ward != CombatStamp.None && BattleEffectLayer.Show(ward, target, Color.white, false)) return;
                    var hunt = CrewCombatEffects.HuntSupport(origin, skillName);
                    if (hunt == CombatStamp.FangDie && BattleEffectLayer.Show(hunt, target, Color.white, false)) return;
                    if (hunt == CombatStamp.WolfHowl && !howlPlayed)
                        howlPlayed = BattleEffectLayer.Show(hunt, actor, Color.white, false);
                }
                var selfStamp = actor == target && !namedSkillVisual && string.IsNullOrEmpty(effect.customVfxName)
                    ? CrewCombatEffects.SelfSkill(origin, skillName) : CombatStamp.None;
                if (selfStamp == CombatStamp.None || !BattleEffectLayer.Show(selfStamp, actor, Color.white, false))
                    BattlePortraitReaction.Support(target.view?.displayImage, effect.type);
                return;
            }
            if (!string.IsNullOrEmpty(effect.customVfxName))
            {
                VFXManager.Instance.SpawnVFX(effect.customVfxName, SkillVfxSettings.Anchor(target));
                return;
            }
            if (namedSkillVisual) return;
            var stamp = CrewCombatEffects.Attack(origin, skillName, effect.type, recastCount);
            if (stamp == CombatStamp.Ambush)
            {
                // The damage engine calls Play a second time only if the extra hit actually executes.
                if (DefersHitFeedback(effect))
                    ambush.QueueAmbushFollowup(target, hit);
                else
                {
                    ambushDamage = effect;
                    ambush = BattleEffectLayer.ShowClip(stamp, target, Color.white, false,
                        afterWindup ? BattleEffectLayer.AmbushContactFrame : 0);
                    if (!hit.HasValue) CrewCombatEffects.OnHit(target);
                }
                if (!casterMoved) BattlePortraitReaction.Play(actor.view?.displayImage, 1f, .55f, Color.white);
                casterMoved = true;
                return;
            }
            if (stamp == CombatStamp.None || !played.Add((null, target))) return;
            if (stamp == CombatStamp.Starfall || stamp == CombatStamp.CapacitorStrike || stamp == CombatStamp.MerlinBolt)
            {
                var clip = BattleEffectLayer.ShowClip(stamp, target, Color.white, false);
                if (clip != null && stamp == CombatStamp.Starfall && casterMoved)
                {
                    // Keep the roots of the smaller splash trees planted on the same baseline.
                    var rect = clip.image.rectTransform;
                    rect.localPosition -= Vector3.up * (.315f * .30f * rect.sizeDelta.y);
                    rect.sizeDelta *= .70f;
                }
                if (clip != null && stamp == CombatStamp.CapacitorStrike)
                    clip.image.rectTransform.sizeDelta *= .84f + .07f * (EffectEngine.CurrentCast?.SpentCapacitor ?? 0);
                if (!casterMoved && !afterWindup) BattlePortraitReaction.Play(actor.view?.displayImage, -1f, 1f, Color.white);
                casterMoved = true;
                return;
            }
            if (BlackthornBolt.IsShot(stamp))
            {
                BlackthornBolt.Impact(stamp, target, splash: casterMoved,
                    landed: !hit.HasValue || hit.Value.HealthDamage > 0f || hit.Value.ShieldDamage > 0f);
                if (!afterWindup && !casterMoved)
                    BattlePortraitReaction.Play(actor.view?.displayImage, -1f, 1.2f, Color.white);
                casterMoved = true;
                return;
            }
            if (stamp == CombatStamp.HuntStrike)
            {
                BattleEffectLayer.Show(stamp, target, Color.white, false);
                BattlePortraitReaction.Play(actor.view?.displayImage, 1f, .7f, Color.white);
                if (!hit.HasValue || hit.Value.HealthDamage > 0f || hit.Value.ShieldDamage > 0f)
                    BattlePortraitReaction.Play(target.view?.displayImage, 1f, 3.6f, new Color32(255, 109, 85, 255), .022f, .055f);
                casterMoved = true;
                return;
            }
            if (stamp == CombatStamp.ShieldBash)
            {
                if (!hit.HasValue) TheLastArk.Battle.BattleSound.Play("hit");
                ShieldContact(actor, target, !hit.HasValue || hit.Value.HealthDamage > 0f || hit.Value.ShieldDamage > 0f);
                casterMoved = true;
                return;
            }
            if (stamp == CombatStamp.GrandChargeWave)
            {
                if (!casterMoved)
                {
                    BattleEffectLayer.Show(CombatStamp.GrandChargeBurst, actor, Color.white, false);
                    TheLastArk.Battle.BattleSound.Play("aegis_charge_impact");
                    BattlePortraitReaction.Play(actor.view?.displayImage, 1f, 1.4f, Color.white);
                    casterMoved = true;
                }
                if (!hit.HasValue || hit.Value.HealthDamage > 0f || hit.Value.ShieldDamage > 0f)
                    BattlePortraitReaction.Play(target.view?.displayImage, 1f, 4f, new Color32(224, 230, 242, 255), .024f, .055f);
            }
            int firstFrame = stamp == CombatStamp.SilverThrust ? BattleEffectLayer.ThrustContactFrame
                : afterWindup ? BattleEffectLayer.ContactFrame(stamp) : 0;
            if (AttackClip(stamp, actor, target, firstFrame) != null && !casterMoved && actor != target)
            {
                bool ram = stamp == CombatStamp.Tackle;
                BattlePortraitReaction.Play(actor.view?.displayImage, 1f, ram ? 3f : .55f, Color.white);
                if (ram && (!hit.HasValue || hit.Value.HealthDamage > 0f || hit.Value.ShieldDamage > 0f))
                    BattlePortraitReaction.Play(target.view?.displayImage, 1f, 4f, new Color32(255, 186, 130, 255), .03f, .045f);
                if (!hit.HasValue && stamp == CombatStamp.FinalExecution && recastCount >= GladiatorRules.DrainRecast)
                    BattleEffectLayer.Show(CombatStamp.BloodReturn, actor, Color.white, false);
                casterMoved = true;
            }
        }

        private static bool IsHarmful(EffectType type) => type == EffectType.Damage || type == EffectType.MentalDamage;
    }
}
