using UnityEngine;

namespace TheLastArk.Character
{
    /// <summary>Align the existing standing art by its authored face crop, not its texture margins.</summary>
    public static class LeaderIllustrationLayout
    {
        private static readonly Vector2 FaceAnchor = new Vector2(.5f, .82f);
        private const float FaceWidthFraction = .27f;

        public static void Apply(UnityEngine.UI.Image image, CharacterData data, Vector3 baseScale, Vector2 basePosition)
        {
            if (image == null || data == null || data.standingSprite == null) return;
            var rect = image.rectTransform;
            Rect source = data.standingSprite.rect;
            Rect face = data.PortraitCropRect;
            if (source.height <= 0f || source.width <= 0f || face.height <= 0f || rect.rect.width <= 0f || rect.rect.height <= 0f) return;

            image.preserveAspect = true;
            Vector2 drawn = EnemyIllustrationLayout.FittedSize(rect.rect.size, image.sprite, true);
            float faceHeight = drawn.y * face.height / source.height;
            float scale = rect.rect.width * FaceWidthFraction / faceHeight;
            Vector2 focus = new Vector2((face.center.x - source.x) / source.width, (face.center.y - source.y) / source.height);
            Vector2 facePoint = Vector2.Scale(focus - rect.pivot, drawn);
            Vector2 targetPoint = Vector2.Scale(FaceAnchor - rect.pivot, rect.rect.size);
            rect.localScale = Vector3.Scale(baseScale, new Vector3(scale, scale, 1f));
            rect.anchoredPosition = basePosition + Vector2.Scale(targetPoint, baseScale) - Vector2.Scale(facePoint, rect.localScale);
        }
    }
}
