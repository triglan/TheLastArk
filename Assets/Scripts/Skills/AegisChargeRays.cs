using UnityEngine;
using UnityEngine.UI;

namespace TheLastArk.Skills
{
    // Draw the entire inward rush in one mesh. Each head and its delayed tail travel
    // the same straight path, so the streak stretches as it accelerates into focus.
    public sealed class AegisChargeRays : MaskableGraphic
    {
        private struct Ray
        {
            public Vector2 direction;
            public float arrival, flight, tailDelay, reach, halfWidth, opacity;
        }

        private static readonly Ray[] Rays = BuildRays();
        private static Texture2D profile;
        private float progress;
        public override Texture mainTexture => profile;

        internal static AegisChargeRays Create(RectTransform parent)
        {
            var obj = new GameObject("Inward silver light", typeof(RectTransform), typeof(CanvasRenderer), typeof(AegisChargeRays));
            var graphic = obj.GetComponent<AegisChargeRays>();
            graphic.rectTransform.SetParent(parent, false);
            graphic.raycastTarget = false;
            if (!profile) profile = Resources.Load<Texture2D>("Effects/AegisChargeRay");
            return graphic;
        }

        internal void Begin(Vector2 fieldSize, float start)
        {
            rectTransform.sizeDelta = Vector2.Scale(fieldSize, new Vector2(.99f, .62f));
            gameObject.SetActive(true);
            SetProgress(start);
        }

        internal void SetProgress(float value)
        {
            progress = value;
            SetVerticesDirty();
        }

        private static Ray[] BuildRays()
        {
            var random = new System.Random(314159);
            float Sample(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());
            var rays = new Ray[320];
            for (int i = 0; i < rays.Length; i++)
            {
                float order = (i + Sample(0f, 1f)) / rays.Length;
                float angle = i * 2.399963f + Sample(-.21f, .21f);
                float depth = Mathf.Pow(Sample(0f, 1f), 1.5f);
                float arrival = Mathf.Lerp(.20f, .943f, Mathf.Pow(order, .69f));
                float flight = Mathf.Lerp(.38f, .20f, depth) * Sample(.85f, 1.08f);
                float collapse = Mathf.SmoothStep(1f, .40f, Mathf.InverseLerp(.77f, .943f, arrival));
                rays[i] = new Ray
                {
                    direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)),
                    arrival = arrival,
                    flight = Mathf.Min(arrival, flight),
                    tailDelay = Mathf.Lerp(.021f, .067f, depth) * collapse,
                    reach = Sample(.65f, 1.08f) * collapse,
                    halfWidth = Mathf.Lerp(.0054f, .020f, depth),
                    opacity = Mathf.Lerp(.69f, 1f, depth)
                };
            }
            return rays;
        }

        private static float Radius(float time)
        {
            float t = Mathf.Clamp01(time);
            return 1f - t * (.28f + .72f * t);
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (!profile) return;
            Vector2 halfSize = rectTransform.rect.size * .5f;
            foreach (var ray in Rays)
            {
                float age = progress - ray.arrival + ray.flight;
                if (age <= 0f || progress >= ray.arrival + ray.tailDelay) continue;
                Vector2 path = Vector2.Scale(halfSize, ray.direction) * ray.reach;
                Vector2 head = path * Radius(age / ray.flight);
                Vector2 tail = path * Radius((age - ray.tailDelay) / ray.flight);
                Vector2 side = Vector2.Perpendicular(path).normalized * (halfSize.y * 2f * ray.halfWidth);
                float alpha = ray.opacity * Mathf.Clamp01(age / .029f);
                Color32 tint = new Color(1f, 1f, 1f, alpha);
                int first = mesh.currentVertCount;
                mesh.AddVert(tail - side * .52f, tint, Vector2.zero);
                mesh.AddVert(tail + side * .52f, tint, Vector2.up);
                mesh.AddVert(head + side, tint, Vector2.one);
                mesh.AddVert(head - side, tint, Vector2.right);
                mesh.AddTriangle(first, first + 1, first + 2);
                mesh.AddTriangle(first, first + 2, first + 3);
            }
        }
    }
}
