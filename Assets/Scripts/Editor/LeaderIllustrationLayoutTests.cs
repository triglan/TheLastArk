using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using TheLastArk.Character;

public class LeaderIllustrationLayoutTests
{
    private GameObject root;
    [TearDown] public void Cleanup() { if (root != null) Object.DestroyImmediate(root); }

    [Test] public void AllCurrentLeadersKeepSameFacePositionAndSizeWithoutMovingBars()
    {
        root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Main Character.prefab"));
        var view = root.GetComponent<CharacterView>();
        var rect = view.displayImage.rectTransform;
        rect.sizeDelta = new Vector2(318, 560);
        Vector3 barPosition = view.barUI.hpSlider.transform.parent.localPosition;
        Vector2? previousFace = null;
        float? previousSize = null;
        int checkedCount = 0;
        foreach (var data in Resources.LoadAll<CharacterData>("Characters/Player/Data"))
        {
            if (data.isEnemy || data.standingSprite == null) continue;
            view.UpdateVisual(new CharacterStatus(data));
            Rect source = data.standingSprite.rect, face = data.PortraitCropRect;
            Vector2 drawn = EnemyIllustrationLayout.FittedSize(rect.rect.size, data.standingSprite, true);
            Vector2 focus = new Vector2((face.center.x - source.x) / source.width, (face.center.y - source.y) / source.height);
            Vector2 position = rect.anchoredPosition + Vector2.Scale(Vector2.Scale(focus - rect.pivot, drawn), rect.localScale);
            float size = face.height / source.height * drawn.y * rect.localScale.y;
            if (previousFace.HasValue) Assert.That(Vector2.Distance(previousFace.Value, position), Is.LessThan(.01f), data.characterName);
            if (previousSize.HasValue) Assert.That(Mathf.Abs(previousSize.Value - size), Is.LessThan(.01f), data.characterName);
            Assert.AreEqual(barPosition, view.barUI.hpSlider.transform.parent.localPosition);
            Assert.AreSame(data.standingSprite, view.displayImage.sprite);
            Assert.IsTrue(view.displayImage.preserveAspect);
            Vector2 firstPosition = rect.anchoredPosition;
            Vector3 firstScale = rect.localScale;
            view.UpdateVisual(new CharacterStatus(data));
            Assert.AreEqual(firstPosition, rect.anchoredPosition);
            Assert.AreEqual(firstScale, rect.localScale);
            previousFace = position; previousSize = size; checkedCount++;
        }
        Assert.GreaterOrEqual(checkedCount, 7);
    }

    [Test] public void CompanionPortraitKeepsItsExistingLayout()
    {
        root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Sub Character.prefab"));
        var view = root.GetComponent<CharacterView>();
        Vector2 position = view.displayImage.rectTransform.anchoredPosition;
        Vector3 scale = view.displayImage.rectTransform.localScale;
        var data = Resources.Load<CharacterData>("Characters/Player/Data/Archmage_Data");
        view.UpdateVisual(new CharacterStatus(data));
        Assert.AreEqual(position, view.displayImage.rectTransform.anchoredPosition);
        Assert.AreEqual(scale, view.displayImage.rectTransform.localScale);
        Assert.AreSame(data.PortraitSprite, view.displayImage.sprite);
    }
}
