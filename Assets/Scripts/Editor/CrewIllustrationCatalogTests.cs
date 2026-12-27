using NUnit.Framework;
using TheLastArk.UI;
using UnityEditor;
using UnityEngine;

public class CrewIllustrationCatalogTests
{
    [TestCase("Guardian", "이지스")]
    [TestCase("Doomsayer", "누멘")]
    public void IllustrationIsIncludedAsABuildDependency(string characterKey, string illustrationName)
    {
        var character = Resources.Load<CharacterData>($"Characters/Player/Data/{characterKey}_Data");
        var catalog = Resources.Load<CrewIllustrationCatalog>("UI/CrewIllustrations");
        string path = $"Assets/Sprites/Backgrounds/{illustrationName}.png";
        // The Editor can also find loose images on disk, masking a broken player-build reference.
        CollectionAssert.Contains(AssetDatabase.GetDependencies(AssetDatabase.GetAssetPath(catalog)), path);
        Assert.That(CrewIllustrationCatalog.Resolve(character, out _, out _), Is.SameAs(AssetDatabase.LoadAssetAtPath<Sprite>(path)));
    }
}
