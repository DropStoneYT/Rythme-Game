using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class PlaceholderGameplayDisplay : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterSceneLoadHandler()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == "PlaceholderGameplay")
        {
            GameObject display = new GameObject("Placeholder Gameplay Display");
            display.AddComponent<PlaceholderGameplayDisplay>();
        }
    }

    private void Awake()
    {
        GameObject canvasObject = new GameObject("Placeholder Gameplay Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        Text label = CreateLabel(canvasObject.transform);
        SongDefinition song = SongSelectionState.SelectedSong;
        string title = song != null ? song.DisplayTitle : "No song selected";
        string difficulty = song != null ? SongSelectionState.SelectedDifficulty.ToString() : "Unknown";
        label.text = title + "\n" + difficulty + "\n\nPlaceholder gameplay scene";

        Button backButton = CreateButton(canvasObject.transform);
        backButton.onClick.AddListener(() => SceneManager.LoadScene("SampleScene"));
    }

    private static Text CreateLabel(Transform parent)
    {
        GameObject labelObject = new GameObject("Selection Details", typeof(RectTransform), typeof(Text));
        labelObject.transform.SetParent(parent, false);
        RectTransform rect = labelObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(1000f, 300f);
        Text text = labelObject.GetComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = 48;
        text.color = Color.white;
        text.alignment = TextAnchor.MiddleCenter;
        return text;
    }

    private static Button CreateButton(Transform parent)
    {
        GameObject buttonObject = new GameObject("Back", typeof(RectTransform), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(parent, false);
        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(0f, -250f);
        rect.sizeDelta = new Vector2(240f, 70f);
        Image image = buttonObject.GetComponent<Image>();
        image.color = new Color(0.19f, 0.37f, 0.55f, 1f);
        Button button = buttonObject.GetComponent<Button>();
        GameObject labelObject = new GameObject("Label", typeof(RectTransform), typeof(Text));
        labelObject.transform.SetParent(buttonObject.transform, false);
        RectTransform labelRect = labelObject.GetComponent<RectTransform>();
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;
        Text label = labelObject.GetComponent<Text>();
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.text = "Back";
        label.fontSize = 36;
        label.color = Color.white;
        label.alignment = TextAnchor.MiddleCenter;
        return button;
    }
}
