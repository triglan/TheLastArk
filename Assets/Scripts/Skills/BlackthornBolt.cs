using UnityEngine;
using UnityEngine.UI;
using TheLastArk.Battle;

namespace TheLastArk.Skills
{
    /// <summary>The flight runs on the same UI layer and clock as the portrait impacts.</summary>
    [DisallowMultipleComponent]
    public sealed class BlackthornBolt : MonoBehaviour
    {
        private const float AimTime = .39f;
        private const float Afterglow = .085f;
        private const float Tip = .96875f;
        private const float RowHeight = .25f;
        private RawImage bolt;
        private Vector2 start, end;
        private float launch, flight, length, arc;
        private bool released;
        private Image caster;
        private CombatStamp shot;

        internal static bool IsShot(CombatStamp stamp) => stamp == CombatStamp.Arrow || stamp == CombatStamp.Blast
            || stamp == CombatStamp.Quickshot || stamp == CombatStamp.Deadeye;

        internal static float Fire(CombatStamp stamp, BattleCharacter actor, BattleCharacter target)
        {
            var source = actor.view?.displayImage;
            var destination = target.view?.displayImage;
            if (!source || !destination || !source.canvas || !destination.canvas) return 0f;
            var canvas = destination.canvas;
            if (source.canvas.rootCanvas != canvas.rootCanvas) return 0f;
            var layer = BattleEffectLayer.For(canvas).LayerAbove(canvas);
            var path = layer.GetComponent<BlackthornBolt>() ?? layer.gameObject.AddComponent<BlackthornBolt>();
            if (!path.bolt)
            {
                var atlas = Resources.Load<Texture2D>("Effects/CrewCombat/BlackthornBolts");
                if (!atlas) return 0f;
                var go = new GameObject("Blackthorn bolt", typeof(RectTransform), typeof(RawImage));
                path.bolt = go.GetComponent<RawImage>();
                path.bolt.texture = atlas;
                path.bolt.raycastTarget = false;
                path.bolt.rectTransform.SetParent(layer, false);
                path.bolt.rectTransform.pivot = new Vector2(Tip, .5f);
            }

            // Measure both anchors in field space so a dolly moves the bolt with the combatants.
            path.start = BattleEffectLayer.PortraitPlacement(CombatStamp.BlackthornRetreat, source, actor, false, layer).center;
            path.end = BattleEffectLayer.PortraitPlacement(stamp, destination, target, false, layer).center;
            path.caster = source;
            path.shot = stamp;
            path.released = false;
            path.bolt.enabled = false;
            var (row, delay, travel, size) = stamp switch
            {
                CombatStamp.Blast => (1, 0f, .29f, .43f),
                CombatStamp.Quickshot => (2, 0f, .17f, .35f),
                CombatStamp.Deadeye => (3, AimTime, .18f, .63f),
                _ => (0, 0f, .22f, .5f)
            };
            path.launch = Time.time + delay;
            path.flight = travel;
            path.length = Mathf.Min(layer.rect.height * size, Vector2.Distance(path.start, path.end) * .93f);
            path.arc = layer.rect.height * (stamp == CombatStamp.Blast ? .102f : stamp == CombatStamp.Quickshot ? .038f : .006f);
            path.bolt.uvRect = new Rect(0, 1f - RowHeight * (row + 1), 1f, RowHeight);
            if (stamp == CombatStamp.Quickshot)
                BattleEffectLayer.Show(CombatStamp.BlackthornRetreat, actor, Color.white, false);
            if (stamp == CombatStamp.Deadeye)
            {
                BattleEffectLayer.Show(CombatStamp.BlackthornFocus, target, Color.white, false);
                AegisChargeCamera.Play(target, delay + travel, focusOnTarget: true);
            }
            path.enabled = true;
            return delay + travel;
        }

        internal static void Impact(CombatStamp stamp, BattleCharacter target, bool splash, bool landed)
        {
            var clip = BattleEffectLayer.ShowClip(stamp, target, Color.white, false);
            if (clip != null)
            {
                var rect = clip.image.rectTransform;
                var path = rect.parent.GetComponent<BlackthornBolt>();
                if (stamp == CombatStamp.Blast && splash)
                {
                    rect.sizeDelta *= .68f;
                    if (path) rect.localRotation = Quaternion.Euler(0, 0, rect.localPosition.x < path.end.x ? 19f : -19f);
                }
                else if (stamp != CombatStamp.Blast && path && path.isActiveAndEnabled && path.shot == stamp)
                {
                    // Each painted streak has its own slope. Continue the tangent of the incoming bolt.
                    float painted = stamp == CombatStamp.Arrow ? .14f : stamp == CombatStamp.Quickshot ? -.35f : -.23f;
                    Vector2 tangent = path.end - path.start - Vector2.up * (4f * path.arc);
                    rect.localRotation = Quaternion.Euler(0, 0, (Mathf.Atan2(tangent.y, tangent.x) - painted) * Mathf.Rad2Deg);
                }
            }
            if (!landed) return;
            bool finisher = stamp == CombatStamp.Deadeye;
            BattlePortraitReaction.Play(target.view?.displayImage, 1f, finisher ? 4.5f : 2.3f,
                finisher ? new Color32(255, 187, 72, 255) : Color.white, .025f, .035f);
        }

        private void LateUpdate()
        {
            float t = (Time.time - launch) / flight;
            if (t < 0f) return;
            if (t >= 1f + Afterglow / flight || !bolt) { enabled = false; return; }
            if (!released)
            {
                released = true;
                bool retreat = shot == CombatStamp.Quickshot;
                BattleSound.Play(retreat ? "blackthorn_retreat" : "blackthorn_loose");
                BattlePortraitReaction.Play(caster, -1f, retreat ? 4.7f : 1.2f, Color.white, retreat ? -.06f : 0f);
                bolt.enabled = true;
                bolt.rectTransform.SetAsLastSibling();
            }
            float u = Mathf.Clamp01(t);
            float fade = 1f - Mathf.Clamp01((t - 1f) * flight / Afterglow);
            Vector2 direction = end - start;
            Vector2 tip = start + direction * u + Vector2.up * (4f * arc * u * (1f - u));
            Vector2 tangent = direction + Vector2.up * (4f * arc * (1f - 2f * u));
            var rect = bolt.rectTransform;
            rect.localPosition = tip;
            rect.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(tangent.y, tangent.x) * Mathf.Rad2Deg);
            rect.sizeDelta = new Vector2(length * (.35f + .65f * Mathf.Clamp01(3f * u)), length * .125f * fade);
            bolt.color = new Color(1f, 1f, 1f, fade);
        }

        private void OnDisable()
        {
            if (bolt) bolt.enabled = false;
            caster = null;
        }
    }
}
