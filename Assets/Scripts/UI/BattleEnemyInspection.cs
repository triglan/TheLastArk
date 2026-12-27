using System.Text;
using TMPro;
using UnityEngine;

namespace TheLastArk.UI
{
    /// <summary>Shows the selected enemy's defenses and effects in the battle header.</summary>
    internal sealed class BattleEnemyInspection : MonoBehaviour
    {
        private static BattleEnemyInspection instance;
        private EnemyBattleCharacter selected;
        private TextMeshProUGUI defenses, effects;
        private BattleHoverTooltip tooltip;
        public static bool Available => instance != null;

        public static void Create(RectTransform header)
        {
            var panel = ManagementTheme.Panel("EnemyInspection", header, ManagementTheme.Surface);
            // The consumable slots and commands use fixed offsets from opposite ends of this header.
            ManagementTheme.Place(panel, Vector2.zero, Vector2.one, new Vector2(758,7), new Vector2(-452,-7));
            instance = panel.gameObject.AddComponent<BattleEnemyInspection>();
            instance.defenses = ManagementTheme.Label(panel, "", 21, ManagementTheme.Cyan);
            ManagementTheme.Place(instance.defenses.rectTransform, new Vector2(0,.50f), Vector2.one, new Vector2(12,0), new Vector2(-10,0));
            instance.effects = ManagementTheme.Label(panel, "", 21);
            ManagementTheme.Place(instance.effects.rectTransform, Vector2.zero, new Vector2(1,.50f), new Vector2(12,0), new Vector2(-10,0));
            instance.effects.enableWordWrapping = false;
            instance.tooltip = panel.gameObject.AddComponent<BattleHoverTooltip>();
            panel.gameObject.SetActive(false);
        }

        public static void Select(EnemyBattleCharacter enemy)
        {
            if (instance == null) return;
            instance.selected = enemy;
            instance.gameObject.SetActive(enemy != null && enemy.HasRuntimeStatus && enemy.CurrentHp > 0);
            if (instance.gameObject.activeSelf) instance.Draw();
        }

        public static void Refresh(CharacterStatus status)
        {
            if (instance != null && instance.selected != null && instance.selected.CurrentStatus == status)
                instance.Draw();
        }

        public static bool IsSelected(EnemyBattleCharacter enemy) => instance != null && instance.selected == enemy;

        private void Draw()
        {
            var status = selected.CurrentStatus;
            if (status.currentHp <= 0 || !selected.isActiveAndEnabled) { Select(null); return; }
            defenses.text = $"대상 상태    방어 {status.FinalArmor:0.#}   ·   마법 저항 {status.FinalMagicResist:0.#}";
            var compact = new StringBuilder();
            var detail = new StringBuilder(defenses.text);
            var enhancement = selected.GetComponent<EnemyEnhancementUI>();
            if (enhancement != null && !string.IsNullOrEmpty(enhancement.Summary))
            {
                compact.Append(enhancement.Summary);
                detail.AppendLine().Append(enhancement.Detail);
            }
            if (status.panic != null && status.panic.IsActive)
            {
                if (compact.Length > 0) compact.Append("   ·   ");
                compact.Append("패닉 ").Append(TheLastArk.Battle.PanicState.Name(status.panic.Type));
                detail.AppendLine().Append(TheLastArk.Battle.PanicState.Description(status.panic.Type));
            }
            foreach (var effect in status.GetStatusSummaries())
            {
                if (compact.Length > 0) compact.Append("   ·   ");
                compact.Append(effect.summary);
                var active = status.GetStatus(effect.type);
                if (active != null && CharacterStatus.ResolveDurationType(effect.type, active.durationType) == StatusDurationType.Turns && !effect.summary.Contains("턴"))
                    compact.Append(" (").Append(active.remainingTurns).Append("턴)");
                detail.AppendLine().Append(effect.breakdown);
            }
            effects.text = compact.Length == 0 ? "적용 중인 효과 없음" : compact.ToString();
            tooltip.SetContent(detail.ToString());
        }

        private void OnDestroy() { if (instance == this) instance = null; }
    }
}
