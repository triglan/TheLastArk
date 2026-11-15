using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEditor.TestTools;
using UnityEngine.TestTools;
using UnityEngine.UI;
using TheLastArk.UI;

public class BattleHoverTooltipTests
{
    private GameObject source, hud, camera;
    private static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    [TearDown] public void Cleanup()
    {
        if (source != null) Object.DestroyImmediate(source);
        if (hud != null) Object.DestroyImmediate(hud);
        if (camera != null) Object.DestroyImmediate(camera);
        var overlay = GameObject.Find("Battle Tooltip Canvas");
        if (overlay != null) Object.DestroyImmediate(overlay);
    }

    [Test]
    public void OpeningManagementAfterHoverUsesTheInteractiveExplorationHud()
    {
        hud = new GameObject("MapCanvas", typeof(Canvas), typeof(GraphicRaycaster));
        var mapCanvas = hud.GetComponent<Canvas>();
        mapCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var header = new GameObject("ExplorationHUD", typeof(RectTransform));
        header.transform.SetParent(hud.transform, false);
        var pen = header.AddComponent<BattleHoverTooltip>();
        pen.SetContent("연필");
        pen.OnPointerEnter(null);
        pen.OnPointerExit(null);

        Assert.IsNotNull(GameObject.Find("Battle Tooltip Canvas"));
        Assert.AreSame(mapCanvas, HudCanvasUtility.FindOverlayCanvas());
    }

    [TestCase(RenderMode.ScreenSpaceCamera)]
    [TestCase(RenderMode.ScreenSpaceOverlay)]
    public void TooltipStaysAboveOverlayTrayAndReusesPanelAfterHide(RenderMode mode)
    {
        camera = new GameObject("Tooltip test camera", typeof(Camera));
        var cam = camera.GetComponent<Camera>();
        cam.orthographic = true; cam.orthographicSize = 540;
        cam.transform.position = new Vector3(0, 0, -100);
        source = new GameObject("Character canvas", typeof(RectTransform), typeof(Canvas));
        var sourceCanvas = source.GetComponent<Canvas>();
        sourceCanvas.renderMode = mode;
        sourceCanvas.worldCamera = cam; sourceCanvas.planeDistance = 5;
        hud = new GameObject("Test command canvas", typeof(RectTransform), typeof(Canvas));
        var commandCanvas = hud.GetComponent<Canvas>();
        commandCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        commandCanvas.sortingOrder = 100;
        var icon = new GameObject("Capacitor", typeof(RectTransform), typeof(Image), typeof(BattleHoverTooltip));
        icon.transform.SetParent(source.transform, false);
        var rect = icon.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(1, 0);
        rect.anchoredPosition = new Vector2(-18, 18);
        var tooltip = icon.GetComponent<BattleHoverTooltip>();
        tooltip.SetContent("축전 2 / 10\n자기 턴 시작 시 +2\n보호막으로 피해를 흡수하면 축전 획득\n전투마다 초기화");
        tooltip.OnPointerEnter(null);
        var panel = (RectTransform)typeof(BattleHoverTooltip).GetField("panel", Private).GetValue(tooltip);
        var canvas = panel.GetComponentInParent<Canvas>();
        Assert.AreEqual(RenderMode.ScreenSpaceOverlay, canvas.renderMode);
        Assert.Greater(canvas.sortingOrder, commandCanvas.sortingOrder);
        Assert.AreNotSame(sourceCanvas, canvas);
        Assert.IsNull(canvas.GetComponent<GraphicRaycaster>());
        foreach (var graphic in panel.GetComponentsInChildren<Graphic>()) Assert.IsFalse(graphic.raycastTarget);
        var host = (RectTransform)canvas.transform;
        Assert.GreaterOrEqual(panel.anchoredPosition.x, host.rect.xMin);
        Assert.LessOrEqual(panel.anchoredPosition.x + panel.rect.width, host.rect.xMax);
        Assert.GreaterOrEqual(panel.anchoredPosition.y - panel.rect.height, host.rect.yMin);
        Assert.LessOrEqual(panel.anchoredPosition.y, host.rect.yMax);
        tooltip.OnPointerExit(null);
        Assert.IsFalse(panel.gameObject.activeSelf);
        tooltip.OnPointerEnter(null);
        Assert.AreSame(panel, typeof(BattleHoverTooltip).GetField("panel", Private).GetValue(tooltip));
        Assert.IsTrue(panel.gameObject.activeSelf);
        Assert.Greater(canvas.sortingOrder, commandCanvas.sortingOrder);
        // Runtime MonoBehaviour callbacks are not invoked by SetActive in Edit Mode.
        if (Application.isPlaying)
        {
            icon.SetActive(false);
            Assert.IsFalse(panel.gameObject.activeSelf);
        }
    }

    [Test]
    public void LongBookFitsAtEveryScreenCornerAndShortStatShrinks()
    {
        var data = Resources.Load<CharacterData>("Characters/Player/Data/Doomsayer_Data");
        source = new GameObject("Hover source", typeof(RectTransform));
        var hover = source.AddComponent<BattleHoverTooltip>();
        hover.SetContent("예언서\n" + data.passiveSkill.levels[1].description);
        hover.OnPointerEnter(null);
        var panel = (RectTransform)typeof(BattleHoverTooltip).GetField("panel", Private).GetValue(hover);
        var driver = panel.parent.GetComponent("HoverTooltipPanel");
        var text = panel.GetComponentInChildren<TMPro.TextMeshProUGUI>();
        text.ForceMeshUpdate();
        Assert.IsFalse(text.isTextTruncated);
        Assert.IsNotNull(panel.Find("CommonFrame").GetComponent<Image>().sprite);
        var bounds = ((RectTransform)panel.parent).rect;
        foreach (var point in new[] { Vector2.zero, new Vector2(Screen.width,0), new Vector2(0,Screen.height), new Vector2(Screen.width,Screen.height) })
        {
            driver.GetType().GetMethod("Follow", Private).Invoke(driver, new object[] { point });
            Assert.GreaterOrEqual(panel.anchoredPosition.x, bounds.xMin);
            Assert.LessOrEqual(panel.anchoredPosition.x + panel.rect.width, bounds.xMax);
            Assert.GreaterOrEqual(panel.anchoredPosition.y - panel.rect.height, bounds.yMin);
            Assert.LessOrEqual(panel.anchoredPosition.y, bounds.yMax);
        }
        var book = panel.rect.size;
        hover.SetContent("공격력 7");
        Assert.Less(panel.rect.width, book.x);
        Assert.Less(panel.rect.height, book.y);
    }

    [UnityTest]
    public IEnumerator TooltipAlsoHidesWhenCharacterIsDisabledInPlayMode()
    {
        yield return new EnterPlayMode();
        TooltipStaysAboveOverlayTrayAndReusesPanelAfterHide(RenderMode.ScreenSpaceCamera);
        Cleanup();
        yield return new ExitPlayMode();
    }
}
