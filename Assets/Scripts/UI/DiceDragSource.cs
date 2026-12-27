using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TheLastArk.UI
{
    public sealed class DiceDragSource : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
    {
        private RectTransform _canvas;
        private RectTransform _ghost;
        private CanvasGroup _group;
        private Image _image;
        private RawImage _fang;
        private GameObject _hover;
        private static Texture2D fangMark;

        public int DieId { get; private set; }
        public static int HeldDieId { get; private set; } = -1;
        public static event System.Action<int> HeldDieChanged;
        /// <summary>A click without drag on an enabled die (used to focus dice for part actions).</summary>
        public static event System.Action<int> Clicked;
        private bool _holding;

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!enabled || eventData.button != PointerEventData.InputButton.Left) return;
            _holding = true;
            HeldDieId = DieId;
            HeldDieChanged?.Invoke(DieId);
        }

        public void OnPointerUp(PointerEventData eventData) => Release();

        public void OnPointerClick(PointerEventData eventData)
        {
            if (!enabled || eventData.dragging || eventData.button != PointerEventData.InputButton.Left) return;
            Clicked?.Invoke(DieId);
        }

        private void Release()
        {
            if (!_holding) return;
            _holding = false;
            HeldDieId = -1;
            HeldDieChanged?.Invoke(-1);
        }

        public void Configure(int dieId, RectTransform canvas)
        {
            DieId = dieId;
            _canvas = canvas;
            if (_group == null) _group = GetComponent<CanvasGroup>();
            if (_image == null) _image = GetComponent<Image>();
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (!enabled || _canvas == null || _image == null) return;
            OnPointerDown(eventData);
            TheLastArk.Battle.BattleSound.Play("dice_pick");
            var preview = new GameObject("DraggedDie", typeof(RectTransform), typeof(Image), typeof(Canvas));
            preview.transform.SetParent(_canvas, false);
            var overlay = preview.GetComponent<Canvas>();
            overlay.overrideSorting = true;
            overlay.sortingOrder = 600;
            _ghost = preview.GetComponent<RectTransform>();
            _ghost.sizeDelta = new Vector2(72f, 72f);
            Image ghostImage = preview.GetComponent<Image>();
            ghostImage.sprite = _image.sprite;
            ghostImage.color = Color.white;
            ghostImage.raycastTarget = false;
            _group.blocksRaycasts = false;
            OnDrag(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (_ghost == null) return;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _canvas, eventData.position, eventData.pressEventCamera, out Vector2 position))
                _ghost.anchoredPosition = position;
            var hit = eventData.pointerCurrentRaycast.gameObject;
            if (_hover == hit) return;
            _hover = hit;
            bool show = hit && hit.GetComponentInParent<global::UI.SkillSlotUI>()?.HasFangPreview == true;
            if (show && !_fang)
            {
                if (!fangMark) fangMark = Resources.Load<Texture2D>("Effects/CeresFangs");
                var badge = new GameObject("Ceres fang", typeof(RectTransform), typeof(RawImage));
                _fang = badge.GetComponent<RawImage>();
                _fang.raycastTarget = false;
                _fang.rectTransform.SetParent(_ghost, false);
                _fang.rectTransform.anchoredPosition = new Vector2(28f, 28f);
                _fang.rectTransform.sizeDelta = Vector2.one * 58f;
                _fang.texture = fangMark;
            }
            if (_fang) _fang.enabled = show && fangMark;
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            ClearDrag();
        }

        private void ClearDrag()
        {
            _hover = null;
            _fang = null;
            Release();
            if (_group != null) _group.blocksRaycasts = true;
            if (_ghost != null) Destroy(_ghost.gameObject);
            _ghost = null;
        }

        private void OnDisable() => ClearDrag();
    }
}
