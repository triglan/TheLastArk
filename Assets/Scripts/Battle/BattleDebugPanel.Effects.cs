#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using TheLastArk.Skills;

namespace TheLastArk.Battle
{
    public sealed partial class BattleDebugPanel
    {
        private RectTransform galleryContent;
        private CharacterData[] galleryCrew;
        private CharacterData gallerySelection;
        private readonly List<Button> galleryActors = new List<Button>();
        private readonly List<Button> gallerySkills = new List<Button>();
        private TextMeshProUGUI galleryTitle;
        private Button galleryMark;
        private Button galleryCultPassive;
        private Button galleryDeadeye;
        private Button galleryCoil;
        private Button gallerySpellfield;
        private Button galleryTackle;
        private Button galleryExecution;
        private BattleCharacter previewCaster;

        private void BuildGallery()
        {
            galleryContent = Rect("CharacterEffects", panel, 0, 80, 610, 652);
            galleryCrew = Array.FindAll(Resources.LoadAll<CharacterData>("Characters/Player"),
                data => data != null && !data.isEnemy && data.activeSkills?.Length > 0);
            Array.Sort(galleryCrew, (a, b) => string.Compare(a.DisplayName, b.DisplayName, StringComparison.CurrentCulture));
            gallerySelection = manager.playerParty.Find(c => c?.status?.origin != null)?.status.origin;
            if (Array.IndexOf(galleryCrew, gallerySelection) < 0 && galleryCrew.Length > 0) gallerySelection = galleryCrew[0];
            Label(galleryContent, "선원 선택", 18, 0, 574, 28, 20);
            int maxSkills = 0;
            for (int i = 0; i < galleryCrew.Length; i++)
            {
                var data = galleryCrew[i];
                maxSkills = Mathf.Max(maxSkills, data.activeSkills.Length);
                galleryActors.Add(Button("EffectActor" + i, galleryContent, data.DisplayName, 18 + i % 2 * 291,
                    34 + i / 2 * 43, 283, 38, () => { gallerySelection = data; RefreshGallery(); }, false));
            }
            float top = 50 + (galleryCrew.Length + 1) / 2 * 43;
            galleryTitle = Label(galleryContent, "", 18, top, 574, 28, 20);
            galleryMark = Button("PlayHuntMark", galleryContent, "패시브 · 사냥 표식", 391, top - 3, 201, 32, PlayGalleryMark, false);
            galleryCultPassive = Button("PlayCultPassive", galleryContent, "", 391, top - 3, 201, 32, PlayCultPassive, false);
            galleryDeadeye = Button("PlayDeadeye", galleryContent, "재시전 · 필중 사격", 391, top - 3, 201, 32, () => PlayGallerySkill(3, true), false);
            galleryCoil = Button("PlayCoil", galleryContent, "재시전 · 전자기장", 391, top - 3, 201, 32, () => PlayGallerySkill(1, true), false);
            gallerySpellfield = Button("PlaySpellfield", galleryContent, "광역 · 마술의 땅", 391, top - 3, 201, 32, () => PlayGallerySkill(2, true), false);
            galleryTackle = Button("PlayTackleReturn", galleryContent, "태클 재시전", 312, top - 3, 135, 32, () => PlayGallerySkill(2, true), false);
            galleryExecution = Button("PlayFinalExecution", galleryContent, "참수 6타", 457, top - 3, 135, 32, () => PlayGallerySkill(3, true), false);
            for (int i = 0; i < maxSkills; i++)
            {
                int slot = i;
                var button = Button("PlayEffectSkill" + i, galleryContent, "", 18 + i % 2 * 291,
                    top + 35 + i / 2 * 51, 283, 46, () => PlayGallerySkill(slot), false);
                var label = button.GetComponentInChildren<TextMeshProUGUI>();
                label.enableAutoSizing = true;
                label.fontSizeMin = 14;
                label.fontSizeMax = 19;
                gallerySkills.Add(button);
            }
            top += 52 + (maxSkills + 1) / 2 * 51;
            Label(galleryContent, "피격 반응", 18, top, 574, 26, 20);
            Button("PlayPhysicalHit", galleryContent, "체력 피격", 18, top + 33, 186, 40, () => PlayGalleryReaction(false, false), false);
            Button("PlayShieldHit", galleryContent, "보호막 피격", 212, top + 33, 186, 40, () => PlayGalleryReaction(true, false), false);
            Button("PlayMentalHit", galleryContent, "정신력 피격", 406, top + 33, 186, 40, () => PlayGalleryReaction(false, true), false);
            Label(galleryContent, "스킬이나 피격 반응을 누르면 전투 화면에서 재생합니다. F8로 다시 열 수 있어요.", 18, top + 85, 574, 52, 17);
            galleryContent.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, top + 137f);
            galleryContent.gameObject.SetActive(false);
        }

        private void RefreshGallery()
        {
            for (int i = 0; i < galleryCrew.Length; i++)
                galleryActors[i].targetGraphic.color = galleryCrew[i] == gallerySelection ? Accent : ButtonColor;
            galleryTitle.text = gallerySelection == null ? "표시할 선원이 없습니다." : gallerySelection.DisplayName + " · 스킬 재생";
            galleryMark.gameObject.SetActive(gallerySelection?.passiveSkill?.passiveTrait == PassiveTrait.HuntingMark);
            var passive = gallerySelection?.passiveSkill;
            bool cult = passive?.passiveTrait == PassiveTrait.PoisonGarden || passive?.passiveTrait == PassiveTrait.SoulLedger;
            galleryCultPassive.gameObject.SetActive(cult);
            if (cult) SetChoice(galleryCultPassive, "패시브 · " + passive.skillName, false);
            galleryDeadeye.gameObject.SetActive(gallerySelection?.passiveSkill?.passiveTrait == PassiveTrait.MarksmanEye);
            galleryCoil.gameObject.SetActive(gallerySelection?.passiveSkill?.passiveTrait == PassiveTrait.IronCapacitor);
            gallerySpellfield.gameObject.SetActive(gallerySelection?.passiveSkill?.passiveTrait == PassiveTrait.PrimordialMana);
            bool duel = gallerySelection?.passiveSkill?.passiveTrait == PassiveTrait.GrandDuel;
            galleryTackle.gameObject.SetActive(duel);
            galleryExecution.gameObject.SetActive(duel);
            for (int i = 0; i < gallerySkills.Count; i++)
            {
                var skills = gallerySelection?.activeSkills;
                var skill = skills != null && i < skills.Length ? skills[i] : null;
                gallerySkills[i].gameObject.SetActive(skill != null);
                if (skill == null) continue;
                bool land = gallerySelection.passiveSkill?.passiveTrait == PassiveTrait.PrimordialMana && i == 2;
                SetChoice(gallerySkills[i], land ? skill.skillName + " · 보호막" : skill.skillName, false);
                gallerySkills[i].interactable = skill.levels?.Length > 0 && skill.levels[0] != null;
            }
        }

        private static bool VisibleCombatant(BattleCharacter c) => c != null && c.status?.currentHp > 0f
            && c.isActiveAndEnabled && c.view?.displayImage != null;

        private BattleCharacter GalleryCaster()
        {
            if (previewCaster != null)
            {
                previewCaster.gameObject.SetActive(false);
                Destroy(previewCaster.gameObject);
                previewCaster = null;
            }
            if (gallerySelection == null) return null;
            var member = manager.playerParty.Find(c => VisibleCombatant(c) && c.status.origin == gallerySelection);
            if (member != null) return member;

            var anchor = manager.playerParty.Find(VisibleCombatant) ?? manager.enemyParty.Find(VisibleCombatant);
            var canvas = anchor?.view.displayImage.canvas?.rootCanvas;
            if (canvas == null) { Tell("선원을 표시할 전투 슬롯이 없습니다."); return null; }
            var root = (RectTransform)canvas.transform;
            var rect = Rect("Preview " + gallerySelection.DisplayName, root, 0, 0, 1, 1);
            rect.anchorMin = rect.anchorMax = new Vector2(.31f, .56f);
            rect.pivot = Vector2.one * .5f;
            rect.sizeDelta = Vector2.one * (root.rect.height * .21f);
            var art = Rect("Standing Illust", rect, 0, 0, rect.rect.width, rect.rect.height);
            var portrait = art.gameObject.AddComponent<Image>();
            portrait.sprite = gallerySelection.PortraitSprite;
            portrait.preserveAspect = true;
            portrait.raycastTarget = false;
            var actor = rect.gameObject.AddComponent<BattleCharacter>();
            actor.view = rect.gameObject.AddComponent<CharacterView>();
            // Drafting a temporary status must not change the next combat dice roll.
            var randomState = UnityEngine.Random.state;
            try { actor.status = new CharacterStatus(gallerySelection); }
            finally { UnityEngine.Random.state = randomState; }
            previewCaster = actor;
            return actor;
        }

        private void PlayCultPassive()
        {
            bool garden = gallerySelection.passiveSkill.passiveTrait == PassiveTrait.PoisonGarden;
            var target = garden ? GalleryCaster() : manager.enemyParty.Find(VisibleCombatant);
            if (!target) { Tell("효과를 표시할 대상이 없습니다."); return; }
            BattleEffectLayer.Show(garden ? CombatStamp.PoisonGarden : CombatStamp.SoulLedger, target, Color.white, false);
            FinishGalleryPreview(1f);
        }

        private void PlayGalleryMark()
        {
            var enemy = manager.enemyParty.Find(c => VisibleCombatant(c) && c == SelectedEnemy?.BattleCharacterComponent)
                ?? manager.enemyParty.Find(VisibleCombatant);
            if (!enemy) { Tell("사냥 표식을 표시할 적이 없습니다."); return; }
            BattleEffectLayer.Show(CombatStamp.HuntTarget, enemy, Color.white, false);
            FinishGalleryPreview(1f);
        }

        private void PlayGallerySkill(int index, bool repeatStage = false)
        {
            var actor = GalleryCaster();
            if (actor == null) return;
            var skill = gallerySelection.activeSkills[index];
            var level = manager.DebugSkillLevel(actor, index, 0, repeatStage);
            if (level == null) return;
            if (skill.levels[0].special == SkillSpecial.MagicLand)
                level = PrimordialManaRules.ResolveAtMana(skill.levels[0], repeatStage ? PrimordialManaRules.LandThreshold : 0);
            if (repeatStage && level.special == SkillSpecial.Execution)
                level = SkillStageRules.Resolve(skill.levels[0], GladiatorRules.DrainRecast);
            var allies = manager.playerParty.FindAll(VisibleCombatant);
            if (!allies.Contains(actor)) allies.Add(actor);
            var enemies = manager.enemyParty.FindAll(VisibleCombatant);
            BattleCharacter primary;
            switch (level.targetType)
            {
                case TargetType.Self: primary = actor; break;
                case TargetType.Friendly:
                case TargetType.AllFriendly:
                case TargetType.FriendlyLeft:
                case TargetType.FriendlyRight:
                case TargetType.FriendlyAdjacent:
                    primary = allies.Find(c => c != actor) ?? (level.excludeSelf ? null : actor);
                    break;
                default: primary = enemies.Find(c => c == SelectedEnemy?.BattleCharacterComponent) ?? enemies.Find(VisibleCombatant); break;
            }
            if (primary == null)
            {
                if (previewCaster != null) Destroy(previewCaster.gameObject);
                Tell("재생할 대상이 없습니다. 적 대상 스킬은 적 관리에서 몬스터를 소환하세요.");
                return;
            }
            var targets = TargetResolver.Resolve(primary, level.targetType, allies, enemies, actor, true);
            if (targets.Count == 0) targets.Add(primary);
            BattleManager.DebugPreviewVisuals(actor, skill, level, targets, allies, repeatStage: repeatStage);
            float duration = Mathf.Max(1.5f, level.visualEffect?.lifetime ?? 0f);
            if (level.effects != null)
                foreach (var e in level.effects) duration = Mathf.Max(duration, e?.visualEffect?.lifetime ?? 0f);
            FinishGalleryPreview(duration);
        }

        private void PlayGalleryReaction(bool shield, bool mental)
        {
            var actor = GalleryCaster();
            if (actor == null) return;
            CrewCombatEffects.OnHit(actor, shield, mental);
            FinishGalleryPreview(1.5f);
        }

        private void FinishGalleryPreview(float duration)
        {
            if (previewCaster != null) Destroy(previewCaster.gameObject, duration);
            panel.gameObject.SetActive(false);
        }
    }
}
#endif
