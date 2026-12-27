using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;
using System.Linq;
using TheLastArk.Managers;
using TheLastArk.Data;
using TheLastArk.Character;

namespace TheLastArk.UI
{
    public partial class ManagementUIManager : MonoBehaviour
    {
        private static ManagementUIManager instance;
        public static ManagementUIManager Instance
        {
            get
            {
                if (instance == null)
                {
                    instance = FindObjectOfType<ManagementUIManager>();
                    if (instance == null)
                    {
                        GameObject go = new GameObject("ManagementUIManager");
                        instance = go.AddComponent<ManagementUIManager>();
                        DontDestroyOnLoad(go);
                    }
                }
                return instance;
            }
        }

        public static bool IsCharacterDetailOpen => instance != null && instance.charDetailPopupPanel != null
            && instance.charDetailPopupPanel.activeInHierarchy;

        public enum TabType
        {
            Train,      // 기차
            Character,  // 캐릭터 & 덱
            Inventory   // 가방 & 유물 & 장비
        }

        private GameObject popupPanel;
        private GameObject charDetailPopupPanel;

        private TabType currentTab = TabType.Character;

        // Container References
        private Transform tabButtonsContainer;
        private Transform contentContainer;

        // Detail Popup UI References
        private GameObject managementDock;
        private CharacterAliveIllustration detailIllustration;
        private CrewSelectionBackdrop detailBackdrop;
        private TextMeshProUGUI detailRankText;
        private TextMeshProUGUI detailTitleText;
        private readonly TextMeshProUGUI[] detailStatValues = new TextMeshProUGUI[(int)CrewStat.Critical + 1];
        private Transform detailSynergiesArea;
        private Transform detailSkillsArea;
        private Transform detailEquipmentsArea;
        private Button detailDeckButton;
        private TextMeshProUGUI detailDeckButtonText;
        private GameObject equipSelectModalPanel;

        private void Awake()
        {
            if (instance == null)
            {
                instance = this;
                DontDestroyOnLoad(gameObject);
            }
            else if (instance != this)
            {
                Destroy(gameObject);
            }
        }

        private void Update()
        {
            if (BattleMapPopupUI.BlocksBattleInput) return;
            // Toggle Management Window with Shortcut Hotkey 'M' or 'C'
            if (Input.GetKeyDown(KeyCode.M) || Input.GetKeyDown(KeyCode.C))
            {
                Toggle();
            }

            // Debug Cheats: F1 (+1000 Gold), F2 (10x Longswords)
            if (Input.GetKeyDown(KeyCode.F1))
            {
                GrantDebugGold(1000);
            }
            if (Input.GetKeyDown(KeyCode.F2))
            {
                GrantDebugLongswords(10);
            }
        }

        public void Toggle()
        {
            if (popupPanel != null && popupPanel.activeSelf)
            {
                Hide();
            }
            else
            {
                Show(currentTab);
            }
        }

        public void Toggle(TabType tab)
        {
            if (popupPanel != null && popupPanel.activeSelf && currentTab == tab)
            {
                Hide();
            }
            else
            {
                Show(tab);
            }
        }

        public void Show(TabType initialTab = TabType.Character)
        {
            if (popupPanel == null)
            {
                CreateUI();
            }

            BindInventoryChanges();
            currentTab = initialTab;
            popupPanel.transform.SetAsLastSibling();
            popupPanel.SetActive(true);
            RefreshTab();
        }

        public void Hide()
        {
            if (equipSelectModalPanel != null) equipSelectModalPanel.SetActive(false);
            if (popupPanel != null)
            {
                popupPanel.SetActive(false);
            }
            if (charDetailPopupPanel != null)
            {
                charDetailPopupPanel.SetActive(false);
            }
        }

        // ─────────────────────────────────────────────────────────────
        // 전용 환경설정 팝업 (ShowSettingsPopup)
        // ─────────────────────────────────────────────────────────────
        public void ShowSettingsPopup()
        {
            SettingsPopupUI.Show();
        }

        public void GrantDebugGold(int amount = 1000)
        {
            if (ResourceManager.Instance != null)
            {
                ResourceManager.Instance.AddGold(amount);
            }
            NotificationManager.Instance?.ShowMessage($"[디버그] {amount} Gold 지급 완료!", Color.yellow);
        }

        public void GrantDebugLongswords(int count = 10)
        {
            var longsword = EquipmentDatabase.GetEquipment("Longsword");
            if (longsword != null && ResourceManager.Instance != null)
            {
                for (int i = 0; i < count; i++)
                {
                    ResourceManager.Instance.AddEquipment(longsword);
                }
                NotificationManager.Instance?.ShowMessage($"[디버그] 롱소드 {count}개 지급 완료!", Color.cyan);
            }
            else
            {
                NotificationManager.Instance?.ShowMessage("[디버그] 롱소드 장비 데이터를 찾을 수 없습니다.", Color.red);
            }
        }

        private void CreateUI()
        {
            BuildShell();
        }

        private void CreateTabButton(Transform parent, TabType tab, string label)
        {
            CommonMenuSkin.CommandButton(parent, $"TabBtn_{tab}", label, () =>
            {
                currentTab = tab;
                RefreshTab();
            });
        }

        private void RefreshTab()
        {
            CloseCharacterDetail();
            // Clear content container
            foreach (Transform child in contentContainer)
            {
                child.gameObject.SetActive(false); Destroy(child.gameObject);
            }

            // Update Tab Button Highlight
            foreach (Transform tabBtn in tabButtonsContainer)
            {
                Image img = tabBtn.GetComponent<Image>();
                if (img != null)
                {
                    bool isSelected = tabBtn.name == $"TabBtn_{currentTab}";
                    CommonMenuSkin.Selected(tabBtn, isSelected);
                    tabBtn.GetComponentInChildren<TextMeshProUGUI>().color = isSelected ? ManagementTheme.Gold : ManagementTheme.Muted;
                }
            }

            switch (currentTab)
            {
                case TabType.Train:
                    BuildTrainTab();
                    break;
                case TabType.Character:
                    BuildCharacterTab();
                    break;
                case TabType.Inventory:
                    BuildInventoryTab();
                    break;
            }

            TMPFontManager.ApplyFontToAll(contentContainer);
        }

        // ─────────────────────────────────────────────────────────────
        // 1. 기차 탭 (Train Tab)
        // ─────────────────────────────────────────────────────────────
        private void BuildTrainTab()
        {
            var root = ManagementTheme.Rect("TrainPanel", contentContainer);
            root.gameObject.AddComponent<TrainManagementUI>().BuildEmbedded(root);
        }

        // ─────────────────────────────────────────────────────────────
        // 2. 캐릭터 & 덱 탭 (Picture 2 디자인 완벽 적용)
        // ─────────────────────────────────────────────────────────────
        private void BuildCharacterTab()
        {
            BuildCrewView();
        }

        // ─────────────────────────────────────────────────────────────
        // Character Card UI Widget (정사각형 초상화 + 정보 축소 형태)
        // ─────────────────────────────────────────────────────────────
        private void CreateCharacterCardUI(Transform parent, CharacterData data, int cardCount, bool inParty, bool isLeader)
        {
            string charId = data.DataId;
            int level = ResourceManager.Instance != null ? ResourceManager.Instance.GetCharacterLevelFromCards(cardCount) : 0;
            if (level < 0) level = 0;

            CharacterStatus status = new CharacterStatus(data);

            GameObject cardObj = new GameObject($"Card_{data.DisplayName}");
            cardObj.transform.SetParent(parent, false);

            LayoutElement le = cardObj.AddComponent<LayoutElement>();
            le.preferredWidth = 220;
            le.preferredHeight = inParty ? 330 : 260;

            Image cardBg = cardObj.AddComponent<Image>();
            cardBg.color = new Color(0.12f, 0.14f, 0.18f, 1f);

            // Leader Highlight Gold Border
            if (isLeader)
            {
                GameObject borderObj = new GameObject("LeaderBorder");
                borderObj.transform.SetParent(cardObj.transform, false);
                RectTransform bRect = borderObj.AddComponent<RectTransform>();
                bRect.anchorMin = Vector2.zero;
                bRect.anchorMax = Vector2.one;
                bRect.offsetMin = new Vector2(-4, -4);
                bRect.offsetMax = new Vector2(4, 4);

                Image bImg = borderObj.AddComponent<Image>();
                bImg.color = new Color(1f, 0.82f, 0.1f, 1f); // Gold
                borderObj.transform.SetAsFirstSibling();
            }

            Button btn = cardObj.AddComponent<Button>();
            btn.onClick.AddListener(() =>
            {
                ShowCharacterDetailPopup(data);
            });

            VerticalLayoutGroup vLayout = cardObj.AddComponent<VerticalLayoutGroup>();
            vLayout.padding = new RectOffset(10, 10, 10, 10);
            vLayout.spacing = 6;
            vLayout.childControlHeight = false;

            // 1. Portrait Image (사진 크게)
            GameObject portraitObj = new GameObject("Portrait");
            portraitObj.transform.SetParent(cardObj.transform, false);
            LayoutElement pLe = portraitObj.AddComponent<LayoutElement>();
            pLe.preferredHeight = 160;

            Image pImg = portraitObj.AddComponent<Image>();
            if (data.PortraitSprite != null)
            {
                pImg.sprite = data.PortraitSprite;
                pImg.preserveAspect = true;
            }
            else
            {
                pImg.color = new Color(0.2f, 0.25f, 0.35f, 1f);
            }

            // 2. Name & Level (정보 작게)
            GameObject nameObj = new GameObject("NameText");
            nameObj.transform.SetParent(cardObj.transform, false);
            LayoutElement nLe = nameObj.AddComponent<LayoutElement>();
            nLe.preferredHeight = 28;
            CreateTextUI(nameObj.transform, $"[{data.DisplayName}] Lv.{level}", 20, Color.green);

            // 3. Compact Info (체력 / 카운트)
            GameObject hpObj = new GameObject("HpText");
            hpObj.transform.SetParent(cardObj.transform, false);
            LayoutElement hpLe = hpObj.AddComponent<LayoutElement>();
            hpLe.preferredHeight = 22;
            CreateTextUI(hpObj.transform, $"HP: {status.FinalMaxHp} | 정신: {status.FinalMaxMental}", 16, Color.white);

            if (inParty)
            {
                CreatePartyOrderControls(cardObj.transform, charId, isLeader);
            }
        }

        private void CreatePartyOrderControls(Transform parent, string characterId, bool isLeader)
        {
            int partyIndex = RunManager.Instance.State.partyDataIDs.IndexOf(characterId);
            int partyCount = RunManager.Instance.State.partyDataIDs.Count;
            if (partyIndex < 0) return;

            GameObject slotTextObj = new GameObject("PartySlotText");
            slotTextObj.transform.SetParent(parent, false);
            LayoutElement slotTextLayout = slotTextObj.AddComponent<LayoutElement>();
            slotTextLayout.preferredHeight = 26;
            string slotLabel = isLeader ? $"[리더] {partyIndex + 1}번" : $"{partyIndex + 1}번";
            CreateTextUI(slotTextObj.transform, slotLabel, 17, isLeader ? Color.yellow : Color.cyan);

            GameObject controlsObj = new GameObject("PartyOrderControls");
            controlsObj.transform.SetParent(parent, false);
            LayoutElement controlsLayout = controlsObj.AddComponent<LayoutElement>();
            controlsLayout.preferredHeight = 34;

            HorizontalLayoutGroup controls = controlsObj.AddComponent<HorizontalLayoutGroup>();
            controls.spacing = 10;
            controls.childAlignment = TextAnchor.MiddleCenter;
            controls.childControlWidth = false;
            controls.childControlHeight = true;
            controls.childForceExpandWidth = false;

            CreatePartyMoveButton(controlsObj.transform, "<", partyIndex > 0, () =>
            {
                if (RunManager.Instance.MovePartyMember(characterId, -1)) RefreshTab();
            });

            CreatePartyMoveButton(controlsObj.transform, ">", partyIndex < partyCount - 1, () =>
            {
                if (RunManager.Instance.MovePartyMember(characterId, 1)) RefreshTab();
            });
        }

        private void CreatePartyMoveButton(Transform parent, string label, bool interactable, UnityEngine.Events.UnityAction onClick)
        {
            GameObject buttonObj = new GameObject(label == "<" ? "MoveLeftButton" : "MoveRightButton");
            buttonObj.transform.SetParent(parent, false);

            LayoutElement layout = buttonObj.AddComponent<LayoutElement>();
            layout.preferredWidth = 80;
            layout.preferredHeight = 32;

            Image image = buttonObj.AddComponent<Image>();
            image.color = interactable
                ? new Color(0.2f, 0.5f, 0.8f, 1f)
                : new Color(0.25f, 0.25f, 0.25f, 0.65f);

            Button button = buttonObj.AddComponent<Button>();
            button.interactable = interactable;
            button.onClick.AddListener(onClick);
            CreateTextUI(buttonObj.transform, label, 22, interactable ? Color.white : Color.gray);
        }

        // ─────────────────────────────────────────────────────────────
        // Character Detail Popup (7종 스탯, 4종 스킬 호버 툴팁, 장비 2슬롯)
        // ─────────────────────────────────────────────────────────────
        private void CreateCharacterDetailPopupUI()
        {
            BuildDetailShell();
        }

        private void CloseCharacterDetail()
        {
            if (equipSelectModalPanel != null) equipSelectModalPanel.SetActive(false);
            if (charDetailPopupPanel != null) charDetailPopupPanel.SetActive(false);
            if (managementDock != null) managementDock.SetActive(true);
        }

        private void ShowCharacterDetailPopup(CharacterData data)
        {
            if (data == null) return;
            if (charDetailPopupPanel == null) CreateCharacterDetailPopupUI();

            string charId = data.DataId;

            var partyIDs = RunManager.Instance != null ? RunManager.Instance.State.partyDataIDs : new List<string>();
            bool inParty = partyIDs.Contains(charId);

            var illustration = CrewIllustrationCatalog.Resolve(data, out var focus, out float zoom);
            managementDock.SetActive(false);
            detailBackdrop.SetIllustration(illustration);
            charDetailPopupPanel.SetActive(true);
            detailIllustration.SetFraming(focus, zoom);
            if (illustration == null || detailIllustration.targetImage.sprite != illustration)
                detailIllustration.SetIllustration(illustration);

            CharacterStatus status = ResolveManagementStatus(data);
            detailTitleText.text = data.DisplayName;
            detailRankText.text = $"{data.JobDisplayName}   /   Lv.{status.charLevel}  ·  {status.LevelTitle}";

            // 7종 스탯 (공격력, 주문력, 체력, 정신력, 방어력, 마법저항력, 치명)
            detailStatValues[(int)CrewStat.Health].text = $"{status.currentHp:0}/{status.FinalMaxHp:0}";
            detailStatValues[(int)CrewStat.Mental].text = $"{status.currentMental:0}/{status.FinalMaxMental:0}";
            detailStatValues[(int)CrewStat.Attack].text = $"{status.FinalAttack:0.#}";
            detailStatValues[(int)CrewStat.SpellPower].text = $"{status.FinalSpellPower:0.#}";
            detailStatValues[(int)CrewStat.Armor].text = $"{status.FinalArmor:0.#}";
            detailStatValues[(int)CrewStat.MagicResist].text = $"{status.FinalMagicResist:0.#}";
            detailStatValues[(int)CrewStat.Critical].text = $"{status.FinalCritRate:0.#}%";

            ClearDetailRow(detailSynergiesArea);
            var partySynergies = SynergyCalculator.CalculateActiveSynergies();
            foreach (var type in data.synergies?.Distinct() ?? Enumerable.Empty<TheLastArk.Data.SynergyType>())
            {
                var badge = ManagementTheme.Panel("Synergy_" + type, detailSynergiesArea, ManagementTheme.Background);
                var size = badge.gameObject.AddComponent<LayoutElement>();
                size.preferredWidth = 150;
                size.preferredHeight = 65;
                var item = badge.gameObject.AddComponent<SynergyItemUI>();
                item.bgImage = badge.GetComponent<Image>();
                item.badgeText = ManagementTheme.Label(badge, "", 20);
                item.ShowName();
                partySynergies.TryGetValue(type, out int count);
                item.SetupItem(type, count);
            }

            ClearDetailRow(detailSkillsArea);
            AddDetailSkill(data.passiveSkill, status.IsTraitAwakened ? 1 : 0, "PassiveSkill", status);
            for (int i = 0; i < (data.activeSkills?.Length ?? 0); i++)
                AddDetailSkill(data.activeSkills[i], status.SkillLevelIndex, "SkillIcon_" + i, status);

            ClearDetailRow(detailEquipmentsArea);
            for (int i = 0; i < CharacterStatus.EquipmentSlotCount; i++)
            {
                int slot = i;
                var item = status.GetEquippedItem(slot);
                var frame = DetailEntry(detailEquipmentsArea, "EquipSlot_" + slot, $"슬롯 {slot + 1}",
                    item != null ? item.equipmentName : "빈 슬롯", out var icon);
                var button = frame.gameObject.AddComponent<Button>();
                ManagementTheme.StyleButton(button);
                button.onClick.AddListener(() => ShowEquipmentSelectModal(data, status, slot));
                string tooltip = "장비 장착";
                if (item == null)
                    ManagementTheme.Label(icon, "+", 30, ManagementTheme.Muted, TextAlignmentOptions.Center);
                else
                {
                    DrawItemIcon(icon, item.icon, InventoryCategory.Equipment);
                    tooltip = $"<b>{item.equipmentName}</b>\n{ManagementInventory.EquipmentDescription(item)}".TrimEnd();
                }
                frame.gameObject.AddComponent<BattleHoverTooltip>().SetContent(tooltip);
            }

            // 5. Deck Toggle Button
            detailDeckButton.onClick.RemoveAllListeners();
            detailDeckButtonText.text = inParty ? "편성에서 제외" : "파티에 편성";
            detailDeckButton.onClick.AddListener(() =>
            {
                if (RunManager.Instance != null)
                {
                    if (inParty)
                    {
                        if (!TryBenchCrew(charId)) return;
                    }
                    else
                    {
                        if (!RunManager.Instance.CanAddPartyMember(data))
                        {
                            NotificationManager.Instance?.ShowMessage("파티는 최대 4명까지 편성할 수 있습니다!", Color.red);
                            return;
                        }

                        RunManager.Instance.AddPartyMember(data);
                    }
                    RefreshTab();
                    ShowCharacterDetailPopup(data);
                }
            });

            TMPFontManager.ApplyFontToAll(charDetailPopupPanel.transform);
        }

        private static void ClearDetailRow(Transform row)
        {
            foreach (Transform child in row)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
        }

        private static RectTransform DetailEntry(Transform parent, string name, string category, string title, out RectTransform icon)
        {
            var entry = ManagementTheme.Panel(name, parent, ManagementTheme.Surface);
            var size = entry.gameObject.AddComponent<LayoutElement>();
            size.flexibleWidth = size.flexibleHeight = 1;
            var well = CommonMenuSkin.SlotPanel("IconFrame", entry);
            ManagementTheme.Place(well, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(8, -30), new Vector2(68, 30));
            icon = ManagementTheme.Rect("Art", well);
            icon.offsetMin = new Vector2(3, 3);
            icon.offsetMax = new Vector2(-3, -3);
            var kind = ManagementTheme.Label(entry, category, 15, ManagementTheme.Muted);
            ManagementTheme.Place(kind.rectTransform, new Vector2(0, .5f), new Vector2(1, .5f),
                new Vector2(78, 0), new Vector2(-8, 24));
            var label = ManagementTheme.Label(entry, title, 22);
            ManagementTheme.Place(label.rectTransform, new Vector2(0, .5f), new Vector2(1, .5f),
                new Vector2(78, -31), new Vector2(-8, 2));
            label.enableAutoSizing = true;
            label.fontSizeMin = 15;
            label.fontSizeMax = 22;
            return entry;
        }

        private void AddDetailSkill(SkillInfo skill, int rank, string name, CharacterStatus status)
        {
            if (skill == null || string.IsNullOrWhiteSpace(skill.skillName)) return;
            var level = skill.levels != null && skill.levels.Length > 0
                ? skill.levels[Mathf.Clamp(rank, 0, skill.levels.Length - 1)] : null;
            var slot = DetailEntry(detailSkillsArea, name, skill == status.origin.passiveSkill ? "패시브" : "액티브",
                skill.skillName, out var icon);
            var art = icon.gameObject.AddComponent<Image>();
            art.sprite = skill.skillIcon != null ? skill.skillIcon : CrewStatIcons.Get(CrewStat.SpellPower);
            art.preserveAspect = true;
            art.raycastTarget = false;
            slot.gameObject.AddComponent<BattleHoverTooltip>().SetDescription(() =>
            {
                var actor = BattleManager.Active?.playerParty?.Find(member => member != null && member.status == status);
                return skill.skillName + "\n" + SkillTooltipUI.DescribeLevel(level, skill, actor);
            });
        }

        // ─────────────────────────────────────────────────────────────
        // Equipment Selection Inventory Modal Popup (장비 교체/장착 인벤토리 모달)
        // ─────────────────────────────────────────────────────────────
        private void ShowEquipmentSelectModal(CharacterData charData, CharacterStatus status, int slotIndex)
        {
            BuildEquipmentSelector(charData, status, slotIndex);
        }

        // ─────────────────────────────────────────────────────────────
        // 3. 가방 / 유물 / 장비 탭 (Inventory & Equipment Tab)
        // ─────────────────────────────────────────────────────────────
        private void BuildInventoryTab()
        {
            BuildInventoryGrid();
        }

        private TextMeshProUGUI CreateTextUI(Transform parent, string text, int fontSize, Color color)
        {
            GameObject txtObj = new GameObject("Text");
            txtObj.transform.SetParent(parent, false);
            RectTransform rect = txtObj.AddComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            TextMeshProUGUI tmp = txtObj.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = Mathf.Min(14, fontSize);
            tmp.fontSizeMax = fontSize;
            tmp.raycastTarget = false;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.font = TMPFontManager.MainKoreanFont;

            return tmp;
        }
    }
}
