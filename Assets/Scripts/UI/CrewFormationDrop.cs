using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace TheLastArk.UI
{
    public sealed class CrewFormationDrop : MonoBehaviour, IDropHandler
    {
        private int slot;
        private Action<CharacterData, int> place;

        public void Configure(int index, Action<CharacterData, int> onDrop)
        {
            slot = index;
            place = onDrop;
        }

        public void OnDrop(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left || e.pointerDrag == null) return;
            var source = e.pointerDrag.GetComponent<CrewPortraitDrag>();
            if (source != null && source.Character != null) place?.Invoke(source.Character, slot);
        }
    }
}
