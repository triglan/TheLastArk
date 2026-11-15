using System.Collections.Generic;
using TheLastArk.Battle;

namespace TheLastArk.Skills
{
    public static class ProphecyBookRules
    {
        public static SkillLevelData Book(CharacterStatus owner)
        {
            var levels = owner?.origin?.passiveSkill?.levels;
            if (levels == null || levels.Length == 0) return null;
            return levels[owner.IsTraitAwakened && levels.Length > 1 ? 1 : 0];
        }

        // One authored entry per page. The final page has a second, conditional hit.
        public static string PageDescription(SkillLevelData book, int page)
        {
            var entries = book?.effects;
            if (page <= 0 || entries == null || entries.Count < page || entries[page - 1] == null) return "";
            var effect = entries[page - 1];
            switch (page)
            {
                case 1: return $"모든 적에게 정신 피해 {effect.fixedValue:0}을 줍니다.";
                case 2: return $"정신력이 가장 높은 적에게 공포 {effect.value:0}를 부여합니다.";
                case 3: return $"정신력이 가장 낮은 아군이 최대 정신력의 {effect.value:0}%를 회복합니다.";
                case 4:
                case 6: return $"모든 적에게 공포 {effect.value:0}를 부여합니다.";
                case 5: return $"정신력이 가장 높은 적의 정신력을 {effect.value:0}% 흡수합니다.";
                case 7: return $"모든 적에게 정신 피해 {effect.fixedValue:0}을 주고, 정신력이 0인 적에게 추가로 정신 피해 {(entries.Count > 7 ? entries[7]?.fixedValue : 0):0}을 줍니다.";
                default: return "";
            }
        }

        public static bool OnTurnStart(List<BattleCharacter> allies, List<BattleCharacter> enemies)
            => ReadTurnPages(allies, enemies, awakenedOnly: false);

        public static bool OnTurnEnd(List<BattleCharacter> allies, List<BattleCharacter> enemies)
            => ReadTurnPages(allies, enemies, awakenedOnly: true);

        private static bool ReadTurnPages(List<BattleCharacter> allies, List<BattleCharacter> enemies, bool awakenedOnly)
        {
            bool activated = false;
            foreach (var actor in allies)
            {
                if (!Alive(actor) || !actor.status.UsesProphecyBook) continue;
                if (awakenedOnly && !actor.status.IsTraitAwakened) continue;
                Read(actor, allies, enemies);
                actor.status.AdvanceProphecy(1);
                actor.view?.UpdateVisual(actor.status);
                activated = true;
            }
            return activated;
        }

        public static void AfterSkill(BattleCharacter actor, SkillLevelData skill, int die)
        {
            if (!Alive(actor) || !actor.status.UsesProphecyBook) return;
            switch (skill.special)
            {
                case SkillSpecial.RepeatProphecyPage:
                    var battle = BattleManager.Active;
                    if (die < skill.specialCount || battle == null) return;
                    Read(actor, battle.playerParty, battle.enemyParty);
                    break;
                case SkillSpecial.SkipProphecyPages:
                    actor.status.AdvanceProphecy(die - 1);
                    break;
                case SkillSpecial.AdvanceAndReadProphecyPages:
                    var activeBattle = BattleManager.Active;
                    if (activeBattle == null) return;
                    for (int step = 1; step < die; step++)
                    {
                        actor.status.AdvanceProphecy(1);
                        Read(actor, activeBattle.playerParty, activeBattle.enemyParty);
                    }
                    break;
                case SkillSpecial.ResetProphecyPage:
                    actor.status.RewindProphecy();
                    break;
                default: return;
            }
            actor.view?.UpdateVisual(actor.status);
        }

        private static void Read(BattleCharacter actor, List<BattleCharacter> allies, List<BattleCharacter> enemies)
        {
            int page = actor.status.ProphecyPage;
            var entries = Book(actor.status)?.effects;
            if (entries == null || entries.Count < page || entries[page - 1] == null) return;
            var effect = entries[page - 1];
            switch (page)
            {
                case 2:
                    var feared = SelectByMental(enemies, highest: true);
                    if (feared != null) EffectEngine.ApplyPageEffect(effect, actor, feared);
                    break;
                case 3:
                    var ally = SelectByMental(allies, highest: false);
                    if (ally != null) ally.ReceiveMentalHeal(ally.status.FinalMaxMental * effect.value * .01f);
                    break;
                case 5:
                    var drained = SelectByMental(enemies, highest: true);
                    if (drained != null && drained.status.currentMental > 0f)
                    {
                        float amount = drained.status.currentMental * effect.value * .01f;
                        actor.ReceiveMentalHeal(drained.TakeMentalDamage(amount, RelicRules.IsAlly(actor)));
                    }
                    break;
                default:
                    foreach (var enemy in enemies.FindAll(Alive))
                    {
                        EffectEngine.ApplyPageEffect(effect, actor, enemy);
                        if (page == 7 && Alive(enemy) && enemy.status.currentMental <= 0f && entries.Count > 7 && entries[7] != null)
                            EffectEngine.ApplyPageEffect(entries[7], actor, enemy);
                    }
                    break;
            }
        }

        private static bool Alive(BattleCharacter member)
            => member != null && member.status != null && member.status.currentHp > 0f;

        private static BattleCharacter SelectByMental(List<BattleCharacter> party, bool highest)
        {
            BattleCharacter selected = null;
            foreach (var candidate in party)
            {
                if (!Alive(candidate)) continue;
                if (selected == null || (highest ? candidate.status.currentMental > selected.status.currentMental
                                                : candidate.status.currentMental < selected.status.currentMental))
                    selected = candidate;
            }
            return selected;
        }
    }
}
