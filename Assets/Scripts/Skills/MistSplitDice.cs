using TheLastArk.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TheLastArk.Skills
{
    // Pooled overlays use the tray's actual die faces. Only the smoke is baked into the sheet.
    internal sealed class MistSplitDice
    {
        private sealed class Face
        {
            public RectTransform rect;
            public Image image;
            public TextMeshProUGUI number;
            public CanvasGroup group;
        }

        private static readonly Sprite[] Sprites = new Sprite[7];
        private readonly GameObject root;
        private readonly Face[] faces = new Face[3];

        internal MistSplitDice(RectTransform parent)
        {
            root = new GameObject("Mist dice", typeof(RectTransform));
            var rect = (RectTransform)root.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            for (int i = 0; i < faces.Length; i++)
            {
                var obj = new GameObject("Die", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
                var face = new Face { rect = (RectTransform)obj.transform, image = obj.GetComponent<Image>(), group = obj.GetComponent<CanvasGroup>() };
                face.rect.SetParent(rect, false);
                face.image.preserveAspect = true;
                face.image.raycastTarget = false;
                face.group.blocksRaycasts = false;
                var label = new GameObject("Value", typeof(RectTransform), typeof(TextMeshProUGUI));
                face.number = label.GetComponent<TextMeshProUGUI>();
                var labelRect = face.number.rectTransform;
                labelRect.SetParent(face.rect, false);
                labelRect.anchorMin = Vector2.zero;
                labelRect.anchorMax = Vector2.one;
                labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;
                face.number.alignment = TextAlignmentOptions.Center;
                face.number.enableAutoSizing = true;
                face.number.fontSizeMin = 5f;
                face.number.fontSizeMax = 120f;
                face.number.color = new Color32(46, 21, 32, 255);
                face.number.raycastTarget = false;
                TMPFontManager.ApplyFont(face.number);
                faces[i] = face;
            }
        }

        internal void Begin(int low, int high)
        {
            root.SetActive(true);
            SetValue(faces[0], low + high);
            SetValue(faces[1], low);
            SetValue(faces[2], high);
            SetProgress(0f);
        }

        private static void SetValue(Face face, int value)
        {
            int spriteIndex = value >= 1 && value <= 6 ? value : 0;
            if (!Sprites[spriteIndex]) Sprites[spriteIndex] = Resources.Load<Sprite>("Dice/die_" + spriteIndex);
            face.image.sprite = Sprites[spriteIndex];
            face.number.text = spriteIndex == 0 ? value.ToString() : "";
        }

        internal void Hide() => root.SetActive(false);

        internal void SetProgress(float t)
        {
            float rise = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.015f, .20f, t));
            float cut = Mathf.InverseLerp(.33f, .40f, t);
            Pose(faces[0], 0f, -.027f + rise * .046f, .19f + rise * .05f, -9f + 9f * rise, rise * (1f - cut));
            float move = 1f - Mathf.Pow(1f - Mathf.InverseLerp(.35f, .71f, t), 3f);
            float lift = Mathf.Sin(move * Mathf.PI);
            float alpha = cut * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.78f, .99f, t)));
            for (int i = 1; i <= 2; i++)
            {
                int side = i == 1 ? -1 : 1;
                Pose(faces[i], side * (.026f + .186f * move), .021f + .057f * lift + side * .022f * move,
                    .105f + .085f * move, side * (13f * lift + 5f * move), alpha);
            }
        }

        private static void Pose(Face face, float x, float y, float size, float rotation, float opacity)
        {
            Vector2 center = new Vector2(.5f + x, .5f + y);
            Vector2 half = Vector2.one * (size * .5f);
            face.rect.anchorMin = center - half;
            face.rect.anchorMax = center + half;
            face.rect.offsetMin = face.rect.offsetMax = Vector2.zero;
            face.rect.localRotation = Quaternion.Euler(0, 0, rotation);
            face.group.alpha = opacity;
        }
    }
}
