using UnityEngine;
using UnityEngine.UI;

namespace TheLastArk.Skills
{
    // Move the illustration vertices only. Its HP bar, target and layout keep their original positions.
    public sealed class BattlePortraitReaction : BaseMeshEffect
    {
        private const float Duration = .24f;
        private float elapsed, distance, swell;
        private Color pulse;

        public static void Play(Image portrait, float direction, float strength, Color pulse, float swell = 0f, float hold = 0f)
        {
            if (portrait == null || !portrait.isActiveAndEnabled) return;
            var reaction = portrait.GetComponent<BattlePortraitReaction>() ?? portrait.gameObject.AddComponent<BattlePortraitReaction>();
            reaction.distance = direction * strength * Mathf.Min(10f, portrait.rectTransform.rect.width * .055f);
            reaction.swell = swell;
            reaction.pulse = pulse;
            reaction.elapsed = -hold;
            reaction.enabled = true;
            portrait.SetVerticesDirty();
        }

        public static void Support(Image portrait, EffectType effect)
        {
            if (!Application.isPlaying) return;
            Color tint = effect == EffectType.Heal || effect == EffectType.MentalHeal || effect == EffectType.Resurrection
                ? new Color32(135, 255, 177, 255) : effect == EffectType.Shield || effect == EffectType.Guard
                ? new Color32(143, 220, 255, 255) : new Color32(255, 221, 150, 255);
            Play(portrait, 0, 0, tint, .075f);
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            if (elapsed >= Duration) enabled = false;
            else graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive()) return;
            float t = Mathf.Clamp01(elapsed / Duration);
            float offset = distance * Mathf.Cos(t * Mathf.PI * 1.65f) * (1f - t) * (1f - t);
            Color tint = Color.Lerp(pulse, Color.white, Mathf.SmoothStep(0f, 1f, t));
            Vector3 center = graphic.rectTransform.rect.center;
            float expansion = swell * (1f - t) * (1f - t);
            var vertex = new UIVertex();
            for (int i = 0; i < mesh.currentVertCount; i++)
            {
                mesh.PopulateUIVertex(ref vertex, i);
                vertex.position += (vertex.position - center) * expansion;
                vertex.position.x += offset;
                vertex.color = (Color)vertex.color * tint;
                mesh.SetUIVertex(vertex, i);
            }
        }
    }
}
