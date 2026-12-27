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
            _targetCanvas.sortingOrder = 3100;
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

        private bool victoryPresented;

        public void ShowVictoryScreen(EnemyEncounterPool pool, int fallbackGold, Action onExit)
        {
            if (victoryPresented) return;
            victoryPresented = true;
            SfxPlayer.Play(SfxPlayer.BattleVictory);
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
            var candidates = giveCard ? GenerateCardCandidates(reward) : new List<CharacterData>();
            var battle = GetComponent<BattleManager>() ?? BattleManager.Active;
            var view = new BattleResultView(GetCanvas(), true, battle);
            int earned = giveGold ? gold : 0;
            int credited = battle != null ? battle.EnemyGoldEarned : 0;
            if (giveGold) ResourceManager.Instance.AddGold(earned);
            if (earned + credited > 0) view.ShowGold(earned, credited);

            bool leaving = false;
            bool claimed = false;
            if (candidates.Count > 0)
            {
                view.CrewReward(candidates, cardAmount, earned + credited > 0, selected =>
                {
                    if (claimed || leaving) return;
                    claimed = true;
                    SfxPlayer.Play(SfxPlayer.RewardGain);
                    ResourceManager.Instance.AddCharacterCard(selected.DataId, cardAmount);
                });
            }
            else if (earned + credited == 0) view.NoRewards();

            view.Exit.onClick.AddListener(() =>
            {
                if (leaving || !view.Exit.gameObject.activeInHierarchy) return;
                leaving = true;
                view.Exit.interactable = false;
                onExit?.Invoke();
            });
        }

        private List<CharacterData> GenerateCardCandidates(BattleRewardSettings reward)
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

            List<CharacterData> result = new List<CharacterData>();
            HashSet<CharacterData> used = new HashSet<CharacterData>();
            int totalSlots = 3;
            if (ResourceManager.Instance != null && ResourceManager.Instance.HasRelicEffect(RelicEffectType.ExtraCardChoice))
            {
                totalSlots += Mathf.Max(1, Mathf.RoundToInt(ResourceManager.Instance.GetRelicBonus(RelicEffectType.ExtraCardChoice)));
            }

            for (int slot = 0; slot < totalSlots; slot++)
            {
                CharacterCardCandidateRule rule = reward != null ? reward.GetCardRule(slot) : CharacterCardCandidateRule.CompletelyRandom;
                List<CharacterData> slotCandidates = FilterCandidates(all, used, rule, ownedFactions, ownedRegions);
                if (slotCandidates.Count == 0)
                {
                    slotCandidates = FilterCandidates(all, used, CharacterCardCandidateRule.CompletelyRandom, ownedFactions, ownedRegions);
                }
                if (slotCandidates.Count == 0) break;

                CharacterData selected = slotCandidates[UnityEngine.Random.Range(0, slotCandidates.Count)];
                used.Add(selected);
                result.Add(selected);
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
            SfxPlayer.Play(SfxPlayer.BattleDefeat);
            BattleManager battle = GetComponent<BattleManager>() ?? BattleManager.Active;
            var view = new BattleResultView(GetCanvas(), false, battle);
            if (battle != null && battle.EnemyGoldEarned > 0) view.ShowGold(0, battle.EnemyGoldEarned);
            else view.NoRewards();
            view.PartyStatus(battle);
            view.ExitLabel.text = "지도로 돌아가기";
            view.Exit.onClick.AddListener(() =>
            {
                if (!view.Exit.interactable) return;
                view.Exit.interactable = false;
                onExit?.Invoke();
            });
        }

        /// <summary>최종 보스 승리 후 엔딩: 도착 컷 → 항해 기록 → 기억 정산. 버튼은 메인 메뉴로 돌아갑니다.</summary>
        public void ShowRunClearScreen(RunClearSummary summary, Action onExit)
        {
            Canvas canvas = GetCanvas();
            // The victory card stays on this canvas after its exit button; hide it under the ending.
            foreach (Transform previous in canvas.transform) previous.gameObject.SetActive(false);
            new RunClearView(this, canvas, summary, onExit);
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
