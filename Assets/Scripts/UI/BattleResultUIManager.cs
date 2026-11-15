using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TheLastArk.UI;
using TheLastArk.Managers;
using TheLastArk.Data;
using TheLastArk.Character;

namespace UI
{
    public class BattleResultUIManager : MonoBehaviour
    {
        public static BattleResultUIManager Instance { get; private set; }

        private Canvas _targetCanvas;
        private Sprite _whiteSprite;
        private TMP_FontAsset _cachedFont;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }
            else
            {
                Destroy(gameObject);
                return;
            }

            Texture2D tex = new Texture2D(1, 1);
            tex.SetPixel(0, 0, Color.white);
            tex.Apply();
            _whiteSprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f));
        }

        private Canvas GetCanvas()
        {
            if (_targetCanvas != null) return _targetCanvas;

            // A character canvas can render behind the HUD; a tooltip canvas has no raycaster.
            // Results need their own visible, clickable overlay regardless of discovery order.
            GameObject canvasObj = new GameObject("BattleResultCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(canvasObj, gameObject.scene);
            _targetCanvas = canvasObj.GetComponent<Canvas>();
            _targetCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _targetCanvas.sortingOrder = 400;
            var scaler = canvasObj.GetComponent<CanvasScaler>();
            scaler.enabled = false;
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = .5f;
            scaler.enabled = true;
            return _targetCanvas;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_targetCanvas != null)
            {
                if (Application.isPlaying) Destroy(_targetCanvas.gameObject);
                else DestroyImmediate(_targetCanvas.gameObject);
            }
        }

        private TMP_FontAsset GetFontAsset()
        {
            if (_cachedFont == null)
                _cachedFont = TMPFontManager.MainKoreanFont;

            if (_cachedFont != null) return _cachedFont;

            var allTMPs = FindObjectsOfType<TextMeshProUGUI>(true);
            foreach (var tmp in allTMPs)
            {
                if (tmp.font == null) continue;
                _cachedFont = tmp.font;
                break;
            }

            return _cachedFont;
        }

        private struct CardCandidate
        {
            public CharacterData character;
            public CharacterCardCandidateRule rule;
        }

        public void ShowVictoryScreen(EnemyEncounterPool pool, int fallbackGold, Action onExit)
        {
            Canvas canvas = GetCanvas();
            TMP_FontAsset font = GetFontAsset();
            BattleRewardSettings reward = pool != null ? pool.ActiveReward : null;
            bool giveGold = reward == null || reward.giveGold;
            bool giveCard = reward != null && reward.giveCharacterCard;
            int baseGold = reward != null ? reward.goldAmount : fallbackGold;
            float goldMultiplier = 1f;
            if (ResourceManager.Instance != null)
            {
                if (ResourceManager.Instance.HasRelicEffect(RelicEffectType.VictoryGoldBonus))
                {
                    goldMultiplier += ResourceManager.Instance.GetRelicBonus(RelicEffectType.VictoryGoldBonus);
                }
                bool isElite = (pool != null && pool.NodeType == NodeType.Elite) || 
                               (RunManager.Instance != null && RunManager.Instance.CurrentNode != null && RunManager.Instance.CurrentNode.nodeType == NodeType.Elite);
                if (isElite && ResourceManager.Instance.HasRelicEffect(RelicEffectType.EliteGoldBonus))
                {
                    goldMultiplier += ResourceManager.Instance.GetRelicBonus(RelicEffectType.EliteGoldBonus);
                }
                // [아크코인] 유물: 매 전투 종료 보상 골드가 -50%~+150%로 변동
                if (ResourceManager.Instance.HasRelicEffect(RelicEffectType.ArkCoin))
                {
                    float coinVariance = UnityEngine.Random.Range(-0.50f, 1.50f);
                    goldMultiplier += coinVariance;
                }
            }
            // [탐욕의 관] 특수 장비: 전투 보상 골드 +20%
            if (ResourceManager.Instance != null && ResourceManager.Instance.EquipmentLoadouts?.characters != null
                && ResourceManager.Instance.EquipmentLoadouts.characters.Exists(c => c.slots != null && System.Array.Exists(c.slots, e => e != null && e.equipmentID == "GreedCrown")))
                goldMultiplier += 0.2f;
            // [신기루] 시너지: 획득 골드 증가 (골드만)
            var synergyConfig = SynergyBalanceConfig.Instance;
            if (synergyConfig != null)
                goldMultiplier += SynergyBalanceConfig.At(synergyConfig.mirageGoldPercent, TheLastArk.Character.SynergyEffects.Tier(SynergyType.Mirage)) * 0.01f;
            int gold = Mathf.Max(0, Mathf.FloorToInt(baseGold * Mathf.Max(0.1f, goldMultiplier)));

            // [황금의 길] 유물: 보유한 골드의 10%만큼 추가 골드 획득 (보유 골드 500일 때 최대 50G)
            if (ResourceManager.Instance != null && ResourceManager.Instance.HasRelicEffect(RelicEffectType.GoldenPath))
            {
                int currentGold = Mathf.Max(0, ResourceManager.Instance.Gold);
                int goldenBonus = Mathf.RoundToInt(Mathf.Min(currentGold, 500) * 0.10f);
                gold += goldenBonus;
            }

            int cardAmount = reward != null ? reward.cardAmount : 1;
            List<CardCandidate> candidates = giveCard ? GenerateCardCandidates(reward) : new List<CardCandidate>();
            if (candidates.Count == 0) giveCard = false;
            bool goldClaimed = !giveGold;
            bool cardClaimed = !giveCard;

            GameObject overlayObj = CreateOverlay(canvas.transform, "VictoryOverlay", new Color(0.07f, 0.09f, 0.15f, 0.88f));
            GameObject cardObj = CreateCard(overlayObj.transform, "VictoryCard", new Vector2(620, 650), new Color(0.12f, 0.16f, 0.26f, 0.95f), new Color(0.85f, 0.65f, 0.2f, 0.6f));

            var layout = cardObj.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(30, 30, 40, 40);
            layout.spacing = 20;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlHeight = false;
            layout.childControlWidth = true;
            layout.childForceExpandHeight = false;
            layout.childForceExpandWidth = true;

            CreateText(cardObj.transform, "TitleText", font, "BATTLE VICTORY", 32, FontStyles.Bold, TextAlignmentOptions.Center, new Color(0.95f, 0.8f, 0.3f, 1f), new Vector2(420, 60));
            CreateLine(cardObj.transform, new Vector2(300, 2), new Color(0.85f, 0.65f, 0.2f, 0.3f));
            CreateText(cardObj.transform, "RewardHeader", font, "전투 획득 보상", 18, FontStyles.Normal, TextAlignmentOptions.Center, new Color(0.8f, 0.9f, 1f, 0.8f), new Vector2(500, 30));

            Button exitButton = null;
            Action updateExit = () => { if (exitButton != null) exitButton.interactable = true; };

            if (giveGold)
            {
                Button goldButton = null;
                TextMeshProUGUI goldValue = null;
                goldButton = CreateRewardClaimItem(cardObj.transform, "GoldItem", font, "골드", $"+ {gold} G", new Color(0.9f, 0.75f, 0.2f), out goldValue, () =>
                {
                    if (goldClaimed) return;
                    ResourceManager.Instance.AddGold(gold);
                    goldClaimed = true;
                    goldButton.interactable = false;
                    goldValue.text = "수령 완료";
                    updateExit();
                });
            }

            if (giveCard)
            {
                GameObject choices = new GameObject("CardChoices");
                choices.transform.SetParent(cardObj.transform, false);
                RectTransform choicesRect = choices.AddComponent<RectTransform>();
                choicesRect.sizeDelta = new Vector2(500, 150);
                HorizontalLayoutGroup choicesLayout = choices.AddComponent<HorizontalLayoutGroup>();
                choicesLayout.spacing = 10;
                choicesLayout.childAlignment = TextAnchor.MiddleCenter;
                choicesLayout.childControlWidth = false;
                choicesLayout.childControlHeight = false;
                choices.SetActive(false);

                Button cardButton = null;
                TextMeshProUGUI cardValue = null;
                cardButton = CreateRewardClaimItem(cardObj.transform, "CardItem", font, "캐릭터 카드", "클릭해서 선택", new Color(0.4f, 0.75f, 1f), out cardValue,
                    () => { if (!cardClaimed) choices.SetActive(true); });

                foreach (CardCandidate item in candidates)
                {
                    CardCandidate candidate = item;
                    CreateCardChoiceButton(choices.transform, font, candidate, () =>
                    {
                        if (cardClaimed || candidate.character == null) return;
                        ResourceManager.Instance.AddCharacterCard(candidate.character.DataId, cardAmount);
                        cardClaimed = true;
                        choices.SetActive(false);
                        cardButton.interactable = false;
                        cardValue.text = $"{candidate.character.DisplayName} +{cardAmount}장";
                        updateExit();
                    });
                }
            }

            exitButton = CreateExitButton(cardObj.transform, font, "보상 확인 및 이동", new Color(0.18f, 0.44f, 0.35f, 1f), new Color(0.22f, 0.55f, 0.44f, 1f), () =>
            {
                if (giveGold && !goldClaimed)
                {
                    ResourceManager.Instance.AddGold(gold);
                    goldClaimed = true;
                }
                if (giveCard && !cardClaimed && candidates.Count > 0 && candidates[0].character != null)
                {
                    ResourceManager.Instance.AddCharacterCard(candidates[0].character.DataId, cardAmount);
                    cardClaimed = true;
                }
                onExit?.Invoke();
            });
            updateExit();
        }

        private List<CardCandidate> GenerateCardCandidates(BattleRewardSettings reward)
        {
            CharacterData[] loaded = Resources.LoadAll<CharacterData>("Characters");
            List<CharacterData> all = new List<CharacterData>();
            Dictionary<string, CharacterData> byId = new Dictionary<string, CharacterData>();
            foreach (CharacterData character in loaded)
            {
                if (character == null || character.isEnemy || string.IsNullOrWhiteSpace(character.DataId)) continue;
                all.Add(character);
                byId[character.DataId] = character;
            }

            HashSet<SynergyType> ownedFactions = new HashSet<SynergyType>();
            HashSet<string> ownedRegions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, int> ownedCard in ResourceManager.Instance.characterCards)
            {
                if (ownedCard.Value < 1 || !byId.TryGetValue(ownedCard.Key, out CharacterData owned)) continue;
                if (!string.IsNullOrWhiteSpace(owned.regionId)) ownedRegions.Add(owned.regionId.Trim());
                foreach (SynergyType synergy in owned.synergies)
                    if (SynergyDatabase.GetInfo(synergy).isFaction) ownedFactions.Add(synergy);
            }

            List<CardCandidate> result = new List<CardCandidate>();
            HashSet<CharacterData> used = new HashSet<CharacterData>();
            int totalSlots = 3;
            if (ResourceManager.Instance != null && ResourceManager.Instance.HasRelicEffect(RelicEffectType.ExtraCardChoice))
            {
                totalSlots += Mathf.Max(1, Mathf.RoundToInt(ResourceManager.Instance.GetRelicBonus(RelicEffectType.ExtraCardChoice)));
            }

            for (int slot = 0; slot < totalSlots; slot++)
            {
                CharacterCardCandidateRule rule = reward != null ? reward.GetCardRule(slot) : CharacterCardCandidateRule.CompletelyRandom;
                CharacterCardCandidateRule actualRule = rule;
                List<CharacterData> slotCandidates = FilterCandidates(all, used, rule, ownedFactions, ownedRegions);
                if (slotCandidates.Count == 0)
                {
                    actualRule = CharacterCardCandidateRule.CompletelyRandom;
                    slotCandidates = FilterCandidates(all, used, CharacterCardCandidateRule.CompletelyRandom, ownedFactions, ownedRegions);
                }
                if (slotCandidates.Count == 0) break;

                CharacterData selected = slotCandidates[UnityEngine.Random.Range(0, slotCandidates.Count)];
                used.Add(selected);
                result.Add(new CardCandidate { character = selected, rule = actualRule });
            }
            return result;
        }

        private static List<CharacterData> FilterCandidates(List<CharacterData> all, HashSet<CharacterData> used,
            CharacterCardCandidateRule rule, HashSet<SynergyType> ownedFactions, HashSet<string> ownedRegions)
        {
            List<CharacterData> result = new List<CharacterData>();
            foreach (CharacterData character in all)
            {
                if (used.Contains(character)) continue;
                if (rule == CharacterCardCandidateRule.SameRegionAsOwnedCharacters &&
                    !ownedRegions.Contains(character.regionId ?? string.Empty)) continue;
                if (rule == CharacterCardCandidateRule.SameFactionAsOwnedCharacters)
                {
                    bool matches = false;
                    foreach (SynergyType synergy in character.synergies)
                    {
                        if (ownedFactions.Contains(synergy) && SynergyDatabase.GetInfo(synergy).isFaction)
                        {
                            matches = true;
                            break;
                        }
                    }
                    if (!matches) continue;
                }
                result.Add(character);
            }
            return result;
        }

        public void ShowDefeatScreen(Action onExit)
        {
            Canvas canvas = GetCanvas();
            TMP_FontAsset font = GetFontAsset();

            GameObject overlayObj = CreateOverlay(canvas.transform, "DefeatOverlay", new Color(0.08f, 0.04f, 0.04f, 0.94f));
            GameObject cardObj = CreateCard(overlayObj.transform, "DefeatCard", new Vector2(480, 420), new Color(0.18f, 0.10f, 0.10f, 0.96f), new Color(0.7f, 0.15f, 0.15f, 0.5f));

            var layout = cardObj.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(30, 30, 45, 45);
            layout.spacing = 25;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlHeight = false;
            layout.childControlWidth = true;
            layout.childForceExpandHeight = false;
            layout.childForceExpandWidth = true;

            CreateText(cardObj.transform, "TitleText", font, "DEFEAT", 36, FontStyles.Bold, TextAlignmentOptions.Center, new Color(0.85f, 0.2f, 0.2f, 1f), new Vector2(420, 60));
            CreateLine(cardObj.transform, new Vector2(260, 2), new Color(0.85f, 0.2f, 0.2f, 0.3f));
            CreateText(cardObj.transform, "DescText", font, "모든 아군 캐릭터가 쓰러졌습니다.\n전력을 가다듬고 다시 도전해보세요.", 16, FontStyles.Normal, TextAlignmentOptions.Center, new Color(0.85f, 0.85f, 0.85f, 0.8f), new Vector2(400, 50));
            CreateSpacer(cardObj.transform, new Vector2(420, 10));
            CreateExitButton(cardObj.transform, font, "피해를 수습하고 이동", new Color(0.48f, 0.16f, 0.16f, 1f), new Color(0.6f, 0.2f, 0.2f, 1f), onExit);
        }

        /// <summary>최종 보스 승리 후 런 클리어 요약. 버튼은 메인 메뉴로 돌아갑니다.</summary>
        public void ShowRunClearScreen(int floorsCleared, int gold, int memoryEarned, Action onExit)
        {
            Canvas canvas = GetCanvas();
            TMP_FontAsset font = GetFontAsset();

            GameObject overlayObj = CreateOverlay(canvas.transform, "RunClearOverlay", new Color(0.03f, 0.05f, 0.09f, 0.96f));
            GameObject cardObj = CreateCard(overlayObj.transform, "RunClearCard", new Vector2(480, 500), new Color(0.07f, 0.12f, 0.20f, 0.96f), new Color(0.95f, 0.75f, 0.25f, 0.5f));

            var layout = cardObj.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(30, 30, 40, 40);
            layout.spacing = 18;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlHeight = false;
            layout.childControlWidth = true;
            layout.childForceExpandHeight = false;
            layout.childForceExpandWidth = true;

            CreateText(cardObj.transform, "TitleText", font, "런 클리어", 36, FontStyles.Bold, TextAlignmentOptions.Center, new Color(0.98f, 0.82f, 0.35f, 1f), new Vector2(420, 60));
            CreateLine(cardObj.transform, new Vector2(260, 2), new Color(0.98f, 0.82f, 0.35f, 0.3f));
            CreateText(cardObj.transform, "DescText", font, "최종 보스를 쓰러뜨렸습니다.", 16, FontStyles.Normal, TextAlignmentOptions.Center, new Color(0.85f, 0.85f, 0.85f, 0.8f), new Vector2(400, 30));
            CreateRewardItem(cardObj.transform, "FloorItem", font, "도달 층", $"{floorsCleared}층", Color.white);
            CreateRewardItem(cardObj.transform, "GoldItem", font, "보유 골드", $"{gold} G", new Color(1f, 0.84f, 0.3f));
            CreateRewardItem(cardObj.transform, "MemoryItem", font, "획득한 기억", $"+{memoryEarned}", new Color(0.4f, 0.75f, 1f));
            CreateSpacer(cardObj.transform, new Vector2(420, 6));
            CreateExitButton(cardObj.transform, font, "메인 메뉴로", new Color(0.18f, 0.35f, 0.55f, 1f), new Color(0.22f, 0.44f, 0.68f, 1f), onExit);
        }

        private GameObject CreateOverlay(Transform parent, string name, Color color)
        {
            GameObject overlayObj = new GameObject(name);
            overlayObj.transform.SetParent(parent, false);

            RectTransform rect = overlayObj.AddComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;

            Image image = overlayObj.AddComponent<Image>();
            image.sprite = _whiteSprite;
            image.color = color;
            return overlayObj;
        }

        private GameObject CreateCard(Transform parent, string name, Vector2 size, Color cardColor, Color outlineColor)
        {
            GameObject cardObj = new GameObject(name);
            cardObj.transform.SetParent(parent, false);

            RectTransform rect = cardObj.AddComponent<RectTransform>();
            rect.sizeDelta = size;
            rect.anchoredPosition = Vector2.zero;

            Image image = cardObj.AddComponent<Image>();
            image.sprite = _whiteSprite;
            image.color = cardColor;

            GameObject outlineObj = new GameObject("Outline");
            outlineObj.transform.SetParent(cardObj.transform, false);
            RectTransform outlineRect = outlineObj.AddComponent<RectTransform>();
            outlineRect.anchorMin = Vector2.zero;
            outlineRect.anchorMax = Vector2.one;
            outlineRect.sizeDelta = new Vector2(6, 6);
            outlineRect.anchoredPosition = Vector2.zero;

            Image outlineImage = outlineObj.AddComponent<Image>();
            outlineImage.sprite = _whiteSprite;
            outlineImage.color = outlineColor;
            outlineObj.transform.SetAsFirstSibling();

            return cardObj;
        }

        private void CreateText(Transform parent, string name, TMP_FontAsset font, string text, float fontSize, FontStyles fontStyle, TextAlignmentOptions alignment, Color color, Vector2 size)
        {
            GameObject textObj = new GameObject(name);
            textObj.transform.SetParent(parent, false);

            RectTransform rect = textObj.AddComponent<RectTransform>();
            rect.sizeDelta = size;

            TextMeshProUGUI tmp = textObj.AddComponent<TextMeshProUGUI>();
            tmp.font = font;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = fontStyle;
            tmp.alignment = alignment;
            tmp.color = color;
            TMPFontManager.ApplyFont(tmp);
        }

        private void CreateLine(Transform parent, Vector2 size, Color color)
        {
            GameObject lineObj = new GameObject("DecoLine");
            lineObj.transform.SetParent(parent, false);

            RectTransform rect = lineObj.AddComponent<RectTransform>();
            rect.sizeDelta = size;

            Image image = lineObj.AddComponent<Image>();
            image.sprite = _whiteSprite;
            image.color = color;
        }

        private void CreateSpacer(Transform parent, Vector2 size)
        {
            GameObject spacer = new GameObject("Spacer");
            spacer.transform.SetParent(parent, false);
            RectTransform rect = spacer.AddComponent<RectTransform>();
            rect.sizeDelta = size;
        }

        private GameObject CreateRewardItem(Transform parent, string objName, TMP_FontAsset font, string label, string val, Color valColor)
        {
            GameObject container = new GameObject(objName);
            container.transform.SetParent(parent, false);

            RectTransform rectContainer = container.AddComponent<RectTransform>();
            rectContainer.sizeDelta = new Vector2(400, 45);

            Image background = container.AddComponent<Image>();
            background.sprite = _whiteSprite;
            background.color = new Color(1f, 1f, 1f, 0.05f);

            CreateAnchoredText(container.transform, "LabelText", font, label, 16, FontStyles.Normal, TextAlignmentOptions.MidlineLeft, Color.white, new Vector2(0f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, 0.5f), new Vector2(15, 0));
            CreateAnchoredText(container.transform, "ValText", font, val, 18, FontStyles.Bold, TextAlignmentOptions.MidlineRight, valColor, new Vector2(0.5f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-15, 0));

            return container;
        }

        private Button CreateRewardClaimItem(Transform parent, string objName, TMP_FontAsset font, string label,
            string value, Color valueColor, out TextMeshProUGUI valueText, Action onClick)
        {
            GameObject container = CreateRewardItem(parent, objName, font, label, value, valueColor);
            Button button = container.AddComponent<Button>();
            button.onClick.AddListener(() => onClick?.Invoke());
            valueText = container.transform.Find("ValText").GetComponent<TextMeshProUGUI>();
            return button;
        }

        private void CreateCardChoiceButton(Transform parent, TMP_FontAsset font, CardCandidate candidate, Action onClick)
        {
            GameObject buttonObj = new GameObject(candidate.character != null ? candidate.character.DataId : "EmptyCard");
            buttonObj.transform.SetParent(parent, false);
            RectTransform rect = buttonObj.AddComponent<RectTransform>();
            rect.sizeDelta = new Vector2(155, 140);
            Image image = buttonObj.AddComponent<Image>();
            image.sprite = _whiteSprite;
            image.color = new Color(0.15f, 0.28f, 0.42f, 1f);
            Button button = buttonObj.AddComponent<Button>();
            button.onClick.AddListener(() => onClick?.Invoke());

            string rule = candidate.rule == CharacterCardCandidateRule.SameFactionAsOwnedCharacters ? "같은 세력"
                : candidate.rule == CharacterCardCandidateRule.SameRegionAsOwnedCharacters ? "같은 지역"
                : "완전 랜덤";
            string characterName = candidate.character != null ? candidate.character.DisplayName : "후보 없음";
            CreateAnchoredText(buttonObj.transform, "CardText", font, $"{characterName}\n<size=13>{rule}</size>", 18,
                FontStyles.Bold, TextAlignmentOptions.Center, Color.white, Vector2.zero, Vector2.one,
                new Vector2(0.5f, 0.5f), Vector2.zero);
        }

        private Button CreateExitButton(Transform parent, TMP_FontAsset font, string text, Color normalColor, Color hoverColor, Action onExit)
        {
            GameObject buttonObj = new GameObject("ExitButton");
            buttonObj.transform.SetParent(parent, false);

            RectTransform rect = buttonObj.AddComponent<RectTransform>();
            rect.sizeDelta = new Vector2(280, 50);

            Image image = buttonObj.AddComponent<Image>();
            image.sprite = _whiteSprite;
            image.color = normalColor;

            Button button = buttonObj.AddComponent<Button>();
            button.onClick.AddListener(() => onExit?.Invoke());

            UIHoverInteraction hover = buttonObj.AddComponent<UIHoverInteraction>();
            hover.targetImage = image;
            hover.normalColor = normalColor;
            hover.hoverColor = hoverColor;

            CreateAnchoredText(buttonObj.transform, "BtnText", font, text, 18, FontStyles.Bold, TextAlignmentOptions.Center, Color.white, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero);
            return button;
        }

        private void CreateAnchoredText(Transform parent, string name, TMP_FontAsset font, string text, float fontSize, FontStyles fontStyle, TextAlignmentOptions alignment, Color color, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPosition)
        {
            GameObject textObj = new GameObject(name);
            textObj.transform.SetParent(parent, false);

            RectTransform rect = textObj.AddComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = Vector2.zero;

            TextMeshProUGUI tmp = textObj.AddComponent<TextMeshProUGUI>();
            tmp.font = font;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = fontStyle;
            tmp.alignment = alignment;
            tmp.color = color;
            TMPFontManager.ApplyFont(tmp);
        }
    }

    public class UIHoverInteraction : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        public Image targetImage;
        public Color normalColor;
        public Color hoverColor;

        private Vector3 _originalScale = Vector3.one;
        private Vector3 _targetScale = Vector3.one;
        private Color _targetColor;

        private void Start()
        {
            _originalScale = transform.localScale;
            _targetScale = _originalScale;
            _targetColor = normalColor;
            if (targetImage != null) targetImage.color = normalColor;
        }

        private void Update()
        {
            transform.localScale = Vector3.Lerp(transform.localScale, _targetScale, Time.unscaledDeltaTime * 12f);
            if (targetImage != null)
                targetImage.color = Color.Lerp(targetImage.color, _targetColor, Time.unscaledDeltaTime * 12f);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _targetScale = _originalScale * 1.05f;
            _targetColor = hoverColor;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _targetScale = _originalScale;
            _targetColor = normalColor;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            _targetScale = _originalScale * 0.96f;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _targetScale = _originalScale * 1.05f;
        }
    }
}
