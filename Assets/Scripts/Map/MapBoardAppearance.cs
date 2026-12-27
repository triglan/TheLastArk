using UnityEngine;

/// <summary>Artwork and node spacing used by the exploration and in-battle maps.</summary>
public sealed class MapBoardAppearance : ScriptableObject
{
    public Sprite background, start, combat, elite, eventNode, rest, boss;
    public float nodeSize;
    public Vector2 spacing;
}
