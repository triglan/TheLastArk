using System.Collections.Generic;
using TheLastArk.Data;
using UnityEngine;

namespace TheLastArk.UI
{
    public enum CrewStat { Health, Mental, Attack, SpellPower, Armor, MagicResist, Critical, ActionPoints }

    public sealed class CrewStatIcons : ScriptableObject
    {
        [SerializeField] private Sprite[] icons;
        private static CrewStatIcons catalog;
        private static readonly string[] Names = { "체력", "정신력", "공격력", "주문력", "방어력", "마법 저항력", "치명타율", "행동력" };

        public static string NameOf(CrewStat stat) => Names[(int)stat];

        private static readonly string[] Descriptions =
        {
            "0이 되면 전투 불능이 된다.", "정신 피해를 받으면 줄어들며, 0이 되면 패닉에 빠진다.",
            "공격력 계수를 쓰는 스킬의 위력을 높인다.", "주문력 계수를 쓰는 스킬의 위력을 높인다.",
            "받는 물리 피해를 줄인다.", "받는 마법 피해를 줄인다.",
            "공격이 치명타로 적중할 확률이다.", "스킬 사용에 소모하는 자원이다."
        };

        public static string Description(CrewStat stat) => Descriptions[(int)stat];

        public static Sprite Get(CrewStat stat)
        {
            if (catalog == null) catalog = Resources.Load<CrewStatIcons>("UI/CrewStatIcons");
            int index = (int)stat;
            return catalog != null && index < catalog.icons.Length ? catalog.icons[index] : null;
        }

        public static IEnumerable<(CrewStat stat, string amount)> Bonuses(EquipmentData item)
        {
            var values = new (CrewStat stat, float value, bool percent)[]
            {
                (CrewStat.Attack, item.bonusAttack, false), (CrewStat.SpellPower, item.bonusSpellPower, false),
                (CrewStat.Health, item.bonusHp, false), (CrewStat.Mental, item.bonusMental, false),
                (CrewStat.Armor, item.bonusArmor, false), (CrewStat.MagicResist, item.bonusMagicResist, false),
                (CrewStat.Critical, item.bonusCritRate, true), (CrewStat.ActionPoints, item.bonusAP, false),
                (CrewStat.Attack, item.bonusAttackPercent * 100, true), (CrewStat.SpellPower, item.bonusSpellPowerPercent * 100, true),
                (CrewStat.Health, item.bonusHpPercent * 100, true), (CrewStat.Armor, item.bonusArmorPercent * 100, true)
            };
            foreach (var bonus in values)
                if (bonus.value != 0)
                    yield return (bonus.stat, bonus.value.ToString("+0.##;-0.##") + (bonus.percent ? "%" : ""));
        }
    }
}
