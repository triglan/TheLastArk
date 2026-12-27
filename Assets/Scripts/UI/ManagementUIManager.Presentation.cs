using System.Collections.Generic;
using System.Linq;
using TheLastArk.Character;
using TheLastArk.Data;
using TheLastArk.Managers;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TheLastArk.UI
{
    public partial class ManagementUIManager
    {
        private InventoryCategory inventoryCategory;
        private InventorySort inventorySort;
        private string selectedInventoryKey;
        private TextMeshProUGUI inventoryTitle, inventoryDescription;
        private ManagementInventoryLayout inventoryLayout;
        private RectTransform inventoryStats;
        private readonly Dictionary<string, UnityEngine.UI.Image> inventoryCards = new Dictionary<string, UnityEngine.UI.Image>();
        private ResourceManager boundResources;
        private readonly Dictionary<string, CharacterStatus> previewStatuses = new Dictionary<string, CharacterStatus>();
        private List<CharacterStatus> previewRunStatuses;

        private CharacterStatus ResolveManagementStatus(CharacterData data)
        {
            var runStatuses = RunManager.Instance.State.partyStatuses;
            if (!ReferenceEquals(previewRunStatuses, runStatuses))
            {
                previewStatuses.Clear();
                previewRunStatuses = runStatuses;
            }
            // The battle scene can be started directly, before run statuses are populated.
            var battle = FindObjectOfType<BattleManager>();
            var live = battle != null ? battle.playerParty.FirstOrDefault(c => c != null && c.status?.origin != null && c.status.origin.DataId == data.DataId) : null;
            var status = live != null ? live.status : RunManager.Instance.State.FindCrewStatus(data.DataId);
            if (status == null && !previewStatuses.TryGetValue(data.DataId, out status)) status = new CharacterStatus(data);
            var resources = ResourceManager.Instance;
            if (live == null)
                status.charLevel = Mathf.Max(status.charLevel, resources.GetCharacterLevelFromCards(resources.GetCardCount(data.DataId)));
            resources.EquipmentLoadouts.ApplyTo(status);
            previewStatuses[data.DataId] = status;
            return status;
        }

        private bool SetManagementEquipment(CharacterStatus status, int slot, EquipmentData equipment)
        {
            if (ResourceManager.Instance.TryEquip(status, slot, equipment, out string reason)) return true;
            NotificationManager.Instance?.ShowMessage(reason, ManagementTheme.Gold);
            return false;
        }

        private void BindInventoryChanges()
        {
            if (boundResources != null) return;
            boundResources = ResourceManager.Instance;
            boundResources.OnEquipmentsChanged += RefreshVisibleInventory;
            boundResources.OnRelicsChanged += RefreshVisibleInventory;
            boundResources.OnConsumablesChanged += RefreshVisibleInventory;
        }

        private void RefreshVisibleInventory()
        {
            if (popupPanel != null && popupPanel.activeSelf && currentTab == TabType.Inventory) RefreshTab();
        }

        private void OnDestroy()
        {
            if (boundResources != null)
            {
                boundResources.OnEquipmentsChanged -= RefreshVisibleInventory;
                boundResources.OnRelicsChanged -= RefreshVisibleInventory;
                boundResources.OnConsumablesChanged -= RefreshVisibleInventory;
            }
            if (popupPanel != null) Destroy(popupPanel);
            if (instance == this) instance = null;
        }

        private void BuildShell()
        {
            var canvas = HudCanvasUtility.FindOverlayCanvas();
            if (canvas == null)
            {
                var go = new GameObject("ManagementCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                canvas = go.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 90;
                var scaler = go.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
            }
            var layer = ManagementTheme.Rect("ManagementLayer", canvas.transform);
            popupPanel = layer.gameObject;
            var main = CommonMenuSkin.FramedPanel("ManagementPopupPanel", layer, ManagementTheme.Background);
            ManagementPanelLayout.DockRight(main);
            managementDock = main.gameObject;
            // A solid inner surface prevents the battle portraits from bleeding through the text.
            var header = ManagementTheme.Panel("Header", main, ManagementTheme.Surface);
            ManagementTheme.Top(header, 7, 64, 7, 7);
            var title = ManagementTheme.Label(header, "방주 관리", 27, ManagementTheme.Text);
            ManagementTheme.Place(title.rectTransform, Vector2.zero, new Vector2(.23f, 1), new Vector2(16, 0), new Vector2(-6, 0));
            var close = CommonMenuSkin.CommandButton(header, "CloseButton", "닫기", Hide);
            close.GetComponentInChildren<TextMeshProUGUI>().color = new Color32(255, 122, 119, 255);
            ManagementTheme.Place((RectTransform)close.transform, new Vector2(1, 0), Vector2.one, new Vector2(-84, 12), new Vector2(-12, -12));
            var tabs = ManagementTheme.Rect("TopTabBar", header);
            ManagementTheme.Place(tabs, new Vector2(.23f, 0), Vector2.one, new Vector2(0, 9), new Vector2(-100, -9));
            ManagementTheme.RowLayout(tabs, 8);
            tabButtonsContainer = tabs;
            CreateTabButton(tabs, TabType.Train, "기차");
            CreateTabButton(tabs, TabType.Character, "승무원");
            CreateTabButton(tabs, TabType.Inventory, "가방");
            var content = ManagementTheme.Rect("ContentArea", main);
            ManagementPanelLayout.FillTabBody(content);
            contentContainer = content;
            BuildDetailShell();
        }

        private void BuildCrewView()
        {
            var root = ManagementTheme.Rect("CharacterRoot", contentContainer);
            var state = RunManager.Instance.State;
            var party = state.partyDataIDs;
            var crew = Resources.LoadAll<CharacterData>("Characters")
                .Where(d => d != null && !d.isEnemy && !string.IsNullOrEmpty(d.DataId))
                .GroupBy(d => d.DataId).ToDictionary(g => g.Key, g => g.First());

            var heading = ManagementTheme.Label(root, $"현재 편성  <size=18>{party.Count} / {RunManager.MaxPartySize}</size>", 25);
            ManagementTheme.Top(heading.rectTransform, 0, 38);
            root.gameObject.AddComponent<SynergyUIBar>().Initialize(root, roster: true);

            var body = ManagementTheme.Rect("Formation", root);
            body.offsetMax = new Vector2(0, -122);
            var column = body.gameObject.AddComponent<VerticalLayoutGroup>();
            column.spacing = 10;
            column.childControlWidth = column.childControlHeight = true;
            column.childForceExpandHeight = false;
            var slots = ManagementTheme.Rect("PartySlots", body);
            slots.gameObject.AddComponent<ManagementGridLayout>().ConfigurePortraits();
            for (int index = 0; index < RunManager.MaxPartySize; index++)
            {
                var slot = CommonMenuSkin.SlotPanel("PartySlot_" + (index + 1), slots);
                slot.gameObject.AddComponent<CrewFormationDrop>().Configure(index, DropCrew);
                CharacterData member = null;
                if (index < party.Count) crew.TryGetValue(party[index], out member);
                if (member != null) CreateCrewCard(slot, member, index);
                else
                {
                    ManagementTheme.Label(slot, $"{index + 1}", 28, ManagementTheme.Muted, TextAlignmentOptions.Center);
                    var caption = ManagementTheme.Label(slot, index == 0 ? "리더 자리" : "빈 자리", 16, ManagementTheme.Muted, TextAlignmentOptions.Center);
                    ManagementTheme.Place(caption.rectTransform, Vector2.zero, new Vector2(1, 0), Vector2.zero, new Vector2(0, 28));
                }
            }

            var benchTitle = ManagementTheme.Label(body, "대기 승무원", 22);
            ManagementTheme.Height(benchTitle.transform, 32);
            var bench = ManagementTheme.Scroll(body, "ReserveCrew", out var content);
            bench.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1;
            bench.gameObject.AddComponent<CrewFormationDrop>().Configure(-1, DropCrew);
            content.gameObject.AddComponent<ManagementGridLayout>().ConfigurePortraits();
            var reserveIds = new HashSet<string>(state.reserveStatuses.Where(s => s?.origin != null).Select(s => s.origin.DataId));
            foreach (var data in crew.Values.OrderBy(d => d.DisplayName))
                if (!party.Contains(data.DataId) && (reserveIds.Contains(data.DataId) || ResourceManager.Instance.GetCardCount(data.DataId) > 0))
                    CreateCrewCard(content, data, -1);
            if (content.childCount == 0)
                ManagementTheme.Label(bench, "이곳으로 끌어 대기시킬 수 있습니다", 17, ManagementTheme.Muted, TextAlignmentOptions.Center);
        }

        private void DropCrew(CharacterData data, int slot)
        {
            var run = RunManager.Instance;
            bool changed = slot < 0 ? TryBenchCrew(data.DataId) : run.PlacePartyMember(data, slot);
            if (changed) RefreshTab();
        }

        private static bool TryBenchCrew(string id)
        {
            bool removed = RunManager.Instance.RemovePartyMember(id, out string reason);
            if (reason != null) NotificationManager.Instance.ShowMessage(reason, ManagementTheme.Gold);
            return removed;
        }

        private void CreateCrewCard(Transform parent, CharacterData data, int slot)
        {
            var status = ResolveManagementStatus(data);
            var card = ManagementTheme.Panel("Card_" + data.DataId, parent, ManagementTheme.Surface);
            var button = card.gameObject.AddComponent<UnityEngine.UI.Button>();
            ManagementTheme.StyleButton(button);
            button.onClick.AddListener(() => ShowCharacterDetailPopup(data));
            card.gameObject.AddComponent<CrewPortraitDrag>().Configure(data);
            var face = ManagementTheme.Rect("Portrait", card).gameObject.AddComponent<UnityEngine.UI.Image>();
            face.rectTransform.offsetMin = new Vector2(2, 26);
            face.rectTransform.offsetMax = new Vector2(-2, -2);
            face.sprite = data.PortraitSprite;
            face.preserveAspect = true;
            face.raycastTarget = false;
            face.enabled = face.sprite != null;
            var rank = ManagementTheme.Panel("Level", face.transform, ManagementTheme.Background);
            ManagementTheme.Place(rank, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -23), new Vector2(48, 0));
            ManagementTheme.Label(rank, $"Lv.{status.charLevel}", 15, ManagementTheme.Text, TextAlignmentOptions.Center);
            if (slot == 0)
            {
                var leader = ManagementTheme.Panel("Leader", face.transform, ManagementTheme.Gold);
                ManagementTheme.Place(leader, Vector2.one, Vector2.one, new Vector2(-44, -23), Vector2.zero);
                ManagementTheme.Label(leader, "리더", 15, ManagementTheme.Background, TextAlignmentOptions.Center);
            }
            var vitals = ManagementTheme.Panel("Vitals", face.transform, new Color32(14, 23, 29, 236));
            ManagementTheme.Place(vitals, Vector2.zero, new Vector2(1, 0), Vector2.zero, new Vector2(0, 36));
            CrewVital(vitals, CrewStat.Health, status.currentHp, status.FinalMaxHp, 0, new Color32(105, 55, 53, 255));
            CrewVital(vitals, CrewStat.Mental, status.currentMental, status.FinalMaxMental, 18, new Color32(44, 80, 92, 255));
            var name = ManagementTheme.Label(card, slot >= 0 ? $"{slot + 1:00}   {data.DisplayName}" : data.DisplayName, 17,
                slot == 0 ? ManagementTheme.Gold : ManagementTheme.Text, TextAlignmentOptions.Center);
            ManagementTheme.Place(name.rectTransform, Vector2.zero, new Vector2(1, 0), Vector2.zero, new Vector2(0, 26));
            ManagementTheme.Border(card, slot == 0 ? ManagementTheme.Gold : ManagementTheme.Line);
        }

        private static void CrewVital(RectTransform parent, CrewStat stat, float current, float max, int top, Color color)
        {
            var row = ManagementTheme.Rect(stat.ToString(), parent);
            ManagementTheme.Top(row, top, 17, 3, 3);
            var fill = ManagementTheme.Panel("Fill", row, color);
            fill.anchorMax = new Vector2(max > 0 ? Mathf.Clamp01(current / max) : 0, 1);
            var icon = ManagementTheme.Rect("Icon", row).gameObject.AddComponent<UnityEngine.UI.Image>();
            ManagementTheme.Place(icon.rectTransform, Vector2.zero, new Vector2(0, 1), new Vector2(4, 0), new Vector2(21, 0));
            icon.sprite = CrewStatIcons.Get(stat);
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            var value = ManagementTheme.Label(row, $"{current:0} / {max:0}", 14, ManagementTheme.Text, TextAlignmentOptions.MidlineRight);
            value.rectTransform.offsetMax = new Vector2(-5, 0);
        }

        private void BuildInventoryGrid()
        {
            inventoryCards.Clear();
            var root = ManagementTheme.Rect("InventoryRoot", contentContainer);
            var resources = ResourceManager.Instance;
            var all = ManagementInventory.Build(resources.Equipments, resources.Relics, resources.Consumables);
            var entries = ManagementInventory.FilterAndSort(all, inventoryCategory, inventorySort);
            var title = ManagementTheme.Label(root, $"보급품 보관함  <size=17><color=#A1B1B5>{all.Count}종 · {all.Sum(e => e.Count)}개</color></size>", 25);
            ManagementTheme.Top(title.rectTransform, 0, 38, 0, 250);
            var sort = CommonMenuSkin.CommandButton(root, "InventorySort", "정렬 · " + ManagementInventory.SortName(inventorySort), () => { inventorySort = (InventorySort)(((int)inventorySort + 1) % 4); RefreshTab(); });
            ManagementTheme.Place((RectTransform)sort.transform, new Vector2(1, 1), Vector2.one, new Vector2(-230, -40), Vector2.zero);
            var filters = ManagementTheme.Rect("InventoryFilters", root); ManagementTheme.Top(filters, 52, 40);
            ManagementTheme.RowLayout(filters);
            foreach (InventoryCategory category in System.Enum.GetValues(typeof(InventoryCategory)))
            {
                var chosen = category;
                int count = all.Where(e => chosen == InventoryCategory.All || e.Category == chosen).Sum(e => e.Count);
                var filter = CommonMenuSkin.CommandButton(filters, "Filter_" + category, $"{ManagementInventory.CategoryName(category)}  {count}", () => { inventoryCategory = chosen; RefreshTab(); }, category == inventoryCategory);
                CommonMenuSkin.Selected(filter.transform, category == inventoryCategory);
            }
            var scroll = ManagementTheme.Scroll(root, "InventoryScroll", out var content);
            content.gameObject.AddComponent<GridLayoutGroup>();
            content.gameObject.AddComponent<ManagementGridLayout>().Configure(155, 200, 4);
            var detail = CommonMenuSkin.FramedPanel("ItemDetails", root, ManagementTheme.Surface);
            inventoryTitle = ManagementTheme.Label(detail, "아이템을 선택하세요", 22, ManagementTheme.Gold);
            ManagementTheme.Top(inventoryTitle.rectTransform, 14, 58, 16, 16);
            var detailScroll = ManagementTheme.Scroll(detail, "ItemDescriptionScroll", out var detailContent);
            detailScroll.GetComponent<UnityEngine.UI.Image>().color = Color.clear;
            ManagementTheme.Place(detailScroll, Vector2.zero, Vector2.one, new Vector2(16, 16), new Vector2(-16, -76));
            detailContent.gameObject.AddComponent<VerticalLayoutGroup>().childForceExpandHeight = false;
            inventoryStats = ManagementTheme.Rect("Bonuses", detailContent);
            var statsLayout = inventoryStats.gameObject.AddComponent<VerticalLayoutGroup>();
            statsLayout.childForceExpandHeight = false;
            inventoryDescription = ManagementTheme.Label(detailContent, "", 18, ManagementTheme.Muted, TextAlignmentOptions.TopLeft);
            inventoryLayout = null;
            if (entries.Count > 0)
            {
                inventoryLayout = root.gameObject.AddComponent<ManagementInventoryLayout>();
                inventoryLayout.Initialize(scroll, detail, inventoryDescription);
            }
            foreach (var entry in entries) CreateInventoryCard(content, entry);
            var selected = entries.FirstOrDefault(e => e.Key == selectedInventoryKey) ?? entries.FirstOrDefault();
            if (selected != null) SelectInventoryItem(selected);
            if (entries.Count == 0)
            {
                detail.gameObject.SetActive(false);
                ManagementTheme.Place(scroll, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0, -108));
                string label = inventoryCategory == InventoryCategory.All
                    ? "보관함이 비어 있습니다."
                    : $"보유한 {KoreanTextUtility.IGa(ManagementInventory.CategoryName(inventoryCategory))} 없습니다.";
                EmptyState(scroll, label, "");
            }
        }

        private void CreateInventoryCard(Transform parent, InventoryEntry entry)
        {
            var card = CommonMenuSkin.SlotPanel("InventoryItem_" + entry.Key, parent);
            inventoryCards[entry.Key] = card.GetComponent<UnityEngine.UI.Image>();
            var button = card.gameObject.AddComponent<UnityEngine.UI.Button>(); ManagementTheme.StyleButton(button);
            button.onClick.AddListener(() => SelectInventoryItem(entry));
            var category = ManagementTheme.Label(card, entry.Equipment != null ? entry.Subtitle : entry.CategoryLabel, 13, ManagementTheme.Muted);
            ManagementTheme.Top(category.rectTransform, 8, 20, 12, 55);
            var count = ManagementTheme.Label(card, "×" + entry.Count, 17, ManagementTheme.Gold, TextAlignmentOptions.MidlineRight);
            ManagementTheme.Top(count.rectTransform, 8, 20, 60, 12);
            var icon = ManagementTheme.Rect("Icon", card);
            ManagementTheme.Place(icon, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-35, -100), new Vector2(35, -30));
            DrawItemIcon(icon, entry.Icon, entry.Category);
            var name = ManagementTheme.Label(card, entry.Name, 18, ManagementTheme.Text, TextAlignmentOptions.Center);
            ManagementTheme.Top(name.rectTransform, 104, 40, 8, 8);
            if (entry.Equipment != null)
            {
                int line = 0;
                foreach (var bonus in CrewStatIcons.Bonuses(entry.Equipment).Take(2))
                {
                    var row = ManagementTheme.Rect(bonus.stat.ToString(), card);
                    ManagementTheme.Top(row, 144 + 24 * line++, 23, 14, 8);
                    ManagementTheme.StatValue(row, bonus.stat, bonus.amount, 16);
                }
            }
            else
            {
                var subtitle = ManagementTheme.Label(card, entry.Subtitle, 14, ManagementTheme.Muted, TextAlignmentOptions.Center);
                ManagementTheme.Top(subtitle.rectTransform, 147, 45, 8, 8);
            }
        }

        private static void DrawItemIcon(RectTransform icon, Sprite sprite, InventoryCategory category)
        {
            if (sprite == null)
            {
                ManagementTheme.InventorySymbol(icon, category);
                return;
            }
            var art = icon.gameObject.AddComponent<Image>();
            art.sprite = sprite;
            art.preserveAspect = true;
            art.raycastTarget = false;
        }

        private static void AddBonusValues(RectTransform row, IEnumerable<(CrewStat stat, string amount)> values, int fontSize)
        {
            ManagementTheme.RowLayout(row, 4);
            foreach (var bonus in values)
            {
                var cell = ManagementTheme.Rect(bonus.stat.ToString(), row);
                cell.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
                ManagementTheme.StatValue(cell, bonus.stat, bonus.amount, fontSize);
            }
        }

        private void SelectInventoryItem(InventoryEntry entry)
        {
            selectedInventoryKey = entry.Key;
            foreach (var item in inventoryCards) CommonMenuSkin.Selected(item.Value.transform, item.Key == entry.Key);
            inventoryTitle.text = entry.Name + $"\n<size=16><color=#A1B1B5>{entry.Subtitle}  ·  ×{entry.Count}</color></size>";
            foreach (Transform child in inventoryStats) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
            inventoryStats.gameObject.SetActive(entry.Equipment != null);
            string description = entry.Description;
            int bonusHeight = 0;
            if (entry.Equipment != null)
            {
                var bonuses = CrewStatIcons.Bonuses(entry.Equipment).ToList();
                const int rowHeight = 36;
                for (int i = 0; i < bonuses.Count; i += 2)
                {
                    var row = ManagementTheme.Rect("Row", inventoryStats);
                    ManagementTheme.Height(row, rowHeight);
                    AddBonusValues(row, bonuses.Skip(i).Take(2), 18);
                    bonusHeight += rowHeight;
                }
                var resources = ResourceManager.Instance;
                var loadouts = resources.EquipmentLoadouts;
                description = ManagementInventory.EquipmentEffects(entry.Equipment);
                if (loadouts.AvailableCount(resources.Equipments, entry.Equipment) < entry.Count)
                    description = (description + "\n" + loadouts.Owners(entry.Equipment)).Trim();
            }
            inventoryDescription.text = description;
            inventoryDescription.gameObject.SetActive(!string.IsNullOrWhiteSpace(description));
            inventoryLayout?.FitBonuses(bonusHeight);
            var scroll = inventoryStats.GetComponentInParent<ScrollRect>(true);
            if (scroll != null) scroll.verticalNormalizedPosition = 1;
        }

        private static void EmptyState(Transform parent, string title, string description)
        {
            var text = ManagementTheme.Label(parent, $"<size=24>{title}</size>\n\n{description}", 17, ManagementTheme.Muted, TextAlignmentOptions.Center);
            ManagementTheme.Place(text.rectTransform, new Vector2(0.08f, 0.25f), new Vector2(0.92f, 0.8f));
        }

        private static RectTransform DetailIconRow(Transform parent, string name, Vector2 min, Vector2 max)
        {
            var row = ManagementTheme.Rect(name, parent);
            ManagementTheme.Place(row, min, max);
            ManagementTheme.RowLayout(row, 10);
            var layout = row.GetComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childForceExpandHeight = layout.childForceExpandWidth = false;
            return row;
        }

        private void BuildDetailShell()
        {
            var root = ManagementTheme.Panel("CharDetailPopup", popupPanel.transform, ManagementTheme.Background);
            charDetailPopupPanel = root.gameObject;
            var backdrop = ManagementTheme.Rect("CrewBlurredBackdrop", root);
            detailBackdrop = backdrop.gameObject.AddComponent<CrewSelectionBackdrop>();
            var portrait = ManagementTheme.Rect("IllustrationFrame", root);
            ManagementTheme.Place(portrait, new Vector2(.02f, .205f), new Vector2(.65f, .98f));
            portrait.gameObject.AddComponent<RectMask2D>().softness = new Vector2Int(72, 32);
            var art = ManagementTheme.Rect("Illustration", portrait).gameObject.AddComponent<Image>();
            art.raycastTarget = false;
            detailIllustration = art.gameObject.AddComponent<CharacterAliveIllustration>();
            detailIllustration.parallaxStrength = new Vector2(10, 4);
            detailIllustration.floatAmplitude = 2;
            detailIllustration.swayAmplitude = 2;
            detailIllustration.breatheScaleAmount = .004f;
            detailIllustration.tiltAngle = .06f;

            var close = CommonMenuSkin.CommandButton(root, "CloseDetail", "명부로 돌아가기", CloseCharacterDetail);
            ManagementTheme.Place((RectTransform)close.transform, Vector2.up, Vector2.up, new Vector2(24, -70), new Vector2(202, -22));

            var rail = ManagementTheme.Panel("CrewInformation", root, new Color(.047f, .078f, .096f, .94f));
            ManagementTheme.Place(rail, new Vector2(.65f, .205f), new Vector2(.986f, .98f));
            var info = ManagementTheme.Rect("Information", rail);
            info.offsetMin = new Vector2(26, 18);
            info.offsetMax = new Vector2(-26, -18);
            detailTitleText = ManagementTheme.Label(info, "", 44, ManagementTheme.Text);
            ManagementTheme.Place(detailTitleText.rectTransform, new Vector2(0, .907f), Vector2.one);
            detailRankText = ManagementTheme.Label(info, "", 21, ManagementTheme.Gold);
            ManagementTheme.Place(detailRankText.rectTransform, new Vector2(0, .843f), new Vector2(1, .907f));
            detailSynergiesArea = DetailIconRow(info, "Synergies", new Vector2(0, .725f), new Vector2(1, .84f));

            var statsHeader = ManagementTheme.Label(info, "능력치", 22, ManagementTheme.Cyan);
            ManagementTheme.Place(statsHeader.rectTransform, new Vector2(0, .64f), new Vector2(1, .71f));
            var stats = ManagementTheme.Rect("Stats", info);
            ManagementTheme.Place(stats, new Vector2(0, .355f), new Vector2(1, .64f));
            for (int i = 0; i < detailStatValues.Length; i++)
            {
                var stat = (CrewStat)i;
                int column = i % 2, line = i / 2;
                var cell = ManagementTheme.Rect(stat.ToString(), stats);
                ManagementTheme.Place(cell, new Vector2(column * .5f, 1 - (line + 1) * .25f),
                    new Vector2((column + 1) * .5f, 1 - line * .25f), new Vector2(column * 12, 0), new Vector2(-12, 0));
                var value = ManagementTheme.StatValue(cell, stat, "", 21);
                value.alignment = TextAlignmentOptions.MidlineRight;
                detailStatValues[i] = value;
                var label = ManagementTheme.Label(cell, CrewStatIcons.NameOf(stat), 17, ManagementTheme.Muted);
                label.rectTransform.offsetMin = new Vector2(40, 0);
                label.rectTransform.anchorMax = new Vector2(.62f, 1);
            }
            var equipmentHeader = ManagementTheme.Label(info, "장착 장비", 22, ManagementTheme.Cyan);
            ManagementTheme.Place(equipmentHeader.rectTransform, new Vector2(0, .269f), new Vector2(1, .337f));
            detailEquipmentsArea = DetailIconRow(info, "EquipArea", new Vector2(0, .142f), new Vector2(1, .267f));
            detailDeckButton = CommonMenuSkin.CommandButton(info, "DeckButton", "", null);
            ManagementTheme.Place((RectTransform)detailDeckButton.transform, Vector2.zero, new Vector2(1, .093f));
            detailDeckButtonText = detailDeckButton.GetComponentInChildren<TextMeshProUGUI>();

            var footer = ManagementTheme.Panel("SkillTray", root, new Color(.041f, .067f, .082f, .96f));
            ManagementTheme.Place(footer, new Vector2(.014f, .018f), new Vector2(.986f, .188f));
            var skillsHeader = ManagementTheme.Label(footer, "전투 스킬", 22, ManagementTheme.Cyan);
            ManagementTheme.Place(skillsHeader.rectTransform, new Vector2(0, .67f), Vector2.one, new Vector2(24, 0), new Vector2(-24, -4));
            detailSkillsArea = DetailIconRow(footer, "SkillsArea", Vector2.zero, new Vector2(1, .665f));
            detailSkillsArea.GetComponent<RectTransform>().offsetMin = new Vector2(24, 14);
            detailSkillsArea.GetComponent<RectTransform>().offsetMax = new Vector2(-24, 0);
            root.gameObject.SetActive(false);
        }
    }
}
