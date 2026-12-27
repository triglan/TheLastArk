using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TheLastArk.Skills
{
    // The battle portraits are camera-space UI. Keep the flipbooks on the same canvas,
    // in front of the artwork even when the hit removes the recipient from the field.
    public sealed class BattleEffectLayer : MonoBehaviour
    {
        private const int Grid = 4;
        internal const int FrameCount = Grid * Grid;
        private const float ShieldBashDuration = .8f;
        internal const int ShieldContactFrame = 6;
        internal const float ShieldWindup = ShieldBashDuration * ShieldContactFrame / FrameCount;
        private const float ThrustDuration = .60f;
        internal const int ThrustContactFrame = 7;
        internal const float ThrustWindup = ThrustDuration * ThrustContactFrame / FrameCount;
        internal const float GrandChargeWindup = 1.04f;
        internal const float HuntWindup = .435f;
        private const float DaggerDuration = .42f;
        private const int DaggerTrailFrame = 3;
        private const float DaggerTrailStart = .235f * DaggerTrailFrame / FrameCount;
        private const float AmbushDuration = .26f;
        private const float AmbushFollowupDuration = .42f;
        internal const int AmbushContactFrame = 9;
        private const int AmbushFollowupContactFrame = 7;
        internal const float AmbushWindup = AmbushDuration * AmbushContactFrame / FrameCount;
        internal sealed class Clip
        {
            public RawImage image;
            public AegisChargeRays chargeRays;
            public MistSplitDice mistDice;
            public TMPro.TextMeshProUGUI forgedValue;
            public AmbushArc ambushArc;
            public HowlAura howl;
            public Texture2D followupSheet;
            public (Vector2 center, float size)? followupPlacement;
            private BattleCharacter followupHitTarget;
            private bool followupLanded, followupShieldOnly;
            private RawImage contactFlash;
            public float elapsed, duration, stopTime;
            public int lastFrame;
            public BattleCharacter target;
            public CombatStamp stamp;
            public bool reaction;

            internal bool BeginAmbushFollowup()
            {
                followupSheet = LoadSheet(CombatStamp.AmbushFollowup);
                if (!followupSheet) return false;
                stopTime = duration + AmbushFollowupDuration;
                return true;
            }

            internal bool ReachedFollowupContact => !image || !image.isActiveAndEnabled
                || lastFrame >= FrameCount + AmbushFollowupContactFrame;

            internal void QueueAmbushFollowup(BattleCharacter recipient, DamageResult? hit)
            {
                // A preview has no damage result. In a real cast only a landed hit gets a reaction.
                followupLanded = !hit.HasValue || hit.Value.HealthDamage > 0f || hit.Value.ShieldDamage > 0f;
                followupHitTarget = recipient;
                followupShieldOnly = hit.HasValue && hit.Value.ShieldDamage > 0f && hit.Value.HealthDamage <= 0f;
                if ((!followupSheet && !BeginAmbushFollowup()) || !image || !image.isActiveAndEnabled)
                {
                    if (followupLanded)
                    {
                        CrewCombatEffects.OnHit(recipient, shieldOnly: followupShieldOnly);
                        TheLastArk.Battle.BattleSound.Play("hit");
                    }
                    return;
                }
                // A protector can receive the first hit and fall before the matched hit resolves.
                if (recipient != target && recipient.view?.displayImage != null)
                {
                    followupPlacement = PortraitPlacement(CombatStamp.AmbushFollowup, recipient.view.displayImage,
                        recipient, false, (RectTransform)image.rectTransform.parent);
                    if (lastFrame >= FrameCount) ApplyFollowupPlacement();
                }
                // Animated casts resolve damage on contact. Previews queue both hits up front.
                if (ReachedFollowupContact) PlayFollowupHit();
            }

            internal void ApplyFollowupPlacement()
            {
                if (!followupPlacement.HasValue) return;
                var placement = followupPlacement.Value;
                image.rectTransform.localPosition = placement.center;
                image.rectTransform.sizeDelta = Vector2.one * placement.size;
            }

            internal void PlayFollowupHit()
            {
                if (!followupLanded) return;
                CrewCombatEffects.PlayHitPulse(followupHitTarget, followupShieldOnly);
                TheLastArk.Battle.BattleSound.Play("hit");
                // Keep the contact flash on the field even when lethal damage has hidden the portrait.
                if (!contactFlash)
                {
                    var obj = new GameObject("Ambush hit flash", typeof(RectTransform), typeof(RawImage));
                    contactFlash = obj.GetComponent<RawImage>();
                    contactFlash.raycastTarget = false;
                    contactFlash.texture = LoadSheet(CombatStamp.GrandChargeBurst);
                    var rect = contactFlash.rectTransform;
                    rect.SetParent(image.rectTransform, false);
                    rect.anchorMin = new Vector2(.30f, .24f);
                    rect.anchorMax = new Vector2(.70f, .64f);
                    rect.offsetMin = rect.offsetMax = Vector2.zero;
                }
                contactFlash.color = followupShieldOnly ? new Color32(162, 220, 255, 255) : new Color32(255, 166, 145, 255);
                contactFlash.uvRect = Frame(0);
                contactFlash.enabled = contactFlash.texture != null;
            }

            internal void UpdateContactFlash(int frame)
            {
                if (!contactFlash || !contactFlash.enabled) return;
                int flashFrame = (frame - FrameCount - AmbushFollowupContactFrame) * 2;
                if (flashFrame >= FrameCount) contactFlash.enabled = false;
                else contactFlash.uvRect = Frame(flashFrame);
            }

            internal void ResetFollowup()
            {
                followupSheet = null;
                followupPlacement = null;
                followupHitTarget = null;
                followupLanded = false;
                if (contactFlash) contactFlash.enabled = false;
            }
        }

        private static readonly Dictionary<CombatStamp, Texture2D> Sheets = new Dictionary<CombatStamp, Texture2D>();
        private readonly List<Clip> clips = new List<Clip>();
        private readonly Dictionary<int, RectTransform> drawLayers = new Dictionary<int, RectTransform>();

        internal static BattleEffectLayer For(Canvas portraitCanvas)
        {
            var root = portraitCanvas.rootCanvas;
            return root.GetComponent<BattleEffectLayer>() ?? root.gameObject.AddComponent<BattleEffectLayer>();
        }

        internal RectTransform LayerAbove(Canvas portraitCanvas)
        {
            int order = portraitCanvas.sortingOrder + 1;
            if (drawLayers.TryGetValue(order, out var rect)) return rect;
            var obj = new GameObject("Battle effects " + order, typeof(RectTransform), typeof(Canvas));
            rect = (RectTransform)obj.transform;
            rect.SetParent(transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var canvas = obj.GetComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingLayerID = portraitCanvas.sortingLayerID;
            canvas.sortingOrder = order;
            GetComponent<AegisChargeCamera>()?.Include(rect);
            drawLayers.Add(order, rect);
            return rect;
        }

        public static bool Show(CombatStamp stamp, BattleCharacter target, Color tint, bool reaction,
            int firstFrame = 0, int endFrame = FrameCount)
            => ShowClip(stamp, target, tint, reaction, firstFrame, endFrame) != null;

        internal static bool ShowMist(BattleCharacter actor, SkillInfo skill, SkillLevelData level, int low, int high)
        {
            if (!Application.isPlaying || !CrewCombatEffects.IsCrimsonMist(actor?.status?.origin, skill?.skillName)
                || level.visualEffect?.IsConfigured == true || !string.IsNullOrEmpty(level.customVfxName)) return false;
            var clip = ShowClip(CombatStamp.CrimsonMist, actor, Color.white, false);
            if (clip == null) return false;
            if (clip.mistDice == null) clip.mistDice = new MistSplitDice(clip.image.rectTransform);
            clip.mistDice.Begin(low, high);
            return true;
        }

        internal static Clip ShowClip(CombatStamp stamp, BattleCharacter target, Color tint, bool reaction,
            int firstFrame = 0, int endFrame = FrameCount)
        {
            var portrait = target?.view?.displayImage;
            if (!Application.isPlaying || stamp == CombatStamp.None || portrait == null) return null;
            // Lethal damage can disable the portrait before the skill plays its final contact.
            var canvas = portrait.canvas ?? portrait.GetComponentInParent<Canvas>(true);
            if (canvas == null) return null;
            var sheet = LoadSheet(stamp);
            if (sheet == null) return null;
            var layer = For(canvas);
            return layer.Play(stamp, sheet, portrait, target, tint, reaction, layer.LayerAbove(canvas), firstFrame, endFrame);
        }

        // The tip travels from -160 to +160 in a 384 px tile and reaches the victim on frame 10.
        // Place the whole strip between the portraits, keeping the tail on the caster's own slot.
        internal static float Launch(CombatStamp flight, BattleCharacter actor, BattleCharacter target, int charge)
        {
            var source = actor.view?.displayImage;
            var victim = target.view?.displayImage;
            if (!source || !victim || !source.canvas || !victim.canvas
                || source.canvas.rootCanvas != victim.canvas.rootCanvas) return 0f;
            var clip = ShowClip(flight, actor, Color.white, false);
            if (clip == null) return 0f;
            var rect = clip.image.rectTransform;
            var root = (RectTransform)rect.parent;
            Vector2 start = rect.localPosition;
            Vector2 end = PortraitPlacement(CombatStamp.MerlinBolt, victim, target, false, root).center;
            Vector2 delta = end - start;
            rect.localPosition = (start + end) * .5f;
            rect.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
            float thickness = flight == CombatStamp.ChargeFlight ? .40f + .05f * charge : .48f;
            rect.sizeDelta = new Vector2(delta.magnitude * (384f / 320f), root.rect.height * thickness);
            BattlePortraitReaction.Play(source, -1f, 1.2f, Color.white);
            return clip.duration * 10f / FrameCount;
        }

        internal static bool ShowForgedDie(BattleCharacter actor, int value)
        {
            var clip = ShowClip(CombatStamp.ForgeDie, actor, Color.white, false);
            if (clip == null) return false;
            if (!clip.forgedValue)
            {
                var go = new GameObject("Forged value", typeof(RectTransform), typeof(TMPro.TextMeshProUGUI));
                var label = clip.forgedValue = go.GetComponent<TMPro.TextMeshProUGUI>();
                label.rectTransform.SetParent(clip.image.rectTransform, false);
                label.rectTransform.anchorMin = new Vector2(.39f, .39f);
                label.rectTransform.anchorMax = new Vector2(.61f, .61f);
                label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
                label.alignment = TMPro.TextAlignmentOptions.Center;
                label.color = new Color32(255, 237, 162, 255);
                label.raycastTarget = false;
                label.enableAutoSizing = true;
                label.fontSizeMin = 5f;
                label.fontSizeMax = 115f;
                TheLastArk.UI.TMPFontManager.ApplyFont(label);
            }
            clip.forgedValue.text = value.ToString();
            return true;
        }

        // Cut the windup and impact from one sheet, at the frame where the hit resolves.
        internal static int ContactFrame(CombatStamp stamp) => stamp switch
        {
            CombatStamp.StokeEmbers => 4,
            CombatStamp.PoisonScent => 6,
            CombatStamp.FullBloom => 6,
            CombatStamp.DeathGarden => 7,
            CombatStamp.CrawlingSerpent => 7,
            CombatStamp.Eternity => 8,
            CombatStamp.Sweep => 3,
            CombatStamp.DownwardCleave => 6,
            CombatStamp.Tackle => 4,
            CombatStamp.Execution => 6,
            CombatStamp.FinalExecution => 6,
            CombatStamp.IllOmen => 4,
            CombatStamp.Rift => 5,
            CombatStamp.Dread => 8,
            CombatStamp.Apocalypse => 5,
            _ => 0
        };

        private static Texture2D LoadSheet(CombatStamp stamp)
        {
            if (Sheets.TryGetValue(stamp, out var sheet) && sheet != null) return sheet;
            sheet = Resources.Load<Texture2D>("Effects/CrewCombat/" + stamp);
            if (sheet != null) Sheets[stamp] = sheet;
            return sheet;
        }

        private Clip Play(CombatStamp stamp, Texture2D sheet, Image portrait, BattleCharacter target, Color tint, bool reaction,
            RectTransform root, int firstFrame, int endFrame)
        {
            bool centered = AtFieldCenter(stamp);
            Clip slot = null;
            foreach (var clip in clips)
            {
                // An ambush may still be finishing its queued replay when the next cast starts.
                if (clip.stamp == CombatStamp.Ambush && clip.stopTime >= clip.duration && clip.image.gameObject.activeSelf) continue;
                if (clip.target == target && clip.reaction == reaction && AtFieldCenter(clip.stamp) == centered
                    && !CrossingBlades(clip.stamp, stamp)) { slot = clip; break; }
                if (slot == null && !clip.image.gameObject.activeSelf) slot = clip;
            }
            if (slot == null)
            {
                var obj = new GameObject("Combat effect", typeof(RectTransform), typeof(RawImage));
                slot = new Clip { image = obj.GetComponent<RawImage>() };
                slot.image.raycastTarget = false;
                clips.Add(slot);
            }
            slot.image.rectTransform.SetParent(root, false);
            var (local, size) = centered
                ? (AegisChargeCamera.FieldCenter(root), root.rect.height * (stamp == CombatStamp.GrandChargeBurst ? .81f : .65f))
                : PortraitPlacement(stamp, portrait, target, reaction, root);
            if (stamp == CombatStamp.WolfHowl)
            {
                local = AegisChargeCamera.FieldCenter(root);
                size = Mathf.Min(root.rect.height * .62f, root.rect.width * .83f);
            }
            var image = slot.image;
            image.texture = sheet;
            image.color = tint;
            image.uvRect = Frame(firstFrame);
            image.rectTransform.localPosition = new Vector3(local.x, local.y);
            image.rectTransform.localRotation = Quaternion.identity;
            image.rectTransform.sizeDelta = Vector2.one * size;
            image.rectTransform.SetAsLastSibling();
            image.gameObject.SetActive(true);
            slot.target = target;
            slot.ResetFollowup();
            if (stamp == CombatStamp.Ambush && !slot.ambushArc)
                slot.ambushArc = image.gameObject.AddComponent<AmbushArc>();
            if (slot.ambushArc) slot.ambushArc.enabled = stamp == CombatStamp.Ambush;
            if (stamp == CombatStamp.WolfHowl && !slot.howl)
                slot.howl = image.gameObject.AddComponent<HowlAura>();
            if (slot.howl) slot.howl.enabled = stamp == CombatStamp.WolfHowl;
            slot.stamp = stamp;
            slot.reaction = reaction;
            slot.duration = stamp switch
            {
                CombatStamp.Arrow => .39f,
                CombatStamp.Blast => .64f,
                CombatStamp.Quickshot => .34f,
                CombatStamp.BlackthornRetreat => .49f,
                CombatStamp.BlackthornFocus => target.status.origin.isEnemy ? .55f : .86f,
                CombatStamp.Deadeye => .53f,
                CombatStamp.MerlinFlight => 0.40f,
                CombatStamp.MerlinBolt => 0.49f,
                CombatStamp.ManaGather => 0.91f,
                CombatStamp.LandWard => 0.94f,
                CombatStamp.Spellfield => 0.73f,
                CombatStamp.Starfall => 1.12f,
                CombatStamp.HexScreen => 0.82f,
                CombatStamp.MagneticField => 0.94f,
                CombatStamp.Coil => 0.75f,
                CombatStamp.ChargeFlight => 0.29f,
                CombatStamp.CapacitorStrike => 0.56f,
                CombatStamp.ArkProtocol => 1.14f,
                CombatStamp.ForgeDie => 1.14f,
                CombatStamp.StokeEmbers => 0.69f,
                CombatStamp.PoisonScent => 0.84f,
                CombatStamp.PoisonGarden => .72f,
                CombatStamp.SoulLedger => .79f,
                CombatStamp.PainPerfume => 0.92f,
                CombatStamp.FullBloom => 0.83f,
                CombatStamp.DeathGarden => 1.18f,
                CombatStamp.SoulPledge => 0.94f,
                CombatStamp.CrawlingSerpent => 1.05f,
                CombatStamp.SoulAltar => 0.94f,
                CombatStamp.Eternity => 1.12f,
                CombatStamp.HoneBlade => 0.96f,
                CombatStamp.Masterpiece => 1.23f,
                CombatStamp.Sweep => 0.47f,
                CombatStamp.DownwardCleave => 0.69f,
                CombatStamp.Tackle => 0.51f,
                CombatStamp.TackleGuard => 0.67f,
                CombatStamp.TackleReturn => 0.94f,
                CombatStamp.Execution => 0.65f,
                CombatStamp.FinalExecution => 0.82f,
                CombatStamp.BloodReturn => 0.72f,
                CombatStamp.IllOmen => 0.84f,
                CombatStamp.Rift => 0.83f,
                CombatStamp.Dread => 0.95f,
                CombatStamp.Apocalypse => 1.13f,
                CombatStamp.BlueBrushSlash => .34f,
                CombatStamp.HuntTarget => .71f,
                CombatStamp.HuntSight => HuntWindup,
                CombatStamp.HuntStrike => .36f,
                CombatStamp.FangDie => .81f,
                CombatStamp.FrostTrap => .84f,
                CombatStamp.WolfHowl => .97f,
                CombatStamp.ShieldBash => ShieldBashDuration,
                CombatStamp.ShieldBashImpact => .32f,
                CombatStamp.SilverThrust => ThrustDuration,
                CombatStamp.WingedWard => 1.02f,
                CombatStamp.VanguardWard => 1.68f,
                CombatStamp.DaggerThrust => DaggerDuration,
                CombatStamp.CrimsonMist => 1.04f,
                CombatStamp.Crosscut => .43f,
                CombatStamp.Ambush => AmbushDuration,
                CombatStamp.GrandChargeGather => GrandChargeWindup,
                CombatStamp.GrandChargeWave => .48f,
                CombatStamp.GrandChargeBurst => .46f,
                CombatStamp.CounterStance => .84f,
                CombatStamp.RallyWind => 1.08f,
                _ => reaction ? .34f : .64f
            };
            slot.elapsed = slot.duration * firstFrame / FrameCount;
            slot.stopTime = slot.duration * endFrame / FrameCount;
            slot.lastFrame = firstFrame;
            if (stamp == CombatStamp.GrandChargeGather)
            {
                if (!slot.chargeRays) slot.chargeRays = AegisChargeRays.Create(image.rectTransform);
                slot.chargeRays.Begin(root.rect.size, slot.elapsed / slot.duration);
            }
            else if (slot.chargeRays) slot.chargeRays.gameObject.SetActive(false);
            slot.mistDice?.Hide();
            if (slot.forgedValue) slot.forgedValue.enabled = false;
            switch (stamp)
            {
                case CombatStamp.ForgeDie: TheLastArk.Battle.BattleSound.Play("anvil_forge"); break;
                case CombatStamp.StokeEmbers when firstFrame == 0: TheLastArk.Battle.BattleSound.Play("anvil_embers"); break;
                case CombatStamp.PoisonScent when firstFrame == 0: TheLastArk.Battle.BattleSound.Play("violetta_scent"); break;
                case CombatStamp.PoisonGarden: TheLastArk.Battle.BattleSound.Play("violetta_garden_passive"); break;
                case CombatStamp.SoulLedger: TheLastArk.Battle.BattleSound.Play("jormungand_ledger"); break;
                case CombatStamp.PainPerfume when firstFrame == 0: TheLastArk.Battle.BattleSound.Play("violetta_perfume"); break;
                case CombatStamp.FullBloom when firstFrame == 0: TheLastArk.Battle.BattleSound.Play("violetta_bloom"); break;
                case CombatStamp.DeathGarden when firstFrame == 0: TheLastArk.Battle.BattleSound.Play("violetta_garden"); break;
                case CombatStamp.SoulPledge when firstFrame == 0: TheLastArk.Battle.BattleSound.Play("jormungand_pledge"); break;
                case CombatStamp.CrawlingSerpent when firstFrame == 0: TheLastArk.Battle.BattleSound.Play("jormungand_serpent"); break;
                case CombatStamp.SoulAltar when firstFrame == 0: TheLastArk.Battle.BattleSound.Play("jormungand_altar"); break;
                case CombatStamp.Eternity when firstFrame == 0: TheLastArk.Battle.BattleSound.Play("jormungand_eternity"); break;
                case CombatStamp.HoneBlade: TheLastArk.Battle.BattleSound.Play("anvil_hone"); break;
                case CombatStamp.Masterpiece: TheLastArk.Battle.BattleSound.Play("anvil_masterpiece"); break;
                case CombatStamp.Sweep when firstFrame == 0: TheLastArk.Battle.BattleSound.Play("balthazar_sweep"); break;
                case CombatStamp.DownwardCleave when firstFrame == 0: TheLastArk.Battle.BattleSound.Play("balthazar_cleave"); break;
                case CombatStamp.Tackle when firstFrame == 0: TheLastArk.Battle.BattleSound.Play("balthazar_ram"); break;
                case CombatStamp.TackleGuard: TheLastArk.Battle.BattleSound.Play("balthazar_guard"); break;
                case CombatStamp.TackleReturn: TheLastArk.Battle.BattleSound.Play("balthazar_rally"); break;
                case CombatStamp.Execution when firstFrame == 0: TheLastArk.Battle.BattleSound.Play("balthazar_execute"); break;
                case CombatStamp.FinalExecution when firstFrame == 0: TheLastArk.Battle.BattleSound.Play("balthazar_final"); break;
                case CombatStamp.BloodReturn: TheLastArk.Battle.BattleSound.Play("balthazar_draw"); break;
                case CombatStamp.BlackthornFocus: TheLastArk.Battle.BattleSound.Play("blackthorn_focus"); break;
                case CombatStamp.MerlinFlight: TheLastArk.Battle.BattleSound.Play("merlin_cast"); break;
                case CombatStamp.MerlinBolt: TheLastArk.Battle.BattleSound.Play("merlin_bolt"); break;
                case CombatStamp.ManaGather: TheLastArk.Battle.BattleSound.Play("merlin_gather"); break;
                case CombatStamp.LandWard: TheLastArk.Battle.BattleSound.Play("merlin_ward"); break;
                case CombatStamp.Spellfield: TheLastArk.Battle.BattleSound.Play("merlin_field"); break;
                case CombatStamp.Starfall: TheLastArk.Battle.BattleSound.Play("merlin_origin"); break;
                case CombatStamp.HexScreen: TheLastArk.Battle.BattleSound.Play("cyan_screen"); break;
                case CombatStamp.MagneticField: TheLastArk.Battle.BattleSound.Play("cyan_magnet"); break;
                case CombatStamp.Coil: TheLastArk.Battle.BattleSound.Play("cyan_coil"); break;
                case CombatStamp.ChargeFlight: TheLastArk.Battle.BattleSound.Play("cyan_arc"); break;
                case CombatStamp.CapacitorStrike: TheLastArk.Battle.BattleSound.Play("cyan_strike"); break;
                case CombatStamp.ArkProtocol: TheLastArk.Battle.BattleSound.Play("cyan_ark"); break;
                case CombatStamp.IllOmen when firstFrame == 0: TheLastArk.Battle.BattleSound.Play("numen_omen"); break;
                case CombatStamp.Rift when firstFrame == 0: TheLastArk.Battle.BattleSound.Play("numen_rift"); break;
                case CombatStamp.Dread when firstFrame == 0: TheLastArk.Battle.BattleSound.Play("numen_shard"); break;
                case CombatStamp.Apocalypse when firstFrame == 0: TheLastArk.Battle.BattleSound.Play("numen_eclipse"); break;
                case CombatStamp.Blast: TheLastArk.Battle.BattleSound.Play("blackthorn_blast"); break;
                case CombatStamp.Deadeye: TheLastArk.Battle.BattleSound.Play("blackthorn_verdict"); break;
                case CombatStamp.DaggerThrust: TheLastArk.Battle.BattleSound.Play("kaede_thrust"); break;
                case CombatStamp.Ambush: PlayAmbushCues(slot, firstFrame - 1, firstFrame); break;
                case CombatStamp.CrimsonMist: TheLastArk.Battle.BattleSound.Play("kaede_mist"); break;
                case CombatStamp.Crosscut: TheLastArk.Battle.BattleSound.Play("kaede_incision"); break;
                case CombatStamp.HuntSight: TheLastArk.Battle.BattleSound.Play("ceres_lock"); break;
                case CombatStamp.HuntStrike: TheLastArk.Battle.BattleSound.Play("ceres_strike"); break;
                case CombatStamp.FangDie: TheLastArk.Battle.BattleSound.Play("ceres_fang"); break;
                case CombatStamp.FrostTrap: TheLastArk.Battle.BattleSound.Play("ceres_ice"); break;
                case CombatStamp.WolfHowl:
                    slot.howl.SetProgress(slot.elapsed / slot.duration);
                    TheLastArk.Battle.BattleSound.Play("ceres_howl");
                    break;
            }
            enabled = true;
            return slot;
        }

        private static bool AtFieldCenter(CombatStamp stamp) =>
            stamp == CombatStamp.GrandChargeGather || stamp == CombatStamp.GrandChargeBurst || stamp == CombatStamp.WolfHowl;

        internal static Vector2 HuntAimPoint(Image portrait)
        {
            var rect = portrait.rectTransform.rect;
            var art = TheLastArk.Character.EnemyIllustrationLayout.FittedSize(rect.size, portrait.sprite, portrait.preserveAspect);
            return rect.center + Vector2.up * (art.y * .115f);
        }

        internal static (Vector2 center, float size) PortraitPlacement(CombatStamp stamp, Image portrait,
            BattleCharacter target, bool reaction, RectTransform root)
        {
            var spriteRect = portrait.rectTransform;
            Vector2 center = spriteRect.rect.center;
            float referenceHeight = spriteRect.rect.height;
            bool aiming = stamp == CombatStamp.BlackthornFocus && target.status.origin.isEnemy;
            if (stamp == CombatStamp.HuntTarget || stamp == CombatStamp.HuntSight || stamp == CombatStamp.HuntStrike
                || aiming || BlackthornBolt.IsShot(stamp) || stamp == CombatStamp.MerlinBolt
                || stamp == CombatStamp.PoisonScent || stamp == CombatStamp.FullBloom || stamp == CombatStamp.SoulLedger
                || stamp == CombatStamp.Eternity || stamp == CombatStamp.CrawlingSerpent
                || stamp == CombatStamp.CapacitorStrike || stamp == CombatStamp.IllOmen || stamp == CombatStamp.Rift)
                center = HuntAimPoint(portrait);
            bool grounded = stamp == CombatStamp.Spellfield || stamp == CombatStamp.Starfall || stamp == CombatStamp.DownwardCleave
                || stamp == CombatStamp.Apocalypse || stamp == CombatStamp.Dread || stamp == CombatStamp.DeathGarden;
            if (stamp == CombatStamp.FrostTrap || grounded)
                referenceHeight = TheLastArk.Character.EnemyIllustrationLayout.FittedSize(spriteRect.rect.size, portrait.sprite, portrait.preserveAspect).y;
            bool ward = stamp == CombatStamp.ManaGather || stamp == CombatStamp.LandWard || stamp == CombatStamp.HexScreen
                || stamp == CombatStamp.PoisonGarden || stamp == CombatStamp.PainPerfume || stamp == CombatStamp.SoulPledge || stamp == CombatStamp.SoulAltar
                || stamp == CombatStamp.ForgeDie || stamp == CombatStamp.Masterpiece || stamp == CombatStamp.HoneBlade
                || stamp == CombatStamp.TackleReturn || stamp == CombatStamp.TackleGuard || stamp == CombatStamp.BloodReturn
                || stamp == CombatStamp.MagneticField || stamp == CombatStamp.ArkProtocol;
            bool selfSkill = ward || stamp == CombatStamp.MerlinFlight || stamp == CombatStamp.ChargeFlight
                || stamp == CombatStamp.CounterStance || stamp == CombatStamp.RallyWind
                || stamp == CombatStamp.WingedWard || stamp == CombatStamp.VanguardWard || stamp == CombatStamp.CrimsonMist
                || stamp == CombatStamp.FangDie || stamp == CombatStamp.BlackthornRetreat
                || (stamp == CombatStamp.BlackthornFocus && !aiming);
            if (selfSkill && target.view.isStandingIllust && portrait.sprite != null && portrait.sprite == target.status.origin.standingSprite)
            {
                // The leader's full-body art extends below the HUD. Locate the visible torso from the authored face crop.
                Rect source = portrait.sprite.rect;
                Rect face = target.status.origin.PortraitCropRect;
                Vector2 drawn = TheLastArk.Character.EnemyIllustrationLayout.FittedSize(spriteRect.rect.size, portrait.sprite, portrait.preserveAspect);
                Vector2 focus = face.center - source.position - Vector2.up * (face.height * .44f);
                center = Vector2.Scale(new Vector2(focus.x / source.width, focus.y / source.height) - spriteRect.pivot, drawn);
                referenceHeight = drawn.y * face.height / source.height * 1.92f;
            }
            Vector2 local = root.InverseTransformPoint(spriteRect.TransformPoint(center));
            Vector2 edge = root.InverseTransformPoint(spriteRect.TransformPoint(center + Vector2.up * referenceHeight));
            float height = root.rect.height;
            bool contactBurst = stamp == CombatStamp.ShieldBashImpact;
            float size = reaction && !contactBurst ? Mathf.Clamp((edge - local).magnitude * .65f, height * .083f, height * .22f)
                                  : Mathf.Clamp((edge - local).magnitude * 1.40f, height * .23f, height * .43f);
            if (selfSkill) size = Mathf.Min((edge - local).magnitude * 1.18f, height * .42f);
            if (ward)
            {
                // The small party slots are stacked. Keep each dome on its own portrait.
                size = target.view.isStandingIllust
                    ? Mathf.Clamp(size * 1.25f, height * .25f, height * .37f)
                    : Mathf.Clamp(size * 1.30f, height * .17f, height * .19f);
                local.y = Mathf.Max(local.y, root.rect.yMin + .45f * size);
            }
            if (stamp == CombatStamp.ForgeDie || stamp == CombatStamp.Masterpiece || stamp == CombatStamp.SoulAltar)
            {
                // Keep the die result legible even on the smaller reserve portraits.
                size = Mathf.Clamp(size * 1.18f, height * .31f, height * .40f);
                local.x = Mathf.Max(local.x, root.rect.xMin + .45f * size);
                local.y = Mathf.Max(local.y, root.rect.yMin + .46f * size);
            }
            if (stamp == CombatStamp.FinalExecution) size *= 1.17f;
            if (stamp == CombatStamp.SoulLedger) size *= .69f;
            if (grounded)
            {
                float tall = (edge - local).magnitude;
                float maxSize = stamp == CombatStamp.Starfall ? .52f : stamp == CombatStamp.Dread ? .41f : .46f;
                size = Mathf.Clamp(tall * 1.55f, height * .34f, height * maxSize);
                float baseOffset = stamp == CombatStamp.Starfall ? .315f : stamp == CombatStamp.Dread ? .35f : .25f;
                local.y += baseOffset * size - .43f * tall;
            }
            if (stamp == CombatStamp.WingedWard || stamp == CombatStamp.VanguardWard)
                size = Mathf.Clamp(size * 1.32f, height * .18f, height * .45f);
            if (stamp == CombatStamp.CrimsonMist)
                size = Mathf.Clamp(size * 1.48f, height * .23f, height * .47f);
            if (stamp == CombatStamp.FangDie)
            {
                size = Mathf.Clamp(size * 1.4f, height * .24f, height * .34f);
                local.y = Mathf.Min(local.y + .53f * size, root.rect.yMax - .48f * size);
            }
            if (stamp == CombatStamp.HuntTarget)
                size = Mathf.Clamp(size, height * .30f, height * .42f);
            if (stamp == CombatStamp.BlackthornFocus || stamp == CombatStamp.BlackthornRetreat)
                size = Mathf.Clamp(size * 1.26f, height * .29f, height * .40f);
            if (stamp == CombatStamp.Deadeye)
                size = Mathf.Clamp(size * 1.14f, height * .37f, height * .49f);
            if (stamp == CombatStamp.FrostTrap)
            {
                // The ice shelf is a quarter of a tile below its centre. Align it with the feet.
                float tall = (edge - local).magnitude;
                size = Mathf.Clamp(tall * 1.43f, height * .31f, height * .54f);
                local.y += .24f * size - .44f * tall;
            }
            // Align the burst with the leading bevel on the shield's contact drawing.
            if (contactBurst) local += new Vector2(.20f, .055f) * size;
            return (local, size);
        }

        private static bool CrossingBlades(CombatStamp a, CombatStamp b) =>
            (a == CombatStamp.SilverThrust && b == CombatStamp.BlueBrushSlash)
            || (a == CombatStamp.BlueBrushSlash && b == CombatStamp.SilverThrust);

        private static Rect Frame(int i) => new Rect(i % Grid / (float)Grid, 1f - (i / Grid + 1f) / Grid, 1f / Grid, 1f / Grid);

        private static void PlayAmbushCues(Clip clip, int previousFrame, int currentFrame)
        {
            for (int frame = previousFrame + 1; frame <= currentFrame; frame++)
            {
                if (frame == 0) TheLastArk.Battle.BattleSound.Play("kaede_ambush");
                if (frame == FrameCount) TheLastArk.Battle.BattleSound.Play("kaede_ambush_followup");
                if (frame == AmbushContactFrame || frame == FrameCount + AmbushFollowupContactFrame)
                    TheLastArk.Battle.BattleSound.Play("kaede_ambush_contact");
                if (frame == FrameCount + AmbushFollowupContactFrame) clip.PlayFollowupHit();
            }
        }

        private static int DaggerFrame(float elapsed)
        {
            // Preserve the original strike speed and spend the extra time on the luminous trail.
            if (elapsed < DaggerTrailStart) return Mathf.FloorToInt(elapsed * DaggerTrailFrame / DaggerTrailStart);
            float trail = Mathf.InverseLerp(DaggerTrailStart, DaggerDuration, elapsed);
            return Mathf.FloorToInt(Mathf.Lerp(DaggerTrailFrame, FrameCount, trail * trail));
        }

        private void Update()
        {
            bool playing = false;
            foreach (var clip in clips)
            {
                if (!clip.image.gameObject.activeSelf) continue;
                clip.elapsed += Time.deltaTime;
                int frame = clip.stamp == CombatStamp.DaggerThrust ? DaggerFrame(clip.elapsed)
                    : Mathf.FloorToInt(clip.elapsed / clip.duration * FrameCount);
                if (clip.stamp == CombatStamp.Ambush)
                {
                    if (clip.followupSheet && clip.elapsed >= clip.duration)
                        frame = FrameCount + Mathf.FloorToInt((clip.elapsed - clip.duration) / AmbushFollowupDuration * FrameCount);
                    int lastPlayable = clip.followupSheet ? 2 * FrameCount - 1
                        : Mathf.RoundToInt(clip.stopTime / clip.duration * FrameCount) - 1;
                    PlayAmbushCues(clip, clip.lastFrame, Mathf.Min(frame, lastPlayable));
                    clip.UpdateContactFlash(frame);
                }
                if (clip.elapsed >= clip.stopTime)
                {
                    clip.image.gameObject.SetActive(false);
                    clip.target = null;
                    continue;
                }
                playing = true;
                float progress = clip.elapsed / clip.duration;
                if (clip.stamp == CombatStamp.GrandChargeGather) clip.chargeRays.SetProgress(progress);
                if (clip.stamp == CombatStamp.WolfHowl) clip.howl.SetProgress(progress);
                if (clip.stamp == CombatStamp.CrimsonMist) clip.mistDice?.SetProgress(progress);
                if (clip.stamp == CombatStamp.ForgeDie && clip.forgedValue)
                {
                    clip.forgedValue.enabled = frame >= 7;
                    clip.forgedValue.alpha = Mathf.Clamp01((1f - progress) * 3.3f);
                    clip.forgedValue.rectTransform.localScale = Vector3.one * Mathf.SmoothStep(.72f, 1f, (frame - 7) / 2f);
                }
                if (frame == clip.lastFrame) continue;
                if (clip.followupSheet != null && clip.lastFrame < FrameCount && frame >= FrameCount)
                {
                    clip.image.texture = clip.followupSheet;
                    if (clip.ambushArc) clip.ambushArc.enabled = false;
                    clip.ApplyFollowupPlacement();
                }
                clip.lastFrame = frame;
                clip.image.uvRect = Frame(frame % FrameCount);
            }
            enabled = playing;
        }
    }
}
