using NUnit.Framework;
using TheLastArk.UI;
using UnityEngine;
using UnityEngine.UI;

public class CrewPortraitGridLayoutTests
{
    private RectTransform viewport;
    private RectTransform content;
    private ScrollRect scroll;
    private CrewPortraitGridLayout layout;
    private GridLayoutGroup grid;

    [SetUp]
    public void SetUp()
    {
        viewport = new GameObject("Viewport", typeof(RectTransform), typeof(ScrollRect)).GetComponent<RectTransform>();
        viewport.sizeDelta = new Vector2(590, 580);
        scroll = viewport.GetComponent<ScrollRect>();
        scroll.enabled = false;
        content = new GameObject("Grid", typeof(RectTransform), typeof(GridLayoutGroup)).GetComponent<RectTransform>();
        content.SetParent(viewport, false);
        grid = content.GetComponent<GridLayoutGroup>();
        layout = content.gameObject.AddComponent<CrewPortraitGridLayout>();
    }

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(viewport.gameObject);

    private RectTransform AddCards(int count)
    {
        for (int i = 0; i < count; i++)
            new GameObject("Card", typeof(RectTransform)).transform.SetParent(content, false);
        return (RectTransform)content.GetChild(content.childCount - 1);
    }

    [Test]
    public void TenCardsFitInTwoRowsIncludingPreviouslyHiddenPage()
    {
        var last = AddCards(10);
        var group = last.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0;
        group.interactable = group.blocksRaycasts = false;
        last.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        layout.Configure(viewport, scroll);
        LayoutRebuilder.ForceRebuildLayoutImmediate(content);

        Assert.IsTrue(scroll.enabled && scroll.vertical && !scroll.horizontal);
        Assert.AreEqual(5, grid.constraintCount);
        Assert.AreEqual(1f, group.alpha);
        Assert.IsTrue(group.interactable && group.blocksRaycasts);
        Assert.AreEqual(content.GetChild(4).localPosition.x, last.localPosition.x, .01f);
        Assert.AreEqual(content.GetChild(5).localPosition.y, last.localPosition.y, .01f);
        Assert.AreEqual(viewport.rect.height, content.rect.height, .01f);
    }

    [Test]
    public void OverflowRevealsLastRowWithoutJumpingWhenSelectingVisibleNeighbour()
    {
        var last = AddCards(25);
        layout.Configure(viewport, scroll);
        layout.EnsureVisible(last);
        float bottom = content.rect.height - viewport.rect.height;
        Assert.Greater(bottom, 0);
        Assert.AreEqual(bottom, content.anchoredPosition.y, .01f);
        layout.Configure(viewport, scroll);
        layout.EnsureVisible((RectTransform)content.GetChild(19));
        Assert.AreEqual(bottom, content.anchoredPosition.y, .01f);
        layout.EnsureVisible((RectTransform)content.GetChild(0));
        Assert.AreEqual(0, content.anchoredPosition.y, .01f);
    }

    [Test]
    public void ShrinkingRosterClampsScrollAndIgnoresInactiveCards()
    {
        var last = AddCards(24);
        layout.Configure(viewport, scroll);
        layout.EnsureVisible(last);
        for (int i = 0; i < 14; i++) content.GetChild(i).gameObject.SetActive(false);
        layout.ApplyLayout();
        layout.EnsureVisible(last);
        Assert.AreEqual(0, content.anchoredPosition.y, .01f);
        Assert.AreEqual(viewport.rect.height, content.rect.height, .01f);
    }
}
