using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Presents timed notes, receptors, score feedback, and audio-driven gameplay.
/// </summary>
public sealed class RhythmGameplayDisplay : MonoBehaviour
{
    private const int LaneCount = 4;
    private const float ReceptorY = 260f;
    private const float SpawnY = -620f;
    private const float LaneSpacing = 150f;
    private const float NoteTravelTime = 2f;
    private const float DifficultNoteSpeedMultiplier = 1.5f;
    private const float ReceptorPulseDuration = 0.4f;
    private const float ReceptorPulseScale = 1.25f;

    [Header("Gameplay")]
    [SerializeField, Range(0f, 1000f)] private float perfectWindowMilliseconds = 10f;
    [SerializeField, Range(0f, 1000f)] private float goodWindowMilliseconds = 50f;
    [SerializeField, Range(0f, 1000f)] private float badWindowMilliseconds = 150f;
    [SerializeField, Range(0.1f, 5f)] private float noteLeadTime = NoteTravelTime;
    [SerializeField] private Sprite[] laneSprites = new Sprite[LaneCount];
    [SerializeField] private Sprite arrowKeySprite;
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private float receptorScale = 1f;
    [SerializeField] private string titleSceneName = "SampleScene";

    private readonly List<RuntimeNote> activeNotes = new List<RuntimeNote>();
    private readonly List<Image> notePool = new List<Image>();
    private readonly Image[] receptors = new Image[LaneCount];
    private readonly float[] receptorHighlightUntil = new float[LaneCount];
    private readonly float[] receptorPulseStartedAt = new float[LaneCount];
    private readonly bool[] receptorPulseActive = new bool[LaneCount];
    private Canvas canvas;
    private Text missLabel;
    private Text scoreLabel;
    private Text judgmentLabel;
    private CanvasGroup judgmentCanvasGroup;
    private Text statusLabel;
    private GameObject creditsPopup;
    private GameObject pauseOverlay;
    private GameObject pauseMenu;
    private GameObject pauseSettings;
    private Text pauseStatusLabel;
    private Text resumeCountdownLabel;
    private Text[] pauseKeyLabels;
    private float creditsPopupUntil;
    private float resumeCountdownUntil;
    private double pauseStartedDspTime;
    private bool paused;
    private bool resuming;
    private ChartEditorKeyBinding? pauseKeyCapture;
    private RhythmChartData chart;
    private AudioClip song;
    private double songStartDspTime;
    private int nextNoteIndex;
    private int perfectCount;
    private int goodCount;
    private int badCount;
    private int missCount;
    private float score;
    private float judgmentShownUntil;
    private bool songStarted;
    private bool finished;
    private bool configured;

    /// <summary>
    /// Returns the configured travel duration, shortened for difficult charts without changing
    /// the chart timestamps or the spawn and receptor positions.
    /// </summary>
    private float ActiveNoteLeadTime
    {
        get
        {
            return SongSelectionState.SelectedDifficulty == ChartDifficulty.Difficult
                ? noteLeadTime / DifficultNoteSpeedMultiplier
                : noteLeadTime;
        }
    }

    /// <summary>
    /// Returns the receptor pulse duration, shortened for difficult charts to match their faster animation speed.
    /// </summary>
    private float ActiveReceptorPulseDuration
    {
        get
        {
            return SongSelectionState.SelectedDifficulty == ChartDifficulty.Difficult
                ? ReceptorPulseDuration / DifficultNoteSpeedMultiplier
                : ReceptorPulseDuration;
        }
    }

    private sealed class RuntimeNote
    {
        public Image image;
        public float time;
        public int lane;
        public bool judged;
    }

    private enum HitJudgment
    {
        Perfect,
        Good,
        Bad,
        Missed
    }

    /// <summary>
    /// Applies scene-authored sprites, audio, timing, and receptor settings before gameplay starts.
    /// </summary>
    public void Configure(Sprite[] sprites, Sprite configuredArrowKeySprite, AudioSource source,
        float configuredPerfectWindowMilliseconds, float configuredGoodWindowMilliseconds,
        float configuredBadWindowMilliseconds, float configuredLeadTime, float configuredReceptorScale)
    {
        if (sprites != null && sprites.Length == LaneCount)
        {
            laneSprites = sprites;
        }

        arrowKeySprite = configuredArrowKeySprite;
        audioSource = source;
        perfectWindowMilliseconds = configuredPerfectWindowMilliseconds;
        goodWindowMilliseconds = configuredGoodWindowMilliseconds;
        badWindowMilliseconds = configuredBadWindowMilliseconds;
        noteLeadTime = configuredLeadTime;
        receptorScale = configuredReceptorScale;
        configured = true;
    }

    /// <summary>
    /// Builds the gameplay UI, validates timing configuration, and starts the selected chart.
    /// </summary>
    private void Start()
    {
        if (!configured)
        {
            configured = true;
        }

        BuildInterface();
        if (!HasValidTimingWindows())
        {
            ShowError("Timing windows must be ordered Perfect <= Good <= Bad.");
            return;
        }
        if (!HasLaneSprites() || arrowKeySprite == null)
        {
            ShowError("Assign four lane sprites and the ArrowKey sprite in the gameplay scene.");
            return;
        }

        LoadSelectedChart();
    }

    /// <summary>
    /// Advances the DSP-timed chart, input handling, note movement, and song completion state.
    /// </summary>
    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (!songStarted || finished)
        {
            return;
        }

        if (!paused && !resuming && keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            PauseSong();
            return;
        }

        if (resuming)
        {
            UpdateResumeCountdown();
            return;
        }

        if (paused)
        {
            ProcessPauseInput();
            ProcessPauseKeyCapture();
            return;
        }

        float songTime = GetSongTime();
        if (creditsPopup != null && Time.unscaledTime >= creditsPopupUntil)
        {
            creditsPopup.SetActive(false);
        }

        SpawnDueNotes(songTime);
        UpdateActiveNotes(songTime);
        ProcessInput(songTime);

        if (song != null && songTime >= song.length && nextNoteIndex >= chart.notes.Count
            && activeNotes.Count == 0)
        {
            FinishSong("Song complete");
        }
    }

    private void OnDestroy()
    {
        if (audioSource != null)
        {
            audioSource.Stop();
        }
    }

    /// <summary>
    /// Creates the reusable gameplay UI, FPS counter, receptors, score display, and pause controls.
    /// </summary>
    private void BuildInterface()
    {
        GameObject canvasObject = new GameObject("Gameplay Canvas", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        EnsureEventSystem();

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        for (int lane = 0; lane < LaneCount; lane++)
        {
            receptors[lane] = CreateImage("Receptor " + lane, canvas.transform, arrowKeySprite,
                new Vector2((lane - 1.5f) * LaneSpacing, ReceptorY), receptorScale,
                GetLaneRotation(lane));
        }

        missLabel = CreateLabel("Misses", canvas.transform, new Vector2(-300f, 300f), 32);
        scoreLabel = CreateLabel("Score", canvas.transform, new Vector2(-300f, 245f), 32);
        statusLabel = CreateLabel("Status", canvas.transform, new Vector2(0f, 350f), 28);
        missLabel.alignment = TextAnchor.MiddleLeft;
        scoreLabel.alignment = TextAnchor.MiddleLeft;
        statusLabel.alignment = TextAnchor.MiddleCenter;
        missLabel.text = "Misses: 0";
        scoreLabel.text = "Score: 0";
        statusLabel.text = string.Empty;
        CreatePauseMenu();
        judgmentLabel = CreateLabel("Judgment", canvas.transform, new Vector2(360f, ReceptorY), 42);
        judgmentLabel.alignment = TextAnchor.MiddleCenter;
        judgmentLabel.fontStyle = FontStyle.Bold;
        judgmentLabel.gameObject.AddComponent<Outline>().effectColor = Color.black;
        judgmentCanvasGroup = judgmentLabel.gameObject.AddComponent<CanvasGroup>();
        judgmentCanvasGroup.alpha = 0f;
        canvas.gameObject.AddComponent<FpsCounterDisplay>();
    }

    /// <summary>
    /// Builds the pause overlay and its primary navigation buttons.
    /// </summary>
    private void CreatePauseMenu()
    {
        Image overlay = CreateImage("Pause Overlay", canvas.transform, null, Vector2.zero, 1f);
        overlay.color = new Color(0.02f, 0.03f, 0.06f, 0.92f);
        overlay.raycastTarget = true;
        StretchToCanvas(overlay.rectTransform);
        pauseOverlay = overlay.gameObject;

        Image card = CreateImage("Pause Card", overlay.transform, null, Vector2.zero, 1f);
        card.color = new Color(0.11f, 0.14f, 0.21f, 1f);
        SetRect(card.rectTransform, Vector2.zero, new Vector2(700f, 600f));
        pauseMenu = card.gameObject;

        CreateLabel("Pause Title", card.transform, new Vector2(0f, 220f), 48).text = "Paused";
        pauseStatusLabel = CreateLabel("Pause Status", card.transform, new Vector2(0f, 155f), 30);
        pauseStatusLabel.alignment = TextAnchor.MiddleCenter;

        CreatePauseButton("Resume", card.transform, new Vector2(0f, 75f), ResumeFromPause);
        CreatePauseButton("Settings", card.transform, new Vector2(0f, -15f), OpenPauseSettings);
        CreatePauseButton("Exit", card.transform, new Vector2(0f, -105f), ReturnToTitle);

        CreatePauseSettings(overlay.transform);
        resumeCountdownLabel = CreateLabel("Resume Countdown", overlay.transform, Vector2.zero, 96);
        resumeCountdownLabel.alignment = TextAnchor.MiddleCenter;
        resumeCountdownLabel.rectTransform.sizeDelta = new Vector2(900f, 180f);
        resumeCountdownLabel.gameObject.SetActive(false);
        pauseOverlay.SetActive(false);
    }

    /// <summary>
    /// Builds pause-menu settings using the same persisted options as the main menu.
    /// </summary>
    private void CreatePauseSettings(Transform parent)
    {
        pauseSettings = new GameObject("Pause Settings", typeof(RectTransform));
        pauseSettings.transform.SetParent(parent, false);
        StretchToCanvas(pauseSettings.GetComponent<RectTransform>());
        pauseSettings.transform.localScale = Vector3.one * (1280f / 1920f);

        Image settingsCard = CreateImage("Pause Settings Card", pauseSettings.transform, null, Vector2.zero, 1f);
        settingsCard.color = new Color(0.11f, 0.14f, 0.21f, 1f);
        settingsCard.raycastTarget = true;
        SetRect(settingsCard.rectTransform, Vector2.zero, new Vector2(1120f, 720f));

        CreateLabel("Pause Settings Title", settingsCard.transform, new Vector2(0f, 285f), 56).text = "Options";
        CreateLabel("Pause Volume Label", settingsCard.transform, new Vector2(-370f, 150f),
            new Vector2(320f, 60f), 36, TextAnchor.MiddleLeft).text = "Master Volume";

        GameObject sliderObject = new GameObject("Pause Master Volume Slider", typeof(RectTransform), typeof(Image));
        sliderObject.transform.SetParent(settingsCard.transform, false);
        SetRect(sliderObject.GetComponent<RectTransform>(), new Vector2(80f, 150f), new Vector2(500f, 28f));
        Image sliderTarget = sliderObject.GetComponent<Image>();
        sliderTarget.color = new Color(0f, 0f, 0f, 0f);
        sliderTarget.raycastTarget = true;
        Image sliderTrack = CreateImage("Track", sliderObject.transform, null, Vector2.zero, 1f);
        sliderTrack.color = new Color(0.24f, 0.29f, 0.38f, 1f);
        StretchToCanvas(sliderTrack.rectTransform);
        GameObject fillArea = new GameObject("Fill Area", typeof(RectTransform));
        fillArea.transform.SetParent(sliderObject.transform, false);
        StretchToCanvas(fillArea.GetComponent<RectTransform>());
        Image fill = CreateImage("Fill", fillArea.transform, null, Vector2.zero, 1f);
        fill.color = new Color(0.3f, 0.67f, 0.95f, 1f);
        StretchToCanvas(fill.rectTransform);
        GameObject handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
        handleArea.transform.SetParent(sliderObject.transform, false);
        StretchToCanvas(handleArea.GetComponent<RectTransform>());
        Image handle = CreateImage("Handle", handleArea.transform, null, Vector2.zero, 1f);
        handle.color = Color.white;
        handle.raycastTarget = true;
        SetRect(handle.rectTransform, Vector2.zero, new Vector2(30f, 44f));
        sliderObject.SetActive(false);
        Slider slider = sliderObject.AddComponent<Slider>();
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.wholeNumbers = false;
        slider.direction = Slider.Direction.LeftToRight;
        slider.transition = Selectable.Transition.None;
        slider.targetGraphic = sliderTarget;
        slider.handleRect = handle.rectTransform;
        slider.fillRect = fill.rectTransform;
        sliderObject.SetActive(true);
        Text volumeText = CreateLabel("Pause Volume Percentage", settingsCard.transform, new Vector2(410f, 150f), new Vector2(130f, 60f), 36);
        slider.SetValueWithoutNotify(GameOptionsSettings.MasterVolume);
        volumeText.text = FormatVolume(slider.value);
        slider.onValueChanged.AddListener(value =>
        {
            GameOptionsSettings.MasterVolume = value;
            AudioListener.volume = value;
            volumeText.text = FormatVolume(value);
        });

        CreateLabel("Pause Editor Label", settingsCard.transform, new Vector2(-220f, 35f), new Vector2(500f, 60f), 36,
            TextAnchor.MiddleLeft).text = "Enable Chart Editor";
        Toggle editorToggle = CreatePauseToggle(settingsCard.transform, new Vector2(170f, 35f));
        editorToggle.SetIsOnWithoutNotify(GameOptionsSettings.ChartEditorEnabled);
        editorToggle.onValueChanged.AddListener(value => GameOptionsSettings.ChartEditorEnabled = value);

        CreateLabel("Pause Keys Title", settingsCard.transform, new Vector2(0f, -35f), new Vector2(700f, 48f), 36).text = "Key Bindings";
        CreatePauseKeyBindingSection(settingsCard.transform);

        CreatePauseButton("Settings Back", settingsCard.transform, new Vector2(0f, -322f),
            ClosePauseSettings, new Vector2(280f, 70f), 36);
        pauseSettings.SetActive(false);
    }

    /// <summary>
    /// Creates the same clipped, scrollable key-binding list used by the main menu options.
    /// </summary>
    private void CreatePauseKeyBindingSection(Transform parent)
    {
        Image viewport = CreateImage("Pause Key Bindings Scroll View", parent, null, Vector2.zero, 1f);
        viewport.color = new Color(0.075f, 0.095f, 0.145f, 1f);
        viewport.raycastTarget = true;
        SetRect(viewport.rectTransform, new Vector2(-10f, -170f), new Vector2(760f, 230f));
        viewport.gameObject.AddComponent<RectMask2D>();

        GameObject contentObject = new GameObject("Pause Key Bindings Content", typeof(RectTransform));
        contentObject.transform.SetParent(viewport.transform, false);
        RectTransform content = contentObject.GetComponent<RectTransform>();
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.sizeDelta = new Vector2(0f, 370f);

        pauseKeyLabels = new Text[5];
        string[] bindingNames = { "Chart Editor", "Left Arrow", "Up Arrow", "Down Arrow", "Right Arrow" };
        for (int i = 0; i < bindingNames.Length; i++)
        {
            int bindingIndex = i;
            GameObject row = new GameObject(bindingNames[i] + " Binding Row", typeof(RectTransform));
            row.transform.SetParent(content, false);
            RectTransform rowRect = row.GetComponent<RectTransform>();
            rowRect.anchorMin = new Vector2(0f, 1f);
            rowRect.anchorMax = new Vector2(1f, 1f);
            rowRect.pivot = new Vector2(0.5f, 1f);
            rowRect.anchoredPosition = new Vector2(0f, -8f - i * 70f);
            rowRect.sizeDelta = new Vector2(0f, 62f);
            CreateLabel(bindingNames[i], row.transform, new Vector2(-195f, -31f),
                new Vector2(300f, 56f), 28, TextAnchor.MiddleLeft).text = bindingNames[i];
            pauseKeyLabels[i] = CreateLabel("Assigned Key", row.transform, new Vector2(20f, -31f),
                new Vector2(160f, 56f), 26);
            pauseKeyLabels[i].text = GameOptionsSettings.GetKey((ChartEditorKeyBinding)i).ToString();
            CreatePauseButton("Change Key Button", row.transform, new Vector2(250f, -31f),
                () => BeginPauseKeyCapture((ChartEditorKeyBinding)bindingIndex), new Vector2(180f, 54f), 24);
        }

        Image scrollbar = CreateImage("Pause Key Bindings Scrollbar", parent, null, Vector2.zero, 1f);
        scrollbar.color = new Color(0.24f, 0.29f, 0.38f, 1f);
        scrollbar.raycastTarget = true;
        SetRect(scrollbar.rectTransform, new Vector2(385f, -170f), new Vector2(18f, 230f));
        Image scrollbarHandle = CreateImage("Handle", scrollbar.transform, null, Vector2.zero, 1f);
        scrollbarHandle.color = new Color(0.3f, 0.67f, 0.95f, 1f);
        scrollbarHandle.raycastTarget = true;
        StretchToCanvas(scrollbarHandle.rectTransform);

        viewport.gameObject.SetActive(false);
        scrollbar.gameObject.SetActive(false);
        Scrollbar scrollBar = scrollbar.gameObject.AddComponent<Scrollbar>();
        scrollBar.direction = Scrollbar.Direction.BottomToTop;
        scrollBar.handleRect = scrollbarHandle.rectTransform;
        scrollBar.targetGraphic = scrollbarHandle;
        scrollBar.transition = Selectable.Transition.ColorTint;
        ScrollRect scrollRect = viewport.gameObject.AddComponent<ScrollRect>();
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
    /// Handles Escape navigation while the pause menu is open.
    /// </summary>
    private void ProcessPauseInput()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame && pauseKeyCapture == null)
        {
            if (pauseSettings.activeSelf)
            {
                ClosePauseSettings();
            }
            else
            {
                ResumeFromPause();
            }
        }
    }

    /// <summary>
    /// Captures a replacement keyboard binding from the pause settings screen.
    /// </summary>
    private void ProcessPauseKeyCapture()
    {
        if (!pauseKeyCapture.HasValue || Keyboard.current == null)
        {
            return;
        }

        Keyboard keyboard = Keyboard.current;
        for (int i = 0; i < keyboard.allKeys.Count; i++)
        {
            Key key = keyboard.allKeys[i].keyCode;
            if (!keyboard.allKeys[i].wasPressedThisFrame || key == Key.None || key == Key.Escape)
            {
                continue;
            }

            ChartEditorKeyBinding binding = pauseKeyCapture.Value;
            GameOptionsSettings.SetKey(binding, key);
            pauseKeyLabels[(int)binding].text = key.ToString();
            pauseKeyCapture = null;
            return;
        }
    }

    /// <summary>
    /// Starts capturing a new key for the selected pause-menu binding.
    /// </summary>
    private void BeginPauseKeyCapture(ChartEditorKeyBinding binding)
    {
        pauseKeyCapture = binding;
        pauseStatusLabel.text = "Press a key to change the binding";
    }

    /// <summary>
    /// Switches from the pause navigation buttons to the settings panel.
    /// </summary>
    private void OpenPauseSettings()
    {
        pauseMenu.SetActive(false);
        pauseSettings.SetActive(true);
        pauseStatusLabel.text = string.Empty;
    }

    /// <summary>
    /// Closes pause settings and returns to the pause navigation buttons.
    /// </summary>
    private void ClosePauseSettings()
    {
        pauseKeyCapture = null;
        pauseSettings.SetActive(false);
        pauseMenu.SetActive(true);
        pauseStatusLabel.text = string.Empty;
    }

    /// <summary>
    /// Starts the three-second ready countdown before resuming the song.
    /// </summary>
    private void ResumeFromPause()
    {
        if (resuming)
        {
            return;
        }

        ClosePauseSettings();
        pauseMenu.SetActive(false);
        resumeCountdownLabel.gameObject.SetActive(true);
        resumeCountdownUntil = Time.unscaledTime + 3f;
        resuming = true;
    }

    /// <summary>
    /// Updates the ready countdown and restores DSP timing when it finishes.
    /// </summary>
    private void UpdateResumeCountdown()
    {
        float remaining = resumeCountdownUntil - Time.unscaledTime;
        if (remaining > 0f)
        {
            resumeCountdownLabel.text = Mathf.CeilToInt(remaining).ToString();
            return;
        }

        resumeCountdownLabel.gameObject.SetActive(false);
        pauseOverlay.SetActive(false);
        paused = false;
        resuming = false;
        audioSource.UnPause();
        songStartDspTime += AudioSettings.dspTime - pauseStartedDspTime;
    }

    /// <summary>
    /// Pauses audio and gameplay while preserving the elapsed song position.
    /// </summary>
    private void PauseSong()
    {
        if (paused || resuming)
        {
            return;
        }

        paused = true;
        pauseStartedDspTime = AudioSettings.dspTime;
        audioSource.Pause();
        pauseOverlay.transform.SetAsLastSibling();
        pauseMenu.SetActive(true);
        pauseSettings.SetActive(false);
        pauseOverlay.SetActive(true);
    }

    /// <summary>
    /// Creates a text button used by the pause navigation and settings panels.
    /// </summary>
    private Button CreatePauseButton(string label, Transform parent, Vector2 position, Action onClick,
        Vector2? size = null, int fontSize = 26)
    {
        Image image = CreateImage(label + " Button", parent, null, position, 1f);
        image.color = new Color(0.19f, 0.37f, 0.55f, 1f);
        image.raycastTarget = true;
        image.rectTransform.sizeDelta = size ?? new Vector2(300f, 64f);
        Button button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(() => onClick());
        Text text = CreateLabel(label + " Label", image.transform, Vector2.zero, fontSize);
        text.alignment = TextAnchor.MiddleCenter;
        text.text = label;
        return button;
    }

    /// <summary>
    /// Creates a toggle control for pause-menu settings.
    /// </summary>
    private static Toggle CreatePauseToggle(Transform parent, Vector2 position)
    {
        GameObject toggleObject = new GameObject("Pause Toggle", typeof(RectTransform), typeof(Image), typeof(Toggle));
        toggleObject.transform.SetParent(parent, false);
        SetRect(toggleObject.GetComponent<RectTransform>(), position, new Vector2(42f, 42f));
        Image background = toggleObject.GetComponent<Image>();
        background.color = new Color(0.24f, 0.29f, 0.38f, 1f);
        background.raycastTarget = true;
        Image checkmark = CreateImage("Checkmark", toggleObject.transform, null, Vector2.zero, 1f);
        checkmark.color = new Color(0.3f, 0.82f, 0.55f, 1f);
        checkmark.raycastTarget = false;
        SetRect(checkmark.rectTransform, Vector2.zero, new Vector2(26f, 26f));
        Toggle toggle = toggleObject.GetComponent<Toggle>();
        toggle.targetGraphic = background;
        toggle.graphic = checkmark;
        return toggle;
    }

    /// <summary>
    /// Stretches a UI rectangle across the full gameplay canvas.
    /// </summary>
    private static void StretchToCanvas(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    /// <summary>
    /// Assigns centered positioning and dimensions to a UI rectangle.
    /// </summary>
    private static void SetRect(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private void LoadSelectedChart()
    {
        SongDefinition definition = SongSelectionState.SelectedSong;
        song = definition != null ? definition.audioClip : null;
        if (!RhythmChartLoader.TryLoad(song, SongSelectionState.SelectedDifficulty, definition,
            out chart, out string error))
        {
            ShowError(error);
            return;
        }

        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
        }

        audioSource.playOnAwake = false;
        audioSource.clip = song;
        audioSource.loop = false;
        songStartDspTime = AudioSettings.dspTime + 0.1;
        audioSource.PlayScheduled(songStartDspTime);
        songStarted = true;
        statusLabel.text = definition.DisplayTitle + " - " + SongSelectionState.SelectedDifficulty;
        ShowCreditsPopup(definition.DisplayTitle);
    }

    /// <summary>
    /// Shows the selected song's creator credits in the top-right popup.
    /// </summary>
    private void ShowCreditsPopup(string songTitle)
    {
        string credits = GetCreditsText(songTitle);
        if (string.IsNullOrEmpty(credits))
        {
            return;
        }

        if (creditsPopup == null)
        {
            Image popupBackground = CreateImage("Credits Popup", canvas.transform, null, Vector2.zero, 1f);
            popupBackground.color = new Color(0.055f, 0.07f, 0.12f, 0.95f);
            popupBackground.raycastTarget = false;
            RectTransform popupRect = popupBackground.rectTransform;
            popupRect.anchorMin = Vector2.one;
            popupRect.anchorMax = Vector2.one;
            popupRect.pivot = Vector2.one;
            popupRect.anchoredPosition = new Vector2(-24f, -24f);
            popupRect.sizeDelta = new Vector2(430f, 120f);

            Text popupText = CreateLabel("Credits Popup Text", popupBackground.transform, Vector2.zero, 22);
            popupText.alignment = TextAnchor.MiddleRight;
            popupText.horizontalOverflow = HorizontalWrapMode.Wrap;
            popupText.verticalOverflow = VerticalWrapMode.Overflow;
            RectTransform textRect = popupText.rectTransform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(16f, 8f);
            textRect.offsetMax = new Vector2(-16f, -8f);
            creditsPopup = popupBackground.gameObject;
        }

        creditsPopup.GetComponentInChildren<Text>().text = credits;
        creditsPopup.SetActive(true);
        creditsPopupUntil = Time.unscaledTime + 3f;
    }

    /// <summary>
    /// Resolves the configured creator credit text for a song title.
    /// </summary>
    private static string GetCreditsText(string songTitle)
    {
        if (songTitle.IndexOf("Desire Drive", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return "Remix creator: puyopuyomegafan\nOriginal creator: Team Shanghai Alice/ZUN";
        }

        if (songTitle.IndexOf("FROL", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return "Creator: FROL\nInspired by: Team Shanghai Alice/ZUN";
        }

        return string.Empty;
    }

    private bool HasLaneSprites()
    {
        if (laneSprites == null || laneSprites.Length != LaneCount)
        {
            return false;
        }

        for (int i = 0; i < LaneCount; i++)
        {
            if (laneSprites[i] == null)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Spawns notes at their unchanged chart timestamps using the difficulty-specific travel
    /// duration while preserving each note's lane position.
    /// </summary>
    private void SpawnDueNotes(float songTime)
    {
        while (nextNoteIndex < chart.notes.Count)
        {
            RhythmChartNote chartNote = chart.notes[nextNoteIndex];
            float noteTime = chartNote.beat * 60f / chart.bpm;
            if (noteTime - songTime > ActiveNoteLeadTime)
            {
                break;
            }

            Image noteImage = GetPooledNote();
            noteImage.sprite = laneSprites[chartNote.lane];
            noteImage.enabled = true;
            noteImage.rectTransform.anchoredPosition = new Vector2(
                (chartNote.lane - 1.5f) * LaneSpacing, SpawnY);
            activeNotes.Add(new RuntimeNote
            {
                image = noteImage,
                time = noteTime,
                lane = chartNote.lane
            });
            nextNoteIndex++;
        }
    }

    /// <summary>
    /// Updates note movement between the unchanged spawn and receptor positions.
    /// </summary>
    private void UpdateActiveNotes(float songTime)
    {
        for (int i = activeNotes.Count - 1; i >= 0; i--)
        {
            RuntimeNote note = activeNotes[i];
            float progress = 1f - (note.time - songTime) / ActiveNoteLeadTime;
            note.image.rectTransform.anchoredPosition = new Vector2(
                note.image.rectTransform.anchoredPosition.x,
                Mathf.Lerp(SpawnY, ReceptorY, progress));

            if (songTime - note.time > badWindowMilliseconds / 1000f)
            {
                JudgeNote(note, HitJudgment.Missed);
                RemoveNoteAt(i);
            }
        }

        UpdateScoreLabel();
    }

    /// <summary>
    /// Reads the persisted lane bindings, pulses the pressed lane, and evaluates it against its closest note.
    /// </summary>
    private void ProcessInput(float songTime)
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            return;
        }

        for (int lane = 0; lane < LaneCount; lane++)
        {
            // Lane bindings follow the enum order after ToggleEditor.
            ChartEditorKeyBinding binding = (ChartEditorKeyBinding)(lane + 1);
            if (GetKey(keyboard, GameOptionsSettings.GetKey(binding)))
            {
                PulseReceptor(lane);
                TryHitLane(lane, songTime);
            }
        }
    }

    /// <summary>
    /// Starts a short scale pulse on the receptor assigned to the pressed lane.
    /// </summary>
    private void PulseReceptor(int lane)
    {
        receptorPulseStartedAt[lane] = Time.unscaledTime;
        receptorPulseActive[lane] = true;
    }

    /// <summary>
    /// Attempts to hit the closest note in the pressed lane and reports whether it succeeded.
    /// </summary>
    private bool TryHitLane(int lane, float songTime)
    {
        int candidateIndex = -1;
        float closestDistance = float.MaxValue;
        for (int i = 0; i < activeNotes.Count; i++)
        {
            RuntimeNote note = activeNotes[i];
            if (note.lane != lane)
            {
                continue;
            }

            float distance = Mathf.Abs(note.time - songTime);
            if (distance <= badWindowMilliseconds / 1000f && distance < closestDistance)
            {
                closestDistance = distance;
                candidateIndex = i;
            }
        }

        if (candidateIndex < 0)
        {
            return false;
        }

        RuntimeNote candidate = activeNotes[candidateIndex];
        receptorHighlightUntil[lane] = Time.unscaledTime + 0.1f;
        receptors[lane].color = Color.white;
        JudgeNote(candidate, GetJudgment(MillisecondsBetween(candidate.time, songTime)));
        RemoveNoteAt(candidateIndex);
        return true;
    }

    /// <summary>
    /// Applies one score and statistic update, then displays its feedback without allowing a second award.
    /// </summary>
    private void JudgeNote(RuntimeNote note, HitJudgment judgment)
    {
        if (note.judged)
        {
            return;
        }

        note.judged = true;
        switch (judgment)
        {
            case HitJudgment.Perfect:
                perfectCount++;
                score += 3f;
                break;
            case HitJudgment.Good:
                goodCount++;
                score += 1f;
                break;
            case HitJudgment.Bad:
                badCount++;
                score += 0.5f;
                break;
            case HitJudgment.Missed:
                missCount++;
                score -= 1f;
                break;
        }

        ShowJudgment(judgment);
        UpdateScoreLabel();
    }

    /// <summary>
    /// Converts the DSP-clock difference to milliseconds using an absolute early/late offset.
    /// </summary>
    private static float MillisecondsBetween(float scheduledTime, float actualTime)
    {
        return Mathf.Abs(actualTime - scheduledTime) * 1000f;
    }

    /// <summary>
    /// Selects the best configured judgment for a timing difference.
    /// </summary>
    private HitJudgment GetJudgment(float differenceMilliseconds)
    {
        if (differenceMilliseconds <= perfectWindowMilliseconds)
        {
            return HitJudgment.Perfect;
        }

        if (differenceMilliseconds <= goodWindowMilliseconds)
        {
            return HitJudgment.Good;
        }

        return HitJudgment.Bad;
    }

    /// <summary>
    /// Shows one reusable, color-coded judgment label and starts its brief fade.
    /// </summary>
    private void ShowJudgment(HitJudgment judgment)
    {
        judgmentLabel.text = GetJudgmentText(judgment);
        judgmentLabel.color = GetJudgmentColor(judgment);
        judgmentCanvasGroup.alpha = 1f;
        judgmentShownUntil = Time.unscaledTime + 0.75f;
    }

    /// <summary>
    /// Returns the display text for a judgment.
    /// </summary>
    private static string GetJudgmentText(HitJudgment judgment)
    {
        switch (judgment)
        {
            case HitJudgment.Perfect: return "Perfect!";
            case HitJudgment.Good: return "Good!";
            case HitJudgment.Bad: return "Bad...";
            default: return "Missed...";
        }
    }

    /// <summary>
    /// Returns the readable feedback color associated with a judgment.
    /// </summary>
    private static Color GetJudgmentColor(HitJudgment judgment)
    {
        switch (judgment)
        {
            case HitJudgment.Perfect: return new Color(0.35f, 1f, 0.65f);
            case HitJudgment.Good: return new Color(0.4f, 0.8f, 1f);
            case HitJudgment.Bad: return new Color(1f, 0.75f, 0.25f);
            default: return new Color(1f, 0.35f, 0.35f);
        }
    }

    private void RemoveNoteAt(int index)
    {
        RuntimeNote note = activeNotes[index];
        note.image.enabled = false;
        notePool.Add(note.image);
        activeNotes.RemoveAt(index);
    }

    private Image GetPooledNote()
    {
        if (notePool.Count > 0)
        {
            Image pooled = notePool[notePool.Count - 1];
            notePool.RemoveAt(notePool.Count - 1);
            return pooled;
        }

        return CreateImage("Falling Note", canvas.transform, null, Vector2.zero, 1f);
    }

    private float GetSongTime()
    {
        return Mathf.Max(0f, (float)(AudioSettings.dspTime - songStartDspTime));
    }

    /// <summary>
    /// Confirms that the configured windows produce an unambiguous judgment order.
    /// </summary>
    private bool HasValidTimingWindows()
    {
        return perfectWindowMilliseconds >= 0f
            && perfectWindowMilliseconds <= goodWindowMilliseconds
            && goodWindowMilliseconds <= badWindowMilliseconds;
    }

    /// <summary>
    /// Displays the completion message and creates the button for returning to the title scene.
    /// </summary>
    private void FinishSong(string message)
    {
        finished = true;
        statusLabel.text = message;
        ClearActiveNotes();
        CreateExitButton();
    }

    private void ShowError(string message)
    {
        finished = true;
        statusLabel.text = "Unable to start gameplay:\n" + message;
        Debug.LogError(statusLabel.text, this);
    }

    private void ClearActiveNotes()
    {
        for (int i = activeNotes.Count - 1; i >= 0; i--)
        {
            RemoveNoteAt(i);
        }
    }

    /// <summary>
    /// Refreshes the persistent score and judgment statistics shown during gameplay.
    /// </summary>
    private void UpdateScoreLabel()
    {
        missLabel.text = "Misses: " + missCount;
        scoreLabel.text = "Score: " + score.ToString("0.##");
    }

    /// <summary>
    /// Creates the completion-screen button that returns to the title scene.
    /// </summary>
    private void CreateExitButton()
    {
        Image buttonImage = CreateImage("Exit Button", canvas.transform, null, new Vector2(0f, -250f), 1f);
        buttonImage.color = new Color(0.19f, 0.37f, 0.55f, 1f);
        buttonImage.raycastTarget = true;
        buttonImage.rectTransform.sizeDelta = new Vector2(260f, 80f);

        Button exitButton = buttonImage.gameObject.AddComponent<Button>();
        exitButton.targetGraphic = buttonImage;
        exitButton.onClick.AddListener(ReturnToTitle);
        Text exitLabel = CreateLabel("Exit Button Label", buttonImage.transform, Vector2.zero, 32);
        exitLabel.alignment = TextAnchor.MiddleCenter;
        exitLabel.text = "Exit";
    }

    /// <summary>
    /// Validates and loads the configured title scene.
    /// </summary>
    private void ReturnToTitle()
    {
        if (string.IsNullOrWhiteSpace(titleSceneName))
        {
            Debug.LogError("A title scene has not been assigned.", this);
            return;
        }

        if (!Application.CanStreamedLevelBeLoaded(titleSceneName))
        {
            Debug.LogError("The title scene is not available in Build Settings: " + titleSceneName, this);
            return;
        }

        SceneManager.LoadScene(titleSceneName);
    }

    /// <summary>
    /// Ensures the gameplay UI has an Input System event module for button interaction.
    /// </summary>
    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null)
        {
            return;
        }

        GameObject eventSystemObject = new GameObject("EventSystem", typeof(EventSystem));
        eventSystemObject.AddComponent<InputSystemUIInputModule>();
    }

    /// <summary>
    /// Restores receptor colors and fades the reusable judgment label using unscaled UI time.
    /// </summary>
    private void LateUpdate()
    {
        for (int lane = 0; lane < LaneCount; lane++)
        {
            if (Time.unscaledTime > receptorHighlightUntil[lane])
            {
                receptors[lane].color = Color.white;
            }

            if (receptorPulseActive[lane])
            {
                float progress = (Time.unscaledTime - receptorPulseStartedAt[lane]) / ActiveReceptorPulseDuration;
                if (progress >= 1f)
                {
                    receptorPulseActive[lane] = false;
                    receptors[lane].rectTransform.localScale = Vector3.one * receptorScale;
                }
                else
                {
                    float pulse = 1f + Mathf.Sin(progress * Mathf.PI) * (ReceptorPulseScale - 1f);
                    receptors[lane].rectTransform.localScale = Vector3.one * (receptorScale * pulse);
                }
            }
        }

        if (judgmentCanvasGroup != null && Time.unscaledTime >= judgmentShownUntil)
        {
            float fadeProgress = Mathf.Clamp01((Time.unscaledTime - judgmentShownUntil) / 0.35f);
            judgmentCanvasGroup.alpha = 1f - fadeProgress;
        }
    }

    private static bool GetKey(Keyboard keyboard, Key key)
    {
        return keyboard[key].wasPressedThisFrame;
    }

    private static float GetLaneRotation(int lane)
    {
        switch (lane)
        {
            case 0:
                return 90f;
            case 1:
                return 0f;
            case 2:
                return 180f;
            case 3:
                return 270f;
            default:
                throw new ArgumentOutOfRangeException(nameof(lane), lane, "Lane must be between 0 and 3.");
        }
    }

    private static Image CreateImage(string name, Transform parent, Sprite sprite, Vector2 position, float scale,
        float rotation = 0f)
    {
        GameObject imageObject = new GameObject(name, typeof(RectTransform), typeof(Image));
        imageObject.transform.SetParent(parent, false);
        RectTransform rect = imageObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.localRotation = Quaternion.Euler(0f, 0f, rotation);
        rect.sizeDelta = new Vector2(96f, 96f);
        rect.localScale = Vector3.one * scale;
        Image image = imageObject.GetComponent<Image>();
        image.sprite = sprite;
        image.preserveAspect = true;
        image.raycastTarget = false;
        return image;
    }

    private static Text CreateLabel(string name, Transform parent, Vector2 position, int fontSize)
    {
        GameObject labelObject = new GameObject(name, typeof(RectTransform), typeof(Text));
        labelObject.transform.SetParent(parent, false);
        RectTransform rect = labelObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(500f, 100f);
        Text label = labelObject.GetComponent<Text>();
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = fontSize;
        label.color = Color.white;
        return label;
    }

    /// <summary>
    /// Formats a normalized volume value as the percentage shown by the options UI.
    /// </summary>
    private static string FormatVolume(float value)
    {
        return Mathf.RoundToInt(value * 100f) + "%";
    }

    /// <summary>
    /// Creates a centered label with the same configurable size and alignment used by menu options.
    /// </summary>
    private static Text CreateLabel(string name, Transform parent, Vector2 position, Vector2 size, int fontSize,
        TextAnchor alignment = TextAnchor.MiddleCenter)
    {
        Text label = CreateLabel(name, parent, position, fontSize);
        label.alignment = alignment;
        label.rectTransform.sizeDelta = size;
        return label;
    }
}
