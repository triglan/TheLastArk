using UnityEngine;
using UnityEngine.UI;

namespace TheLastArk.Skills
{
    // Each frame contains two independent, dissolving streams. Move them on the
    // render clock so the opening motion stays smooth between painted frames.
    [DisallowMultipleComponent]
    public sealed class HowlAura : BaseMeshEffect
    {
        private RawImage pulse;
        private float spread, height, separation;

        internal void SetProgress(float t)
        {
            float form = Mathf.SmoothStep(0f, 1f, t / .16f);
            float open = Mathf.SmoothStep(0f, 1f, (t - .125f) / .205f);
            float release = Mathf.InverseLerp(.46f, .97f, t);
            spread = .42f + .36f * form + .25f * open + .64f * release * release;
            height = .42f + .32f * form + .24f * open;
            separation = -.09f + .114f * open + .117f * release * release;
            graphic.SetVerticesDirty();

            if (!pulse)
            {
                var obj = new GameObject("Howl pressure wave", typeof(RectTransform), typeof(RawImage));
                pulse = obj.GetComponent<RawImage>();
                pulse.rectTransform.SetParent(transform, false);
                pulse.raycastTarget = false;
                pulse.texture = Resources.Load<Texture2D>("Effects/HowlPulse");
            }
            // The crack of the howl lands at 0.19 s. The leading edge outruns
            // the jaws, leaving the space between the fangs clear at full gape.
            float age = Mathf.InverseLerp(.177f, .79f, t);
            pulse.enabled = pulse.texture && age > 0f && age < 1f;
            if (!pulse.enabled) return;
            float radius = 1f - Mathf.Pow(1f - age, 2.65f);
            float unit = graphic.rectTransform.rect.width;
            pulse.rectTransform.sizeDelta = new Vector2(.26f + 2.92f * radius, .12f + 1.26f * radius) * unit;
            float opacity = Mathf.SmoothStep(0f, 1f, age / .09f) * (1f - Mathf.SmoothStep(0f, 1f, age));
            pulse.color = new Color(1f, 1f, 1f, opacity);
        }

        protected override void OnDisable()
        {
            if (pulse) pulse.enabled = false;
            base.OnDisable();
        }

        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive()) return;
            Rect uv = ((RawImage)graphic).uvRect;
            Rect rect = graphic.GetPixelAdjustedRect();
            float halfWidth = rect.width * spread * .5f;
            mesh.Clear();
            for (int side = -1; side <= 1; side += 2)
            {
                float offset = side * separation * rect.height;
                float y = side < 0 ? -rect.height * height * .5f : 0f;
                float v = side < 0 ? uv.yMin : uv.center.y;
                int start = mesh.currentVertCount;
                for (int i = 0; i < 4; i++)
                {
                    bool right = i >= 2;
                    bool top = i == 1 || i == 2;
                    var pos = new Vector2(right ? halfWidth : -halfWidth, offset + y + (top ? rect.height * height * .5f : 0f));
                    var texel = new Vector2(right ? uv.xMax : uv.xMin, v + (top ? uv.height * .5f : 0f));
                    mesh.AddVert(rect.center + pos, graphic.color, texel);
                }
                mesh.AddTriangle(start, start + 1, start + 2);
                mesh.AddTriangle(start + 2, start + 3, start);
            }
        }
    }
}
