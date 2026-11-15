using UnityEngine;
using TheLastArk.Data;

namespace TheLastArk.UI
{
    public class EquipmentTooltipUI : MonoBehaviour
    {
        private static EquipmentTooltipUI instance;
        private static bool isQuitting = false;

        public static bool HasInstance => instance != null && !isQuitting;

        public static EquipmentTooltipUI Instance
        {
            get
            {
                if (isQuitting) return null;
                if (instance == null)
                {
                    instance = FindObjectOfType<EquipmentTooltipUI>();
                    if (instance == null && Application.isPlaying)
                    {
                        GameObject go = new GameObject("EquipmentTooltipUI");
                        instance = go.AddComponent<EquipmentTooltipUI>();
                        DontDestroyOnLoad(go);
                    }
                }
                return instance;
            }
        }

        private void Awake()
        {
            if (instance != null && instance != this) { Destroy(gameObject); return; }
            instance = this;
            DontDestroyOnLoad(gameObject);
        }
        private void OnDisable() => HideTooltip();
        private void OnApplicationQuit() => isQuitting = true;

        public void ShowTooltip(EquipmentData eq)
        {
            if (eq == null) { HideTooltip(); return; }
            HoverTooltipPanel.Show(this, eq.equipmentName, ManagementInventory.EquipmentDescription(eq));
        }
        public void HideTooltip() => HoverTooltipPanel.Hide(this);
    }
}
