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
    private const int PetalCount = 18;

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
    private RectTransform fumoRect;
    private Vector2 fumoRestPosition;
    private RectTransform[] menuButtonRects;
    private CanvasGroup[] menuButtonGroups;
    private float[] menuButtonTargetY;
    private PetalDrift[] petals;
    private Sprite generatedBackgroundSprite;
    private Texture2D generatedBackgroundTexture;
    private float menuIntroTime;
    private bool menuUiInitialized;

    private struct PetalDrift
    {
        public RectTransform Rect;
        public Vector2 Position;
        public float Phase;
        public float FallSpeed;
        public float Sway;
        public float RotationSpeed;
    }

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

        CreateAtmosphericBackground(canvasObject.transform);
        CreateTitleAndFumoArtwork(canvasObject.transform);
        CreateCherryBlossomPetals(canvasObject.transform);
        ShowMenuMusicCredits(canvasObject.transform);

        EnsureEventSystem();
        menuButtonRects = new RectTransform[3];
        menuButtonGroups = new CanvasGroup[3];
        menuButtonTargetY = new float[3];
        Button startButton = CreateMenuImage("Start", startSprite, canvasObject.transform, 300f, false);
        CreateMenuImage("Options", optionsSprite, canvasObject.transform, 0f, false);
        CreateMenuImage("Leave", leaveSprite, canvasObject.transform, -300f, true);
        CreateOptionsPanel(canvasObject.transform);
        SongSelectionMenu songSelectionMenu = canvasObject.AddComponent<SongSelectionMenu>();
        songSelectionMenu.Initialize(songs, gameplaySceneName, menuAudioSource, menuSelectSound, hoverButtonSound);
        startButton.onClick.AddListener(songSelectionMenu.Open);
        canvasObject.AddComponent<FpsCounterDisplay>();
        menuUiInitialized = true;
    }

    /// <summary>
    /// Captures one Input System key press and prevents that same press from reaching editor input.
    /// </summary>
    private void Update()
    {
        if (!menuUiInitialized)
        {
            return;
        }

        if (creditsPopup != null && Time.unscaledTime >= creditsPopupUntil)
        {
            creditsPopup.SetActive(false);
        }

        menuIntroTime = Mathf.Min(menuIntroTime + Time.unscaledDeltaTime, 1.2f);
        float introProgress = Mathf.SmoothStep(0f, 1f, menuIntroTime / 0.8f);
        for (int i = 0; i < menuButtonRects.Length; i++)
        {
            Vector2 position = menuButtonRects[i].anchoredPosition;
            position.y = menuButtonTargetY[i] - (1f - introProgress) * 28f;
            menuButtonRects[i].anchoredPosition = position;
            menuButtonGroups[i].alpha = introProgress;
        }

        if (fumoRect != null)
        {
            Vector2 position = fumoRestPosition;
            position.y += Mathf.Sin(Time.unscaledTime * 0.75f) * 10f;
            fumoRect.anchoredPosition = position;
        }

        RectTransform canvasRect = petals[0].Rect.parent as RectTransform;
        float screenWidth = canvasRect != null && canvasRect.rect.width > 0f
            ? canvasRect.rect.width
            : Screen.width / (float)Mathf.Max(1, Screen.height) * 1080f;
        for (int i = 0; i < petals.Length; i++)
        {
            PetalDrift petal = petals[i];
            petal.Position.y -= petal.FallSpeed * Time.unscaledDeltaTime;
            petal.Position.x += Mathf.Sin(Time.unscaledTime * 0.7f + petal.Phase)
                * petal.Sway * Time.unscaledDeltaTime;
            if (petal.Position.y < -570f)
            {
                petal.Position.y = 570f + (i % 4) * 42f;
                petal.Position.x = Mathf.Repeat(petal.Position.x + screenWidth * 0.43f, screenWidth) - screenWidth * 0.5f;
            }

            petal.Rect.anchoredPosition = petal.Position;
            petal.Rect.Rotate(0f, 0f, petal.RotationSpeed * Time.unscaledDeltaTime);
            petals[i] = petal;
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
    /// Releases the runtime-generated background graphics when this menu is destroyed.
    /// </summary>
    private void OnDestroy()
    {
        if (generatedBackgroundSprite != null)
        {
            Destroy(generatedBackgroundSprite);
        }

        if (generatedBackgroundTexture != null)
        {
            Destroy(generatedBackgroundTexture);
        }
    }

    /// <summary>
    /// Shows the main-menu background music credits in the top-right popup.
    /// </summary>
    private void ShowMenuMusicCredits(Transform parent)
    {
        Image popupBackground = CreateImage("Credits Popup", null, parent);
        popupBackground.color = new Color(0.16f, 0.055f, 0.09f, 0.94f);
        RectTransform popupRect = popupBackground.rectTransform;
        popupRect.anchorMin = Vector2.one;
        popupRect.anchorMax = Vector2.one;
        popupRect.pivot = Vector2.one;
        popupRect.anchoredPosition = new Vector2(-28f, -28f);
        popupRect.sizeDelta = new Vector2(475f, 92f);

        Text popupText = CreateLabel(
            "Credits Popup Text",
            "Remix creator: RoboticWisp\nOriginal creator: Team Shanghai Alice/ZUN",
            popupBackground.transform,
            Vector2.zero,
            popupRect.sizeDelta - new Vector2(38f, 16f),
            19,
            TextAnchor.MiddleRight);
        popupText.horizontalOverflow = HorizontalWrapMode.Wrap;
        popupText.verticalOverflow = VerticalWrapMode.Overflow;
        creditsPopup = popupBackground.gameObject;
        creditsPopupUntil = Time.unscaledTime + 3f;
    }

    /// <summary>
    /// Builds a small, stylized twilight landscape texture with layered mountains and shrine silhouettes.
    /// </summary>
    private void CreateAtmosphericBackground(Transform parent)
    {
        const int width = 512;
        const int height = 288;
        generatedBackgroundTexture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        generatedBackgroundTexture.name = "Generated Shrine Twilight";
        generatedBackgroundTexture.filterMode = FilterMode.Bilinear;
        generatedBackgroundTexture.wrapMode = TextureWrapMode.Clamp;

        Color[] pixels = new Color[width * height];
        Color upperSky = new Color(0.13f, 0.075f, 0.16f);
        Color horizonSky = new Color(0.49f, 0.19f, 0.25f);
        Color lowerSky = new Color(0.16f, 0.07f, 0.13f);
        for (int y = 0; y < height; y++)
        {
            float y01 = y / (float)(height - 1);
            Color sky = y01 > 0.43f
                ? Color.Lerp(horizonSky, upperSky, Mathf.InverseLerp(0.43f, 1f, y01))
                : Color.Lerp(lowerSky, horizonSky, Mathf.InverseLerp(0f, 0.43f, y01));
            for (int x = 0; x < width; x++)
            {
                float moonDistance = Vector2.Distance(new Vector2(x, y), new Vector2(394f, 215f));
                float moonGlow = Mathf.Clamp01(1f - moonDistance / 95f) * 0.23f;
                pixels[y * width + x] = Color.Lerp(sky, new Color(0.95f, 0.53f, 0.42f), moonGlow);
            }
        }

        DrawCircle(pixels, width, height, 394, 215, 25, new Color(1f, 0.81f, 0.66f), true);
        DrawCircle(pixels, width, height, 394, 215, 32, new Color(1f, 0.67f, 0.52f, 0.45f), false);
        DrawPolygon(pixels, width, height, new Color(0.31f, 0.105f, 0.2f),
            new Vector2(0, 112), new Vector2(62, 177), new Vector2(105, 128),
            new Vector2(160, 191), new Vector2(224, 120), new Vector2(278, 165),
            new Vector2(340, 119), new Vector2(401, 170), new Vector2(470, 120), new Vector2(512, 157),
            new Vector2(512, 0), new Vector2(0, 0));
        DrawPolygon(pixels, width, height, new Color(0.22f, 0.065f, 0.14f),
            new Vector2(0, 71), new Vector2(58, 119), new Vector2(125, 84),
            new Vector2(188, 144), new Vector2(249, 86), new Vector2(321, 131),
            new Vector2(382, 80), new Vector2(449, 125), new Vector2(512, 80),
            new Vector2(512, 0), new Vector2(0, 0));
        DrawPolygon(pixels, width, height, new Color(0.12f, 0.035f, 0.085f),
            new Vector2(0, 52), new Vector2(75, 77), new Vector2(140, 62),
            new Vector2(214, 91), new Vector2(281, 58), new Vector2(355, 88),
            new Vector2(420, 56), new Vector2(512, 76), new Vector2(512, 0), new Vector2(0, 0));

        Color shrine = new Color(0.075f, 0.028f, 0.066f);
        DrawRect(pixels, width, height, 340, 48, 403, 92, shrine);
        DrawPolygon(pixels, width, height, shrine,
            new Vector2(326, 90), new Vector2(417, 90), new Vector2(433, 99),
            new Vector2(317, 99), new Vector2(334, 106), new Vector2(408, 106));
        DrawRect(pixels, width, height, 328, 39, 344, 71, shrine);
        DrawRect(pixels, width, height, 398, 39, 414, 71, shrine);
        DrawRect(pixels, width, height, 361, 25, 370, 48, new Color(0.82f, 0.28f, 0.3f));
        DrawCircle(pixels, width, height, 85, 204, 19, new Color(0.9f, 0.4f, 0.44f, 0.3f), false);
        DrawCircle(pixels, width, height, 85, 204, 6, new Color(1f, 0.71f, 0.62f, 0.5f), false);
        DrawCircle(pixels, width, height, 451, 160, 13, new Color(0.93f, 0.48f, 0.47f, 0.32f), false);
        for (int i = 0; i < 44; i++)
        {
            int x = (i * 97 + 31) % width;
            int y = 124 + (i * 53 + 17) % 150;
            pixels[y * width + x] = new Color(1f, 0.76f, 0.64f, 0.62f);
        }

        generatedBackgroundTexture.SetPixels(pixels);
        generatedBackgroundTexture.Apply(false, false);
        generatedBackgroundSprite = Sprite.Create(
            generatedBackgroundTexture,
            new Rect(0f, 0f, width, height),
            new Vector2(0.5f, 0.5f),
            100f);
        Image background = CreateImage("Twilight Shrine Landscape", generatedBackgroundSprite, parent);
        background.preserveAspect = false;
        background.raycastTarget = false;
        StretchToParent(background.rectTransform);

        var titleKicker = CreateLabel(
            "Menu Kicker",
            "GENSOKYO  /  THE LAND BEYOND THE BARRIER",
            parent,
            new Vector2(0f, 520f),
            new Vector2(690f, 28f),
            16);
        SetAnchoredRect(
            titleKicker.rectTransform,
            new Vector2(0.25f, 0.5f),
            new Vector2(0f, 520f),
            new Vector2(690f, 28f));
        titleKicker.color = new Color(1f, 0.81f, 0.67f, 0.94f);
        titleKicker.fontStyle = FontStyle.Bold;

        var lowerCaption = CreateLabel(
            "Menu Location",
            "HAKUREI SHRINE  -  A NIGHT OF MUSIC AND PETALS",
            parent,
            new Vector2(0f, -506f),
            new Vector2(650f, 26f),
            14);
        lowerCaption.color = new Color(0.94f, 0.68f, 0.63f, 0.8f);
    }

    /// <summary>
    /// Adds a fixed pool of soft, drifting petals without allocating during the animation.
    /// </summary>
    private void CreateCherryBlossomPetals(Transform parent)
    {
        petals = new PetalDrift[PetalCount];
        RectTransform canvasRect = parent as RectTransform;
        float screenWidth = canvasRect != null && canvasRect.rect.width > 0f
            ? canvasRect.rect.width
            : Screen.width / (float)Mathf.Max(1, Screen.height) * 1080f;
        for (int i = 0; i < petals.Length; i++)
        {
            float horizontal = Mathf.Repeat(i * 0.618034f + 0.12f, 1f);
            float vertical = Mathf.Repeat(i * 0.381966f + 0.23f, 1f);
            Image petalImage = CreateImage("Blossom Petal " + i, null, parent);
            petalImage.color = i % 3 == 0
                ? new Color(1f, 0.73f, 0.77f, 0.65f)
                : new Color(1f, 0.86f, 0.82f, 0.54f);
            petalImage.raycastTarget = false;
            RectTransform petalRect = petalImage.rectTransform;
            Vector2 position = new Vector2((horizontal - 0.5f) * screenWidth, (vertical - 0.5f) * 1040f);
            SetCenteredRect(petalRect, position, new Vector2(8f + i % 4 * 2f, 13f + i % 3 * 2f));
            petalRect.localRotation = Quaternion.Euler(0f, 0f, i * 41f);
            petals[i] = new PetalDrift
            {
                Rect = petalRect,
                Position = position,
                Phase = i * 1.71f,
                FallSpeed = 24f + i % 5 * 5f,
                Sway = 13f + i % 4 * 4f,
                RotationSpeed = (i % 2 == 0 ? 1f : -1f) * (12f + i % 3 * 5f)
            };
        }
    }

    /// <summary>
    /// Builds the Options UI beside the existing menu so the current menu assets and navigation remain intact.
    /// </summary>
    private void CreateOptionsPanel(Transform parent)
    {
        var panel = CreateImage("Options Panel", null, parent);
        panel.gameObject.SetActive(false);
        panel.color = new Color(0.035f, 0.018f, 0.035f, 0.94f);
        panel.raycastTarget = true;
        StretchToParent(panel.rectTransform);

        var card = CreateImage("Options Card", null, panel.transform);
        card.color = new Color(0.16f, 0.055f, 0.09f, 1f);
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
        sliderTrack.color = new Color(0.11f, 0.035f, 0.06f, 1f);
        StretchToParent(sliderTrack.rectTransform);

        var fillArea = new GameObject("Fill Area", typeof(RectTransform));
        fillArea.transform.SetParent(sliderObject.transform, false);
        StretchToParent(fillArea.GetComponent<RectTransform>());
        var fill = CreateImage("Fill", null, fillArea.transform);
        fill.color = new Color(0.83f, 0.49f, 0.25f, 1f);
        StretchToParent(fill.rectTransform);

        var handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
        handleArea.transform.SetParent(sliderObject.transform, false);
        StretchToParent(handleArea.GetComponent<RectTransform>());
        var handle = CreateImage("Handle", null, handleArea.transform);
        handle.color = new Color(1f, 0.88f, 0.68f, 1f);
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
        toggleBackground.color = new Color(0.1f, 0.035f, 0.06f, 1f);
        toggleBackground.raycastTarget = true;
        var checkmark = CreateImage("Checkmark", null, toggleObject.transform);
        checkmark.color = new Color(0.84f, 0.3f, 0.34f, 1f);
        SetCenteredRect(checkmark.rectTransform, Vector2.zero, new Vector2(26f, 26f));
        var editorToggle = toggleObject.GetComponent<Toggle>();
        editorToggle.targetGraphic = toggleBackground;
        editorToggle.graphic = checkmark;
        editorToggle.colors = new ColorBlock
        {
            normalColor = toggleBackground.color,
            highlightedColor = new Color(0.42f, 0.11f, 0.15f, 1f),
            pressedColor = new Color(0.2f, 0.05f, 0.08f, 1f),
            selectedColor = new Color(0.42f, 0.11f, 0.15f, 1f),
            disabledColor = new Color(0.1f, 0.035f, 0.06f, 0.5f),
            colorMultiplier = 1f,
            fadeDuration = 0.18f
        };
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
        viewport.color = new Color(0.105f, 0.035f, 0.06f, 1f);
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
        scrollbar.color = new Color(0.29f, 0.1f, 0.12f, 1f);
        scrollbar.raycastTarget = true;
        SetCenteredRect(scrollbar.rectTransform, new Vector2(385f, -170f), new Vector2(18f, 230f));
        var scrollbarHandle = CreateImage("Handle", null, scrollbar.transform);
        scrollbarHandle.color = new Color(0.83f, 0.49f, 0.25f, 1f);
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

    /// <summary>
    /// Creates a framed text button used by Options and its key-binding controls.
    /// </summary>
    private Button CreateTextButton(string name, string label, Transform parent, Vector2 position, Vector2 size)
    {
        var image = CreateImage(name, null, parent);
        image.color = new Color(0.31f, 0.095f, 0.13f, 1f);
        image.raycastTarget = true;
        SetCenteredRect(image.rectTransform, position, size);
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.None;
        button.colors = new ColorBlock
        {
            normalColor = image.color,
            highlightedColor = new Color(0.5f, 0.17f, 0.19f, 1f),
            pressedColor = new Color(0.2f, 0.05f, 0.08f, 1f),
            selectedColor = new Color(0.5f, 0.17f, 0.19f, 1f),
            disabledColor = new Color(0.31f, 0.095f, 0.13f, 0.5f),
            colorMultiplier = 1f,
            fadeDuration = 0.18f
        };
        AddButtonFrame(image.transform, size, new Color(0.83f, 0.57f, 0.32f, 0.9f));
        Text buttonLabel = CreateLabel("Label", label, image.transform, Vector2.zero, size, MenuFontSize);
        buttonLabel.color = new Color(1f, 0.91f, 0.78f, 1f);
        WireMenuButton(button, image.gameObject);
        return button;
    }

    /// <summary>
    /// Adds the warm double-line frame used by buttons throughout the menu.
    /// </summary>
    private static void AddButtonFrame(Transform parent, Vector2 size, Color color)
    {
        Image top = CreateImage("Gold Top Rule", null, parent);
        top.color = color;
        SetCenteredRect(top.rectTransform, new Vector2(0f, size.y * 0.5f - 3f), new Vector2(size.x - 12f, 2f));
        Image bottom = CreateImage("Gold Bottom Rule", null, parent);
        bottom.color = color;
        SetCenteredRect(bottom.rectTransform, new Vector2(0f, -size.y * 0.5f + 3f), new Vector2(size.x - 12f, 2f));
        Image accent = CreateImage("Vermilion Accent", null, parent);
        accent.color = new Color(0.88f, 0.27f, 0.31f, 1f);
        SetCenteredRect(accent.rectTransform, new Vector2(-size.x * 0.5f + 8f, 0f), new Vector2(4f, size.y - 20f));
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

    /// <summary>
    /// Positions an element relative to a normalized parent anchor for aspect-ratio-safe composition.
    /// </summary>
    private static void SetAnchoredRect(RectTransform rectTransform, Vector2 anchor, Vector2 position, Vector2 size)
    {
        rectTransform.anchorMin = anchor;
        rectTransform.anchorMax = anchor;
        rectTransform.pivot = new Vector2(0.5f, 0.5f);
        rectTransform.anchoredPosition = position;
        rectTransform.sizeDelta = size;
    }

    /// <summary>
    /// Fills a polygon into a generated texture using a bounded point-in-polygon pass.
    /// </summary>
    private static void DrawPolygon(Color[] pixels, int width, int height, Color color, params Vector2[] vertices)
    {
        float minX = width;
        float maxX = 0f;
        float minY = height;
        float maxY = 0f;
        for (int i = 0; i < vertices.Length; i++)
        {
            minX = Mathf.Min(minX, vertices[i].x);
            maxX = Mathf.Max(maxX, vertices[i].x);
            minY = Mathf.Min(minY, vertices[i].y);
            maxY = Mathf.Max(maxY, vertices[i].y);
        }

        int xMin = Mathf.Clamp(Mathf.FloorToInt(minX), 0, width - 1);
        int xMax = Mathf.Clamp(Mathf.CeilToInt(maxX), 0, width - 1);
        int yMin = Mathf.Clamp(Mathf.FloorToInt(minY), 0, height - 1);
        int yMax = Mathf.Clamp(Mathf.CeilToInt(maxY), 0, height - 1);
        for (int y = yMin; y <= yMax; y++)
        {
            for (int x = xMin; x <= xMax; x++)
            {
                bool inside = false;
                float sampleX = x + 0.5f;
                float sampleY = y + 0.5f;
                for (int i = 0, previous = vertices.Length - 1; i < vertices.Length; previous = i++)
                {
                    Vector2 currentVertex = vertices[i];
                    Vector2 previousVertex = vertices[previous];
                    bool crosses = (currentVertex.y > sampleY) != (previousVertex.y > sampleY)
                        && sampleX < (previousVertex.x - currentVertex.x) * (sampleY - currentVertex.y)
                            / (previousVertex.y - currentVertex.y) + currentVertex.x;
                    if (crosses)
                    {
                        inside = !inside;
                    }
                }

                if (inside)
                {
                    pixels[y * width + x] = Color.Lerp(pixels[y * width + x], color, color.a);
                }
            }
        }
    }

    /// <summary>
    /// Draws a filled rectangle into the background texture.
    /// </summary>
    private static void DrawRect(Color[] pixels, int width, int height, int left, int bottom, int right, int top, Color color)
    {
        int xMin = Mathf.Clamp(left, 0, width - 1);
        int xMax = Mathf.Clamp(right, 0, width - 1);
        int yMin = Mathf.Clamp(bottom, 0, height - 1);
        int yMax = Mathf.Clamp(top, 0, height - 1);
        for (int y = yMin; y <= yMax; y++)
        {
            for (int x = xMin; x <= xMax; x++)
            {
                int index = y * width + x;
                pixels[index] = Color.Lerp(pixels[index], color, color.a);
            }
        }
    }

    /// <summary>
    /// Draws a filled disk or thin ring for moonlight and danmaku details.
    /// </summary>
    private static void DrawCircle(Color[] pixels, int width, int height, int centerX, int centerY, int radius, Color color, bool filled)
    {
        int outerRadiusSquared = radius * radius;
        int innerRadius = Mathf.Max(0, radius - 2);
        int innerRadiusSquared = innerRadius * innerRadius;
        for (int y = Mathf.Max(0, centerY - radius); y <= Mathf.Min(height - 1, centerY + radius); y++)
        {
            for (int x = Mathf.Max(0, centerX - radius); x <= Mathf.Min(width - 1, centerX + radius); x++)
            {
                int xDistance = x - centerX;
                int yDistance = y - centerY;
                int distanceSquared = xDistance * xDistance + yDistance * yDistance;
                if (distanceSquared <= outerRadiusSquared && (filled || distanceSquared >= innerRadiusSquared))
                {
                    int index = y * width + x;
                    pixels[index] = Color.Lerp(pixels[index], color, color.a);
                }
            }
        }
    }

    /// <summary>
    /// Creates a framed shrine-inspired menu button while retaining its established scene name and actions.
    /// </summary>
    private Button CreateMenuImage(string name, Sprite sprite, Transform parent, float verticalOffset, bool quitsApplication)
    {
        int index = name == "Start" ? 0 : name == "Options" ? 1 : 2;
        float targetY = verticalOffset > 0f ? 116f : verticalOffset < 0f ? -132f : -16f;
        float width = index == 0 ? 420f : index == 1 ? 380f : 340f;
        float height = index == 0 ? 116f : index == 1 ? 94f : 78f;
        var image = CreateImage(name, null, parent);
        image.color = new Color(0.2f, 0.055f, 0.09f, 0.97f);
        image.raycastTarget = true;
        var rectTransform = image.rectTransform;
        SetAnchoredRect(
            rectTransform,
            new Vector2(0.25f, 0.5f),
            new Vector2(0f, targetY - 28f),
            new Vector2(width, height));
        menuButtonRects[index] = rectTransform;
        menuButtonTargetY[index] = targetY;
        var canvasGroup = image.gameObject.AddComponent<CanvasGroup>();
        canvasGroup.alpha = 0f;
        menuButtonGroups[index] = canvasGroup;

        AddButtonFrame(image.transform, new Vector2(width, height), new Color(0.83f, 0.57f, 0.32f, 0.9f));
        string title = index == 0 ? "START" : index == 1 ? "OPTIONS" : "LEAVE";
        string subtitle = index == 0 ? "BEGIN YOUR JOURNEY" : index == 1 ? "SOUND  /  CONTROLS" : "RETURN TO THE OUTSIDE";
        Text label = CreateLabel("Label", title, image.transform, new Vector2(10f, 8f), new Vector2(width - 36f, height * 0.56f), index == 0 ? 40 : 34);
        label.fontStyle = FontStyle.Bold;
        label.color = new Color(1f, 0.92f, 0.8f, 1f);
        Text detail = CreateLabel("Sub-label", subtitle, image.transform, new Vector2(10f, -height * 0.25f), new Vector2(width - 36f, 25f), 14);
        detail.color = new Color(0.91f, 0.66f, 0.53f, 1f);

        var button = image.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.targetGraphic = image;
        button.colors = new ColorBlock
        {
            normalColor = image.color,
            highlightedColor = new Color(0.36f, 0.09f, 0.13f, 1f),
            pressedColor = new Color(0.12f, 0.035f, 0.06f, 1f),
            selectedColor = new Color(0.36f, 0.09f, 0.13f, 1f),
            disabledColor = new Color(0.2f, 0.055f, 0.09f, 0.5f),
            colorMultiplier = 1f,
            fadeDuration = 0.2f
        };
        if (quitsApplication)
        {
            button.onClick.AddListener(QuitApplication);
        }

        WireMenuButton(button, image.gameObject);
        return button;
    }

    /// <summary>
    /// Creates the existing title on the left and Fumo art on the right as a balanced focal point.
    /// </summary>
    private void CreateTitleAndFumoArtwork(Transform parent)
    {
        if (gensokyosBandSprite != null)
        {
            var title = CreateImage("Gensokyos Band Title", gensokyosBandSprite, parent);
            title.preserveAspect = true;
            SetAnchoredRect(
                title.rectTransform,
                new Vector2(0.25f, 0.5f),
                new Vector2(0f, 335f),
                new Vector2(780f, 468f));
        }
        else
        {
            Debug.LogError("The Gensokyo's Band title sprite is not assigned on MainMenuDisplay.", this);
        }

        if (fumoSprite != null)
        {
            var fumo = CreateImage("Fumo", fumoSprite, parent);
            fumo.preserveAspect = true;
            fumoRestPosition = new Vector2(650f, -195f);
            SetAnchoredRect(
                fumo.rectTransform,
                new Vector2(0.84f, 0.5f),
                new Vector2(0f, fumoRestPosition.y),
                new Vector2(390f, 680f));
            fumoRect = fumo.rectTransform;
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
    private const float HoverScale = 1.045f;
    private Vector3 originalScale;
    private AudioSource menuAudioSource;
    private AudioClip hoverSound;
    private Image buttonImage;
    private Color originalColor;
    private Color hoverColor;
    private bool isHovered;

    /// <summary>
    /// Caches the button's resting appearance before pointer feedback is applied.
    /// </summary>
    private void Awake()
    {
        originalScale = transform.localScale;
        buttonImage = GetComponent<Image>();
        if (buttonImage != null)
        {
            originalColor = buttonImage.color;
            hoverColor = new Color(0.42f, 0.11f, 0.15f, originalColor.a);
        }
    }

    /// <summary>
    /// Smoothly eases button scale and tint toward the current pointer state.
    /// </summary>
    private void Update()
    {
        float blend = 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime);
        Vector3 targetScale = isHovered ? originalScale * HoverScale : originalScale;
        transform.localScale = Vector3.Lerp(transform.localScale, targetScale, blend);
        if (buttonImage != null)
        {
            Color targetColor = isHovered ? hoverColor : originalColor;
            buttonImage.color = Color.Lerp(buttonImage.color, targetColor, blend);
        }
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
        isHovered = true;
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
        isHovered = false;
    }
}
