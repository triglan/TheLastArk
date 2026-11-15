using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TheLastArk.UI
{
    public static class HudCanvasUtility
    {
        public static Canvas FindOverlayCanvas()
        {
            var hud = GameObject.Find("TopBarCanvas") ?? GameObject.Find("ExplorationHUD");
            var host = hud != null ? hud.GetComponentInParent<Canvas>()?.rootCanvas : null;
            if (CanHostControls(host)) return host;

            // A tooltip can be the first Canvas returned even after the pointer leaves it.
            // Only consider scene UI that can actually receive pointer events.
            var scene = SceneManager.GetActiveScene();
            foreach (var canvas in Object.FindObjectsOfType<Canvas>())
                if (canvas.gameObject.scene == scene && CanHostControls(canvas)) return canvas;
            return null;
        }

        private static bool CanHostControls(Canvas canvas)
            => canvas != null && canvas.isActiveAndEnabled && canvas.isRootCanvas
                && canvas.renderMode == RenderMode.ScreenSpaceOverlay
                && canvas.TryGetComponent<GraphicRaycaster>(out var raycaster) && raycaster.isActiveAndEnabled;
    }
}
