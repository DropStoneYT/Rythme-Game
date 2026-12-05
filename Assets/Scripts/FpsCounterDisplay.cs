using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Shows the current frame rate on a screen-space canvas while F1 is held.
/// </summary>
[RequireComponent(typeof(Canvas))]
public sealed class FpsCounterDisplay : MonoBehaviour
{
    private Text fpsLabel;

    /// <summary>
    /// Creates the FPS label and applies a frame-rate cap based on the active display refresh rate.
    /// </summary>
    private void Awake()
    {
        QualitySettings.vSyncCount = 1;
        DisplayInfo activeDisplay = Screen.mainWindowDisplayInfo;
        double refreshRate = activeDisplay.refreshRate.value;
        bool usingDesktopResolutionFallback = false;
        if (double.IsNaN(refreshRate) || double.IsInfinity(refreshRate) || refreshRate < 1d)
        {
            refreshRate = Screen.currentResolution.refreshRateRatio.value;
            usingDesktopResolutionFallback = true;
        }

        if (double.IsNaN(refreshRate) || double.IsInfinity(refreshRate) || refreshRate < 1d)
        {
            Debug.LogWarning("Could not read a valid display refresh rate; retaining vertical sync.", this);
        }
        else
        {
            int frameRateCap = Mathf.RoundToInt((float)refreshRate);
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = frameRateCap;
            string displayDescription = usingDesktopResolutionFallback
                ? "the desktop resolution fallback"
                : "display " + activeDisplay.name;
            if (usingDesktopResolutionFallback)
            {
                Debug.LogWarning("Could not read the active monitor refresh rate; using the desktop resolution instead.",
                    this);
            }
            Debug.Log("FPS cap set to " + frameRateCap + " based on " + displayDescription + " at "
                + refreshRate.ToString("0.##") + " Hz.", this);
        }

        GameObject labelObject = new GameObject("FPS Counter", typeof(RectTransform), typeof(Text));
        labelObject.transform.SetParent(transform, false);
        RectTransform labelRect = labelObject.GetComponent<RectTransform>();
        labelRect.anchorMin = new Vector2(1f, 0f);
        labelRect.anchorMax = new Vector2(1f, 0f);
        labelRect.pivot = new Vector2(1f, 0f);
        labelRect.anchoredPosition = new Vector2(-20f, 20f);
        labelRect.sizeDelta = new Vector2(180f, 40f);

        fpsLabel = labelObject.GetComponent<Text>();
        fpsLabel.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        fpsLabel.fontSize = 24;
        fpsLabel.color = Color.white;
        fpsLabel.alignment = TextAnchor.MiddleRight;
        fpsLabel.raycastTarget = false;
        fpsLabel.text = "FPS: --";
        fpsLabel.gameObject.SetActive(false);
    }

    /// <summary>
    /// Updates the displayed frame rate while F1 is held.
    /// </summary>
    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        bool showFps = keyboard != null && keyboard.f1Key.isPressed;
        if (fpsLabel.gameObject.activeSelf != showFps)
        {
            fpsLabel.gameObject.SetActive(showFps);
        }
        if (showFps && Time.unscaledDeltaTime > 0f)
        {
            fpsLabel.text = "FPS: " + Mathf.RoundToInt(1f / Time.unscaledDeltaTime);
        }
    }
}
