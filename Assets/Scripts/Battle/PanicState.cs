namespace TheLastArk.Battle
{
    /// <summary>Shared panic list (players and enemies). One panic = one penalty.</summary>
    public enum PanicType { None, Hallucination, Depression, Compulsion, Lethargy, Seizure, Agitation }

    [System.Serializable]
    public sealed class PanicState
    {
        public const int TypeCount = 6;
        public const int SeizureSanityLoss = 5;
        public const float AgitationDamageMultiplier = 1.5f;
        public const float DepressionEnemyDamageDecrease = 0.5f;

        public PanicType Type { get; private set; }
        /// <summary>강박: the first skill actually fired after the panic began (players).</summary>
        public SkillInfo LockedSkill { get; set; }
        /// <summary>강박: the first pattern used after the panic began (enemies), -1 until then.</summary>
        public int LockedPatternIndex { get; set; } = -1;
        public bool IsActive => Type != PanicType.None;

        public void Begin(PanicType type)
        {
            Type = type;
            LockedSkill = null;
            LockedPatternIndex = -1;
        }

        public void Clear() => Begin(PanicType.None);

        /// <summary>Uniform pick among the six panics (1/6 each).</summary>
        public static PanicType Roll() => (PanicType)UnityEngine.Random.Range(1, TypeCount + 1);

        public static string Name(PanicType type) => type switch
        {
            PanicType.Hallucination => "환각",
            PanicType.Depression => "우울",
            PanicType.Compulsion => "강박",
            PanicType.Lethargy => "무기력",
            PanicType.Seizure => "발작",
            PanicType.Agitation => "동요",
            _ => ""
        };

        public static string Description(PanicType type) => Description(type, false);

        public static string Description(PanicType type, bool isEnemy) => type switch
        {
            PanicType.Hallucination => "단일 공격 대상이 생존한 적·아군 전체 중 무작위로 지정됩니다.",
            PanicType.Depression => isEnemy
                ? "주는 피해가 50% 감소합니다."
                : "사용하는 주사위의 효과 눈금이 절반이 됩니다.",
            PanicType.Compulsion => isEnemy
                ? "패닉 후 처음 사용한 행동만 반복합니다."
                : "패닉 후 처음 사용한 스킬만 사용할 수 있습니다.",
            PanicType.Lethargy => isEnemy
                ? "공격 행동을 할 수 없습니다. 방어·지원만 가능합니다."
                : "공격 스킬을 사용할 수 없습니다. 방어·지원만 가능합니다.",
            PanicType.Seizure => isEnemy
                ? "적 턴 종료 시 다른 아군의 정신력이 5 감소합니다."
                : "아군 턴 종료 시 다른 아군의 정신력이 5 감소합니다.",
            PanicType.Agitation => "받는 체력 피해가 50% 증가합니다.",
            _ => ""
        };

        public static string ShortEffect(PanicType type, bool isEnemy) => type switch
        {
            PanicType.Hallucination => "단일 공격 대상 무작위",
            PanicType.Depression => isEnemy ? "주는 피해 -50%" : "주사위 눈금 절반",
            PanicType.Compulsion => isEnemy ? "첫 행동만 반복" : "첫 스킬만 사용 가능",
            PanicType.Lethargy => "공격 불가",
            PanicType.Seizure => "턴 종료 시 동료 정신력 -5",
            PanicType.Agitation => "받는 체력 피해 +50%",
            _ => ""
        };
    }
}
