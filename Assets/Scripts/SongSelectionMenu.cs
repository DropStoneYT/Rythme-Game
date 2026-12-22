using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Builds and controls the song and difficulty selection screens.
/// </summary>
public sealed class SongSelectionMenu : MonoBehaviour
{
    private const int FontSize = 36;
    private readonly Color panelColor = new Color(0.035f, 0.018f, 0.035f, 0.96f);
    private readonly Color cardColor = new Color(0.16f, 0.055f, 0.09f, 1f);
    private readonly Color buttonColor = new Color(0.31f, 0.095f, 0.13f, 1f);

    private SongDefinition[] songs;
    private string gameplaySceneName;
    private AudioSource menuAudioSource;
    private AudioClip menuSelectSound;
    private AudioClip hoverButtonSound;
    private GameObject panel;
    private GameObject songPage;
    private GameObject difficultyPage;
    private GameObject messagePage;
    private Text selectedSongLabel;
    private Text messageLabel;
    private SongDefinition selectedSong;

    /// <summary>
    /// Supplies menu content, scene routing, and UI audio dependencies before first use.
    /// </summary>
    public void Initialize(
        SongDefinition[] definitions,
        string targetGameplayScene,
        AudioSource audioSource,
        AudioClip selectSound,
        AudioClip hoverSound)
    {
        songs = definitions ?? new SongDefinition[0];
        gameplaySceneName = targetGameplayScene;
        menuAudioSource = audioSource;
        menuSelectSound = selectSound;
        hoverButtonSound = hoverSound;
        BuildUi();
        panel.SetActive(false);
    }

    /// <summary>
    /// Opens the song list and resets the selection sub-pages.
    /// </summary>
    public void Open()
    {
        if (panel == null)
        {
            return;
        }

        panel.SetActive(true);
        songPage.SetActive(true);
        difficultyPage.SetActive(false);
        messagePage.SetActive(false);
    }

    /// <summary>
    /// Creates the song, difficulty, and message pages using the main menu's shrine palette.
    /// </summary>
    private void BuildUi()
    {
        panel = CreateImage("Song Selection Panel", transform, panelColor, true).gameObject;
        StretchToParent(panel.GetComponent<RectTransform>());

        GameObject card = CreateImage("Song Selection Card", panel.transform, cardColor, false).gameObject;
        SetCenteredRect(card.GetComponent<RectTransform>(), Vector2.zero, new Vector2(1200f, 820f));
        CreateLabel("Song Selection Title", "Select a Song", card.transform, new Vector2(0f, 340f), new Vector2(800f, 70f), 56);

        songPage = new GameObject("Song List Page", typeof(RectTransform));
        songPage.transform.SetParent(card.transform, false);
        SetCenteredRect(songPage.GetComponent<RectTransform>(), new Vector2(0f, -10f), new Vector2(1050f, 570f));
        CreateSongList(songPage.transform);
        CreateTextButton("Song List Back", "Back", card.transform, new Vector2(0f, -335f), new Vector2(220f, 60f), Close);

        difficultyPage = new GameObject("Difficulty Page", typeof(RectTransform));
        difficultyPage.transform.SetParent(card.transform, false);
        SetCenteredRect(difficultyPage.GetComponent<RectTransform>(), new Vector2(0f, -10f), new Vector2(900f, 570f));
        selectedSongLabel = CreateLabel("Selected Song", string.Empty, difficultyPage.transform, new Vector2(0f, 190f), new Vector2(800f, 70f), 42);
        CreateTextButton("Easy", "Easy", difficultyPage.transform, new Vector2(0f, 70f), new Vector2(420f, 80f), () => SelectDifficulty(ChartDifficulty.Easy));
        CreateTextButton("Difficult", "Difficult", difficultyPage.transform, new Vector2(0f, -40f), new Vector2(420f, 80f), () => SelectDifficulty(ChartDifficulty.Difficult));
        CreateTextButton("Difficulty Back", "Back", difficultyPage.transform, new Vector2(0f, -190f), new Vector2(220f, 60f), Open);

        messagePage = new GameObject("Missing Chart Message", typeof(RectTransform));
        messagePage.transform.SetParent(card.transform, false);
        SetCenteredRect(messagePage.GetComponent<RectTransform>(), Vector2.zero, new Vector2(900f, 400f));
        Image messageBackground = CreateImage("Message Background", messagePage.transform, panelColor, true);
        StretchToParent(messageBackground.rectTransform);
        messageLabel = CreateLabel("Message", string.Empty, messagePage.transform, new Vector2(0f, 50f), new Vector2(800f, 100f), 36);
        CreateTextButton("Message Close", "Close", messagePage.transform, new Vector2(0f, -100f), new Vector2(220f, 60f), () => messagePage.SetActive(false));
        messagePage.SetActive(false);
    }

    /// <summary>
    /// Builds the scrollable song list and its matching warm-toned scrollbar.
    /// </summary>
    private void CreateSongList(Transform parent)
    {
        GameObject viewport = CreateImage("Song List Viewport", parent, new Color(0f, 0f, 0f, 0.15f), true).gameObject;
        SetCenteredRect(viewport.GetComponent<RectTransform>(), Vector2.zero, new Vector2(850f, 500f));
        viewport.AddComponent<RectMask2D>();

        GameObject content = new GameObject("Song List Content", typeof(RectTransform));
        content.transform.SetParent(viewport.transform, false);
        RectTransform contentRect = content.GetComponent<RectTransform>();
        contentRect.anchorMin = new Vector2(0f, 1f);
        contentRect.anchorMax = new Vector2(1f, 1f);
        contentRect.pivot = new Vector2(0.5f, 1f);
        contentRect.sizeDelta = new Vector2(0f, Mathf.Max(500f, songs.Length * 76f));

        for (int i = 0; i < songs.Length; i++)
        {
            SongDefinition definition = songs[i];
            string title = definition != null && !string.IsNullOrWhiteSpace(definition.DisplayTitle)
                ? definition.DisplayTitle
                : "Unavailable song";
            int index = i;
            Button button = CreateTextButton("Song " + i, title, content.transform, Vector2.zero, new Vector2(780f, 62f), () => SelectSong(index));
            RectTransform buttonRect = button.GetComponent<RectTransform>();
            buttonRect.anchorMin = new Vector2(0.5f, 1f);
            buttonRect.anchorMax = new Vector2(0.5f, 1f);
            buttonRect.anchoredPosition = new Vector2(0f, -8f - i * 76f);
        }

        GameObject scrollbarObject = CreateImage("Song List Scrollbar", parent, new Color(0.29f, 0.1f, 0.12f, 1f), true).gameObject;
        SetCenteredRect(scrollbarObject.GetComponent<RectTransform>(), new Vector2(455f, 0f), new Vector2(18f, 500f));
        Scrollbar scrollbar = scrollbarObject.AddComponent<Scrollbar>();
        Image handleImage = CreateImage("Handle", scrollbarObject.transform, new Color(0.83f, 0.49f, 0.25f, 1f), true);
        StretchToParent(handleImage.rectTransform);
        scrollbar.handleRect = handleImage.rectTransform;
        scrollbar.targetGraphic = handleImage;
        scrollbar.direction = Scrollbar.Direction.BottomToTop;

        ScrollRect scrollRect = viewport.AddComponent<ScrollRect>();
        scrollRect.content = contentRect;
        scrollRect.viewport = viewport.GetComponent<RectTransform>();
        scrollRect.vertical = true;
        scrollRect.horizontal = false;
        scrollRect.verticalScrollbar = scrollbar;
        scrollRect.movementType = ScrollRect.MovementType.Clamped;
        scrollRect.scrollSensitivity = 35f;
    }

    private void SelectSong(int index)
    {
        selectedSong = index >= 0 && index < songs.Length ? songs[index] : null;
        if (selectedSong == null || selectedSong.audioClip == null)
        {
            ShowMessage("This song is unavailable.");
            return;
        }

        selectedSongLabel.text = selectedSong.DisplayTitle;
        songPage.SetActive(false);
        difficultyPage.SetActive(true);
    }

    private void SelectDifficulty(ChartDifficulty difficulty)
    {
        if (!ChartStorage.Exists(selectedSong, difficulty))
        {
            ShowMessage("This difficulty hasn't been created yet!");
            return;
        }

        SongSelectionState.Set(selectedSong, difficulty);
        if (string.IsNullOrWhiteSpace(gameplaySceneName))
        {
            ShowMessage("A gameplay scene has not been assigned.");
            return;
        }
        if (!Application.CanStreamedLevelBeLoaded(gameplaySceneName))
        {
            ShowMessage("The gameplay scene is not available in Build Settings:\n" + gameplaySceneName);
            return;
        }

        SceneManager.LoadScene(gameplaySceneName);
    }

    private void ShowMessage(string message)
    {
        messageLabel.text = message;
        messagePage.SetActive(true);
    }

    private void Close()
    {
        panel.SetActive(false);
    }

    /// <summary>
    /// Creates a warm burgundy action button with gold rules and the existing menu hover behavior.
    /// </summary>
    private Button CreateTextButton(string name, string label, Transform parent, Vector2 position, Vector2 size, Action onClick)
    {
        Image image = CreateImage(name, parent, buttonColor, true);
        SetCenteredRect(image.rectTransform, position, size);
        Button button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.None;
        AddButtonFrame(image.transform, size);
        Text buttonLabel = CreateLabel("Label", label, image.transform, Vector2.zero, size, FontSize);
        buttonLabel.color = new Color(1f, 0.91f, 0.78f, 1f);
        button.onClick.AddListener(() => { PlaySelectSound(); onClick(); });
        image.gameObject.AddComponent<MenuButtonHover>().Configure(menuAudioSource, hoverButtonSound);
        return button;
    }

    /// <summary>
    /// Adds the fine gold rules and vermilion accent used by the main menu buttons.
    /// </summary>
    private static void AddButtonFrame(Transform parent, Vector2 size)
    {
        Color gold = new Color(0.83f, 0.57f, 0.32f, 0.9f);
        Image top = CreateImage("Gold Top Rule", parent, gold, false);
        SetCenteredRect(top.rectTransform, new Vector2(0f, size.y * 0.5f - 3f), new Vector2(size.x - 12f, 2f));
        Image bottom = CreateImage("Gold Bottom Rule", parent, gold, false);
        SetCenteredRect(bottom.rectTransform, new Vector2(0f, -size.y * 0.5f + 3f), new Vector2(size.x - 12f, 2f));
        Image accent = CreateImage("Vermilion Accent", parent, new Color(0.88f, 0.27f, 0.31f, 1f), false);
        SetCenteredRect(accent.rectTransform, new Vector2(-size.x * 0.5f + 8f, 0f), new Vector2(4f, size.y - 20f));
    }

    private void PlaySelectSound()
    {
        if (menuAudioSource != null && menuSelectSound != null)
        {
            menuAudioSource.PlayOneShot(menuSelectSound);
        }
    }

    private static Image CreateImage(string name, Transform parent, Color color, bool raycastTarget)
    {
        GameObject imageObject = new GameObject(name, typeof(RectTransform), typeof(Image));
        imageObject.transform.SetParent(parent, false);
        Image image = imageObject.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = raycastTarget;
        return image;
    }

    private static Text CreateLabel(string name, string value, Transform parent, Vector2 position, Vector2 size, int fontSize)
    {
        GameObject labelObject = new GameObject(name, typeof(RectTransform), typeof(Text));
        labelObject.transform.SetParent(parent, false);
        SetCenteredRect(labelObject.GetComponent<RectTransform>(), position, size);
        Text text = labelObject.GetComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.text = value;
        text.fontSize = fontSize;
        text.color = Color.white;
        text.alignment = TextAnchor.MiddleCenter;
        text.raycastTarget = false;
        return text;
    }

    private static void SetCenteredRect(RectTransform rectTransform, Vector2 position, Vector2 size)
    {
        rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
        rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        rectTransform.pivot = new Vector2(0.5f, 0.5f);
        rectTransform.anchoredPosition = position;
        rectTransform.sizeDelta = size;
    }

    private static void StretchToParent(RectTransform rectTransform)
    {
        rectTransform.anchorMin = Vector2.zero;
        rectTransform.anchorMax = Vector2.one;
        rectTransform.offsetMin = Vector2.zero;
        rectTransform.offsetMax = Vector2.zero;
    }
}
