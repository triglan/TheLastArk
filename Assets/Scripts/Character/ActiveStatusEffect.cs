using UnityEngine;

// ──────────────────────────────────────────────────────────────────────────────
// CharacterData.cs 에 이미 있는 EffectType에 아래 항목을 추가하세요.
//   public enum EffectType { Damage, Heal, Stun, Bleed, Poison, Strength }
//
// 이 파일은 상태이상 인스턴스를 나타내는 새 클래스입니다.
// CharacterStatus.cs 의 activeStatusEffects 리스트에서 사용합니다.
// ──────────────────────────────────────────────────────────────────────────────

/// <summary>
/// 캐릭터에 걸린 상태이상 하나를 나타냅니다.
/// BattleCharacter.ApplyStatusEffect()로 추가하고,
/// StatusEffectPhaseHandler.ProcessAll()에서 매 턴 처리합니다.
/// </summary>
[System.Serializable]
public class ActiveStatusEffect
{
    public ActiveStatusEffect Copy() => (ActiveStatusEffect)MemberwiseClone();

    public EffectType effectType;   // Bleed, Poison, Stun 등
    public float damagePerTurn;     // 매 턴 입힐 피해량 (데미지형만)
    public int remainingTurns;      // 남은 지속 턴 수
    public int remainingCharges;
    public StatusDurationType durationType;
    public float secondaryValue;
    public int skillSlot = -1;
    public BattleCharacter source;
    public Sprite displayIcon;

    public bool IsActive
    {
        get
        {
            switch (durationType)
            {
                case StatusDurationType.Permanent:
                case StatusDurationType.UntilOwnerPhase:
                case StatusDurationType.Marker:
                    return true;
                case StatusDurationType.Charges:
                    return remainingCharges > 0;
                default:
                    return remainingTurns > 0;
            }
        }
    }

    public ActiveStatusEffect(EffectType type, float dmg, int turns, StatusDurationType duration = StatusDurationType.Turns)
    {
        effectType     = type;
        damagePerTurn  = dmg;
        remainingTurns = turns;
        durationType   = duration;
    }

    public string GetDisplayText()
    {
        string valueText = GetValueText();
        string durationText = GetDurationText();
        return string.IsNullOrEmpty(durationText)
            ? $"{GetDisplayName(effectType)}{valueText}"
            : $"{GetDisplayName(effectType)}{valueText} · {durationText}";
    }

    private string GetValueText()
    {
        if (damagePerTurn <= 0f) return "";
        if (effectType == EffectType.Reflect) return $" {damagePerTurn:0.##}%";
        if (effectType == EffectType.Strength || effectType == EffectType.Amplification
            || effectType == EffectType.Protection || effectType == EffectType.MagicGuard)
            return $" +{damagePerTurn:0.##}";
        if (effectType == EffectType.Weakness || effectType == EffectType.Frailty
            || effectType == EffectType.Vulnerable || effectType == EffectType.Corrosion)
            return $" -{damagePerTurn:0.##}";
        return $" {damagePerTurn:0.##}";
    }

    public string GetDurationText()
    {
        if (effectType == EffectType.Evasion) return $"{(secondaryValue == 1f ? "모든 피해" : secondaryValue == 2f ? "물리 피해" : "체력 피해")} {remainingCharges}회 · 다음 자기 턴까지";
        switch (CharacterStatus.ResolveDurationType(effectType, durationType))
        {
            case StatusDurationType.Permanent: return "영구";
            case StatusDurationType.Charges: return $"{remainingCharges}회";
            case StatusDurationType.UntilOwnerPhase: return "다음 자기 턴까지";
            case StatusDurationType.Marker: return "";
            default: return $"{remainingTurns}턴";
        }
    }

    public static string GetDisplayName(EffectType type)
    {
        switch (type)
        {
            case EffectType.Damage: return "피해";
            case EffectType.Heal: return "회복";
            case EffectType.MentalDamage: return "정신 피해";
            case EffectType.MentalHeal: return "정신 회복";
            case EffectType.Resurrection: return "부활";
            case EffectType.Strength: return "힘";
            case EffectType.Weakness: return "약화";
            case EffectType.Amplification: return "증폭";
            case EffectType.Frailty: return "쇠약";
            case EffectType.Protection: return "견고";
            case EffectType.Vulnerable: return "파쇄";
            case EffectType.MagicGuard: return "항마";
            case EffectType.Corrosion: return "침식";
            case EffectType.Reflect: return "반사";
            case EffectType.Guard: return "보호";
            case EffectType.Shield: return "보호막";
            case EffectType.Counter: return "반격";
            case EffectType.Taunt: return "도발";
            case EffectType.Focus: return "집중";
            case EffectType.Evasion: return "회피";
            case EffectType.HuntMark: return "사냥 표식";
            case EffectType.DuelTarget: return "결투 대상";
            case EffectType.ForgedDie: return "단조 주사위";
            case EffectType.StrengthScale: return "태클 · 힘 배율";
            case EffectType.DiceBoost: return "눈금 강화";
            case EffectType.Bleed: return "출혈";
            case EffectType.Poison: return "독";
            case EffectType.Burn: return "화상";
            case EffectType.Stun: return "기절";
            case EffectType.Frost: return "냉기";
            case EffectType.Fear: return "공포";
            case EffectType.Pressure: return "압박";
            case EffectType.Despair: return "절망";
            case EffectType.Confusion: return "혼란";
            case EffectType.Blockade: return "봉쇄";
            case EffectType.Fatigue: return "피로";
            case EffectType.Pierce: return "관통";
            default: return type.ToString();
        }
    }

    public static string GetDescription(EffectType type)
    {
        switch (type)
        {
            case EffectType.Strength: return "공격력이 수치만큼 증가합니다.";
            case EffectType.Weakness: return "공격력이 수치만큼 감소합니다.";
            case EffectType.Amplification: return "주문력이 수치만큼 증가합니다.";
            case EffectType.Frailty: return "주문력이 수치만큼 감소합니다.";
            case EffectType.Protection: return "방어력이 수치만큼 증가합니다.";
            case EffectType.Vulnerable: return "방어력이 수치만큼 감소합니다.";
            case EffectType.MagicGuard: return "마법 저항력이 수치만큼 증가합니다.";
            case EffectType.Corrosion: return "마법 저항력이 수치만큼 감소합니다.";
            case EffectType.Shield: return "체력 대신 피해를 먼저 흡수합니다.";
            case EffectType.Guard: return "지정된 아군이 받는 공격을 시전자가 대신 맞습니다.";
            case EffectType.Taunt: return "적의 단일 공격을 자신에게 유도합니다.";
            case EffectType.Counter: return "공격을 받으면 공격력만큼 반격합니다.";
            case EffectType.Reflect: return "받는 피해의 일부를 공격자에게 되돌려 줍니다.";
            case EffectType.Focus: return "도발·보호·회피를 무시하고 지정 대상을 공격합니다.";
            case EffectType.Evasion: return "받는 피해를 횟수만큼 무효화합니다.";
            case EffectType.Pierce: return "공격 시 대상의 방어력을 일정 비율 무시합니다.";
            case EffectType.HuntMark: return "표식이 남은 대상에게 받는 피해가 증가합니다.";
            case EffectType.DuelTarget: return "발타자르와 서로 주고받는 피해가 증가합니다.";
            case EffectType.ForgedDie: return "명장의 낙인으로 스킬의 피해량, 회복량, 보호막이 증가합니다.";
            case EffectType.StrengthScale: return "이번 턴 동안 보유한 힘과 새로 얻는 힘이 배율만큼 증가합니다.";
            case EffectType.DiceBoost: return "다음 사용하는 주사위의 눈금이 증가합니다.";
            case EffectType.Bleed: return "물리 공격으로 체력 피해를 받을 때마다 현재 출혈만큼 추가 피해를 받고 1 감소합니다.";
            case EffectType.Poison: return "라운드 종료 시 수치만큼 피해를 받고 독이 10% 감소합니다.";
            case EffectType.Burn: return "라운드 종료 시 최대 체력 비례 피해를 받고, 받는 회복량이 절반으로 줄어듭니다.";
            case EffectType.Stun: return "행동할 수 없습니다.";
            case EffectType.Frost: return "사용하는 주사위의 효과 눈금이 수치만큼 감소합니다.";
            case EffectType.Fear: return "라운드 종료 시 정신 피해를 받습니다. 잃은 정신력이 많을수록 피해가 커집니다.";
            case EffectType.Pressure: return "행동할 때마다 정신 피해를 받습니다.";
            case EffectType.Despair: return "독화원의 주문력을 높이며 이전과 전파가 가능합니다.";
            case EffectType.Confusion: return "공격 대상이 일정 확률로 무작위 변경됩니다.";
            case EffectType.Blockade: return "지정된 스킬을 사용할 수 없습니다.";
            case EffectType.Fatigue: return "같은 스킬을 연속으로 사용할 수 없습니다.";
            default: return "";
        }
    }
}
