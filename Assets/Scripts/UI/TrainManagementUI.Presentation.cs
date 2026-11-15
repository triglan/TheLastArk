using System.Linq;
using TheLastArk.Data;
using TheLastArk.Managers;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TheLastArk.UI
{
    public partial class TrainManagementUI
    {
        private ResourceManager observedResources;
        private TrainManager observedTrain;
        private bool isMaintenance;
        private TextMeshProUGUI goldValue, crewValue;
        private const float CarCardHeight = 300;
        private int selectedCar = -1;
        private TrainCarArtwork carArtwork;
        private Button[] carButtons;
        private Image[] carImages;
        private TextMeshProUGUI[] carNames;
        private ScrollRect detailScroll;

        public void BuildEmbedded(Transform parent, bool maintenance = false)
        {
            isMaintenance = maintenance;
            mainFont = TMPFontManager.MainKoreanFont;
            var title = ManagementTheme.Label(parent, maintenance ? "기차 정비 현황" : "기차 운용 현황", 25);
            ManagementTheme.Place(title.rectTransform, new Vector2(0, 1), new Vector2(.43f, 1), new Vector2(0, -38), Vector2.zero);
            var gold = ManagementTheme.Rect("Gold", parent);
            ManagementTheme.Place(gold, new Vector2(1, 1), Vector2.one, new Vector2(-270, -38), new Vector2(-130, 0));
            goldValue = ManagementTheme.IconValue(gold, Resources.Load<Sprite>("Map/icon_gold"), "보유 골드", "");
            var crew = ManagementTheme.Rect("CrewCount", parent);
            ManagementTheme.Place(crew, new Vector2(1, 1), Vector2.one, new Vector2(-123, -38), new Vector2(-4, 0));
            crewValue = ManagementTheme.IconValue(crew, Resources.Load<Sprite>("UI/CrewCount"), "승무원 / 수용량", "");
            var hp = ManagementTheme.Panel("Durability", parent, ManagementTheme.Surface);
            ManagementTheme.Top(hp, 45, 23);
            var fill = ManagementTheme.Panel("Fill", hp, new Color32(58, 90, 95, 255));
            var hpText = ManagementTheme.Label(hp, "", 16, ManagementTheme.Text, TextAlignmentOptions.Center);
            hp.gameObject.AddComponent<TrainHpUpdater>().Init(hp, fill, hpText);
            BuildTrainStrip(parent);
            var detail = CommonMenuSkin.FramedPanel("CarDetails", parent, ManagementTheme.Surface);
            ManagementTheme.Place(detail, Vector2.zero, new Vector2(1, .68f));
            var scroll = ManagementTheme.Scroll(detail, "CarScroll", out var content);
            scroll.offsetMin = new Vector2(7, 7);
            scroll.offsetMax = new Vector2(-7, -7);
            detailScroll = scroll.GetComponent<ScrollRect>();
            carsContainer = content;
            var list = content.gameObject.AddComponent<VerticalLayoutGroup>();
            list.childControlWidth = list.childControlHeight = true;
            list.childForceExpandHeight = false;
            if (maintenance)
            {
                CreatePartModal(parent);
                CreateBuildModal(parent);
                CreateSynergyModal(parent);
                CreateModuleModal(parent);
            }
            observedResources = ResourceManager.Instance;
            observedTrain = TrainManager.Instance;
            observedResources.OnGoldChanged += UpdateUI;
            observedTrain.OnTrainCarsChanged += UpdateUI;
            UpdateUI();
        }

        private void BuildTrainStrip(Transform parent)
        {
            var band = ManagementTheme.Rect("TrainStrip", parent);
            ManagementTheme.Place(band, new Vector2(0, .68f), Vector2.one, new Vector2(0, 8), new Vector2(0, -74));
            var train = ManagementTheme.Rect("Train", band);
            var cars = TrainManager.Instance.GetAllCars();
            var fit = train.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectRatio = cars.Count * 1.70f;
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            carArtwork = Resources.Load<TrainCarArtwork>("UI/TrainCarArtwork");
            carButtons = new Button[cars.Count];
            carImages = new Image[cars.Count];
            carNames = new TextMeshProUGUI[cars.Count];
            for (int i = 0; i < cars.Count; i++)
            {
                int index = i;
                var cell = ManagementTheme.Panel("CarSelect_" + (i + 1), train, Color.clear);
                ManagementTheme.Place(cell, new Vector2((float)i / cars.Count, 0), new Vector2((i + 1f) / cars.Count, 1));
                carImages[i] = ManagementTheme.Rect("CarArt", cell).gameObject.AddComponent<Image>();
                carImages[i].rectTransform.anchorMin = new Vector2(0, .235f);
                carImages[i].preserveAspect = true;
                carImages[i].raycastTarget = false;
                carNames[i] = ManagementTheme.Label(cell, "", 18, ManagementTheme.Muted, TextAlignmentOptions.Center);
                carNames[i].rectTransform.anchorMax = new Vector2(1, .235f);
                carNames[i].enableAutoSizing = true;
                carNames[i].fontSizeMin = 12;
                carNames[i].fontSizeMax = 18;
                carButtons[i] = cell.gameObject.AddComponent<Button>();
                ManagementTheme.StyleButton(carButtons[i]);
                carButtons[i].targetGraphic = carImages[i];
                carButtons[i].onClick.AddListener(() =>
                {
                    selectedCar = index;
                    UpdateCarsUI();
                    detailScroll.verticalNormalizedPosition = 1;
                });
            }
        }

        private void OnEnable()
        {
            // The village keeps its workshop alive between visits.
            if (carButtons == null) return;
            selectedCar = -1;
            foreach (var modal in new[] { partModalPanel, buildModalPanel, synergyModalPanel, moduleModalPanel })
                if (modal != null) modal.SetActive(false);
            UpdateUI();
        }

        private void OnDestroy()
        {
            if (observedResources != null) observedResources.OnGoldChanged -= UpdateUI;
            if (observedTrain != null) observedTrain.OnTrainCarsChanged -= UpdateUI;
        }

        private GameObject BuildModal(Transform parent, string name, out Transform content, out TextMeshProUGUI title, bool grid = false)
        {
            var root = CommonMenuSkin.FramedPanel(name, parent, ManagementTheme.Background);
            title = ManagementTheme.Label(root, "", 24, ManagementTheme.Gold);
            ManagementTheme.Top(title.rectTransform, 14, 54, 18, 100);
            var close = CommonMenuSkin.CommandButton(root, "Close", "닫기", () => root.gameObject.SetActive(false));
            ManagementTheme.Place((RectTransform)close.transform, new Vector2(1, 1), Vector2.one, new Vector2(-88, -62), new Vector2(-14, -18));
            var scroll = ManagementTheme.Scroll(root, "Options", out var list);
            ManagementTheme.Place(scroll, Vector2.zero, Vector2.one, new Vector2(16, 16), new Vector2(-16, -84));
            if (grid)
            {
                list.gameObject.AddComponent<GridLayoutGroup>();
                list.gameObject.AddComponent<ManagementGridLayout>().Configure(180, 64, 3);
            }
            else
            {
                var layout = list.gameObject.AddComponent<VerticalLayoutGroup>();
                layout.spacing = 12; layout.childControlWidth = layout.childControlHeight = true;
                layout.childForceExpandHeight = false;
            }
            content = list;
            root.gameObject.SetActive(false);
            return root.gameObject;
        }

        private void BuildCarCard(TrainCar car, int slotIndex)
        {
            if (car == null) return;
            bool empty = car.carType == TrainCarType.Optional;
            var card = CommonMenuSkin.FramedPanel("Car_Slot_" + slotIndex, carsContainer, ManagementTheme.Surface);
            if (!isMaintenance)
            {
                BuildCarOverview(card, car);
                return;
            }
            ManagementTheme.Height(card, CarCardHeight);
            var title = ManagementTheme.Label(card, empty ? "빈 차량" : car.carName, 25, ManagementTheme.Gold);
            ManagementTheme.Top(title.rectTransform, 15, 44, 16, 110);
            var level = ManagementTheme.Label(card, empty ? "미건설" : $"Lv.{car.level} / {car.MaxLevel}", 17, ManagementTheme.Muted, TextAlignmentOptions.MidlineRight);
            ManagementTheme.Place(level.rectTransform, new Vector2(1, 1), Vector2.one, new Vector2(-115, -59), new Vector2(-16, -15));
            var effect = ManagementTheme.Label(card, CarDescription(car), 17, ManagementTheme.Text, TextAlignmentOptions.TopLeft);
            ManagementTheme.Top(effect.rectTransform, 78, 46, 16, 16);
            effect.gameObject.AddComponent<BattleHoverTooltip>().SetContent(CarDescription(car));

            if (empty)
            {
                int cost = TrainManager.Instance.GetDiscountedCost(TrainCar.OptionalCarBuildCost);
                var build = CommonMenuSkin.CommandButton(card, "BuildButton", $"차량 건설  ·  {cost} G", () => OpenBuildOptionalCarModal(slotIndex - 2), true);
                ManagementTheme.Top((RectTransform)build.transform, 240, 44, 16, 16);
                // Open the list even when gold is short, so the player can inspect each facility.
                var hint = ManagementTheme.Label(card, "의무실 · 전투 강화소\n기도실 · 특성 훈련소", 18, ManagementTheme.Muted);
                ManagementTheme.Top(hint.rectTransform, 128, 76, 16, 16);
                return;
            }

            int upgradeCost = TrainManager.Instance.GetDiscountedCost(car.UpgradeCost);
            var upgrade = CommonMenuSkin.CommandButton(card, "UpgradeButton", car.CanUpgrade ? $"강화  ·  {upgradeCost} G" : "최대 강화 완료", () =>
            {
                if (TrainManager.Instance.TryUpgradeCar(car)) UpdateUI();
            }, true);
            bool nexusLocked = car.carType == TrainCarType.Nexus && TrainManager.IsBattleInProgress;
            upgrade.interactable = car.CanUpgrade && ResourceManager.Instance.Gold >= upgradeCost && !nexusLocked;
            ManagementTheme.Top((RectTransform)upgrade.transform, 130, 40, 16, 16);
            var actions = ManagementTheme.Rect("CarActions", card);
            ManagementTheme.Top(actions, 177, 34, 16, 16); ManagementTheme.RowLayout(actions);
            if (car.carType == TrainCarType.Nexus)
                CommonMenuSkin.CommandButton(actions, "ChangeModuleButton", "모듈 교체", () => OpenModuleSelectModal(car)).interactable = !nexusLocked;
            if (car.carType == TrainCarType.Nexus && car.installedModuleId == NexusModuleDatabase.OriginId)
                CommonMenuSkin.CommandButton(actions, "OriginPartsButton", "오리진 파츠", () => OpenPartModal(car));
            if (car.IsBuiltOptionalCar)
            {
                if (car.carType == TrainCarType.TraitTrainingCamp)
                    CommonMenuSkin.CommandButton(actions, "SynergySelectButton", "시너지 선택", () => OpenSynergySelectModal(car));
                int cost = TrainManager.Instance.GetDiscountedCost(TrainCar.OptionalCarDismantleCost);
                var remove = CommonMenuSkin.CommandButton(actions, "DismantleButton", $"철거 · {cost} G", () =>
                {
                    if (TrainManager.Instance.TryDismantleOptionalCar(slotIndex - 2)) UpdateUI();
                });
                remove.interactable = ResourceManager.Instance.Gold >= cost;
            }
            var partsLabel = ManagementTheme.Label(card, $"장착 파츠  {car.installedParts.Count} / {car.MaxPartSlots}", 16, ManagementTheme.Cyan);
            ManagementTheme.Top(partsLabel.rectTransform, 217, 24, 16, 16);
            var slots = ManagementTheme.Rect("PartSlots", card);
            ManagementTheme.Top(slots, 246, 38, 16, 16);
            ManagementTheme.RowLayout(slots, 6);
            for (int i = 0; i < car.MaxPartSlots; i++)
            {
                string id = i < car.installedParts.Count ? car.installedParts[i] : null;
                var part = id != null ? TrainPartDatabase.GetPart(id) : null;
                string partLabel = part == null ? "+ 장착"
                    : TrainPartDatabase.IsOriginPart(id) ? $"{part.partName} {PartLevelName(car.GetPartLevel(id))}  ·  해제" : part.partName + "  ·  해제";
                var button = ManagementTheme.Button(slots, "PartSlot_" + i, partLabel, () =>
                {
                    if (part == null) OpenPartModal(car);
                    else { TrainManager.Instance.TryUninstallPart(car, id); UpdateUI(); }
                }, background: CommonMenuSkin.Slot);
                button.GetComponentInChildren<TextMeshProUGUI>().fontSize = 17;
                if (nexusLocked) button.interactable = false;
                if (part != null) button.gameObject.AddComponent<BattleHoverTooltip>().SetContent(
                    partLabel + "\n" + (TrainPartDatabase.IsOriginPart(id) && TrainManager.Instance.OriginPartBalance != null
                        ? TrainManager.Instance.OriginPartBalance.Describe(id, car.GetPartLevel(id)) : part.description));
            }
        }

        private void BuildCarOverview(RectTransform card, TrainCar car)
        {
            var layout = card.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(22, 22, 16, 18);
            layout.spacing = 8;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandHeight = false;
            var header = ManagementTheme.Rect("CarHeader", card);
            ManagementTheme.Height(header, 36);
            bool empty = car.carType == TrainCarType.Optional;
            var name = ManagementTheme.Label(header, empty ? "빈 차량" : car.carName, 24, ManagementTheme.Gold);
            name.rectTransform.offsetMax = new Vector2(-76, 0);
            var level = ManagementTheme.Label(header, empty ? "미건설" : $"강화 {car.level} / {car.MaxLevel}", 18, ManagementTheme.Muted, TextAlignmentOptions.MidlineRight);
            level.rectTransform.anchorMin = new Vector2(.75f, 0);
            ManagementTheme.Label(card, empty ? "마을 정비소에서 시설을 건설할 수 있습니다." : CarDescription(car), 19);
            if (empty) return;
            var line = ManagementTheme.Panel("Divider", card, ManagementTheme.Line);
            ManagementTheme.Height(line, 1);
            ManagementTheme.Label(card, $"장착 파츠  {car.installedParts?.Count ?? 0} / {car.MaxPartSlots}", 17, ManagementTheme.Muted);
            if (car.installedParts == null) return;
            foreach (string id in car.installedParts)
            {
                var part = TrainPartDatabase.GetPart(id);
                if (part == null) continue;
                bool origin = TrainPartDatabase.IsOriginPart(id);
                int partLevel = car.GetPartLevel(id);
                string nameAndLevel = origin ? $"{part.partName} · {PartLevelName(partLevel)}" : part.partName;
                ManagementTheme.Label(card, nameAndLevel, 18, ManagementTheme.Cyan);
                var balance = TrainManager.Instance.OriginPartBalance;
                string effect = origin && balance != null ? balance.Describe(id, partLevel) : part.description;
                ManagementTheme.Label(card, effect, 17, ManagementTheme.Muted);
            }
        }

        private string CarDescription(TrainCar car)
        {
            switch (car.carType)
            {
                case TrainCarType.Nexus:
                    var module = NexusModuleDatabase.GetModule(car.installedModuleId);
                    return (module != null ? module.moduleName : "오리진") + " 모듈\n" +
                        (string.IsNullOrEmpty(car.installedModuleId) || car.installedModuleId == NexusModuleDatabase.OriginId
                            ? $"턴마다 행동 주사위 {car.level + 2}개 제공" : module?.description ?? "");
                case TrainCarType.CrewQuarters: return $"승무원 최대 {TrainManager.Instance.GetMaxCrewCapacity()}명 수용";
                case TrainCarType.Infirmary: return $"전투 종료 후 아군 체력 {2 + car.level} 회복";
                case TrainCarType.CombatEnhancement: return $"전투 중 공격력 · 주문력 +{car.level * 5}%";
                case TrainCarType.PrayerRoom: return $"전투 중 치유량 +{TrainManager.Instance.GetPrayerRoomHealMultiplier() * 100:0}%";
                case TrainCarType.TraitTrainingCamp:
                    var selected = car.selectedSynergies;
                    return selected == null || selected.Count == 0 ? "시너지 미지정" :
                        string.Join(" · ", selected.GroupBy(type => type).Select(group =>
                            $"{TheLastArk.Character.SynergyDatabase.GetInfo(group.Key).displayName} +{group.Count()}"));
                default: return "시설을 건설해 탐험을 지원하세요.";
            }
        }

        private void PolishModal(GameObject panel)
        {
            foreach (var text in panel.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                text.color = ManagementTheme.Text; text.font = mainFont;
                text.fontSize = Mathf.Max(text.fontSize, 18);
                text.text = text.text.Replace("<color=yellow>", "<color=#C8AE77>").Replace("<color=cyan>", "<color=#92C7CD>")
                    .Replace("#88CCFF", "#A1B1B5").Replace("<size=14>", "<size=17>").Replace("<size=13>", "<size=16>");
                text.raycastTarget = false;
                text.enableWordWrapping = true;
                text.overflowMode = TextOverflowModes.Ellipsis;
                if (text.transform.parent.name == "Info")
                {
                    text.alignment = TextAlignmentOptions.MidlineLeft;
                    text.raycastTarget = true;
                    var tooltip = text.GetComponent<BattleHoverTooltip>() ?? text.gameObject.AddComponent<BattleHoverTooltip>();
                    tooltip.SetContent(text.text);
                }
            }
            foreach (var layout in panel.GetComponentsInChildren<HorizontalLayoutGroup>(true))
            {
                layout.childControlWidth = true; layout.childForceExpandWidth = false;
                foreach (Transform child in layout.transform)
                {
                    var size = child.GetComponent<LayoutElement>();
                    if (size == null) continue;
                    size.minWidth = child.name == "Info" ? 100 : 115;
                    size.preferredWidth = child.name == "Info" ? 300 : 115;
                    size.flexibleWidth = child.name == "Info" ? 1 : 0;
                }
                ManagementTheme.Height(layout.transform, panel == moduleModalPanel ? 186 : 132);
                var background = layout.GetComponent<Image>(); if (background != null) background.color = ManagementTheme.Surface;
            }
            foreach (var button in panel.GetComponentsInChildren<Button>(true))
            {
                CommonMenuSkin.StyleCommand(button);
            }
            panel.transform.SetAsLastSibling();
        }
    }
}
