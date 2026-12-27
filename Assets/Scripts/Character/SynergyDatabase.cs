using System.Collections.Generic;
using UnityEngine;
using TheLastArk.Data;

namespace TheLastArk.Character
{
    public class SynergyTierInfo
    {
        public int threshold;
        public string description;

        public SynergyTierInfo(int threshold, string description)
        {
            this.threshold = threshold;
            this.description = description;
        }
    }

    public class SynergyInfo
    {
        public SynergyType type;
        public string displayName;
        public string iconEmoji;
        public bool isFaction; // true: 세력 시너지, false: 직업 시너지
        public string summaryDescription;
        public List<SynergyTierInfo> tiers;

        public SynergyInfo(SynergyType type, string displayName, string iconEmoji, bool isFaction, string summaryDescription, List<SynergyTierInfo> tiers)
        {
            this.type = type;
            this.displayName = displayName;
            this.iconEmoji = iconEmoji;
            this.isFaction = isFaction;
            this.summaryDescription = summaryDescription;
            this.tiers = tiers;
        }

        public int GetNextThreshold(int currentCount)
        {
            if (tiers == null || tiers.Count == 0) return 0;
            foreach (var tier in tiers)
            {
                if (currentCount < tier.threshold) return tier.threshold;
            }
            return tiers[tiers.Count - 1].threshold; // Max threshold reached
        }

        public SynergyTierInfo GetCurrentActiveTier(int currentCount)
        {
            if (tiers == null) return null;
            SynergyTierInfo highest = null;
            foreach (var tier in tiers)
            {
                if (currentCount >= tier.threshold)
                {
                    if (highest == null || tier.threshold > highest.threshold)
                    {
                        highest = tier;
                    }
                }
            }
            return highest;
        }
    }

    public static class SynergyDatabase
    {
        private static Dictionary<SynergyType, SynergyInfo> infoDict;
        private static readonly Dictionary<SynergyType, Sprite> icons = new Dictionary<SynergyType, Sprite>();

        public static Sprite GetIcon(SynergyType type)
        {
            if (icons.TryGetValue(type, out var icon)) return icon;
            foreach (var data in Resources.LoadAll<SynergyData>("Synergies"))
            {
                if (data.synergyType == type && data.icon != null)
                {
                    icons[type] = data.icon;
                    return data.icon;
                }
            }
            icon = Resources.Load<Sprite>("Icons/Synergy/" + type);
            icons[type] = icon;
            return icon;
        }

        public static IEnumerable<SynergyType> ActiveTypes
        {
            get
            {
                if (infoDict == null) InitDatabase();
                return infoDict.Keys;
            }
        }

        public static SynergyInfo GetInfo(SynergyType type)
        {
            if (infoDict == null) InitDatabase();
            if (infoDict.TryGetValue(type, out SynergyInfo info)) return info;

            // Default Fallback
            return new SynergyInfo(type, type.ToString(), "시너지", false, "기본 시너지 효과", new List<SynergyTierInfo> { new SynergyTierInfo(2, "기본 효과") });
        }

        private static void InitDatabase()
        {
            infoDict = new Dictionary<SynergyType, SynergyInfo>();

            infoDict[SynergyType.ArchiumUnion] = new SynergyInfo(
                SynergyType.ArchiumUnion, "아르키움 유니온", "유니온", true,
                "턴 시작 시 추가 주사위를 굴리고, 가장 높은 눈금의 주사위 1개를 강화합니다.",
                new List<SynergyTierInfo>
                {
                    new SynergyTierInfo(2, "추가 주사위 1개"),
                    new SynergyTierInfo(4, "추가 주사위 1개 · 최고 눈금 +2"),
                    new SynergyTierInfo(6, "추가 주사위 2개 · 최고 눈금 +2"),
                    new SynergyTierInfo(8, "추가 주사위 3개 · 최고 눈금 +4")
                }
            );
            infoDict[SynergyType.Lionheart] = new SynergyInfo(
                SynergyType.Lionheart, "라이언하트", "라이언", true,
                "턴 시작 시 북방 주사위를 얻습니다. 북방 주사위를 사용하면 소비한 눈금에 비례해 보호막을 얻습니다.",
                new List<SynergyTierInfo>
                {
                    new SynergyTierInfo(3, "북방 주사위 1개 · 눈금만큼 보호막"),
                    new SynergyTierInfo(5, "북방 주사위 2개 · 눈금만큼 보호막"),
                    new SynergyTierInfo(7, "북방 주사위 3개 · 눈금의 2배 보호막")
                }
            );
            infoDict[SynergyType.Elysium] = new SynergyInfo(
                SynergyType.Elysium, "성도 엘리시움", "엘리시움", true,
                "다른 진영 시너지가 없을 때만 발동합니다. 턴 시작 시 천상 주사위를 굴려 눈금 합의 절반만큼 모든 아군 체력을 회복합니다.",
                new List<SynergyTierInfo>
                {
                    new SynergyTierInfo(2, "천상 주사위 1개"),
                    new SynergyTierInfo(4, "천상 주사위 2개"),
                    new SynergyTierInfo(6, "천상 주사위 2개 · 초과 회복 50% 보호막 전환"),
                    new SynergyTierInfo(8, "천상 주사위 3개 · 초과 회복 100% 보호막 전환")
                }
            );
            infoDict[SynergyType.BlueTower] = new SynergyInfo(
                SynergyType.BlueTower, "푸른 마탑", "마탑", true,
                "마탑 소속의 주문력이 증가합니다. 서로 다른 스킬을 일정 횟수 발동하면 마탑 소속 전체의 정신력을 회복합니다.",
                new List<SynergyTierInfo>
                {
                    new SynergyTierInfo(2, "주문력 +10% · 다른 스킬 3종마다 정신력 +2 (턴당 1회)"),
                    new SynergyTierInfo(4, "주문력 +20% · 다른 스킬 3종마다 정신력 +3 (턴당 1회)"),
                    new SynergyTierInfo(6, "주문력 +30% · 다른 스킬 2종마다 정신력 +4 (턴당 2회)")
                }
            );
            infoDict[SynergyType.Elvenwood] = new SynergyInfo(
                SynergyType.Elvenwood, "엘븐우드 대삼림", "엘븐우드", true,
                "턴 시작 시 높은 눈금의 대형 주사위를 추가로 얻습니다.",
                new List<SynergyTierInfo>
                {
                    new SynergyTierInfo(2, "12면 주사위 1개"),
                    new SynergyTierInfo(4, "12면 · 18면 주사위 각 1개"),
                    new SynergyTierInfo(6, "12면 · 18면 · 24면 주사위 각 1개")
                }
            );
            infoDict[SynergyType.Mirage] = new SynergyInfo(
                SynergyType.Mirage, "신기루", "신기루", true,
                "턴당 1회 골드 주사위를 구매할 수 있으며, 파티 직업 구성에 따라 아군 전체를 지원합니다.",
                new List<SynergyTierInfo>
                {
                    new SynergyTierInfo(2, "직업 지원 1단계"),
                    new SynergyTierInfo(4, "보상 골드 +25% · 직업 지원 2단계"),
                    new SynergyTierInfo(6, "보상 골드 +50% · 직업 지원 3단계"),
                    new SynergyTierInfo(8, "보상 골드 +100% · 직업 지원 4단계")
                }
            );
            infoDict[SynergyType.WhisperCult] = new SynergyInfo(
                SynergyType.WhisperCult, "속삭이는 교단", "교단", true,
                "턴 시작 시 꿈틀거리는 주사위를 굴려 적에게 정신 피해와 공포를 줍니다. 정신력 50% 이하 적에게 정신 피해가 증가합니다.",
                new List<SynergyTierInfo>
                {
                    new SynergyTierInfo(3, "1개: 무작위 적 눈금-1 정신 피해 + 공포 1 · 저정신력 피해 +25%"),
                    new SynergyTierInfo(5, "2개: 각 무작위 적 눈금만큼 정신 피해 + 공포 2 · 저정신력 피해 +40%"),
                    new SynergyTierInfo(7, "2개: 합계만큼 모든 적 정신 피해 + 공포 3 · 저정신력 피해 +50%")
                }
            );
            infoDict[SynergyType.Cheongwoon] = new SynergyInfo(
                SynergyType.Cheongwoon, "청운", "청운", true,
                "턴 시작 시 눈금이 고정된 구름 주사위를 얻습니다. 눈금 0~1로만 공격 스킬을 쓰면 적중한 적에게 쇠약을 부여합니다 (턴당 1회).",
                new List<SynergyTierInfo>
                {
                    new SynergyTierInfo(3, "눈금 0 구름 주사위 2개 · 쇠약 1"),
                    new SynergyTierInfo(5, "눈금 1 구름 주사위 2개 · 쇠약 2"),
                    new SynergyTierInfo(7, "눈금 1 구름 주사위 4개 · 쇠약 3")
                }
            );
            infoDict[SynergyType.SilentArcadia] = new SynergyInfo(
                SynergyType.SilentArcadia, "침묵의 아르카디아", "아르카디아", true,
                "턴 종료 시 사용하지 않은 주사위를 다음 턴으로 이월합니다. 리더 보너스는 적용되지 않습니다.",
                new List<SynergyTierInfo>
                {
                    new SynergyTierInfo(1, "이월 1개"),
                    new SynergyTierInfo(2, "이월 2개"),
                    new SynergyTierInfo(3, "이월 2개 · 6턴부터 매 턴 무작위 소속 1명 최대 눈금 적용")
                }
            );
            infoDict[SynergyType.Guardian] = new SynergyInfo(
                SynergyType.Guardian, "수호자", "수호자", false,
                "아군 전체가 받는 체력 피해가 감소합니다. 수호자가 보호·도발로 받는 피해는 추가로 감소합니다.",
                new List<SynergyTierInfo>
                {
                    new SynergyTierInfo(2, "받는 체력 피해 -10% · 보호·도발 시 추가 -10%"),
                    new SynergyTierInfo(4, "받는 체력 피해 -15% · 보호·도발 시 추가 -20%")
                }
            );
            infoDict[SynergyType.Warrior] = new SynergyInfo(
                SynergyType.Warrior, "전사", "전사", false,
                "전사 소속이 매 턴 사용하는 첫 물리 공격 스킬의 피해가 증가합니다.",
                new List<SynergyTierInfo>
                {
                    new SynergyTierInfo(2, "첫 공격 스킬 +35%"),
                    new SynergyTierInfo(4, "첫 공격 스킬 +50% · 두 번째 +25%")
                }
            );
            infoDict[SynergyType.Assassin] = new SynergyInfo(
                SynergyType.Assassin, "암살자", "암살자", false,
                "암살자 소속의 공격력·주문력과 주사위 효과 눈금이 증가합니다.",
                new List<SynergyTierInfo>
                {
                    new SynergyTierInfo(2, "공격력·주문력 +10% · 효과 눈금 +1"),
                    new SynergyTierInfo(4, "공격력·주문력 +20% · 효과 눈금 +2")
                }
            );
            infoDict[SynergyType.Ranger] = new SynergyInfo(
                SynergyType.Ranger, "사수", "사수", false,
                "아군 전체의 치명타 확률과 치명타 피해가 증가합니다.",
                new List<SynergyTierInfo>
                {
                    new SynergyTierInfo(2, "치명타 확률 +10% · 치명타 피해 +15%"),
                    new SynergyTierInfo(4, "치명타 확률 +20% · 치명타 피해 +25%")
                }
            );
            infoDict[SynergyType.Mage] = new SynergyInfo(
                SynergyType.Mage, "마법사", "마법사", false,
                "아군이 적에게 부여하는 출혈·독·화상 등 디버프 수치가 증가합니다.",
                new List<SynergyTierInfo>
                {
                    new SynergyTierInfo(2, "디버프 수치 1.5배"),
                    new SynergyTierInfo(4, "디버프 수치 2배")
                }
            );
            infoDict[SynergyType.Support] = new SynergyInfo(
                SynergyType.Support, "지원가", "지원가", false,
                "아군 전체가 받는 회복·보호막이 증가합니다. 지원가의 지원을 받은 아군은 정신력을 회복합니다 (대상별 턴당 1회).",
                new List<SynergyTierInfo>
                {
                    new SynergyTierInfo(1, "회복·보호막 +15% · 정신력 +1"),
                    new SynergyTierInfo(2, "회복·보호막 +25% · 정신력 +2"),
                    new SynergyTierInfo(3, "회복·보호막 +35% · 정신력 +3")
                }
            );
        }
    }
}
