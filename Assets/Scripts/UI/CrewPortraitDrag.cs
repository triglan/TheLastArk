using UnityEngine;
using UnityEngine.EventSystems;

namespace TheLastArk.UI
{
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class CrewPortraitDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public CharacterData Character { get; private set; }
        private RectTransform preview;
        private CanvasGroup group;
        private int pointerId;

        public void Configure(CharacterData character)
        {
            Character = character;
            group = GetComponent<CanvasGroup>();
        }

        public void OnBeginDrag(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left || preview != null || Character == null) return;
            var canvas = GetComponentInParent<Canvas>().rootCanvas;
            preview = ManagementTheme.Rect("DraggedCrew", canvas.transform);
            preview.anchorMin = preview.anchorMax = Vector2.one * .5f;
            float side = Mathf.Min(100, ((RectTransform)transform).rect.width);
            preview.sizeDelta = new Vector2(side, side);
            var face = preview.gameObject.AddComponent<UnityEngine.UI.Image>();
            face.sprite = Character.PortraitSprite;
            face.preserveAspect = true;
            face.raycastTarget = false;
            pointerId = e.pointerId;
            group.alpha = .4f;
            group.blocksRaycasts = false;
            e.eligibleForClick = false;
            OnDrag(e);
        }

        public void OnDrag(PointerEventData e)
        {
            if (preview != null && pointerId == e.pointerId && RectTransformUtility.ScreenPointToWorldPointInRectangle(
                (RectTransform)preview.parent, e.position, e.pressEventCamera, out Vector3 position))
                preview.position = position;
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (e.pointerId == pointerId) ClearPreview();
        }

        private void OnDisable() => ClearPreview();

        private void ClearPreview()
        {
            if (preview == null) return;
            preview.gameObject.SetActive(false);
            Destroy(preview.gameObject);
            preview = null;
            group.alpha = 1;
            group.blocksRaycasts = true;
        }
    }
}
