using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// Builds the main menu, options panel, and song-selection entry point.
/// </summary>
public sealed class MainMenuDisplay : MonoBehaviour
{
    private const int MenuFontSize = 36;

    [SerializeField] private Sprite startSprite;
    [SerializeField] private Sprite optionsSprite;
    [SerializeField] private Sprite leaveSprite;
    [SerializeField] private Sprite gensokyosBandSprite;
    [SerializeField] private Sprite fumoSprite;
    [SerializeField] private AudioClip menuSelectSound;
    [SerializeField] private AudioClip hoverButtonSound;
    [SerializeField] private AudioClip volumeTestSound;
    [SerializeField] private AudioClip menuBackgroundMusic;
    [SerializeField] private SongDefinition[] songs = new SongDefinition[0];
    [SerializeField] private string gameplaySceneName = "PlaceholderGameplay";

    private Text[] keyBindingTexts;
    private Button[] changeKeyButtons;
    private bool waitingForKey;
    private ChartEditorKeyBinding activeKeyBinding;
    private AudioSource menuAudioSource;
    private GameObject creditsPopup;
    private float creditsPopupUntil;

    /// <summary>
    /// Initializes menu audio, creates the main menu UI, and adds the FPS counter.
    /// </summary>
    private void Awake()
    {
        AudioListener.volume = GameOptionsSettings.MasterVolume;

        if (startSprite == null || optionsSprite == null || leaveSprite == null)
        {
            Debug.LogError("Main menu sprites are not assigned.", this);
            return;
        }

        var canvasObject = new GameObject("Main Menu Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        canvasObject.AddComponent<GraphicRaycaster>();
        menuAudioSource = canvasObject.AddComponent<AudioSource>();
        menuAudioSource.playOnAwake = false;
        menuAudioSource.spatialBlend = 0f;

        if (menuBackgroundMusic == null)
        {
            Debug.LogError("Main menu background music is not assigned on MainMenuDisplay.", this);
        }
        else
        {
            AudioSource backgroundMusicSource = canvasObject.AddComponent<AudioSource>();
            backgroundMusicSource.playOnAwake = false;
            backgroundMusicSource.spatialBlend = 0f;
            backgroundMusicSource.loop = true;
            backgroundMusicSource.clip = menuBackgroundMusic;
            backgroundMusicSource.Play();
        }

        if (menuSelectSound == null || hoverButtonSound == null || volumeTestSound == null)
        {
            Debug.LogError("Menu select, hover, and volume test sounds must be assigned on MainMenuDisplay.", this);
        }

        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var background = CreateImage("Background", null, canvasObject.transform);
        background.color = new Color(0.055f, 0.07f, 0.12f, 1f);
        StretchToParent(background.rectTransform);
        CreateTopRightDecorations(canvasObject.transform);
        ShowMenuMusicCredits(canvasObject.transform);

        EnsureEventSystem();
        // Create menu buttons
        Button startButton = CreateMenuImage("Start", startSprite, canvasObject.transform, 300f, false);
        CreateMenuImage("Options", optionsSprite, canvasObject.transform, 0f, false);
        CreateMenuImage("Leave", leaveSprite, canvasObject.transform, -300f, true);
        CreateOptionsPanel(canvasObject.transform);
        SongSelectionMenu songSelectionMenu = canvasObject.AddComponent<SongSelectionMenu>();
        songSelectionMenu.Initialize(songs, gameplaySceneName, menuAudioSource, menuSelectSound, hoverButtonSound);
        startButton.onClick.AddListener(songSelectionMenu.Open);
        canvasObject.AddComponent<FpsCounterDisplay>();
    }

    /// <summary>
    /// Captures one Input System key press and prevents that same press from reaching editor input.
    /// </summary>
    private void Update()
    {
        if (creditsPopup != null && Time.unscaledTime >= creditsPopupUntil)
        {
            creditsPopup.SetActive(false);
        }

        if (!waitingForKey)
        {
            return;
        }

        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            return;
        }

        for (int i = 0; i < keyboard.allKeys.Count; i++)
        {
            var control = keyboard.allKeys[i];
            if (control.wasPressedThisFrame && control.keyCode != Key.None)
            {
                // The key capture is shared with the editor so the chosen key cannot trigger gameplay.
                GameOptionsSettings.SetKey(activeKeyBinding, control.keyCode);
                GameOptionsSettings.KeyCapturedFrame = Time.frameCount;
                keyBindingTexts[(int)activeKeyBinding].text = control.keyCode.ToString();
                FinishKeyCapture();
                return;
            }
        }
    }

    /// <summary>
    /// Shows the main-menu background music credits in the top-right popup.
    /// </summary>
    private void ShowMenuMusicCredits(Transform parent)
    {
        Image popupBackground = CreateImage("Credits Popup", null, parent);
        popupBackground.color = new Color(0.055f, 0.07f, 0.12f, 0.95f);
        RectTransform popupRect = popupBackground.rectTransform;
        popupRect.anchorMin = Vector2.one;
        popupRect.anchorMax = Vector2.one;
        popupRect.pivot = Vector2.one;
        popupRect.anchoredPosition = new Vector2(-24f, -24f);
        popupRect.sizeDelta = new Vector2(430f, 120f);

        Text popupText = CreateLabel(
            "Credits Popup Text",
            "Remix creator: RoboticWisp\nOriginal creator: Team Shanghai Alice/ZUN",
            popupBackground.transform,
            Vector2.zero,
            popupRect.sizeDelta - new Vector2(32f, 16f),
            22,
            TextAnchor.MiddleRight);
        popupText.horizontalOverflow = HorizontalWrapMode.Wrap;
        popupText.verticalOverflow = VerticalWrapMode.Overflow;
        creditsPopup = popupBackground.gameObject;
        creditsPopupUntil = Time.unscaledTime + 3f;
    }

    /// <summary>
    /// Builds the Options UI beside the existing menu so the current menu assets and navigation remain intact.
    /// </summary>
    private void CreateOptionsPanel(Transform parent)
    {
        var panel = CreateImage("Options Panel", null, parent);
        panel.gameObject.SetActive(false);
        panel.color = new Color(0.055f, 0.07f, 0.12f, 0.97f);
        panel.raycastTarget = true;
        StretchToParent(panel.rectTransform);

        var card = CreateImage("Options Card", null, panel.transform);
        card.color = new Color(0.11f, 0.14f, 0.21f, 1f);
        SetCenteredRect(card.rectTransform, Vector2.zero, new Vector2(1120f, 720f));

        CreateLabel("Options Title", "Options", card.transform, new Vector2(0f, 285f), new Vector2(700f, 80f), 56);
        CreateLabel("Volume Label", "Master Volume", card.transform, new Vector2(-370f, 150f), new Vector2(320f, 60f), MenuFontSize, TextAnchor.MiddleLeft);

        var sliderObject = new GameObject("Master Volume Slider", typeof(RectTransform), typeof(Image));
        sliderObject.transform.SetParent(card.transform, false);
        SetCenteredRect(sliderObject.GetComponent<RectTransform>(), new Vector2(80f, 150f), new Vector2(500f, 28f));
        var sliderTarget = sliderObject.GetComponent<Image>();
        sliderTarget.color = new Color(0f, 0f, 0f, 0f);
        sliderTarget.raycastTarget = true;

        var sliderTrack = CreateImage("Track", null, sliderObject.transform);
        sliderTrack.color = new Color(0.24f, 0.29f, 0.38f, 1f);
        StretchToParent(sliderTrack.rectTransform);

        var fillArea = new GameObject("Fill Area", typeof(RectTransform));
        fillArea.transform.SetParent(sliderObject.transform, false);
        StretchToParent(fillArea.GetComponent<RectTransform>());
        var fill = CreateImage("Fill", null, fillArea.transform);
        fill.color = new Color(0.3f, 0.67f, 0.95f, 1f);
        StretchToParent(fill.rectTransform);

        var handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
        handleArea.transform.SetParent(sliderObject.transform, false);
        StretchToParent(handleArea.GetComponent<RectTransform>());
        var handle = CreateImage("Handle", null, handleArea.transform);
        handle.color = Color.white;
        handle.raycastTarget = true;
        SetCenteredRect(handle.rectTransform, Vector2.zero, new Vector2(30f, 44f));

        sliderObject.SetActive(false);
        var slider = sliderObject.AddComponent<Slider>();
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.wholeNumbers = false;
        slider.direction = Slider.Direction.LeftToRight;
        slider.transition = Selectable.Transition.None;
        slider.targetGraphic = sliderTarget;
        slider.handleRect = handle.rectTransform;
        slider.fillRect = fill.rectTransform;
        sliderObject.SetActive(true);

        // Play the preview after the pointer releases the slider so it reflects the final volume.
        var sliderEvents = sliderObject.AddComponent<EventTrigger>();
        sliderEvents.triggers = new System.Collections.Generic.List<EventTrigger.Entry>();
        var releaseEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
        releaseEntry.callback.AddListener(eventData =>
        {
            var pointerEvent = eventData as PointerEventData;
            if (pointerEvent != null && pointerEvent.button == PointerEventData.InputButton.Left)
            {
                PlayVolumeTestSound();
            }
        });
        sliderEvents.triggers.Add(releaseEntry);

        Text volumeText = CreateLabel("Volume Percentage", "100%", card.transform, new Vector2(410f, 150f), new Vector2(130f, 60f), MenuFontSize);
        slider.SetValueWithoutNotify(GameOptionsSettings.MasterVolume);
        volumeText.text = FormatVolume(slider.value);
        slider.onValueChanged.AddListener(value =>
        {
            GameOptionsSettings.MasterVolume = value;
            AudioListener.volume = value;
            volumeText.text = FormatVolume(value);
        });

        CreateLabel("Chart Editor Toggle Label", "Enable Chart Editor", card.transform, new Vector2(-220f, 35f), new Vector2(500f, 60f), MenuFontSize, TextAnchor.MiddleLeft);
        var toggleObject = new GameObject("Enable Chart Editor Toggle", typeof(RectTransform), typeof(Image), typeof(Toggle));
        toggleObject.transform.SetParent(card.transform, false);
        SetCenteredRect(toggleObject.GetComponent<RectTransform>(), new Vector2(170f, 35f), new Vector2(42f, 42f));
        var toggleBackground = toggleObject.GetComponent<Image>();
        toggleBackground.color = new Color(0.24f, 0.29f, 0.38f, 1f);
        toggleBackground.raycastTarget = true;
        var checkmark = CreateImage("Checkmark", null, toggleObject.transform);
        checkmark.color = new Color(0.3f, 0.82f, 0.55f, 1f);
        SetCenteredRect(checkmark.rectTransform, Vector2.zero, new Vector2(26f, 26f));
        var editorToggle = toggleObject.GetComponent<Toggle>();
        editorToggle.targetGraphic = toggleBackground;
        editorToggle.graphic = checkmark;
        editorToggle.SetIsOnWithoutNotify(GameOptionsSettings.ChartEditorEnabled);
        editorToggle.onValueChanged.AddListener(value =>
        {
            PlayMenuSelectSound();
            GameOptionsSettings.ChartEditorEnabled = value;
        });
        AddHoverSound(toggleObject.gameObject);

        CreateLabel("Key Bindings Title", "Key Bindings", card.transform, new Vector2(0f, -35f), new Vector2(700f, 48f), MenuFontSize);
        CreateKeyBindingSection(card.transform);

        var backButton = CreateTextButton("Back Button", "Back", card.transform, new Vector2(0f, -322f), new Vector2(280f, 70f));
        backButton.onClick.AddListener(() =>
        {
            FinishKeyCapture();
            panel.gameObject.SetActive(false);
        });

        GetMenuButton(parent, "Options").onClick.AddListener(() => panel.gameObject.SetActive(true));
    }

    /// <summary>
    /// Creates a clipped, scrollable list of editor and lane bindings with one row per binding enum value.
    /// </summary>
    private void CreateKeyBindingSection(Transform parent)
    {
        var viewport = CreateImage("Key Bindings Scroll View", null, parent);
        viewport.color = new Color(0.075f, 0.095f, 0.145f, 1f);
        viewport.raycastTarget = true;
        SetCenteredRect(viewport.rectTransform, new Vector2(-10f, -170f), new Vector2(760f, 230f));
        viewport.gameObject.AddComponent<RectMask2D>();

        var contentObject = new GameObject("Key Bindings Content", typeof(RectTransform));
        contentObject.transform.SetParent(viewport.transform, false);
        var content = contentObject.GetComponent<RectTransform>();
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        // Content is taller than the viewport; ScrollRect uses this excess height to calculate its scrollbar.
        content.sizeDelta = new Vector2(0f, 370f);

        // Keep all five bindings in one clipped list so adding entries does not crowd the Options panel.
        keyBindingTexts = new Text[5];
        changeKeyButtons = new Button[5];
        // Keep this display order aligned with ChartEditorKeyBinding because the row index selects its binding.
        string[] bindingNames = { "Chart Editor", "Left Arrow", "Up Arrow", "Down Arrow", "Right Arrow" };
        for (int i = 0; i < bindingNames.Length; i++)
        {
            ChartEditorKeyBinding binding = (ChartEditorKeyBinding)i;
            var row = new GameObject(bindingNames[i] + " Binding Row", typeof(RectTransform));
            row.transform.SetParent(content, false);
            var rowRect = row.GetComponent<RectTransform>();
            rowRect.anchorMin = new Vector2(0f, 1f);
            rowRect.anchorMax = new Vector2(1f, 1f);
            rowRect.pivot = new Vector2(0.5f, 1f);
            rowRect.anchoredPosition = new Vector2(0f, -8f - i * 70f);
            rowRect.sizeDelta = new Vector2(0f, 62f);

            CreateLabel(bindingNames[i], bindingNames[i], row.transform, new Vector2(-195f, -31f), new Vector2(300f, 56f), 28, TextAnchor.MiddleLeft);
            keyBindingTexts[i] = CreateLabel("Assigned Key", GameOptionsSettings.GetKey(binding).ToString(), row.transform, new Vector2(20f, -31f), new Vector2(160f, 56f), 26);
            int bindingIndex = i;
            changeKeyButtons[i] = CreateTextButton("Change Key Button", "Change Key", row.transform, new Vector2(250f, -31f), new Vector2(180f, 54f));
            changeKeyButtons[i].onClick.AddListener(() => BeginKeyCapture((ChartEditorKeyBinding)bindingIndex));
        }

        var scrollbar = CreateImage("Key Bindings Scrollbar", null, parent);
        scrollbar.color = new Color(0.24f, 0.29f, 0.38f, 1f);
        scrollbar.raycastTarget = true;
        SetCenteredRect(scrollbar.rectTransform, new Vector2(385f, -170f), new Vector2(18f, 230f));
        var scrollbarHandle = CreateImage("Handle", null, scrollbar.transform);
        scrollbarHandle.color = new Color(0.3f, 0.67f, 0.95f, 1f);
        scrollbarHandle.raycastTarget = true;
        StretchToParent(scrollbarHandle.rectTransform);

        // Assign ScrollRect and Scrollbar references while disabled so their layout state initializes together.
        viewport.gameObject.SetActive(false);
        scrollbar.gameObject.SetActive(false);
        var scrollBar = scrollbar.gameObject.AddComponent<Scrollbar>();
        scrollBar.direction = Scrollbar.Direction.BottomToTop;
        scrollBar.handleRect = scrollbarHandle.rectTransform;
        scrollBar.targetGraphic = scrollbarHandle;
        scrollBar.transition = Selectable.Transition.ColorTint;
        var scrollRect = viewport.gameObject.AddComponent<ScrollRect>();
        scrollRect.content = content;
        scrollRect.viewport = viewport.rectTransform;
        scrollRect.horizontal = false;
        scrollRect.vertical = true;
        scrollRect.movementType = ScrollRect.MovementType.Clamped;
        scrollRect.scrollSensitivity = 35f;
        scrollRect.verticalScrollbar = scrollBar;
        viewport.gameObject.SetActive(true);
        scrollbar.gameObject.SetActive(true);
    }

    /// <summary>
    /// Suspends chart-editor shortcuts and lane input until this binding receives its replacement key.
    /// </summary>
    private void BeginKeyCapture(ChartEditorKeyBinding binding)
    {
        FinishKeyCapture();
        waitingForKey = true;
        activeKeyBinding = binding;
        GameOptionsSettings.IsCapturingKey = true;
        changeKeyButtons[(int)binding].GetComponentInChildren<Text>().text = "Press a Key...";
    }

    /// <summary>
    /// Restores normal editor input, including when capture is cancelled by leaving Options.
    /// </summary>
    private void FinishKeyCapture()
    {
        if (waitingForKey && changeKeyButtons != null)
        {
            changeKeyButtons[(int)activeKeyBinding].GetComponentInChildren<Text>().text = "Change Key";
        }

        waitingForKey = false;
        GameOptionsSettings.IsCapturingKey = false;
    }

    private static Button GetMenuButton(Transform parent, string buttonName)
    {
        Transform buttonTransform = parent.Find(buttonName);
        return buttonTransform.GetComponent<Button>();
    }

    private Button CreateTextButton(string name, string label, Transform parent, Vector2 position, Vector2 size)
    {
        var image = CreateImage(name, null, parent);
        image.color = new Color(0.19f, 0.37f, 0.55f, 1f);
        image.raycastTarget = true;
        SetCenteredRect(image.rectTransform, position, size);
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.ColorTint;
        button.colors = new ColorBlock
        {
            normalColor = image.color,
            highlightedColor = new Color(0.28f, 0.5f, 0.7f, 1f),
            pressedColor = new Color(0.12f, 0.25f, 0.4f, 1f),
            selectedColor = new Color(0.28f, 0.5f, 0.7f, 1f),
            disabledColor = new Color(0.19f, 0.37f, 0.55f, 0.5f),
            colorMultiplier = 1f,
            fadeDuration = 0.1f
        };
        CreateLabel("Label", label, image.transform, Vector2.zero, size, MenuFontSize);
        WireMenuButton(button, image.gameObject);
        return button;
    }

    private void WireMenuButton(Button button, GameObject buttonObject)
    {
        button.onClick.AddListener(PlayMenuSelectSound);
        AddHoverSound(buttonObject);
    }

    private void AddHoverSound(GameObject buttonObject)
    {
        buttonObject.AddComponent<MenuButtonHover>().Configure(menuAudioSource, hoverButtonSound);
    }

    private void PlayMenuSelectSound()
    {
        if (menuAudioSource != null && menuSelectSound != null)
        {
            menuAudioSource.PlayOneShot(menuSelectSound);
        }
    }

    private void PlayVolumeTestSound()
    {
        if (menuAudioSource != null && volumeTestSound != null)
        {
            menuAudioSource.PlayOneShot(volumeTestSound);
        }
    }

    private static Text CreateLabel(string name, string value, Transform parent, Vector2 position, Vector2 size, int fontSize, TextAnchor alignment = TextAnchor.MiddleCenter)
    {
        var labelObject = new GameObject(name, typeof(RectTransform), typeof(Text));
        labelObject.transform.SetParent(parent, false);
        SetCenteredRect(labelObject.GetComponent<RectTransform>(), position, size);
        var text = labelObject.GetComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.text = value;
        text.fontSize = fontSize;
        text.color = Color.white;
        text.alignment = alignment;
        text.raycastTarget = false;
        return text;
    }

    private static string FormatVolume(float value)
    {
        return Mathf.RoundToInt(value * 100f) + "%";
    }

    /// <summary>
    /// Uses a shared center anchor so runtime UI coordinates are measured from the parent center.
    /// </summary>
    private static void SetCenteredRect(RectTransform rectTransform, Vector2 position, Vector2 size)
    {
        rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
        rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        rectTransform.pivot = new Vector2(0.5f, 0.5f);
        rectTransform.anchoredPosition = position;
        rectTransform.sizeDelta = size;
    }

    private Button CreateMenuImage(string name, Sprite sprite, Transform parent, float verticalOffset, bool quitsApplication)
    {
        var image = CreateImage(name, sprite, parent);
        image.preserveAspect = true;
        image.raycastTarget = true;

        var rectTransform = image.rectTransform;
        rectTransform.anchorMin = new Vector2(0.22f, 0.5f);
        rectTransform.anchorMax = new Vector2(0.22f, 0.5f);
        rectTransform.pivot = new Vector2(0.5f, 0.5f);
        rectTransform.anchoredPosition = new Vector2(0f, verticalOffset);
        rectTransform.sizeDelta = new Vector2(360f, 360f);

        var button = image.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.targetGraphic = image;
        if (quitsApplication)
        {
            button.onClick.AddListener(QuitApplication);
        }

        WireMenuButton(button, image.gameObject);
        return button;
    }

    /// <summary>
    /// Creates the decorative Gensokyo's Band title and Fumo artwork in the top-right corner.
    /// </summary>
    private void CreateTopRightDecorations(Transform parent)
    {
        if (gensokyosBandSprite != null)
        {
            var title = CreateImage("Gensokyos Band Title", gensokyosBandSprite, parent);
            title.preserveAspect = true;
            SetCenteredRect(title.rectTransform, new Vector2(650f, 330f), new Vector2(620f, 460f));
        }
        else
        {
            Debug.LogError("The Gensokyo's Band title sprite is not assigned on MainMenuDisplay.", this);
        }

        if (fumoSprite != null)
        {
            var fumo = CreateImage("Fumo", fumoSprite, parent);
            fumo.preserveAspect = true;
            SetCenteredRect(fumo.rectTransform, new Vector2(650f, -120f), new Vector2(420f, 735f));
        }
        else
        {
            Debug.LogError("The Fumo sprite is not assigned on MainMenuDisplay.", this);
        }
    }

    private static void EnsureEventSystem()
    {
        var eventSystem = EventSystem.current;
        if (eventSystem == null)
        {
            eventSystem = new GameObject("EventSystem", typeof(EventSystem)).GetComponent<EventSystem>();
        }

        if (eventSystem.GetComponent<InputSystemUIInputModule>() == null)
        {
            var existingInputModule = eventSystem.GetComponent<BaseInputModule>();
            if (existingInputModule != null)
            {
                existingInputModule.enabled = false;
            }

            eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();
        }
    }


    // Creates an Image UI element with the specified name, sprite, and parent transform.
    private static Image CreateImage(string name, Sprite sprite, Transform parent)
    {
        var imageObject = new GameObject(name, typeof(RectTransform), typeof(Image));
        imageObject.transform.SetParent(parent, false);

        var image = imageObject.GetComponent<Image>();
        image.sprite = sprite;
        image.raycastTarget = false;
        return image;
    }


    // Stretches the RectTransform to fill its parent.
    private static void StretchToParent(RectTransform rectTransform)
    {
        rectTransform.anchorMin = Vector2.zero;
        rectTransform.anchorMax = Vector2.one;
        rectTransform.offsetMin = Vector2.zero;
        rectTransform.offsetMax = Vector2.zero;
    }

    private static void QuitApplication()
    {
#if !UNITY_EDITOR
        Application.Quit();
#endif
    }
}

/// <summary>
/// Identifies the configurable editor and lane key bindings.
/// </summary>
internal enum ChartEditorKeyBinding
{
    // These values index the Options UI arrays, so keep their order synchronized with its rows.
    ToggleEditor,
    LaneLeft,
    LaneUp,
    LaneDown,
    LaneRight
}

/// <summary>
/// Persists menu preferences and exposes validated key-binding values.
/// </summary>
internal static class GameOptionsSettings
{
    private const string VolumePreference = "Options.MasterVolume";
    private const string ChartEditorEnabledPreference = "Options.ChartEditorEnabled";
    private const string ChartEditorToggleKeyPreference = "Options.ChartEditorToggleKey";
    private const string LaneLeftKeyPreference = "Options.LaneLeftKey";
    private const string LaneUpKeyPreference = "Options.LaneUpKey";
    private const string LaneDownKeyPreference = "Options.LaneDownKey";
    private const string LaneRightKeyPreference = "Options.LaneRightKey";

    /// <summary>
    /// Gets or sets whether the options menu is currently capturing a key.
    /// </summary>
    public static bool IsCapturingKey { get; set; }

    /// <summary>
    /// Gets or sets the frame in which a key was captured.
    /// </summary>
    public static int KeyCapturedFrame { get; set; } = -1;

    /// <summary>
    /// Gets or sets the persisted master audio volume.
    /// </summary>
    public static float MasterVolume
    {
        get => Mathf.Clamp01(PlayerPrefs.GetFloat(VolumePreference, 1f));
        set
        {
            PlayerPrefs.SetFloat(VolumePreference, Mathf.Clamp01(value));
            PlayerPrefs.Save();
        }
    }

    /// <summary>
    /// Gets or sets whether the development chart editor is available.
    /// </summary>
    public static bool ChartEditorEnabled
    {
        get => PlayerPrefs.GetInt(ChartEditorEnabledPreference, 1) != 0;
        set
        {
            PlayerPrefs.SetInt(ChartEditorEnabledPreference, value ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

    /// <summary>
    /// Gets or sets the key used to toggle the chart editor.
    /// </summary>
    public static Key ChartEditorToggleKey
    {
        get => ReadKey(ChartEditorToggleKeyPreference, Key.F8);
        set => SaveKey(ChartEditorToggleKeyPreference, value);
    }

    /// <summary>
    /// Gets the persisted key for a binding, using the gameplay defaults when unset.
    /// </summary>
    public static Key GetKey(ChartEditorKeyBinding binding)
    {
        // Arrow defaults preserve existing editor controls for players without saved preferences.
        switch (binding)
        {
            case ChartEditorKeyBinding.ToggleEditor:
                return ChartEditorToggleKey;
            case ChartEditorKeyBinding.LaneLeft:
                return ReadKey(LaneLeftKeyPreference, Key.LeftArrow);
            case ChartEditorKeyBinding.LaneUp:
                return ReadKey(LaneUpKeyPreference, Key.UpArrow);
            case ChartEditorKeyBinding.LaneDown:
                return ReadKey(LaneDownKeyPreference, Key.DownArrow);
            case ChartEditorKeyBinding.LaneRight:
                return ReadKey(LaneRightKeyPreference, Key.RightArrow);
            default:
                Debug.LogError("Unknown chart editor key binding: " + binding);
                return Key.None;
        }
    }

    /// <summary>
    /// Validates and persists a key for the requested binding.
    /// </summary>
    public static void SetKey(ChartEditorKeyBinding binding, Key key)
    {
        switch (binding)
        {
            case ChartEditorKeyBinding.ToggleEditor:
                ChartEditorToggleKey = key;
                break;
            case ChartEditorKeyBinding.LaneLeft:
                SaveKey(LaneLeftKeyPreference, key);
                break;
            case ChartEditorKeyBinding.LaneUp:
                SaveKey(LaneUpKeyPreference, key);
                break;
            case ChartEditorKeyBinding.LaneDown:
                SaveKey(LaneDownKeyPreference, key);
                break;
            case ChartEditorKeyBinding.LaneRight:
                SaveKey(LaneRightKeyPreference, key);
                break;
            default:
                Debug.LogError("Unknown chart editor key binding: " + binding);
                break;
        }
    }

    private static Key ReadKey(string preference, Key defaultKey)
    {
        int savedKey = PlayerPrefs.GetInt(preference, (int)defaultKey);
        Key key = (Key)savedKey;
        return Enum.IsDefined(typeof(Key), key) && key != Key.None ? key : defaultKey;
    }

    private static void SaveKey(string preference, Key key)
    {
        if (!Enum.IsDefined(typeof(Key), key) || key == Key.None)
        {
            Debug.LogError("A key binding must be a valid keyboard key.");
            return;
        }

        PlayerPrefs.SetInt(preference, (int)key);
        PlayerPrefs.Save();
    }
}

/// <summary>
/// Applies hover scale and sound feedback to a menu button.
/// </summary>
public sealed class MenuButtonHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private const float HoverScale = 1.12f;
    private Vector3 originalScale;
    private AudioSource menuAudioSource;
    private AudioClip hoverSound;

    private void Awake()
    {
        originalScale = transform.localScale;
    }

    /// <summary>
    /// Assigns the audio dependencies used for hover feedback.
    /// </summary>
    public void Configure(AudioSource audioSource, AudioClip sound)
    {
        menuAudioSource = audioSource;
        hoverSound = sound;
    }

    /// <summary>
    /// Enlarges the button and plays its hover sound when the pointer enters.
    /// </summary>
    public void OnPointerEnter(PointerEventData eventData)
    {
        transform.localScale = originalScale * HoverScale;
        if (menuAudioSource != null && hoverSound != null)
        {
            menuAudioSource.PlayOneShot(hoverSound);
        }
    }

    /// <summary>
    /// Restores the button's original scale when the pointer leaves.
    /// </summary>
    public void OnPointerExit(PointerEventData eventData)
    {
        transform.localScale = originalScale;
    }
}
