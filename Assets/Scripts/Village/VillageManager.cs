using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TheLastArk.UI;
using TMPro;
using System.Collections.Generic;
using System.Linq;

namespace TheLastArk.Village
{
    public class VillageManager : MonoBehaviour
    {
        [Header("Background Settings")]
        public Sprite backgroundImage;

        private RectTransform canvasRect;

        private int remainingChoices = 3;
        private System.Collections.Generic.HashSet<string> unlockedFacilities = new System.Collections.Generic.HashSet<string>();
        private TMPro.TextMeshProUGUI remainingChoicesText;
        private bool restUsed;
        private TextMeshProUGUI restDescription;
        private const float RestRecovery = .25f;
        private TheLastArk.Managers.ResourceManager observedResources;
        private readonly Dictionary<string, Button> facilityButtons = new Dictionary<string, Button>();
        private readonly Dictionary<string, TextMeshProUGUI> facilityStates = new Dictionary<string, TextMeshProUGUI>();

        void Start()
        {
            SetupDefaultUI();
        }

        private void SetupDefaultUI()
        {
            // Camera
            Camera cam = Camera.main;
            if (cam == null)
            {
                GameObject camObj = new GameObject("Main Camera");
                cam = camObj.AddComponent<Camera>();
                camObj.tag = "MainCamera";
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.08f, 0.08f, 0.12f, 1f);
            }

            // EventSystem
            UnityEngine.EventSystems.EventSystem es = FindObjectOfType<UnityEngine.EventSystems.EventSystem>();
            if (es == null)
            {
                GameObject esObj = new GameObject("EventSystem");
                esObj.AddComponent<UnityEngine.EventSystems.EventSystem>();
                esObj.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
            }

            // Canvas
            Canvas canvas = GameObject.Find("VillageCanvas")?.GetComponent<Canvas>();
            if (canvas == null)
            {
                GameObject canvasObj = new GameObject("VillageCanvas");
                canvas = canvasObj.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 10;
                canvasObj.AddComponent<CanvasScaler>();
                canvasObj.AddComponent<GraphicRaycaster>();

                CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                scaler.matchWidthOrHeight = 0.5f;
            }
            canvasRect = canvas.GetComponent<RectTransform>();

            // Background Image
            CreateBackground(canvas.transform);

            // Keep both the character and facility controls between the HUD frame bands.
            var safeArea = ManagementTheme.Rect("VillageContent", canvas.transform);
            ManagementTheme.Place(safeArea, new Vector2(0.045f, 0.12f), new Vector2(0.96f, 0.855f));
            CreateLeftPanel(safeArea);
            CreateRightPanel(safeArea);

            // TopBar (ExplorationResourceUI)
            Transform existingRes = canvas.transform.Find("ResourcePanel");
            if (existingRes == null)
            {
                if (canvas.transform.Find("ExplorationHUD") == null)
                {
                    var hud = Resources.Load<GameObject>("UI/VillageHUD");
                    if (hud != null) Instantiate(hud, canvas.transform, false).name = "ExplorationHUD";
                }
                var resourceUI = gameObject.GetComponent<ExplorationResourceUI>();
                if (resourceUI == null) resourceUI = gameObject.AddComponent<ExplorationResourceUI>();
                resourceUI.Initialize(canvas.transform);
            }
            observedResources = TheLastArk.Managers.ResourceManager.Instance;
            observedResources.OnRelicsChanged += UpdateRemainingChoicesUI;
        }

        private void OnDestroy()
        {
            if (observedResources != null) observedResources.OnRelicsChanged -= UpdateRemainingChoicesUI;
        }

        private void CreateBackground(Transform canvasTransform)
        {
            var background = ManagementTheme.Panel("VillageBackground", canvasTransform, new Color(0.10f, 0.15f, 0.20f));
            background.SetAsFirstSibling();
            var image = background.GetComponent<Image>();
            image.raycastTarget = false;
            if (backgroundImage != null)
            {
                image.sprite = backgroundImage; image.color = Color.white;
                image.preserveAspect = false;
                var aspect = background.gameObject.AddComponent<AspectRatioFitter>();
                aspect.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                aspect.aspectRatio = backgroundImage.rect.width / backgroundImage.rect.height;
            }
            var shade = ManagementTheme.Panel("VillageShade", canvasTransform, new Color(0.02f, 0.04f, 0.06f, 0.15f));
            shade.SetSiblingIndex(1); shade.GetComponent<Image>().raycastTarget = false;
        }

        private void CreateLeftPanel(Transform parent)
        {
            var left = ManagementTheme.Rect("LeftPanel_LeaderIllustration", parent);
            ManagementTheme.Place(left, Vector2.zero, new Vector2(0.46f, 1));
            string leaderId = RunManager.Instance.State.leaderCharacterID;
            var data = Resources.LoadAll<CharacterData>("Characters").FirstOrDefault(c => c != null && c.DataId == leaderId);
            var artRect = ManagementTheme.Rect("LeaderArtwork", left);
            ManagementTheme.Place(artRect, Vector2.zero, Vector2.one, new Vector2(16, 92), new Vector2(-16, -8));
            var art = artRect.gameObject.AddComponent<Image>();
            art.sprite = data != null ? data.standingSprite : null;
            art.preserveAspect = true; art.raycastTarget = false; art.enabled = art.sprite != null;
            if (art.sprite == null)
            {
                var empty = ManagementTheme.Label(artRect, "탐험을 이끌 승무원을 기다리는 중", 23, ManagementTheme.Text, TextAlignmentOptions.Center);
                empty.raycastTarget = false;
            }
            var nameplate = CommonMenuSkin.FramedPanel("LeaderNameplate", left, ManagementTheme.Background);
            ManagementTheme.Place(nameplate, Vector2.zero, new Vector2(.80f, 0), new Vector2(94, 0), new Vector2(-20, 78));
            var tag = ManagementTheme.Label(nameplate, "원정대 리더", 16, ManagementTheme.Gold);
            ManagementTheme.Top(tag.rectTransform, 10, 22, 20, 20);
            var name = ManagementTheme.Label(nameplate, data != null ? data.DisplayName : "리더 미지정", 27);
            ManagementTheme.Top(name.rectTransform, 34, 36, 20, 20);
        }

        private void CreateRightPanel(Transform canvasTransform)
        {
            var panel = CommonMenuSkin.FramedPanel("VillageFacilities", canvasTransform, ManagementTheme.Background);
            ManagementTheme.Place(panel, new Vector2(.49f, .085f), new Vector2(1, .94f));
            var title = ManagementTheme.Label(panel, "시설 선택", 33);
            ManagementTheme.Top(title.rectTransform, 22, 48, 30, 186);
            remainingChoicesText = ManagementTheme.Label(panel, "", 22, ManagementTheme.Gold, TextAlignmentOptions.MidlineRight);
            ManagementTheme.Top(remainingChoicesText.rectTransform, 22, 48, 190, 30);
            var hint = ManagementTheme.Label(panel, "첫 방문에 행동 1회 소모 · 재방문 무료", 19, ManagementTheme.Muted);
            ManagementTheme.Top(hint.rectTransform, 73, 30, 30, 24);

            var scroll = ManagementTheme.Scroll(panel, "FacilityScroll", out var menu);
            ManagementTheme.Place(scroll, Vector2.zero, Vector2.one, new Vector2(25, 98), new Vector2(-18, -118));
            var layout = menu.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 14;
            layout.childControlWidth = layout.childControlHeight = layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            var market = FacilityRow(menu);
            AddFacility(market, "Shop", "상점", "소모품 · 유물", () => GetFacility<ShopUI>().Show());
            AddFacility(market, "Forge", "대장간", "장비 구매 · 합성", () => GetFacility<ForgeUI>().Show());
            var services = FacilityRow(menu);
            AddFacility(services, "Tavern", "주점", "용병 영입 · 스킬 변경", () => GetFacility<TavernUI>().Show());
            AddFacility(services, "Maintenance", "정비소", "차량 강화 · 건설 · 파츠", MaintenanceUI.Show);
            var rest = AddFacility(menu, "Rest", "휴식", "", ApplyRestEffect);
            ManagementTheme.Height(rest.transform, 100);
            var depart = CommonMenuSkin.CommandButton(panel, "Depart", "탐색 계속", () => SceneManager.LoadScene("MapScene"), true);
            ManagementTheme.Place((RectTransform)depart.transform, Vector2.zero, new Vector2(1, 0), new Vector2(28, 22), new Vector2(-28, 78));
            PlaceEmblem(depart.transform, "Depart", 24, 52);
            UpdateRemainingChoicesUI();
        }

        private static T GetFacility<T>() where T : MonoBehaviour
        {
            var ui = FindObjectOfType<T>();
            return ui != null ? ui : new GameObject(typeof(T).Name).AddComponent<T>();
        }

        private static Transform FacilityRow(Transform parent)
        {
            var row = ManagementTheme.Rect("FacilityRow", parent);
            ManagementTheme.Height(row, 150);
            ManagementTheme.RowLayout(row, 14);
            return row;
        }

        private Button AddFacility(Transform parent, string id, string title, string description, System.Action enter)
        {
            var button = CommonMenuSkin.CommandButton(parent, "Visit_" + id, "", () => TryEnterFacility(id, enter));
            var rect = (RectTransform)button.transform;
            var heading = button.GetComponentInChildren<TextMeshProUGUI>();
            bool rest = id == "Rest";
            heading.text = title;
            heading.alignment = TextAlignmentOptions.MidlineLeft;
            heading.fontSize = 28;
            ManagementTheme.Top(heading.rectTransform, rest ? 13 : 28, 38, 98, 12);
            var detail = ManagementTheme.Label(rect, description, 18, ManagementTheme.Muted);
            ManagementTheme.Top(detail.rectTransform, rest ? 51 : 69, 32, 98, 12);
            if (rest) restDescription = detail;
            PlaceEmblem(rect, id, 18, 66);
            var state = ManagementTheme.Label(rect, "", 16, ManagementTheme.Cyan,
                rest ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.MidlineLeft);
            if (rest) ManagementTheme.Top(state.rectTransform, 14, 30, 194, 22);
            else ManagementTheme.Top(state.rectTransform, 107, 25, 98, 12);
            facilityButtons[id] = button;
            facilityStates[id] = state;
            return button;
        }

        private static void PlaceEmblem(Transform parent, string id, float left, float side)
        {
            var art = ManagementTheme.Rect("Emblem", parent).gameObject.AddComponent<Image>();
            ManagementTheme.Place(art.rectTransform, new Vector2(0, .5f), new Vector2(0, .5f),
                new Vector2(left, -side / 2), new Vector2(left + side, side / 2));
            art.sprite = Resources.Load<Sprite>("UI/Village/" + id);
            art.preserveAspect = true;
            art.raycastTarget = false;
        }

        private void TryEnterFacility(string facilityId, System.Action onEnter)
        {
            if (facilityId == "Rest" && restUsed) return;
            if (unlockedFacilities.Contains(facilityId))
            {
                // Already unlocked, enter freely
                onEnter?.Invoke();
                return;
            }

            bool isFreeRest = (facilityId == "Rest" && TheLastArk.Managers.ResourceManager.Instance != null && TheLastArk.Managers.ResourceManager.Instance.HasRelicEffect(TheLastArk.Data.RelicEffectType.FreeRest));

            if (remainingChoices > 0 || isFreeRest)
            {
                // Unlock and enter
                if (!isFreeRest)
                {
                    remainingChoices--;
                    UpdateRemainingChoicesUI();
                }
                
                unlockedFacilities.Add(facilityId);
                onEnter?.Invoke();
                UpdateRemainingChoicesUI();
            }
            else
            {
                Debug.LogWarning("[VillageManager] 더 이상 새로운 시설을 방문할 수 없습니다. (행동 횟수 소진)");
            }
        }

        private void UpdateRemainingChoicesUI()
        {
            if (remainingChoicesText != null) remainingChoicesText.text = $"남은 행동   {remainingChoices} / 3";
            bool freeRest = TheLastArk.Managers.ResourceManager.Instance.HasRelicEffect(TheLastArk.Data.RelicEffectType.FreeRest);
            float crewRecovery = RestRecovery + TheLastArk.Managers.ResourceManager.Instance.GetRelicBonus(TheLastArk.Data.RelicEffectType.RestBonusHeal);
            restDescription.text = $"체력·정신력 {crewRecovery * 100:0}%  ·  기차 내구도 {RestRecovery * 100:0}% 회복";
            foreach (var pair in facilityButtons)
            {
                bool used = pair.Key == "Rest" && restUsed;
                bool open = unlockedFacilities.Contains(pair.Key);
                bool free = pair.Key == "Rest" && freeRest;
                bool allowed = !used && (open || remainingChoices > 0 || free);
                pair.Value.interactable = allowed;
                var status = facilityStates[pair.Key];
                status.text = used ? "휴식 완료" : open ? "재방문 가능" : free ? "행동 소모 없음" : !allowed ? "행동 부족" : pair.Key == "Rest" ? "마을당 1회" : "";
                status.color = used || !allowed ? ManagementTheme.Muted : open || free ? ManagementTheme.Cyan : ManagementTheme.Gold;
            }
        }

        private void ApplyRestEffect()
        {
            Debug.Log("[VillageManager] 휴식 진행: 파티 및 기차 회복!");

            // 1. Train Heal
            if (TheLastArk.Managers.TrainManager.Instance != null)
            {
                int healAmount = Mathf.RoundToInt(TheLastArk.Managers.TrainManager.Instance.maxTrainDurability * RestRecovery);
                TheLastArk.Managers.TrainManager.Instance.IncreaseDurability(healAmount);
            }

            // 2. Party Heal
            if (RunManager.Instance != null && RunManager.Instance.State != null)
            {
                float bonusHealRatio = 0f;
                if (TheLastArk.Managers.ResourceManager.Instance != null)
                {
                    bonusHealRatio = TheLastArk.Managers.ResourceManager.Instance.GetRelicBonus(TheLastArk.Data.RelicEffectType.RestBonusHeal);
                }

                float totalHealRatio = RestRecovery + bonusHealRatio;

                foreach (var status in RunManager.Instance.State.partyStatuses)
                {
                    status.currentHp = Mathf.Min(status.FinalMaxHp, status.currentHp + (status.FinalMaxHp * totalHealRatio));
                    status.currentMental = Mathf.Min(status.FinalMaxMental, status.currentMental + (status.FinalMaxMental * totalHealRatio));
                }
            }

            restUsed = true;
            UpdateRemainingChoicesUI();
        }

    }
}
