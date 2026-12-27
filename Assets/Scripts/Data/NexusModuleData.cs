using System;
using System.Collections.Generic;
using UnityEngine;

namespace TheLastArk.Data
{
    [System.Serializable]
    public class NexusModuleData
    {
        public string moduleId;
        public string moduleName;
        public string description;
        public int maxLevel;
        public int baseUpgradeCost;
        public int basePartSlots;
        public Sprite icon;

        public NexusModuleData(string id, string name, string desc, int maxLevel, int upgradeCost, int partSlots, Sprite icon = null)
        {
            this.moduleId = id;
            this.moduleName = name;
            this.description = desc;
            this.maxLevel = maxLevel;
            this.baseUpgradeCost = upgradeCost;
            this.basePartSlots = partSlots;
            this.icon = icon;
        }
    }

    public static class NexusModuleDatabase
    {
        public const string OriginId = "Module_Origin";
        public const string GambleId = "Module_Gamble";
        public const string LimitId = "Module_Limit";
        public const string ClusterId = "Module_Cluster";
        public const string ArcanaId = "Module_Arcana";
        public const string SinId = "Module_Sin";

        private static readonly Dictionary<string, NexusModuleData> _allModules = new Dictionary<string, NexusModuleData>();

        static NexusModuleDatabase()
        {
            // 1. 오리진 모듈
            Register(new NexusModuleData(
                OriginId,
                "오리진",
                "매 턴 행동 주사위를 공급합니다.\n넥서스 칸을 강화하면 기본 주사위 수와 효율이 증가합니다.",
                maxLevel: 4,
                upgradeCost: 140,
                partSlots: 3
            ));

            // 2. 갬블 모듈
            Register(new NexusModuleData(
                GambleId,
                "갬블",
                "매 턴 주사위를 굴려 나온 눈금 합만큼 행동력을 획득합니다.\n확정 전 1회 재굴림이 가능합니다.",
                maxLevel: 6,
                upgradeCost: 100,
                partSlots: 2
            ));

            // 3. 리미트 모듈 (블랙잭 방식)
            Register(new NexusModuleData(
                LimitId,
                "리미트",
                "매 턴 1~10 숫자 카드를 뽑아 합계에 비례해 행동력을 얻습니다.\n21을 넘으면 카드 뽑기가 중단되고 행동력 1만 얻습니다.",
                maxLevel: 4,
                upgradeCost: 150,
                partSlots: 2
            ));

            // 4. 클러스터 모듈 (포커 방식)
            Register(new NexusModuleData(
                ClusterId,
                "클러스터",
                "매 턴 5장의 카드로 포커 족보를 완성해 행동력을 얻습니다.\n각 카드 문양에 따라 추가 전투 효과가 발동합니다.",
                maxLevel: 3,
                upgradeCost: 200,
                partSlots: 2
            ));

            // 5. 아르카나 모듈 (타로 카드 방식)
            Register(new NexusModuleData(
                ArcanaId,
                "아르카나",
                "매 턴 타로 카드를 뽑아 특수 효과와 행동력을 얻습니다.\n강화 단계에 따라 새 카드가 해금되며, 1회 다시 뽑을 수 있습니다.",
                maxLevel: 3,
                upgradeCost: 200,
                partSlots: 2
            ));

            // 6. 씬 모듈 (7대 죄악 방식)
            Register(new NexusModuleData(
                SinId,
                "씬",
                "3턴마다 무작위 7대 죄악이 발동해 3턴간 유지됩니다.\n높은 보상을 얻는 대신 고유 패널티가 함께 적용됩니다.",
                maxLevel: 4,
                upgradeCost: 200,
                partSlots: 2
            ));
        }

        public static void Register(NexusModuleData module)
        {
            if (module == null) return;
            _allModules[module.moduleId] = module;
        }

        public static NexusModuleData GetModule(string moduleId)
        {
            if (string.IsNullOrEmpty(moduleId))
            {
                moduleId = OriginId;
            }
            _allModules.TryGetValue(moduleId, out var data);
            return data;
        }

        public static List<NexusModuleData> GetAllModules()
        {
            return new List<NexusModuleData>(_allModules.Values);
        }
    }
}
