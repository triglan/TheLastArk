using UnityEngine;

namespace TheLastArk.Skills
{
    public enum CombatStamp { None, Daggers, Lance, Arrow, Claws, Mana, Blade, Arc, Omen, Parry, Sparks, Impact, Frost, Blast, Crosscut, Ambush, Quickshot, Deadeye, Spellfield, Starfall, Coil, Rift, Apocalypse, Dread, Sweep, BlueBrushSlash, ShieldBash, CounterStance, RallyWind, ShieldBashImpact, SilverThrust, WingedWard, VanguardWard, GrandChargeGather, GrandChargeWave, GrandChargeBurst, DaggerThrust, CrimsonMist, AmbushFollowup,
        HuntTarget, HuntSight, HuntStrike, FangDie, FrostTrap, WolfHowl, BlackthornFocus, BlackthornRetreat,
        MerlinFlight, MerlinBolt, ManaGather, LandWard, HexScreen, MagneticField, ChargeFlight, CapacitorStrike, ArkProtocol, IllOmen,
        ForgeDie, StokeEmbers, HoneBlade, Masterpiece, DownwardCleave, Tackle, TackleGuard, TackleReturn, Execution, FinalExecution, BloodReturn,
        PoisonScent, PainPerfume, FullBloom, DeathGarden, SoulPledge, CrawlingSerpent, SoulAltar, Eternity,
        PoisonGarden, SoulLedger }

    public static class CrewCombatEffects
    {
        private static PassiveTrait Trait(CharacterData data) =>
            data == null || data.isEnemy || data.passiveSkill == null ? PassiveTrait.None : data.passiveSkill.passiveTrait;

        private static bool IsSlot(CharacterData data, string name, int index) =>
            !string.IsNullOrEmpty(name) && data.activeSkills != null && index < data.activeSkills.Length &&
            data.activeSkills[index]?.skillName == name;

        public static CombatStamp Attack(CharacterData data, string skillName, EffectType effect, int recastCount = 0)
        {
            var trait = Trait(data);
            if (trait == PassiveTrait.HuntingMark && IsSlot(data, skillName, 2)) return CombatStamp.FrostTrap;
            if (trait == PassiveTrait.ProphecyBook && effect == EffectType.Fear) return CombatStamp.Dread;
            if (effect != EffectType.Damage && effect != EffectType.MentalDamage) return CombatStamp.None;
            switch (trait)
            {
                case PassiveTrait.PoisonGarden:
                    if (IsSlot(data, skillName, 0)) return CombatStamp.PoisonScent;
                    if (IsSlot(data, skillName, 2)) return CombatStamp.FullBloom;
                    if (IsSlot(data, skillName, 3)) return CombatStamp.DeathGarden;
                    return CombatStamp.None;
                case PassiveTrait.SoulLedger:
                    if (IsSlot(data, skillName, 1)) return CombatStamp.CrawlingSerpent;
                    if (IsSlot(data, skillName, 3)) return CombatStamp.Eternity;
                    return CombatStamp.None;
                case PassiveTrait.MastersBrand: return IsSlot(data, skillName, 1) ? CombatStamp.StokeEmbers : CombatStamp.Impact;
                case PassiveTrait.GrandDuel:
                    if (IsSlot(data, skillName, 0)) return CombatStamp.Sweep;
                    if (IsSlot(data, skillName, 1)) return CombatStamp.DownwardCleave;
                    if (IsSlot(data, skillName, 2)) return CombatStamp.Tackle;
                    if (IsSlot(data, skillName, 3))
                        return recastCount >= GladiatorRules.CriticalRecast ? CombatStamp.FinalExecution : CombatStamp.Execution;
                    return CombatStamp.Blade;
                case PassiveTrait.BlackDeath:
                    if (IsSlot(data, skillName, 0)) return CombatStamp.DaggerThrust;
                    if (IsSlot(data, skillName, 2)) return CombatStamp.Crosscut;
                    return IsSlot(data, skillName, 3) ? CombatStamp.Ambush : CombatStamp.Daggers;
                case PassiveTrait.GuardianOath:
                    if (IsSlot(data, skillName, 0)) return CombatStamp.SilverThrust;
                    return IsSlot(data, skillName, 3) ? CombatStamp.GrandChargeWave : CombatStamp.Lance;
                case PassiveTrait.MarksmanEye:
                    if (IsSlot(data, skillName, 1)) return CombatStamp.Blast;
                    if (IsSlot(data, skillName, 2)) return CombatStamp.Quickshot;
                    return IsSlot(data, skillName, 3) ? CombatStamp.Deadeye : CombatStamp.Arrow;
                case PassiveTrait.HuntingMark: return IsSlot(data, skillName, 0) ? CombatStamp.HuntStrike : CombatStamp.Claws;
                case PassiveTrait.PrimordialMana:
                    if (IsSlot(data, skillName, 0)) return CombatStamp.MerlinBolt;
                    if (IsSlot(data, skillName, 2)) return CombatStamp.Spellfield;
                    return IsSlot(data, skillName, 3) ? CombatStamp.Starfall : CombatStamp.Mana;
                case PassiveTrait.OffenseDefense:
                    if (IsSlot(data, skillName, 0)) return CombatStamp.BlueBrushSlash;
                    return IsSlot(data, skillName, 1) ? CombatStamp.ShieldBash : CombatStamp.Blade;
                case PassiveTrait.IronCapacitor:
                    if (IsSlot(data, skillName, 2)) return CombatStamp.CapacitorStrike;
                    return IsSlot(data, skillName, 1) ? CombatStamp.Coil : CombatStamp.Arc;
                case PassiveTrait.ProphecyBook:
                    if (IsSlot(data, skillName, 0)) return CombatStamp.IllOmen;
                    if (IsSlot(data, skillName, 1)) return CombatStamp.Rift;
                    return IsSlot(data, skillName, 3) ? CombatStamp.Apocalypse : CombatStamp.Omen;
                default: return CombatStamp.None;
            }
        }

        // These actions resolve outside the usual per-target effect loop.
        internal static bool ShowSpecial(BattleCharacter actor, SkillLevelData level, int forgedValue = 0)
        {
            if (!Application.isPlaying || !actor || level == null || level.visualEffect?.IsConfigured == true
                || !string.IsNullOrEmpty(level.customVfxName)) return false;
            var trait = Trait(actor.status?.origin);
            if (trait == PassiveTrait.SoulLedger && level.special == SkillSpecial.SoulAltar)
                return BattleEffectLayer.Show(CombatStamp.SoulAltar, actor, Color.white, false);
            if (trait == PassiveTrait.MastersBrand && level.special == SkillSpecial.ForgeDie)
            {
                if (level.effects == null || level.effects.Count == 0 || forgedValue <= 0) return false;
                var entry = level.effects[0];
                if (entry?.visualEffect?.IsConfigured == true || !string.IsNullOrEmpty(entry?.customVfxName)) return false;
                return BattleEffectLayer.ShowForgedDie(actor, forgedValue);
            }
            if (trait == PassiveTrait.MastersBrand && level.special == SkillSpecial.Masterpiece)
                return BattleEffectLayer.Show(CombatStamp.Masterpiece, actor, Color.white, false);
            return trait == PassiveTrait.GrandDuel && level.special == SkillSpecial.TackleReturn
                && BattleEffectLayer.Show(CombatStamp.TackleReturn, actor, Color.white, false);
        }

        // A ward belongs to its recipient, who may be an ally, the caster, or both.
        public static CombatStamp Ward(CharacterData data, string skillName)
        {
            switch (Trait(data))
            {
                case PassiveTrait.PoisonGarden:
                    if (IsSlot(data, skillName, 1)) return CombatStamp.PainPerfume;
                    break;
                case PassiveTrait.SoulLedger:
                    if (IsSlot(data, skillName, 0)) return CombatStamp.SoulPledge;
                    break;
                case PassiveTrait.MastersBrand:
                    if (IsSlot(data, skillName, 2)) return CombatStamp.HoneBlade;
                    break;
                case PassiveTrait.GrandDuel:
                    if (IsSlot(data, skillName, 2)) return CombatStamp.TackleGuard;
                    break;
                case PassiveTrait.PrimordialMana:
                    if (IsSlot(data, skillName, 1)) return CombatStamp.ManaGather;
                    if (IsSlot(data, skillName, 2)) return CombatStamp.LandWard;
                    break;
                case PassiveTrait.IronCapacitor:
                    if (IsSlot(data, skillName, 0)) return CombatStamp.HexScreen;
                    if (IsSlot(data, skillName, 1)) return CombatStamp.MagneticField;
                    if (IsSlot(data, skillName, 3)) return CombatStamp.ArkProtocol;
                    break;
            }
            return CombatStamp.None;
        }

        internal static CombatStamp HuntSupport(CharacterData data, string skillName)
        {
            if (Trait(data) != PassiveTrait.HuntingMark) return CombatStamp.None;
            if (IsSlot(data, skillName, 1)) return CombatStamp.FangDie;
            return IsSlot(data, skillName, 3) ? CombatStamp.WolfHowl : CombatStamp.None;
        }

        public static CombatStamp SelfSkill(CharacterData data, string skillName)
        {
            if (Trait(data) == PassiveTrait.MarksmanEye && IsSlot(data, skillName, 3)) return CombatStamp.BlackthornFocus;
            if (Trait(data) == PassiveTrait.GuardianOath && IsSlot(data, skillName, 2)) return CombatStamp.VanguardWard;
            if (Trait(data) != PassiveTrait.OffenseDefense) return CombatStamp.None;
            if (IsSlot(data, skillName, 2)) return CombatStamp.CounterStance;
            return IsSlot(data, skillName, 3) ? CombatStamp.RallyWind : CombatStamp.None;
        }

        public static bool IsWingedWard(CharacterData data, string skillName, EffectType effect) =>
            effect == EffectType.Guard && Trait(data) == PassiveTrait.GuardianOath && IsSlot(data, skillName, 1);

        internal static bool IsCrimsonMist(CharacterData data, string skillName) =>
            Trait(data) == PassiveTrait.BlackDeath && IsSlot(data, skillName, 1);

        public static CombatStamp Hurt(CharacterData data, bool shieldOnly, bool mental, out Color tint)
        {
            tint = Color.white;
            if (data == null || data.isEnemy) return CombatStamp.None;
            if (mental) { tint = new Color32(233, 176, 255, 255); return CombatStamp.Omen; }
            if (shieldOnly) { tint = new Color32(163, 223, 255, 255); return CombatStamp.Parry; }
            switch (Trait(data))
            {
                case PassiveTrait.BlackDeath: tint = new Color32(255, 153, 178, 255); return CombatStamp.Sparks;
                case PassiveTrait.GuardianOath: tint = new Color32(208, 231, 255, 255); return CombatStamp.Parry;
                case PassiveTrait.MarksmanEye: tint = new Color32(244, 199, 136, 255); return CombatStamp.Sparks;
                case PassiveTrait.HuntingMark: tint = new Color32(201, 234, 166, 255); return CombatStamp.Impact;
                case PassiveTrait.PrimordialMana: tint = new Color32(207, 197, 255, 255); return CombatStamp.Mana;
                case PassiveTrait.OffenseDefense: tint = new Color32(255, 192, 126, 255); return CombatStamp.Parry;
                case PassiveTrait.IronCapacitor: tint = new Color32(165, 222, 255, 255); return CombatStamp.Arc;
                case PassiveTrait.ProphecyBook: tint = new Color32(234, 160, 218, 255); return CombatStamp.Omen;
                default: return CombatStamp.Sparks;
            }
        }

        public static void OnHit(BattleCharacter target, bool shieldOnly = false, bool mental = false)
        {
            if (!Application.isPlaying || target.view?.displayImage == null) return;
            var data = target.status.origin;
            PlayHitPulse(target, shieldOnly, mental);
            var stamp = Hurt(data, shieldOnly, mental, out var tint);
            if (stamp != CombatStamp.None) BattleEffectLayer.Show(stamp, target, tint, true);
        }

        internal static void PlayHitPulse(BattleCharacter target, bool shieldOnly, bool mental = false)
        {
            if (!target || !target.view) return;
            float direction = target.status.origin != null && target.status.origin.isEnemy ? 1f : -1f;
            Color pulse = shieldOnly ? new Color32(144, 215, 255, 255)
                : mental ? new Color32(222, 149, 255, 255) : new Color32(255, 140, 124, 255);
            BattlePortraitReaction.Play(target.view.displayImage, direction, shieldOnly ? .45f : 1f, pulse);
        }
    }
}
