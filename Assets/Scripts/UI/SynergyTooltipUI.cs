using UnityEngine;
using System.Text;
using TheLastArk.Data;
using TheLastArk.Character;

namespace TheLastArk.UI
{
    public class SynergyTooltipUI : MonoBehaviour
    {
        private static SynergyTooltipUI instance;
        private static bool isQuitting = false;

        public static bool HasInstance => instance != null && !isQuitting;

        public static SynergyTooltipUI Instance
        {
            get
            {
                if (isQuitting) return null;
                if (instance == null)
                {
                    instance = FindObjectOfType<SynergyTooltipUI>();
                    if (instance == null && Application.isPlaying)
                    {
                        GameObject go = new GameObject("SynergyTooltipUI");
                        instance = go.AddComponent<SynergyTooltipUI>();
                        DontDestroyOnLoad(go);
                    }
                }
                return instance;
            }
        }

        public static string Describe(SynergyInfo info, int count = -1)
        {
            if (info == null) return "";
            var text = new StringBuilder(info.summaryDescription?.Trim());
            var active = info.GetCurrentActiveTier(count);
            if (info.tiers != null)
                foreach (var tier in info.tiers)
                {
                    string effect = tier.description ?? "";
                    string prefix = "(" + tier.threshold + ")";
                    if (effect.StartsWith(prefix)) effect = effect.Substring(prefix.Length).TrimStart();
                    text.Append('\n').Append(tier == active ? "<color=#9BE4C0>" : "<color=#CEBD98>")
                        .Append(tier.threshold).Append("명</color>  ").Append(effect);
                }
            return text.ToString().Trim();
        }

        public void ShowTooltip(SynergyType type, int count, Object source = null)
        {
            var info = SynergyDatabase.GetInfo(type);
            HoverTooltipPanel.Show(source != null ? source : this, info.displayName + "  ·  " + count + "명", Describe(info, count));
        }

        public void HideTooltip(Object source = null) => HoverTooltipPanel.Hide(source != null ? source : this);
        private void Awake()
        {
            if (instance != null && instance != this) { Destroy(gameObject); return; }
            instance = this;
            DontDestroyOnLoad(gameObject);
        }
        private void OnApplicationQuit() => isQuitting = true;
        private void OnDestroy() { if (instance == this) { HideTooltip(); instance = null; } }
    }
}
