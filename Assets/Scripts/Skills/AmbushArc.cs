using UnityEngine;
using UnityEngine.UI;

namespace TheLastArk.Skills
{
    // Wrap the original ink and its moving tip around the target. Each pair of vertices
    // samples a radial strip of the current flipbook cell, including the outer sparks.
    public sealed class AmbushArc : BaseMeshEffect
    {
        private const float CellSize = 384f;
        private const float HalfBand = 50f;
        private const float Radius = 118f;
        private const int StepsPerSample = 4;
        // Distance to the blade in source pixels, every ten degrees from -40° to 270°.
        private static readonly float[] BladeRadius =
        {
            111, 117, 122, 127, 130, 130, 128, 125, 122, 120, 118, 118, 119, 121, 122, 121,
            119, 116, 111, 105, 99, 93, 89, 86, 85, 86, 89, 94, 100, 107, 115, 123
        };

        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive()) return;
            var image = (RawImage)graphic;
            Rect uv = image.uvRect;
            Rect rect = image.GetPixelAdjustedRect();
            float scale = rect.width / CellSize;
            int steps = (BladeRadius.Length - 1) * StepsPerSample;
            mesh.Clear();
            for (int i = 0; i <= steps; i++)
            {
                float sample = (float)i / StepsPerSample;
                int index = Mathf.Min((int)sample, BladeRadius.Length - 2);
                float sourceRadius = Mathf.Lerp(BladeRadius[index], BladeRadius[index + 1], sample - index);
                Vector2 source = Direction(-40f + 10f * sample) / CellSize;
                Vector2 arc = Direction(Mathf.Lerp(-62f, 301f, (float)i / steps)) * scale;
                for (int side = -1; side <= 1; side += 2)
                {
                    float offset = side * HalfBand;
                    Vector2 texel = uv.center + Vector2.Scale(uv.size, source * (sourceRadius + offset));
                    mesh.AddVert(rect.center + arc * (Radius + offset), image.color, texel);
                }
                if (i == 0) continue;
                int v = i * 2;
                mesh.AddTriangle(v - 2, v, v - 1);
                mesh.AddTriangle(v - 1, v, v + 1);
            }
        }

        private static Vector2 Direction(float degrees)
        {
            float angle = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        }
    }
}
