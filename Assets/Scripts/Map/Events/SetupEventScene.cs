using TheLastArk.Map.Events;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

public class SetupEventScene : MonoBehaviour
{
    private void Start()
    {
        var currentEvent = EventManager.Instance.CurrentEvent;
        if (currentEvent == null)
        {
            Debug.LogError("[SetupEventScene] 현재 이벤트가 없습니다! 맵으로 돌아갑니다.");
            SceneManager.LoadScene("MapScene");
            return;
        }

        var camera = Camera.main;
        if (camera == null)
        {
            camera = new GameObject("Main Camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
        }
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = TheLastArk.UI.ManagementTheme.Background;
        if (FindObjectOfType<EventSystem>() == null)
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

        EventPopupUI.Show(currentEvent, () => SceneManager.LoadScene("MapScene"), null);
    }
}
