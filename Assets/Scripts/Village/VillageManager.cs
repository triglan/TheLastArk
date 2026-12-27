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

        private const int MaxChoices = 3;
        private int remainingChoices = MaxChoices;
        private readonly HashSet<string> unlockedFacilities = new HashSet<string>();
        private readonly Image[] actionPips = new Image[MaxChoices];
        private bool restUsed;
        private const float RestRecovery = .25f;
        private TheLastArk.Managers.ResourceManager observedResources;
        private readonly Dictionary<string, VillageFacilityCard> facilities = new Dictionary<string, VillageFacilityCard>();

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
            CreateBackground(canvas.transform);
            var content = ManagementTheme.Rect("VillageContent", canvas.transform);
            var crew = ManagementTheme.Rect("RestingParty", content);
            crew.gameObject.AddComponent<VillageRestingParty>();
            CreateFacilityCards(content);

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
            if (backgroundImage == null) backgroundImage = Resources.Load<Sprite>("UI/Village/StationPlatform");
            if (backgroundImage != null)
            {
                image.sprite = backgroundImage; image.color = Color.white;
                image.preserveAspect = false;
                var aspect = background.gameObject.AddComponent<AspectRatioFitter>();
                aspect.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                aspect.aspectRatio = backgroundImage.rect.width / backgroundImage.rect.height;
            }
        }

        private void CreateFacilityCards(Transform parent)
        {
            var heading = ManagementTheme.Panel("VillageActions", parent, new Color(.055f, .09f, .10f, .94f));
            ManagementTheme.Place(heading, new Vector2(.5f, .89f), new Vector2(.5f, .89f),
                new Vector2(-66, -34), new Vector2(66, 0));
            var actionIcon = Resources.Load<Sprite>("UI/Village/ActionTicket");
            for (int i = 0; i < actionPips.Length; i++)
            {
                var pip = ManagementTheme.Rect("Action " + (i + 1), heading).gameObject.AddComponent<Image>();
                pip.rectTransform.anchorMin = pip.rectTransform.anchorMax = Vector2.one * .5f;
                pip.rectTransform.sizeDelta = new Vector2(36f, 24f);
                pip.rectTransform.anchoredPosition = new Vector2((i - (MaxChoices - 1) * .5f) * 39f, 0);
                pip.sprite = actionIcon;
                pip.preserveAspect = true;
                pip.raycastTarget = false;
                actionPips[i] = pip;
            }

            var row = ManagementTheme.Rect("VillageFacilities", parent);
            ManagementTheme.Place(row, new Vector2(.04f, .89f), new Vector2(.96f, .89f),
                new Vector2(0, -300), new Vector2(0, -45));
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 14;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlHeight = layout.childControlWidth = true;
            layout.childForceExpandHeight = true;
            layout.childForceExpandWidth = false;
            var art = Resources.LoadAll<Sprite>("UI/Village/FacilityCards").ToDictionary(sprite => sprite.name);

            AddFacility("Shop", "상점", "소모품 · 유물", () => GetFacility<ShopUI>().Show());
            AddFacility("Forge", "대장간", "장비 구매 · 합성", () => GetFacility<ForgeUI>().Show());
            AddFacility("Tavern", "주점", "용병 영입 · 스킬 변경", () => GetFacility<TavernUI>().Show());
            AddFacility("Maintenance", "정비소", "차량 강화 · 건설 · 파츠", MaintenanceUI.Show);
            AddFacility("Rest", "휴식", "", ApplyRestEffect);

            void AddFacility(string id, string title, string description, System.Action enter)
            {
                var card = VillageFacilityCard.Create(row, id, title, description, art[id]);
                card.onClick.AddListener(() => TryEnterFacility(id, enter));
                facilities.Add(id, card);
            }

            var depart = CommonMenuSkin.CommandButton(parent, "Depart", "탐색 계속", () => SceneManager.LoadScene("MapScene"), true);
            ManagementTheme.Place((RectTransform)depart.transform, Vector2.zero, Vector2.zero,
                new Vector2(26, 24), new Vector2(252, 85));
            var caption = depart.GetComponentInChildren<TextMeshProUGUI>();
            caption.rectTransform.offsetMin = new Vector2(35, 0);
            var emblem = ManagementTheme.Rect("Emblem", depart.transform).gameObject.AddComponent<Image>();
            ManagementTheme.Place(emblem.rectTransform, Vector2.zero, Vector2.up, new Vector2(16, 10), new Vector2(69, -10));
            emblem.sprite = Resources.Load<Sprite>("UI/Village/Depart");
            emblem.preserveAspect = true;
            emblem.raycastTarget = false;
            UpdateRemainingChoicesUI();
        }

        private static T GetFacility<T>() where T : MonoBehaviour
        {
            var ui = FindObjectOfType<T>();
            return ui != null ? ui : new GameObject(typeof(T).Name).AddComponent<T>();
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
            for (int i = 0; i < actionPips.Length; i++)
                actionPips[i].color = i < remainingChoices ? Color.white : new Color(.40f, .43f, .46f, .55f);
            bool freeRest = TheLastArk.Managers.ResourceManager.Instance.HasRelicEffect(TheLastArk.Data.RelicEffectType.FreeRest);
            float crewRecovery = RestRecovery + TheLastArk.Managers.ResourceManager.Instance.GetRelicBonus(TheLastArk.Data.RelicEffectType.RestBonusHeal);
            facilities["Rest"].SetDescription($"체력·정신력 {crewRecovery * 100:0}%\n기차 내구도 {RestRecovery * 100:0}%");
            foreach (var pair in facilities)
            {
                bool used = pair.Key == "Rest" && restUsed;
                bool open = unlockedFacilities.Contains(pair.Key);
                bool free = pair.Key == "Rest" && freeRest;
                bool allowed = !used && (open || remainingChoices > 0 || free);
                pair.Value.SetVisitState(allowed, open || free);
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
