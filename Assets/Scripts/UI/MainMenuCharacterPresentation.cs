using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace TheLastArk.UI
{
    // Shared by the saved scene preview and the runtime character selection flow.
    public partial class MainMenuUI
    {
        [Header("Character selection icons")]
        [SerializeField] private Sprite[] crewStatIcons = new Sprite[6];
        [SerializeField] private Sprite crewCostCircle;
        private static readonly Color CrewInk = new Color(.025f, .045f, .065f, .91f);
        private static readonly Color CrewWhite = new Color(.96f, .98f, 1f, 1f);
        private static readonly Color CrewMuted = new Color(.72f, .80f, .85f, 1f);
        private static readonly Color CrewGold = new Color(.91f, .75f, .43f, 1f);
        private static readonly Color CrewCyan = new Color(.49f, .77f, .81f, 1f);
        private Coroutine crewDetailReveal;

        private static void CrewRect(Transform target, float x0, float y0, float x1, float y1)
        {
            if (target == null) return;
            var rect = target as RectTransform;
            if (rect == null) return;
            rect.anchorMin = new Vector2(x0, y0);
            rect.anchorMax = new Vector2(x1, y1);
            rect.pivot = new Vector2(.5f, .5f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            rect.localScale = Vector3.one;
        }

        private static GameObject CrewChild(Transform parent, string name)
        {
            var found = parent.Find(name);
            if (found != null) return found.gameObject;
            var result = new GameObject(name, typeof(RectTransform));
            result.transform.SetParent(parent, false);
            result.layer = parent.gameObject.layer;
            return result;
        }

        private static UnityEngine.UI.Image CrewPanel(Transform parent, string name, Color color,
            float x0, float y0, float x1, float y1)
        {
            var go = CrewChild(parent, name);
            CrewRect(go.transform, x0, y0, x1, y1);
            var image = go.GetComponent<UnityEngine.UI.Image>();
            if (image == null) image = go.AddComponent<UnityEngine.UI.Image>();
            image.sprite = null;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private TextMeshProUGUI CrewLabel(Transform parent, string name, string text, float size,
            Color color, float x0, float y0, float x1, float y1,
            TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft)
        {
            var go = CrewChild(parent, name);
            CrewRect(go.transform, x0, y0, x1, y1);
            var label = go.GetComponent<TextMeshProUGUI>();
            if (label == null) label = go.AddComponent<TextMeshProUGUI>();
            if (mainFont != null) label.font = mainFont;
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.fontStyle = FontStyles.Normal;
            label.alignment = alignment;
            label.enableWordWrapping = false;
            label.enableAutoSizing = true;
            label.fontSizeMin = size * .78f;
            label.fontSizeMax = size;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.raycastTarget = false;
            return label;
        }

        private static void CrewSurface(Transform target, Color color)
        {
            if (target == null) return;
            var image = target.GetComponent<UnityEngine.UI.Image>();
            if (image != null) { image.sprite = null; image.color = color; image.raycastTarget = false; }
            var outline = target.GetComponent<UnityEngine.UI.Outline>();
            if (outline != null) outline.enabled = false;
        }

        [ContextMenu("Style Character Selection")]
        public void ApplyCharacterSelectionPresentation()
        {
            if (characterSelectionPanel == null || characterListContainer == null) return;
            Transform root = characterSelectionPanel.transform;
            Transform roster = root.Find("CharacterGridPanel");
            Transform detail = root.Find("CharacterDetailPanel");
            if (roster == null || detail == null) return;

            var shade = root.Find("CrewContentShade");
            if (shade != null) shade.gameObject.SetActive(false);
            StyleCrewTrain(root);

            CrewRect(roster, .62f, .13f, .96f, .765f);
            CrewSurface(roster, CrewInk);
            CrewPanel(roster, "HeaderRule", new Color(.5f,.65f,.72f,.32f), .045f,.912f,.955f,.915f);
            CrewLabel(roster, "GridHeader", "승무원 선택", 25, CrewWhite, .045f,.917f,.58f,.995f).fontStyle = FontStyles.Bold;
            CrewLabel(roster, "RosterCaption", "리더 1명 선택", 16, CrewMuted, .58f,.917f,.955f,.995f,TextAlignmentOptions.MidlineRight);
            var portraitGrid = ConfigureCrewRoster(roster);

            var crew = new List<CharacterData>();
            foreach (var data in Resources.LoadAll<CharacterData>("Characters"))
                if (data != null && !data.isEnemy && characterListContainer.Find("Card_" + data.DataId) != null) crew.Add(data);
            for (int i = 0; i < crew.Count; i++)
            {
                var data = crew[i];
                var card = characterListContainer.Find("Card_" + data.DataId);
                StyleCrewCard(card, data, data == selectedCharacterData);
            }
            if (selectedCharacterData != null)
                portraitGrid.EnsureVisible(characterListContainer.Find("Card_" + selectedCharacterData.DataId) as RectTransform);

            // Float above the illustration, clear of both the roster and the footer.
            detail.gameObject.SetActive(selectedCharacterData != null);
            CrewRect(detail, .04f,.13f,.605f,.292f);
            CrewSurface(detail, Color.clear);
            var dossier = CrewPanel(detail, "DossierSurface", new Color(.018f,.041f,.064f,.84f), 0,0,1,1);
            dossier.transform.SetAsFirstSibling();
            CrewPanel(detail, "SectionRule", new Color(.68f,.84f,.89f,.30f), .479f,.12f,.4805f,.88f);
            foreach (string name in new[] { "DetailPortrait", "HeroPlaceholder", "HeroCaption", "HeroRule", "HeroName" })
            { var old = detail.Find(name); if (old != null) old.gameObject.SetActive(false); }
            if (detailPortraitImageComponent != null) detailPortraitImageComponent.gameObject.SetActive(false);

            var info = detail.Find("InfoContainer");
            CrewRect(info, .023f,.16f,.457f,.86f);
            foreach (string oldName in new[] { "DossierCaption", "InfoRule", "StatsHeading" })
            { var old = info.Find(oldName); if (old != null) old.gameObject.SetActive(false); }
            if (detailStatsTextComponent != null) detailStatsTextComponent.gameObject.SetActive(false);
            StyleCrewIdentity(detail, info);
            StyleCrewStats(info);
            StyleCrewSkills(detail);
            StyleCrewActions(root);
            CommonMenuSkin.Frame(roster);
            CommonMenuSkin.Frame(detail);
            if (Application.isPlaying && isActiveAndEnabled && detail.gameObject.activeInHierarchy)
            {
                if (crewDetailReveal != null) StopCoroutine(crewDetailReveal);
                crewDetailReveal = StartCoroutine(RevealCrewDetail((RectTransform)detail));
            }
            StyleCrewBackground(root);
            if (!Application.isPlaying) ApplyTrainCustomizationState(false);
            RefreshArkFeatureVisibility();
        }

        private System.Collections.IEnumerator RevealCrewDetail(RectTransform detail)
        {
            if (!detail.TryGetComponent<CanvasGroup>(out var group)) group = detail.gameObject.AddComponent<CanvasGroup>();
            Vector2 target = detail.anchoredPosition;
            const float duration = .16f;
            for (float elapsed = 0; elapsed < duration; elapsed += Time.unscaledDeltaTime)
            {
                float t = 1 - elapsed / duration;
                group.alpha = 1 - t * t;
                detail.anchoredPosition = target + Vector2.down * (14 * t * t);
                yield return null;
            }
            detail.anchoredPosition = target;
            group.alpha = 1;
            crewDetailReveal = null;
        }

        private CrewPortraitGridLayout ConfigureCrewRoster(Transform roster)
        {
            foreach (var name in new[] { "PreviousCrew", "NextCrew", "RosterIndex" })
            {
                var old = roster.Find(name);
                if (old != null) old.gameObject.SetActive(false);
            }
            var viewport = CrewChild(roster, "RosterViewport").GetComponent<RectTransform>();
            CrewRect(viewport, .045f,.035f,.955f,.89f);
            if (viewport.GetComponent<UnityEngine.UI.RectMask2D>() == null) viewport.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            var hit = viewport.GetComponent<UnityEngine.UI.Image>();
            if (hit == null) hit = viewport.gameObject.AddComponent<UnityEngine.UI.Image>();
            hit.color = Color.clear; hit.raycastTarget = true;
            if (characterListContainer.parent != viewport) characterListContainer.SetParent(viewport, false);
            var scroll = viewport.GetComponent<UnityEngine.UI.ScrollRect>();
            if (scroll == null) scroll = viewport.gameObject.AddComponent<UnityEngine.UI.ScrollRect>();
            if (scroll.verticalScrollbar == null)
            {
                var track = CrewPanel(roster, "RosterScrollTrack", Color.clear, .957f,.035f,.992f,.89f);
                track.raycastTarget = true;
                CrewPanel(track.transform, "Rail", new Color(.4f,.56f,.63f,.30f), .36f,0,.64f,1);
                var handle = CrewChild(track.transform, "Handle");
                CrewRect(handle.transform, 0,0,1,1);
                var thumb = CrewPanel(handle.transform, "Thumb", CrewCyan, .30f,0,.70f,1);
                if (!track.TryGetComponent<UnityEngine.UI.Scrollbar>(out var bar))
                    bar = track.gameObject.AddComponent<UnityEngine.UI.Scrollbar>();
                bar.direction = UnityEngine.UI.Scrollbar.Direction.BottomToTop;
                bar.handleRect = (RectTransform)handle.transform;
                bar.targetGraphic = thumb;
                scroll.verticalScrollbar = bar;
                scroll.verticalScrollbarVisibility = UnityEngine.UI.ScrollRect.ScrollbarVisibility.AutoHide;
            }
            var grid = characterListContainer.GetComponent<UnityEngine.UI.GridLayoutGroup>();
            if (grid != null) grid.enabled = true;
            var fitter = characterListContainer.GetComponent<UnityEngine.UI.ContentSizeFitter>();
            if (fitter != null) fitter.enabled = false;
            var portraitGrid = characterListContainer.GetComponent<CrewPortraitGridLayout>();
            if (portraitGrid == null) portraitGrid = characterListContainer.gameObject.AddComponent<CrewPortraitGridLayout>();
            portraitGrid.Configure(viewport, scroll);
            return portraitGrid;
        }

        private void StyleCrewBackground(Transform root)
        {
            var layer = root.Find("CharacterBackgroundLayer");
            if (layer == null) return;
            // Reserve real space for the train and footer instead of drawing them over a face.
            CrewRect(layer, 0,.10f,.65f,.795f);
            if (layer.GetComponent<UnityEngine.UI.RectMask2D>() == null)
                layer.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            layer.GetComponent<UnityEngine.UI.RectMask2D>().softness = new Vector2Int(120,50);
            var backdropObject = CrewChild(root, "CrewBlurredBackdrop");
            CrewRect(backdropObject.transform, 0,0,1,1);
            backdropObject.transform.SetAsFirstSibling();
            var backdrop = backdropObject.GetComponent<CrewSelectionBackdrop>();
            if (backdrop == null) backdrop = backdropObject.AddComponent<CrewSelectionBackdrop>();
            backdrop.SetIllustration(characterBackgroundImageComponent != null ? characterBackgroundImageComponent.sprite : null);
            var vignette = layer.Find("VignetteOverlay")?.GetComponent<UnityEngine.UI.Image>();
            if (vignette != null) { vignette.color = new Color(.025f,.04f,.06f,.14f); vignette.raycastTarget = false; }
            if (characterAliveEffect != null)
            {
                // Keep the illustration alive without pushing a high-placed face beyond the frame.
                characterAliveEffect.parallaxStrength = new Vector2(16,6);
                characterAliveEffect.floatAmplitude = 2;
                characterAliveEffect.swayAmplitude = 3;
                characterAliveEffect.breatheScaleAmount = .006f;
                characterAliveEffect.tiltAngle = .08f;
                CrewIllustrationCatalog.Resolve(selectedCharacterData, out var focus, out float zoom);
                characterAliveEffect.SetFraming(focus, zoom);
            }
        }

        private void StyleCrewTrain(Transform root)
        {
            var header = root.Find("TrainCustomizationHeader");
            if (header == null) return;
            header.gameObject.SetActive(true);
            CrewRect(header,.04f,.785f,.96f,.985f);
            CrewSurface(header,CrewInk);
            var title = header.Find("TitleText")?.GetComponent<TextMeshProUGUI>();
            CrewRect(title != null ? title.transform : null,.015f,.82f,.60f,.98f);
            if (title != null) { title.text = "방주 기차"; title.fontSize = 22; title.color = CrewWhite; }
            var hint = header.Find("TrainHint");
            CrewRect(hint,.61f,.82f,.985f,.98f);
            CrewRect(header.Find("TrackLine"),.015f,.035f,.985f,.045f);
            var train = header.Find("TrainImage");
            CrewRect(train,.015f,.02f,.985f,.82f);
            if (train != null) foreach (Transform slot in train)
            {
                var trainArt = slot.GetComponent<UnityEngine.UI.Image>();
                if (trainArt != null) trainArt.preserveAspect = true;
                if (!slot.name.StartsWith("CarSlot_")) continue;
                var name = slot.Find("Text")?.GetComponent<TextMeshProUGUI>();
                var status = slot.Find("CarStatus")?.GetComponent<TextMeshProUGUI>();
                if (name != null)
                {
                    CrewRect(name.transform,.025f,.25f,.975f,.47f);
                    name.fontSize = 20; name.enableAutoSizing = true; name.fontSizeMin = 15; name.fontSizeMax = 20;
                }
                if (status != null)
                {
                    CrewRect(status.transform,.025f,.08f,.975f,.24f);
                    status.fontSize = 15; status.enableAutoSizing = true; status.fontSizeMin = 12; status.fontSizeMax = 15;
                }
            }
        }

        public void ApplyTrainCustomizationState(bool unlocked)
        {
            if (characterSelectionPanel == null) return;
            var header = characterSelectionPanel.transform.Find("TrainCustomizationHeader");
            if (header == null) return;
            header.gameObject.SetActive(true);
            var hint = header.Find("TrainHint")?.GetComponent<TextMeshProUGUI>();
            if (hint != null)
            {
                hint.text = unlocked ? "각 칸을 선택하여 커스텀" : "기차 커스텀 · 방주에서 해금";
                hint.fontSize = 16; hint.color = unlocked ? CrewCyan : CrewMuted;
            }
            var train = header.Find("TrainImage");
            if (train == null) return;
            Sprite lockSprite = Resources.Load<Sprite>("Icons/lock");
            foreach (Transform slot in train)
            {
                // Only existing customizable slots are locked; the locomotive keeps its original art/color.
                if (!slot.name.StartsWith("CarSlot_") || slot.GetComponent<UnityEngine.UI.Button>() == null) continue;
                var state = slot.GetComponent<CrewTrainSlotLock>();
                if (state == null) state = slot.gameObject.AddComponent<CrewTrainSlotLock>();
                state.Apply(unlocked, lockSprite);
                var hover = slot.GetComponent<UIHoverTrigger>();
                if (hover == null) hover = slot.gameObject.AddComponent<UIHoverTrigger>();
                hover.title = "기차 커스텀"; hover.category = unlocked ? "해금 완료" : "잠김";
                hover.description = unlocked ? "이 칸을 선택해 커스텀합니다." : "방주에서 기차 커스텀을 해금하면 사용할 수 있습니다.";
                hover.onHoverEnter = ShowHoverTooltip; hover.onHoverExit = HideHoverTooltip;
            }
        }

        private void StyleCrewCard(Transform card, CharacterData data, bool selected)
        {
            var layout = card.GetComponent<UnityEngine.UI.VerticalLayoutGroup>();
            if (layout != null) layout.enabled = false;
            var image = card.GetComponent<UnityEngine.UI.Image>();
            CommonMenuSkin.Sliced(image, CommonMenuSkin.Slot);
            image.raycastTarget = true;
            var edge = card.GetComponent<UnityEngine.UI.Outline>();
            if (edge != null) edge.enabled = false;
            var button = card.GetComponent<UnityEngine.UI.Button>();
            if (button != null)
            {
                button.targetGraphic = image;
                var colors = button.colors;
                colors.normalColor = Color.white;
                colors.highlightedColor = new Color(1.3f,1.3f,1.3f,1);
                colors.pressedColor = new Color(.8f,.85f,.9f,1);
                colors.selectedColor = Color.white;
                colors.fadeDuration = .12f;
                button.colors = colors;
            }
            var portrait = card.Find("Portrait");
            CrewRect(portrait,0,.31f,1,1);
            var portraitImage = portrait.GetComponent<UnityEngine.UI.Image>();
            portraitImage.rectTransform.offsetMin = new Vector2(5, 0);
            portraitImage.rectTransform.offsetMax = new Vector2(-5, -5);
            portraitImage.sprite = data.PortraitSprite;
            portraitImage.color = portraitImage.sprite != null ? Color.white : Color.clear;
            portraitImage.preserveAspect = true;
            var missing = CrewLabel(card,"PortraitPlaceholder","준비 중",18,CrewMuted,.08f,.25f,.92f,.9f,TextAlignmentOptions.Center);
            missing.enableWordWrapping = true;
            missing.gameObject.SetActive(portraitImage.sprite == null);
            var shade = CrewPanel(card,"NameShade",new Color(.015f,.025f,.04f,.94f),0,0,1,.31f).rectTransform;
            shade.offsetMin = new Vector2(4, 3);
            shade.offsetMax = new Vector2(-4, 1);
            shade.SetAsLastSibling();
            var name=CrewLabel(card,"NameText",data.DisplayName,17,selected?CrewGold:CrewWhite,.06f,.145f,.94f,.305f,TextAlignmentOptions.Center);
            name.transform.SetAsLastSibling();
            name.enableWordWrapping = false;
            name.fontSizeMin=11;
            var role = CrewLabel(card,"RoleText",data.JobDisplayName,13,CrewMuted,.06f,.035f,.94f,.155f,TextAlignmentOptions.Center);
            role.transform.SetAsLastSibling();
            foreach (var oldName in new[] { "SelectionBar", "SelectedMarker", "SelectedMarkerBg", "CrewNumber" })
            {
                var old = card.Find(oldName);
                if (old != null) old.gameObject.SetActive(false);
            }
            CommonMenuSkin.Selected(card, selected);
        }

        private void StyleCrewIdentity(Transform detail, Transform info)
        {
            var syn = detail.Find("SynergiesPanel");
            if (syn == null || detailSynergiesContainer == null) return;
            foreach (string oldName in new[] { "SynergiesHeader", "SectionLabel" })
            { var old = syn.Find(oldName); if (old != null) old.gameObject.SetActive(false); }
            int count = selectedCharacterData != null && selectedCharacterData.synergies != null ? selectedCharacterData.synergies.Count : 0;
            float infoWidth = Mathf.Max(1, ((RectTransform)info).rect.width);
            const float gap = 7;
            float side = Mathf.Min(46, infoWidth * .102f, ((RectTransform)info).rect.height * .44f);
            float badgeWidth = count * side + Mathf.Max(0,count-1)*gap;
            var infoRect = (RectTransform)info;
            float right = infoRect.anchorMax.x;
            CrewRect(syn, right - (right - infoRect.anchorMin.x) * badgeWidth / infoWidth, .51f, right, .86f);
            CrewRect(detailSynergiesContainer,0,0,1,1);
            var layout = detailSynergiesContainer.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            if (layout != null) { layout.spacing=gap; layout.childAlignment=TextAnchor.MiddleRight; }

            foreach (Transform badge in detailSynergiesContainer)
            {
                if (!badge.gameObject.activeSelf) continue;
                ((RectTransform)badge).sizeDelta=Vector2.one*side;
                var element=badge.GetComponent<UnityEngine.UI.LayoutElement>();
                if(element!=null){element.minWidth=element.preferredWidth=side;element.minHeight=element.preferredHeight=side;}
                var bg=badge.GetComponent<UnityEngine.UI.Image>();
                if (bg != null) bg.color = ManagementTheme.Background;
                var edge = badge.GetComponent<UnityEngine.UI.Outline>() ?? badge.gameObject.AddComponent<UnityEngine.UI.Outline>();
                edge.enabled = true; edge.effectColor = ManagementTheme.Line; edge.effectDistance = new Vector2(1,-1);
                var oldText=badge.Find("Text");if(oldText!=null)oldText.gameObject.SetActive(false);
                TheLastArk.Data.SynergyType type;
                if(!System.Enum.TryParse(badge.name.Substring("Synergy_".Length),out type))continue;
                var iconObject=CrewChild(badge,"SynergyIcon");CrewRect(iconObject.transform,0,0,1,1);
                if(iconObject.GetComponent<CanvasRenderer>()==null)iconObject.AddComponent<CanvasRenderer>();
                var sprite=TheLastArk.Character.SynergyDatabase.GetIcon(type);
                var glyph=iconObject.GetComponent<CrewSynergyGlyph>();
                var oldImage=iconObject.GetComponent<UnityEngine.UI.Image>();if(oldImage!=null)oldImage.enabled=false;
                var artwork=CrewChild(iconObject.transform,"Artwork");CrewRect(artwork.transform,0,0,1,1);
                var image=artwork.GetComponent<UnityEngine.UI.Image>();
                if(sprite!=null)
                {
                    if(glyph!=null)glyph.enabled=false;
                    if(image==null)image=artwork.AddComponent<UnityEngine.UI.Image>();
                    image.sprite=sprite;image.preserveAspect=true;image.raycastTarget=false;image.enabled=true;
                }
                else
                {
                    if(image!=null)image.enabled=false;
                    if(glyph==null)glyph=iconObject.AddComponent<CrewSynergyGlyph>();
                    glyph.enabled=true;glyph.color=CrewCyan;glyph.raycastTarget=false;glyph.SetSynergy(type);
                }
            }
            float available=infoWidth-badgeWidth-16;
            float jobWidth=Mathf.Min(90,available*.31f);
            if(detailJobTextComponent!=null)
            {
                detailJobTextComponent.text=selectedCharacterData!=null?selectedCharacterData.JobDisplayName:"";
                detailJobTextComponent.fontSize=17;detailJobTextComponent.enableAutoSizing=true;
                detailJobTextComponent.fontSizeMin=12;detailJobTextComponent.fontSizeMax=17;
                detailJobTextComponent.color=CrewMuted;
                detailJobTextComponent.enableWordWrapping=false;detailJobTextComponent.alignment=TextAlignmentOptions.MidlineLeft;
            }
            float nameWidth=available-jobWidth-10;
            if(detailNameTextComponent!=null)
            {
                detailNameTextComponent.fontSize=28;detailNameTextComponent.enableAutoSizing=false;
                nameWidth=Mathf.Min(nameWidth,detailNameTextComponent.GetPreferredValues(detailNameTextComponent.text).x+4);
                detailNameTextComponent.enableAutoSizing=true;detailNameTextComponent.fontSizeMin=16;detailNameTextComponent.fontSizeMax=28;
                detailNameTextComponent.enableWordWrapping=false;detailNameTextComponent.color=CrewWhite;
                detailNameTextComponent.alignment=TextAlignmentOptions.MidlineLeft;
                CrewRect(detailNameTextComponent.transform,0,.50f,nameWidth/infoWidth,1);
            }
            if(detailJobTextComponent!=null)CrewRect(detailJobTextComponent.transform,(nameWidth+10)/infoWidth,.50f,available/infoWidth,1);
        }

        private void StyleCrewStats(Transform info)
        {
            if (selectedCharacterData == null) return;
            var d = selectedCharacterData;
            float[] values = { d.maxHp,d.maxMental,d.baseAttack,d.spellPower,d.armor,d.magicResist };
            for (int i=0;i<6;i++)
            {
                float x=i/6f;
                var tile=CrewPanel(info,"Stat"+i,new Color(.075f,.12f,.16f,.55f),x,0,x+1f/6f-.008f,.38f);
                var oldLabel=tile.transform.Find("Label"); if(oldLabel!=null)oldLabel.gameObject.SetActive(false);
                // Source icons have transparent padding; a generous image box keeps the glyph legible.
                var icon=CrewPanel(tile.transform,"Icon",Color.white,.00f,-.27f,.56f,1.27f);
                icon.sprite=crewStatIcons!=null && i<crewStatIcons.Length?crewStatIcons[i]:null;
                icon.preserveAspect=true;
                if(icon.sprite==null) icon.color=Color.clear;
                CrewLabel(tile.transform,"Value",values[i].ToString("0.##"),24,CrewWhite,.52f,.05f,.9f,.95f,TextAlignmentOptions.MidlineRight);
                tile.raycastTarget=true;
                var hover=tile.GetComponent<UIHoverTrigger>(); if(hover==null)hover=tile.gameObject.AddComponent<UIHoverTrigger>();
                hover.title = CrewStatIcons.NameOf((CrewStat)i) + "  " + values[i].ToString("0.##");
                hover.description = CrewStatIcons.Description((CrewStat)i);
                hover.onHoverEnter=ShowHoverTooltip;hover.onHoverExit=HideHoverTooltip;
            }
        }

        private void StyleCrewSkills(Transform detail)
        {
            if (detailSkillsContainer == null) return;
            CrewLabel(detail,"PassiveHeading","패시브",15,CrewGold,.5f,.79f,.59f,.96f,TextAlignmentOptions.Center);
            CrewLabel(detail,"SkillsHeading","전투 스킬",15,CrewMuted,.61f,.79f,.98f,.96f);
            var skillsHint=detail.Find("SkillsHint"); if(skillsHint!=null)skillsHint.gameObject.SetActive(false);
            CrewRect(detailSkillsContainer,.5f,.22f,.98f,.76f);
            var passive=detailSkillsContainer.Find("PassiveRow");
            var active=detailSkillsContainer.Find("ActiveRow");
            CrewRect(passive,0,0,.195f,1);
            CrewRect(active,.22f,0,1,1);
            foreach(var row in new[]{passive,active})
            {
                if(row==null) continue;
                var layout=row.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>();
                if(layout!=null) layout.enabled=false;
                var slots=new List<Transform>();
                foreach(Transform slot in row) if(slot.gameObject.activeSelf) slots.Add(slot);
                for(int i=0;i<slots.Count;i++)
                {
                    var slot=slots[i];
                    float width=1f/Mathf.Max(row==passive?1:4,slots.Count);
                    CrewRect(slot,i*width,.05f,(i+1)*width-.035f,.95f);
                    var bg=slot.GetComponent<UnityEngine.UI.Image>();
                    if(bg!=null) bg.color=slot.Find("Icon") != null ? Color.clear : ManagementTheme.Background;
                    var edge=slot.GetComponent<UnityEngine.UI.Outline>();
                    if(edge!=null) edge.enabled=false;
                    var square=slot.GetComponent<UnityEngine.UI.AspectRatioFitter>();
                    if(square!=null) square.enabled=false;
                    var slotRect=(RectTransform)slot;
                    float side=Mathf.Min(((RectTransform)row).rect.height*.95f, ((RectTransform)row).rect.width*width-12f);
                    slotRect.anchorMin=slotRect.anchorMax=new Vector2((i+.5f)*width,.5f);
                    slotRect.pivot=new Vector2(.5f,.5f); slotRect.sizeDelta=Vector2.one*Mathf.Max(1,side); slotRect.anchoredPosition=Vector2.zero;
                    var icon=slot.Find("Icon");
                    CrewRect(icon,0,0,1,1);
                    if(icon!=null)icon.GetComponent<UnityEngine.UI.Image>().preserveAspect=false;
                    var cost=slot.Find("CostBadge");
                    if(cost!=null)
                    {
                        cost.gameObject.SetActive(row!=passive);
                        var costRect=(RectTransform)cost;
                        costRect.anchorMin=costRect.anchorMax=new Vector2(0,1);
                        costRect.pivot=new Vector2(.5f,.5f);costRect.sizeDelta=new Vector2(40,40);
                        costRect.anchoredPosition=new Vector2(12,-12);
                        var costImage=cost.GetComponent<UnityEngine.UI.Image>();costImage.sprite=crewCostCircle;
                        costImage.type=UnityEngine.UI.Image.Type.Simple;costImage.color=new Color(.025f,.34f,.83f,1);
                        costImage.preserveAspect=true;
                        var costEdge=cost.GetComponent<UnityEngine.UI.Outline>();if(costEdge!=null)costEdge.enabled=false;
                        var number=cost.GetComponentInChildren<TextMeshProUGUI>(true);
                        if (number != null)
                        {
                            CrewRect(number.transform,.12f,.1f,.88f,.9f);
                            number.color=Color.white;
                            number.enableWordWrapping=false;
                            number.enableAutoSizing=true;
                            number.fontSizeMin=10;
                            number.fontSizeMax=19;
                            number.alignment=TextAlignmentOptions.Center;
                        }
                        cost.SetAsLastSibling();
                    }
                    var hover = slot.GetComponent<UIHoverTrigger>();
                    if (hover != null && icon != null)
                    {
                        var caption = CrewLabel(slot, "SkillName", hover.title, 15, CrewWhite,
                            -.06f,-.33f,1.06f,-.035f,TextAlignmentOptions.Center);
                        caption.fontSizeMin = 10;
                    }
                }
            }
        }

        private void StyleCrewActions(Transform root)
        {
            var footer = CrewPanel(root,"CrewFooterSurface",CrewInk,0,0,1,.105f);
            var back = root.Find("BackButton");
            if (back != null) footer.transform.SetSiblingIndex(back.GetSiblingIndex()
                - (footer.transform.GetSiblingIndex() < back.GetSiblingIndex() ? 1 : 0));
            StyleCrewAction(root.Find("BackButton"),"‹  메인 화면",CrewWhite,.04f,.022f,.19f,.084f);
            StyleCrewAction(root.Find("RelicGachaButton"),"방주 유물 소환",CrewWhite,.40f,.022f,.585f,.084f);
            StyleCrewAction(root.Find("ConfirmStartButton"),"여정 시작  ›",new Color(1f,.88f,.61f),.62f,.022f,.96f,.084f);
            var relic=root.Find("DrawnRelicSlot");
            CrewRect(relic,.343f,.022f,.385f,.084f);
            CrewSurface(relic,new Color(.055f,.10f,.14f,.96f));
            if(relic!=null)
            {
                var relicBg=relic.GetComponent<UnityEngine.UI.Image>();
                if(relicBg!=null) relicBg.raycastTarget=true;
                var empty=CrewLabel(relic,"EmptyRelic","?",25,CrewMuted,.1f,.1f,.9f,.9f,TextAlignmentOptions.Center);
                empty.gameObject.SetActive(selectedStartingRelic==null);
                if(relicPreviewImageComponent!=null)
                {
                    if(relicPreviewImageComponent.sprite==null) relicPreviewImageComponent.color=Color.clear;
                    relicPreviewImageComponent.transform.SetAsLastSibling();
                }
            }
            var caption=root.Find("DepartureCaption");if(caption!=null)caption.gameObject.SetActive(false);
            var departureHint=root.Find("DepartureHint");if(departureHint!=null)departureHint.gameObject.SetActive(false);
        }

        private void StyleCrewAction(Transform target,string title,Color foreground,float x0,float y0,float x1,float y1)
        {
            if(target==null) return;
            CrewRect(target,x0,y0,x1,y1);
            var image=target.GetComponent<UnityEngine.UI.Image>();
            image.raycastTarget=true;
            var button=target.GetComponent<UnityEngine.UI.Button>();
            CommonMenuSkin.StyleCommand(button);
            CrewLabel(target,"Text",title,23,foreground,.06f,.08f,.94f,.92f,TextAlignmentOptions.Center).fontStyle=FontStyles.Bold;
        }
    }
}
