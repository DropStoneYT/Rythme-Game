using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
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

    [Header("Gameplay")]
    [SerializeField, Range(0.05f, 0.5f)] private float hitWindowSeconds = 0.15f;
    [SerializeField, Range(0.1f, 5f)] private float noteLeadTime = NoteTravelTime;
    [SerializeField] private Sprite[] laneSprites = new Sprite[LaneCount];
    [SerializeField] private Sprite arrowKeySprite;
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private float receptorScale = 1f;

    private readonly List<RuntimeNote> activeNotes = new List<RuntimeNote>();
    private readonly List<Image> notePool = new List<Image>();
    private readonly Image[] receptors = new Image[LaneCount];
    private readonly float[] receptorHighlightUntil = new float[LaneCount];
    private Canvas canvas;
    private Text scoreLabel;
    private Text statusLabel;
    private RhythmChartData chart;
    private AudioClip song;
    private double songStartDspTime;
    private int nextNoteIndex;
    private int hitCount;
    private int missCount;
    private bool songStarted;
    private bool finished;
    private bool configured;

    private sealed class RuntimeNote
    {
        public Image image;
        public float time;
        public int lane;
    }

    /// <summary>
    /// Applies scene-authored sprites, audio, timing, and receptor settings before gameplay starts.
    /// </summary>
    public void Configure(Sprite[] sprites, Sprite configuredArrowKeySprite, AudioSource source, float configuredHitWindow,
        float configuredLeadTime, float configuredReceptorScale)
    {
        if (sprites != null && sprites.Length == LaneCount)
        {
            laneSprites = sprites;
        }

        arrowKeySprite = configuredArrowKeySprite;
        audioSource = source;
        hitWindowSeconds = configuredHitWindow;
        noteLeadTime = configuredLeadTime;
        receptorScale = configuredReceptorScale;
        configured = true;
    }

    private void Start()
    {
        if (!configured)
        {
            configured = true;
        }

        BuildInterface();
        if (!HasLaneSprites() || arrowKeySprite == null)
        {
            ShowError("Assign four lane sprites and the ArrowKey sprite in the gameplay scene.");
            return;
        }

        LoadSelectedChart();
    }

    private void Update()
    {
        if (!songStarted || finished)
        {
            return;
        }

        float songTime = GetSongTime();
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

    private void BuildInterface()
    {
        GameObject canvasObject = new GameObject("Gameplay Canvas", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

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

        scoreLabel = CreateLabel("Score", canvas.transform, new Vector2(-500f, 300f), 32);
        statusLabel = CreateLabel("Status", canvas.transform, new Vector2(0f, 300f), 28);
        scoreLabel.alignment = TextAnchor.MiddleLeft;
        statusLabel.alignment = TextAnchor.MiddleCenter;
        scoreLabel.text = "Hits: 0   Misses: 0";
        statusLabel.text = string.Empty;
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

    private void SpawnDueNotes(float songTime)
    {
        while (nextNoteIndex < chart.notes.Count)
        {
            RhythmChartNote chartNote = chart.notes[nextNoteIndex];
            float noteTime = chartNote.beat * 60f / chart.bpm;
            if (noteTime - songTime > noteLeadTime)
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

    private void UpdateActiveNotes(float songTime)
    {
        for (int i = activeNotes.Count - 1; i >= 0; i--)
        {
            RuntimeNote note = activeNotes[i];
            float progress = 1f - (note.time - songTime) / noteLeadTime;
            note.image.rectTransform.anchoredPosition = new Vector2(
                note.image.rectTransform.anchoredPosition.x,
                Mathf.Lerp(SpawnY, ReceptorY, progress));

            if (songTime - note.time > hitWindowSeconds)
            {
                missCount++;
                RemoveNoteAt(i);
            }
        }

        UpdateScoreLabel();
    }

    private void ProcessInput(float songTime)
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            return;
        }

        Key[] keys = { Key.LeftArrow, Key.UpArrow, Key.DownArrow, Key.RightArrow };
        for (int lane = 0; lane < LaneCount; lane++)
        {
            if (GetKey(keyboard, keys[lane]))
            {
                TryHitLane(lane, songTime);
            }
        }
    }

    private void TryHitLane(int lane, float songTime)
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
            if (distance <= hitWindowSeconds && distance < closestDistance)
            {
                closestDistance = distance;
                candidateIndex = i;
            }
        }

        if (candidateIndex < 0)
        {
            return;
        }

        hitCount++;
        receptorHighlightUntil[lane] = Time.unscaledTime + 0.1f;
        receptors[lane].color = Color.white;
        RemoveNoteAt(candidateIndex);
        UpdateScoreLabel();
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

    private void FinishSong(string message)
    {
        finished = true;
        statusLabel.text = message + "\nHits: " + hitCount + "   Misses: " + missCount;
        ClearActiveNotes();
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

    private void UpdateScoreLabel()
    {
        scoreLabel.text = "Hits: " + hitCount + "   Misses: " + missCount;
    }

    private void LateUpdate()
    {
        for (int lane = 0; lane < LaneCount; lane++)
        {
            if (Time.unscaledTime > receptorHighlightUntil[lane])
            {
                receptors[lane].color = Color.white;
            }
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
}
