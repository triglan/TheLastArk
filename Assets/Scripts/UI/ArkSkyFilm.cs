using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace TheLastArk.UI
{
    [RequireComponent(typeof(RawImage), typeof(VideoPlayer))]
    public sealed class ArkSkyFilm : MonoBehaviour
    {
        private VideoPlayer player;
        private RawImage screen;
        private Image poster;

        private void Awake()
        {
            screen = GetComponent<RawImage>();
            screen.enabled = false;
            screen.raycastTarget = false;
            poster = transform.parent.GetComponent<Image>();
            player = GetComponent<VideoPlayer>();
            player.playOnAwake = false;
            player.renderMode = VideoRenderMode.APIOnly;
            player.audioOutputMode = VideoAudioOutputMode.None;
            player.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
            player.waitForFirstFrame = true;
            player.isLooping = true;
            player.clip = Resources.Load<VideoClip>("Ark/Art/GalaxyCurrent");
            player.frameReady += ShowFirstFrame;
            player.errorReceived += OnPlaybackError;
        }

        private void OnEnable()
        {
            if (player.clip == null) return;
            player.sendFrameReadyEvents = true;
            player.Play();
        }

        private void ShowFirstFrame(VideoPlayer source, long frame)
        {
            if (!isActiveAndEnabled || source.texture == null) return;
            screen.texture = source.texture;
            screen.enabled = true;
            poster.enabled = false;
            source.sendFrameReadyEvents = false;
        }

        private void OnPlaybackError(VideoPlayer source, string message)
        {
            ShowPoster();
            Debug.LogWarning("Ark galaxy video: " + message, this);
        }

        private void OnDisable()
        {
            player.sendFrameReadyEvents = false;
            player.Stop();
            ShowPoster();
        }

        private void ShowPoster()
        {
            screen.enabled = false;
            screen.texture = null;
            poster.enabled = true;
        }

        private void OnDestroy()
        {
            if (player == null) return;
            player.frameReady -= ShowFirstFrame;
            player.errorReceived -= OnPlaybackError;
        }
    }
}
