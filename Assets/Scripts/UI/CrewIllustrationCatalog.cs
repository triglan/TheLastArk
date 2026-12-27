using System;
using UnityEngine;

namespace TheLastArk.UI
{
    [CreateAssetMenu(menuName = "UI/Crew Illustration Catalog")]
    public sealed class CrewIllustrationCatalog : ScriptableObject
    {
        [Serializable]
        private sealed class Frame
        {
            public CharacterData character;
            public Sprite illustration;
            [Tooltip("Face center in the illustration, measured from the lower left.")]
            public Vector2 faceFocus = new Vector2(.5f, .75f);
            [Range(1f, 1.5f)] public float zoom = 1f;
        }

        [SerializeField] private Frame[] frames = Array.Empty<Frame>();
        private static CrewIllustrationCatalog catalog;

        public static Sprite Resolve(CharacterData character, out Vector2 focus, out float zoom)
        {
            focus = new Vector2(.5f, .75f);
            zoom = 1f;
            if (character == null) return null;
            if (catalog == null) catalog = Resources.Load<CrewIllustrationCatalog>("UI/CrewIllustrations");
            var frame = catalog != null ? Array.Find(catalog.frames, entry => entry?.character == character) : null;
            if (frame?.illustration != null)
            {
                focus = frame.faceFocus;
                zoom = frame.zoom;
                return frame.illustration;
            }

            var background = CharacterBackgroundLoader.LoadCharacterBackground(character);
            if (background != null) return background;
            return character.standingSprite != null ? character.standingSprite : character.PortraitSprite;
        }
    }
}
