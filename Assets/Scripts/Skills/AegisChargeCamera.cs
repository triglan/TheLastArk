using System.Collections.Generic;
using UnityEngine;

namespace TheLastArk.Skills
{
    // Screen-space camera canvases compensate for lens changes. Dolly their field layers
    // together around a common vanishing point, leaving the overlay HUD in screen space.
    [DisallowMultipleComponent]
    public sealed class AegisChargeCamera : MonoBehaviour
    {
        private readonly List<(RectTransform rect, Vector3 scale, Vector3 anchor, Vector3 position)> layers
            = new List<(RectTransform, Vector3, Vector3, Vector3)>();
        private Vector3 focus;
        private float elapsed, contact, zoom = 1f;
        private bool targeted;

        internal static Vector2 FieldCenter(RectTransform field) =>
            field.rect.min + Vector2.Scale(field.rect.size, new Vector2(.50f, .60f));

        internal static void Play(BattleCharacter target, float windup, bool focusOnTarget = false)
        {
            var canvas = target.view?.displayImage?.canvas?.rootCanvas;
            if (canvas == null || canvas.renderMode != RenderMode.ScreenSpaceCamera) return;
            var root = (RectTransform)canvas.transform;
            var push = canvas.GetComponent<AegisChargeCamera>() ?? canvas.gameObject.AddComponent<AegisChargeCamera>();
            push.Restore();
            push.focus = FieldCenter(root);
            push.targeted = focusOnTarget;
            if (focusOnTarget)
            {
                var art = target.view.displayImage.rectTransform;
                push.focus = root.InverseTransformPoint(art.TransformPoint(BattleEffectLayer.HuntAimPoint(target.view.displayImage)));
            }
            push.contact = windup;
            push.elapsed = 0f;
            push.enabled = true;
            foreach (Transform child in root)
                if (child is RectTransform layer) push.Include(layer);
        }

        internal void Include(RectTransform rect)
        {
            if (!isActiveAndEnabled) return;
            layers.Add((rect, rect.localScale, rect.anchoredPosition3D, rect.localPosition));
            Apply(layers.Count - 1);
        }

        private void Apply(int index)
        {
            var layer = layers[index];
            if (layer.rect == null) return;
            layer.rect.localScale = Vector3.Scale(layer.scale, new Vector3(zoom, zoom, 1f));
            Vector3 offset = (layer.position - focus) * (zoom - 1f);
            offset.z = 0f;
            layer.rect.anchoredPosition3D = layer.anchor + offset;
        }

        private void LateUpdate()
        {
            elapsed += Time.deltaTime;
            float t = elapsed - contact;
            float pushTime = targeted ? .105f : .14f;
            if (t < -pushTime) return;
            if (t >= .38f) { enabled = false; return; }
            float strength = t < 0f ? Mathf.SmoothStep(0f, 1f, 1f + t / pushTime)
                : 1f - Mathf.SmoothStep(0f, 1f, (t - .035f) / .345f);
            zoom = 1f + strength * (targeted ? .285f : .115f);
            for (int i = 0; i < layers.Count; i++) Apply(i);
        }

        private void OnDisable() => Restore();

        private void Restore()
        {
            zoom = 1f;
            for (int i = 0; i < layers.Count; i++) Apply(i);
            layers.Clear();
        }
    }
}
