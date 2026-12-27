using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;
using System.Linq;
using TheLastArk.Data;
using TheLastArk.Managers;

namespace TheLastArk.UI
{
    public partial class ForgeUI : MonoBehaviour
    {
        private GameObject popupPanel;
        private TextMeshProUGUI balanceText;
        private TextMeshProUGUI inventoryText;
        private Button buyTabButton, synthesisTabButton;

        private enum TabType { BuyEquipment, Synthesize }
        private TabType currentTab = TabType.BuyEquipment;

        private Transform contentArea;

        // Buy Equipment Data
        private class ForgeItemSlot
        {
            public EquipmentData equipment;
            public int price;
            public bool sold;
        }
        private List<ForgeItemSlot> forgeSlots = new List<ForgeItemSlot>();

        // Synthesize Data
        private int selectedIndex1 = -1;
        private int selectedIndex2 = -1;
        private ResourceManager observedResources;

        private void RefreshVisibleForge()
        {
            if (popupPanel != null && popupPanel.activeInHierarchy) RefreshUI();
        }

        private void InventoryChanged()
        {
            selectedIndex1 = selectedIndex2 = -1;
            RefreshVisibleForge();
        }

        private void OnDestroy()
        {
            if (observedResources == null) return;
            observedResources.OnGoldChanged -= RefreshVisibleForge;
            observedResources.OnEquipmentsChanged -= InventoryChanged;
        }

        public void Show()
        {
            if (observedResources == null)
            {
                observedResources = ResourceManager.Instance;
                observedResources.OnGoldChanged += RefreshVisibleForge;
                observedResources.OnEquipmentsChanged += InventoryChanged;
            }
            if (popupPanel == null)
            {
                CreateUI();
            }

            GenerateForgeItems();
            SwitchTab(TabType.BuyEquipment);
            popupPanel.transform.SetAsLastSibling();
            popupPanel.SetActive(true);
        }

        public void Hide()
        {
            if (popupPanel != null) popupPanel.SetActive(false);
        }

        private void CreateUI()
        {
            popupPanel = ManagementDialog.Create(HudCanvasUtility.FindOverlayCanvas(), "ForgePopup", "마을 대장간", "장비 구매 · 합성", Hide, 0.08f, out var window, facility: "Forge");
            var toolbar = ManagementDialog.Toolbar(window);
            balanceText = ManagementDialog.GoldBalance(toolbar);
            inventoryText = ManagementTheme.Label(toolbar, "", 19, ManagementTheme.Muted);
            ManagementTheme.Place(inventoryText.rectTransform, new Vector2(0.28f, 0), new Vector2(0.55f, 1));
            var tabs = ManagementTheme.Rect("ForgeTabsArea", toolbar);
            ManagementTheme.Place(tabs, new Vector2(0.58f, 0), Vector2.one, new Vector2(0, 7), new Vector2(-8, -7));
            ManagementTheme.RowLayout(tabs, 8);
            buyTabButton = CommonMenuSkin.CommandButton(tabs, "Tab_장비 구매", "장비 구매", () => SwitchTab(TabType.BuyEquipment));
            synthesisTabButton = CommonMenuSkin.CommandButton(tabs, "Tab_장비 합성", "장비 합성", () => SwitchTab(TabType.Synthesize));
            contentArea = ManagementDialog.Body(window);
        }

        private void UpdateTabStyle(Button button, bool selected)
        {
            CommonMenuSkin.Selected(button.transform, selected);
            button.GetComponentInChildren<TextMeshProUGUI>().color = selected ? ManagementTheme.Gold : ManagementTheme.Muted;
        }

        private void GenerateForgeItems()
        {
            forgeSlots.Clear();

            var all1Star = EquipmentDatabase.GetEquipmentsByStar(1);
            all1Star = all1Star.OrderBy(x => Random.value).ToList();

            int count = Mathf.Min(4, all1Star.Count);
            for (int i = 0; i < count; i++)
            {
                forgeSlots.Add(new ForgeItemSlot
                {
                    equipment = all1Star[i],
                    price = 50 + (i * 20),
                    sold = false
                });
            }
        }

        private void SwitchTab(TabType tab)
        {
            currentTab = tab;
            selectedIndex1 = -1;
            selectedIndex2 = -1;
            RefreshUI();
        }

        private void RefreshUI()
        {
            if (contentArea == null) return;
            foreach (Transform child in contentArea) { child.gameObject.SetActive(false); Destroy(child.gameObject); }

            var resources = ResourceManager.Instance;
            balanceText.text = resources.Gold.ToString("N0");
            inventoryText.text = $"보유 장비  {resources.Equipments.Count}개";
            UpdateTabStyle(buyTabButton, currentTab == TabType.BuyEquipment);
            UpdateTabStyle(synthesisTabButton, currentTab == TabType.Synthesize);

            if (currentTab == TabType.BuyEquipment)
            {
                BuildBuyEquipmentView();
            }
            else
            {
                BuildSynthesizeView();
            }

            if (popupPanel != null)
            {
                TMPFontManager.ApplyFontToAll(popupPanel.transform);
            }
        }

        private void BuildBuyEquipmentView()
        {
            var root = ManagementTheme.Rect("EquipmentShop", contentArea);
            var scroll = ManagementTheme.Scroll(root, "ForgeProducts", out var list);

            list.gameObject.AddComponent<GridLayoutGroup>();
            list.gameObject.AddComponent<ManagementGridLayout>().Configure(500, 286, 2);
            var resources = ResourceManager.Instance;
            for (int i = 0; i < forgeSlots.Count; i++)
            {
                var slot = forgeSlots[i];
                var item = slot.equipment;
                string name = item != null ? item.equipmentName : "장비";
                string description = item != null ? ManagementInventory.EquipmentEffects(item) : "";
                string unavailable = item == null ? "상품 정보를 확인할 수 없습니다." : !resources.CanAfford(slot.price) ? "골드가 부족합니다." : "";
                ManagementDialog.Product(list, $"EquipCard_{i}", InventoryCategory.Equipment,
                    item != null ? $"{item.starLevel}성 장비" : "장비", name, description,
                    item != null ? item.icon : null, slot.price, slot.sold, unavailable, () =>
                {
                    if (slot.sold) return;
                    slot.sold = true;
                    if (!resources.TryPurchaseEquipment(item, slot.price, out string reason))
                    {
                        slot.sold = false;
                        SfxPlayer.Play(SfxPlayer.UiError);
                        NotificationManager.Instance?.ShowMessage(reason, ManagementTheme.Gold);
                        RefreshUI(); return;
                    }
                    SfxPlayer.Play(SfxPlayer.ShopBuy);
                    NotificationManager.Instance?.ShowMessage($"장비 [{name}] 구매 완료!", ManagementTheme.Cyan);
                    RefreshUI();
                }, item);
            }
            if (forgeSlots.Count == 0) ManagementTheme.Label(list, "지금 구매할 수 있는 장비가 없습니다.", 24, ManagementTheme.Muted);
        }

        private void BuildSynthesizeView()
        {
            BuildProtectedSynthesisView();
        }

        private void ExecuteSynthesis()
        {
            if (!ResourceManager.Instance.TrySynthesize(selectedIndex1, selectedIndex2, out var result, out string reason))
            {
                SfxPlayer.Play(SfxPlayer.UiError);
                NotificationManager.Instance?.ShowMessage(reason, ManagementTheme.Gold);
                RefreshUI();
                return;
            }
            SfxPlayer.Play(SfxPlayer.ForgeCraft);
            NotificationManager.Instance?.ShowMessage($"합성 완료! [{result.starLevel}성] {result.equipmentName}", ManagementTheme.Cyan);
            selectedIndex1 = selectedIndex2 = -1;
            RefreshUI();
        }

    }
}
