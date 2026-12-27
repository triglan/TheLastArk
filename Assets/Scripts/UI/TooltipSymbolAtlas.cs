using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TextCore;

namespace TheLastArk.UI
{
    /// <summary>
    /// Builds one cached runtime TMP_SpriteAsset from existing stat, status, and die sprites
    /// so tooltips can render inline icons without maintaining a separate baked texture atlas.
    /// </summary>
    internal static class TooltipSymbolAtlas
    {
        private const int CellSize = 64;
        private static TMP_SpriteAsset cachedAsset;
        private static readonly HashSet<string> availableKeys = new HashSet<string>();
        private static bool initialized;
        private const string CurrentSpriteAssetVersion = "1.1.0";
        private static readonly System.Reflection.FieldInfo SpriteAssetVersionField =
            typeof(TMP_SpriteAsset).GetField("m_Version", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

        internal static TMP_SpriteAsset GetSpriteAsset()
        {
            EnsureInitialized();
            return cachedAsset;
        }

        internal static bool HasKey(string key)
        {
            EnsureInitialized();
            return availableKeys.Contains(key);
        }

        internal static string Inline(string key, string fallback, string colorHex = null)
        {
            EnsureInitialized();
            if (availableKeys.Contains(key))
                return $"<sprite name=\"{key}\" tint=0>";
            return string.IsNullOrEmpty(colorHex) ? fallback : $"<color={colorHex}>{fallback}</color>";
        }

        private static void EnsureInitialized()
        {
            if (initialized) return;
            initialized = true;

            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;

            var entries = new List<(string key, Sprite sprite)>();
            AddIfValid(entries, "atk", CrewStatIcons.Get(CrewStat.Attack));
            AddIfValid(entries, "spell", CrewStatIcons.Get(CrewStat.SpellPower));
            AddIfValid(entries, "hp", CrewStatIcons.Get(CrewStat.Health));
            AddIfValid(entries, "mental", CrewStatIcons.Get(CrewStat.Mental));
            AddIfValid(entries, "armor", CrewStatIcons.Get(CrewStat.Armor));
            AddIfValid(entries, "mr", CrewStatIcons.Get(CrewStat.MagicResist));
            AddIfValid(entries, "shield", IconLibrary.FindIcon(EffectType.Shield));
            AddIfValid(entries, "die", Resources.Load<Sprite>("Dice/die_5"));

            if (entries.Count == 0) return;

            int width = entries.Count * CellSize;
            var atlas = new Texture2D(width, CellSize, TextureFormat.RGBA32, false)
            {
                name = "TooltipSymbolAtlas",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32[width * CellSize];
            atlas.SetPixels32(clear);

            var tempRt = RenderTexture.GetTemporary(CellSize, CellSize, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var previousRt = RenderTexture.active;
            try
            {
                for (int i = 0; i < entries.Count; i++)
                {
                    Sprite sp = entries[i].sprite;
                    Texture tex = sp.texture;
                    if (tex == null || tex.width <= 0 || tex.height <= 0) continue;

                    Rect tr = sp.textureRect;
                    Vector2 scale = new Vector2(tr.width / tex.width, tr.height / tex.height);
                    Vector2 offset = new Vector2(tr.x / tex.width, tr.y / tex.height);

                    RenderTexture.active = tempRt;
                    GL.Clear(true, true, Color.clear);
                    Graphics.Blit(tex, tempRt, scale, offset);

                    atlas.ReadPixels(new Rect(0, 0, CellSize, CellSize), i * CellSize, 0, false);
                    availableKeys.Add(entries[i].key);
                }
                atlas.Apply(false, false);
            }
            finally
            {
                RenderTexture.active = previousRt;
                RenderTexture.ReleaseTemporary(tempRt);
            }

            if (availableKeys.Count == 0)
            {
                Object.DestroyImmediate(atlas);
                return;
            }

            Material mat = CreateSpriteMaterial(atlas);
            if (mat == null)
            {
                availableKeys.Clear();
                Object.DestroyImmediate(atlas);
                return;
            }

            cachedAsset = ScriptableObject.CreateInstance<TMP_SpriteAsset>();
            cachedAsset.name = "TooltipSymbols";
            // 런타임 생성 에셋은 버전이 비어 있어 TMP가 레거시 업그레이드(spriteInfoList 변환)를 시도하다 NRE가 난다.
            SpriteAssetVersionField?.SetValue(cachedAsset, CurrentSpriteAssetVersion);
            cachedAsset.spriteSheet = atlas;
            cachedAsset.material = mat;

            uint glyphIndex = 0;
            for (int i = 0; i < entries.Count; i++)
            {
                if (!availableKeys.Contains(entries[i].key)) continue;
                var glyph = new TMP_SpriteGlyph(
                    glyphIndex,
                    new GlyphMetrics(CellSize, CellSize, 0f, CellSize * 0.86f, CellSize * 1.06f),
                    new GlyphRect(i * CellSize, 0, CellSize, CellSize),
                    1.15f,
                    0);
                cachedAsset.spriteGlyphTable.Add(glyph);

                var character = new TMP_SpriteCharacter(0xFFFE, glyph)
                {
                    name = entries[i].key,
                    scale = 1.15f
                };
                cachedAsset.spriteCharacterTable.Add(character);
                glyphIndex++;
            }

            cachedAsset.UpdateLookupTables();
        }

        private static void AddIfValid(List<(string key, Sprite sprite)> entries, string key, Sprite sprite)
        {
            if (sprite != null && sprite.texture != null) entries.Add((key, sprite));
        }

        private static Material CreateSpriteMaterial(Texture2D atlas)
        {
            var reference = Resources.Load<TMP_SpriteAsset>("Ark/Art/MemorySymbols");
            if (reference != null && reference.material != null)
            {
                var clone = new Material(reference.material) { name = "TooltipSymbolsMaterial", mainTexture = atlas };
                return clone;
            }
            Shader shader = Shader.Find("TextMeshPro/Sprite");
            if (shader == null) return null;
            return new Material(shader) { name = "TooltipSymbolsMaterial", mainTexture = atlas };
        }
    }
}
