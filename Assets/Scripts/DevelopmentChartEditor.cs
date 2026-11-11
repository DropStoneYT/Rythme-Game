using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Provides the in-game chart authoring window for creating and editing song charts.
/// </summary>
public sealed class DevelopmentChartEditor : MonoBehaviour
{
    private const int LaneCount = 4;
    private const int MaximumBpm = 400;
    private const int MaximumSubdivision = 16;
    private const float RowHeight = 32f;
    private const float LaneHeaderWidth = 72f;
    private static readonly string[] LaneNames = { "Orange Arrow", "RedArrow", "BlueArrow", "GreenArrow" };
    private static readonly GUIContent EmptyContent = GUIContent.none;

    [SerializeField] private AudioSource previewAudioSource;
    [SerializeField] private AudioClip[] songs;
    [SerializeField] private int selectedSongIndex;
    [Tooltip("Assign sprites in this order: Orange Arrow, RedArrow, BlueArrow, GreenArrow.")]
    [SerializeField] private Sprite[] laneSprites = new Sprite[LaneCount];
    [SerializeField, Range(1, MaximumBpm)] private int bpm = 120;
    [SerializeField, Range(1, MaximumSubdivision)] private int subdivision = 4;
    [SerializeField] private ChartDifficulty editingDifficulty = ChartDifficulty.Easy;

    private readonly List<ChartNote> notes = new List<ChartNote>();
    // This lookup is derived from beat/lane data and rebuilt when timing settings change.
    private readonly HashSet<long> noteCells = new HashSet<long>();
    private readonly Dictionary<long, List<int>> noteIndicesByCell = new Dictionary<long, List<int>>();
    private readonly Rect[] laneSpriteUvs = new Rect[LaneCount];
    private readonly bool[] laneSpriteUvValid = new bool[LaneCount];
    private bool editorOpen;
    private bool chartDirty;
    private bool cursorWasVisible;
    private CursorLockMode previousCursorLockState;
    private string statusMessage = "No saved chart for this song yet.";
    private string bpmInput = "120";
    private Vector2 scrollPosition;
    private Rect windowRect;
    private bool windowPositionInitialized;
    private int cachedTotalSteps;
    private bool totalStepsDirty = true;
    private bool hasPendingRewindGraceInterval;
    private float pendingRewindGraceStartTime;
    private float pendingRewindGraceEndTime;

    /// <summary>
    /// Returns the selected song only when the serialized song list and index are valid.
    /// A missing clip is represented as null so callers can disable song-dependent actions.
    /// </summary>
    private AudioClip SelectedSong
    {
        get
        {
            if (songs == null || songs.Length == 0 || selectedSongIndex < 0 || selectedSongIndex >= songs.Length)
            {
                return null;
            }

            return songs[selectedSongIndex];
        }
    }

    /// <summary>
    /// Prepares the preview source and restores this song's chart when the component starts.
    /// The source is created only when no source was assigned or already exists on this object.
    /// </summary>
    private void Awake()
    {
        Debug.Log("DevelopmentChartEditor Awake");

        if (previewAudioSource == null)
        {
            previewAudioSource = GetComponent<AudioSource>();
            if (previewAudioSource == null)
            {
                previewAudioSource = gameObject.AddComponent<AudioSource>();
            }
        }

        previewAudioSource.playOnAwake = false;
        CacheLaneSpriteUvs();
        SetSelectedSong();
        LoadChart();
    }

    /// <summary>
    /// Handles the configurable editor shortcut independently of gameplay input. Disabling
    /// the editor in Options also closes it if it was already open.
    /// </summary>
    private void Update()
    {
        if (!GameOptionsSettings.ChartEditorEnabled)
        {
            if (editorOpen)
            {
                SetEditorOpen(false);
            }
        }
        else if (!GameOptionsSettings.IsCapturingKey
            && GameOptionsSettings.KeyCapturedFrame != Time.frameCount)
        {
            Keyboard keyboard = Keyboard.current;
            Key toggleKey = GameOptionsSettings.ChartEditorToggleKey;
            if (keyboard != null)
            {
                for (int i = 0; i < keyboard.allKeys.Count; i++)
                {
                    var control = keyboard.allKeys[i];
                    if (control.keyCode == toggleKey && control.wasPressedThisFrame)
                    {
                        SetEditorOpen(!editorOpen);
                        break;
                    }
                }
            }
        }

        if (editorOpen && !GameOptionsSettings.IsCapturingKey
            && GameOptionsSettings.KeyCapturedFrame != Time.frameCount
            && previewAudioSource != null && previewAudioSource.isPlaying)
        {
            ProcessKeyboardNoteInput();
        }
    }

    /// <summary>
    /// Maps configurable lane keys to the established lane order and converts preview position
    /// to a subdivision step before using the same toggle path as a grid click.
    /// </summary>
    private void ProcessKeyboardNoteInput()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            return;
        }

        int step = Mathf.RoundToInt(previewAudioSource.time * bpm / 60f * subdivision);
        // Preserve the chart's serialized lane order while allowing each physical key to be rebound.
        if (WasKeyPressed(keyboard, GameOptionsSettings.GetKey(ChartEditorKeyBinding.LaneLeft)))
        {
            ToggleNote(step, 0);
        }
        if (WasKeyPressed(keyboard, GameOptionsSettings.GetKey(ChartEditorKeyBinding.LaneUp)))
        {
            ToggleNote(step, 1);
        }
        if (WasKeyPressed(keyboard, GameOptionsSettings.GetKey(ChartEditorKeyBinding.LaneDown)))
        {
            ToggleNote(step, 2);
        }
        if (WasKeyPressed(keyboard, GameOptionsSettings.GetKey(ChartEditorKeyBinding.LaneRight)))
        {
            ToggleNote(step, 3);
        }
    }

    /// <summary>
    /// Resolves a saved Input System key by enum instead of using fixed arrow-key controls.
    /// </summary>
    private static bool WasKeyPressed(Keyboard keyboard, Key key)
    {
        if (key == Key.None)
        {
            return false;
        }

        for (int i = 0; i < keyboard.allKeys.Count; i++)
        {
            var control = keyboard.allKeys[i];
            if (control.keyCode == key)
            {
                return control.wasPressedThisFrame;
            }
        }

        return false;
    }

    /// <summary>
    /// Restores the user's cursor state if this component is disabled while the editor is open.
    /// </summary>
    private void OnDisable()
    {
        if (editorOpen)
        {
            RestoreCursor();
            editorOpen = false;
        }
    }

    /// <summary>
    /// Draws the editor only while open, centering its initial window and preserving GUI tint
    /// after drawing the dimmed game backdrop.
    /// </summary>
    private void OnGUI()
    {
        if (!editorOpen)
        {
            return;
        }

        if (!windowPositionInitialized)
        {
            float width = Mathf.Min(1100f, Screen.width - 24f);
            float height = Mathf.Min(820f, Screen.height - 24f);
            windowRect = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);
            windowPositionInitialized = true;
        }

        Color previousColor = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.72f);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = previousColor;

        windowRect = GUI.Window(7412, windowRect, DrawEditorWindow, "Development Chart Editor");
    }

    /// <summary>
    /// Composes the song selector, editing controls, status, and scrollable chart grid into
    /// the draggable IMGUI window.
    /// </summary>
    private void DrawEditorWindow(int windowId)
    {
        GUILayout.BeginVertical();

        GUILayout.BeginHorizontal();
        GUILayout.Label(SelectedSong != null ? SelectedSong.name : "No song assigned", GUILayout.ExpandWidth(true));
        if (GUILayout.Button("Close (F8)", GUILayout.Width(110f)))
        {
            SetEditorOpen(false);
        }
        GUILayout.EndHorizontal();

        DrawSongSelector();
        DrawControls();

        GUILayout.Label(statusMessage, GUILayout.Height(24f));
        DrawGrid();

        GUILayout.EndVertical();
        GUI.DragWindow(new Rect(0f, 0f, windowRect.width, 22f));
    }

    /// <summary>
    /// Lists assigned songs and prevents selecting an empty slot or redundantly reloading
    /// the song that is already active.
    /// </summary>
    private void DrawSongSelector()
    {
        if (songs == null || songs.Length == 0)
        {
            return;
        }

        GUILayout.BeginHorizontal();
        GUILayout.Label("Song", GUILayout.Width(45f));
        for (int i = 0; i < songs.Length; i++)
        {
            string songName = songs[i] != null ? songs[i].name : "Unassigned";
            GUI.enabled = songs[i] != null && i != selectedSongIndex;
            if (GUILayout.Button(songName))
            {
                SwitchSong(i);
            }
        }
        GUI.enabled = true;
        GUILayout.EndHorizontal();
    }

    /// <summary>
    /// Draws chart settings and transport controls. BPM text is accepted only when it parses
    /// to the supported range, so incomplete or invalid typing does not alter the chart.
    /// </summary>
    private void DrawControls()
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label("BPM", GUILayout.Width(38f));
        string newBpmInput = GUILayout.TextField(bpmInput, GUILayout.Width(58f));
        if (newBpmInput != bpmInput)
        {
            bpmInput = newBpmInput;
            if (int.TryParse(bpmInput, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedBpm)
                && parsedBpm >= 1 && parsedBpm <= MaximumBpm && parsedBpm != bpm)
            {
                bpm = parsedBpm;
                totalStepsDirty = true;
                chartDirty = true;
            }
        }

        GUILayout.Space(16f);
        GUILayout.Label("Subdivision", GUILayout.Width(78f));
        if (GUILayout.Button("-", GUILayout.Width(28f)))
        {
            SetSubdivision(subdivision - 1);
        }
        GUILayout.Label(subdivision.ToString(CultureInfo.InvariantCulture), GUILayout.Width(24f));
        if (GUILayout.Button("+", GUILayout.Width(28f)))
        {
            SetSubdivision(subdivision + 1);
        }

        GUILayout.Space(16f);
        if (GUILayout.Button(previewAudioSource != null && previewAudioSource.isPlaying ? "Pause" : "Play", GUILayout.Width(70f)))
        {
            TogglePlayback();
        }
        if (GUILayout.Button("Save", GUILayout.Width(70f)))
        {
            SaveChart();
        }
        if (GUILayout.Button("Load", GUILayout.Width(70f)))
        {
            LoadChart();
        }
        if (GUILayout.Button("Easy", GUILayout.Width(65f)))
        {
            SetEditingDifficulty(ChartDifficulty.Easy);
        }
        if (GUILayout.Button("Difficult", GUILayout.Width(80f)))
        {
            SetEditingDifficulty(ChartDifficulty.Difficult);
        }
        if (GUILayout.Button("Rewind 6s & Undo 5s", GUILayout.Width(150f)))
        {
            RewindSixSecondsAndUndoFiveSeconds();
        }

        GUILayout.FlexibleSpace();
        GUILayout.Label(string.Format(CultureInfo.InvariantCulture, "{0:0.00}s / {1:0.00}s", GetPlaybackTime(), SelectedSong != null ? SelectedSong.length : 0f));
        GUILayout.EndHorizontal();
    }

    /// <summary>
    /// Builds a four-lane grid whose rows correspond to beat subdivisions. Converts audio time
    /// into a display step for scrolling and the playhead; saved notes remain beat/lane data.
    /// </summary>
    private void DrawGrid()
    {
        GUILayout.BeginHorizontal();
        GUILayout.Space(LaneHeaderWidth);
        for (int lane = 0; lane < LaneCount; lane++)
        {
            GUILayout.Label(LaneNames[lane], GUILayout.ExpandWidth(true));
        }
        GUILayout.EndHorizontal();

        Rect gridRect = GUILayoutUtility.GetRect(0f, 10000f, 0f, 10000f, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
        int totalSteps = GetTotalSteps();
        float contentHeight = totalSteps * RowHeight;
        float contentWidth = Mathf.Max(200f, gridRect.width - 20f);
        // Convert audio time to a grid step only for drawing; notes remain stored as beats and lanes.
        float playbackStep = GetPlaybackTime() * bpm / 60f * subdivision;
        if (previewAudioSource != null && previewAudioSource.isPlaying)
        {
            // Keep the active step in view while leaving space below it for upcoming notes.
            scrollPosition.y = Mathf.Clamp(playbackStep * RowHeight - gridRect.height * 0.4f, 0f, Mathf.Max(0f, contentHeight - gridRect.height));
        }

        Rect contentRect = new Rect(0f, 0f, contentWidth, contentHeight);
        scrollPosition = GUI.BeginScrollView(gridRect, scrollPosition, contentRect);
        try
        {
            float laneWidth = (contentWidth - LaneHeaderWidth) / LaneCount;
            int firstVisibleStep = Mathf.Max(0, Mathf.FloorToInt(scrollPosition.y / RowHeight) - 1);
            int lastVisibleStep = Mathf.Min(
                totalSteps - 1,
                Mathf.CeilToInt((scrollPosition.y + gridRect.height) / RowHeight) + 1);
            int barLength = subdivision * 4;
            for (int step = firstVisibleStep; step <= lastVisibleStep; step++)
            {
                float y = step * RowHeight;
                bool barLine = step % barLength == 0;
                Rect labelRect = new Rect(0f, y, LaneHeaderWidth - 4f, RowHeight - 1f);
                GUI.Box(labelRect, barLine
                    ? "Bar " + (step / barLength + 1).ToString(CultureInfo.InvariantCulture)
                    : (step / (float)subdivision + 1f).ToString("0.##", CultureInfo.InvariantCulture));

                for (int lane = 0; lane < LaneCount; lane++)
                {
                    Rect cellRect = new Rect(LaneHeaderWidth + lane * laneWidth, y, laneWidth - 2f, RowHeight - 1f);
                    bool hasNote = HasNote(step, lane);
                    Color oldColor = GUI.color;
                    GUI.color = hasNote ? new Color(0.3f, 0.34f, 0.42f, 1f) : (barLine ? new Color(0.24f, 0.26f, 0.3f, 1f) : new Color(0.17f, 0.19f, 0.22f, 1f));
                    GUI.Box(cellRect, EmptyContent);
                    GUI.color = oldColor;

                    if (GUI.Button(cellRect, EmptyContent, GUIStyle.none))
                    {
                        ToggleNote(step, lane);
                    }

                    if (hasNote)
                    {
                        DrawLaneSprite(lane, cellRect);
                    }
                }
            }

            if (SelectedSong != null && playbackStep <= totalSteps)
            {
                Color oldColor = GUI.color;
                GUI.color = new Color(1f, 0.25f, 0.3f, 0.95f);
                GUI.DrawTexture(new Rect(LaneHeaderWidth, playbackStep * RowHeight, contentWidth - LaneHeaderWidth, 2f), Texture2D.whiteTexture);
                GUI.color = oldColor;
            }
        }
        finally
        {
            GUI.EndScrollView();
        }
    }

    /// <summary>
    /// Draws the assigned lane sprite from its atlas texture rectangle, or a text fallback
    /// when that lane has no sprite assigned.
    /// </summary>
    private void DrawLaneSprite(int lane, Rect cellRect)
    {
        if (laneSprites == null || lane >= laneSprites.Length || laneSprites[lane] == null)
        {
            GUI.Label(cellRect, "Note");
            return;
        }

        Sprite sprite = laneSprites[lane];
        if (!laneSpriteUvValid[lane])
        {
            CacheLaneSpriteUvs();
        }

        Rect uv = laneSpriteUvs[lane];
        float size = Mathf.Min(26f, cellRect.height - 4f);
        Rect iconRect = new Rect(cellRect.x + (cellRect.width - size) * 0.5f, cellRect.y + (cellRect.height - size) * 0.5f, size, size);
        GUI.DrawTextureWithTexCoords(iconRect, sprite.texture, uv, true);
    }

    /// <summary>
    /// Caches atlas UVs because sprite geometry does not change while the editor is open.
    /// </summary>
    private void CacheLaneSpriteUvs()
    {
        for (int lane = 0; lane < LaneCount; lane++)
        {
            laneSpriteUvValid[lane] = false;
            if (laneSprites == null || lane >= laneSprites.Length || laneSprites[lane] == null
                || laneSprites[lane].texture == null)
            {
                continue;
            }

            Sprite sprite = laneSprites[lane];
            Rect textureRect = sprite.textureRect;
            laneSpriteUvs[lane] = new Rect(
                textureRect.x / sprite.texture.width,
                textureRect.y / sprite.texture.height,
                textureRect.width / sprite.texture.width,
                textureRect.height / sprite.texture.height);
            laneSpriteUvValid[lane] = true;
        }
    }

    /// <summary>
    /// Adds a note at the exact subdivision beat or removes the note already occupying that
    /// beat/lane cell, then refreshes the derived lookup and marks the chart dirty.
    /// </summary>
    private void ToggleNote(int step, int lane)
    {
        long cellKey = GetCellKey(step, lane);
        if (noteCells.Contains(cellKey))
        {
            List<int> indices;
            if (noteIndicesByCell.TryGetValue(cellKey, out indices))
            {
                for (int i = indices.Count - 1; i >= 0; i--)
                {
                    notes.RemoveAt(indices[i]);
                }
            }

            RebuildNoteCellCache();
            chartDirty = true;
            return;
        }

        notes.Add(new ChartNote { beat = step / (float)subdivision, lane = lane });
        RebuildNoteCellCache();
        chartDirty = true;
    }

    /// <summary>
    /// Checks the derived cell lookup so drawing each grid cell does not scan the full chart.
    /// </summary>
    private bool HasNote(int step, int lane)
    {
        return noteCells.Contains(GetCellKey(step, lane));
    }

    /// <summary>
    /// Encodes a non-negative grid step and lane into a unique key for the four-lane grid.
    /// </summary>
    private static long GetCellKey(int step, int lane)
    {
        // Pack the grid coordinate into one key so cell lookups do not scan every chart note.
        return (long)step * LaneCount + lane;
    }

    /// <summary>
    /// Recreates the display lookup from authoritative beat/lane note data. This must be called
    /// after notes load or subdivision changes because the same beat maps to a different step.
    /// </summary>
    private void RebuildNoteCellCache()
    {
        noteCells.Clear();
        noteIndicesByCell.Clear();
        for (int i = 0; i < notes.Count; i++)
        {
            long cellKey = GetCellKey(Mathf.RoundToInt(notes[i].beat * subdivision), notes[i].lane);
            noteCells.Add(cellKey);
            List<int> indices;
            if (!noteIndicesByCell.TryGetValue(cellKey, out indices))
            {
                indices = new List<int>();
                noteIndicesByCell.Add(cellKey, indices);
            }

            indices.Add(i);
        }
        totalStepsDirty = true;
    }

    /// <summary>
    /// Determines the grid length from the song duration, then extends it when a saved note
    /// falls beyond that duration so every charted note remains reachable.
    /// </summary>
    private int GetTotalSteps()
    {
        if (!totalStepsDirty)
        {
            return cachedTotalSteps;
        }

        int steps = SelectedSong != null
            ? Mathf.CeilToInt(SelectedSong.length * bpm / 60f * subdivision)
            : subdivision * 16;

        for (int i = 0; i < notes.Count; i++)
        {
            steps = Mathf.Max(steps, Mathf.CeilToInt(notes[i].beat * subdivision) + 1);
        }

        cachedTotalSteps = Mathf.Max(steps, 1);
        totalStepsDirty = false;
        return cachedTotalSteps;
    }

    /// <summary>
    /// Reads the preview source's current position, returning zero when there is no playable clip.
    /// </summary>
    private float GetPlaybackTime()
    {
        return previewAudioSource != null && previewAudioSource.clip != null ? previewAudioSource.time : 0f;
    }

    /// <summary>
    /// Pauses the active preview or starts the selected clip. A newly selected or completed clip
    /// starts from its beginning, while a paused clip resumes from its current time.
    /// </summary>
    private void TogglePlayback()
    {
        if (SelectedSong == null || previewAudioSource == null)
        {
            statusMessage = "Assign a song in the Inspector before previewing.";
            return;
        }

        if (previewAudioSource.isPlaying)
        {
            previewAudioSource.Pause();
            return;
        }

        if (previewAudioSource.clip != SelectedSong)
        {
            previewAudioSource.clip = SelectedSong;
            previewAudioSource.time = 0f;
        }
        else if (previewAudioSource.time >= SelectedSong.length)
        {
            previewAudioSource.time = 0f;
        }

        previewAudioSource.Play();
    }

    /// <summary>
    /// Rewinds the preview by six seconds while removing notes only from the final five
    /// seconds of that interval, leaving one second for the player to enter notes. A
    /// consecutive rewind also removes the grace interval left by the previous rewind.
    /// </summary>
    private void RewindSixSecondsAndUndoFiveSeconds()
    {
        if (SelectedSong == null || previewAudioSource == null || previewAudioSource.clip == null)
        {
            statusMessage = "Assign a song in the Inspector before rewinding.";
            return;
        }

        bool wasPlaying = previewAudioSource.isPlaying;
        float originalTime = Mathf.Clamp(previewAudioSource.time, 0f, SelectedSong.length);
        float targetTime = Mathf.Max(0f, originalTime - 6f);
        float undoStartTime = Mathf.Max(0f, originalTime - 5f);

        if (wasPlaying)
        {
            previewAudioSource.Pause();
        }

        int removedCount = RemoveNotesInTimeRange(undoStartTime, originalTime);
        if (hasPendingRewindGraceInterval
            && Mathf.Abs(originalTime - pendingRewindGraceStartTime) <= 0.01f)
        {
            removedCount += RemoveNotesInTimeRange(pendingRewindGraceStartTime, pendingRewindGraceEndTime);
        }

        pendingRewindGraceStartTime = targetTime;
        pendingRewindGraceEndTime = undoStartTime;
        hasPendingRewindGraceInterval = true;
        previewAudioSource.time = targetTime;
        if (wasPlaying)
        {
            previewAudioSource.Play();
        }

        if (removedCount == 0)
        {
            statusMessage = string.Format(
                CultureInfo.InvariantCulture,
                "Rewound to {0:0.00}s; no notes were in the last 5 seconds.",
                targetTime);
            return;
        }

        chartDirty = true;
        // Use the existing chart persistence path so the JSON shape remains unchanged.
        if (SaveChart())
        {
            statusMessage = string.Format(
                CultureInfo.InvariantCulture,
                "Rewound to {0:0.00}s and removed {1} note{2}.",
                targetTime,
                removedCount,
                removedCount == 1 ? string.Empty : "s");
        }
    }

    /// <summary>
    /// Removes notes inclusively by converting their musical beat positions to song time.
    /// </summary>
    private int RemoveNotesInTimeRange(float startTime, float endTime)
    {
        int removedCount = 0;
        for (int i = notes.Count - 1; i >= 0; i--)
        {
            float noteTime = notes[i].beat * 60f / bpm;
            if (noteTime >= startTime && noteTime <= endTime)
            {
                notes.RemoveAt(i);
                removedCount++;
            }
        }

        if (removedCount > 0)
        {
            RebuildNoteCellCache();
        }

        return removedCount;
    }

    /// <summary>
    /// Applies only supported subdivisions and refreshes the step-based lookup because stored
    /// beat positions are unchanged while their displayed grid steps may move.
    /// </summary>
    private void SetSubdivision(int value)
    {
        if (value < 1 || value > MaximumSubdivision || value == subdivision)
        {
            return;
        }

        subdivision = value;
        RebuildNoteCellCache();
        chartDirty = true;
    }

    private void SetEditingDifficulty(ChartDifficulty value)
    {
        if (editingDifficulty == value)
        {
            return;
        }

        if (chartDirty && !SaveChart())
        {
            return;
        }

        editingDifficulty = value;
        LoadChart();
    }

    /// <summary>
    /// Saves dirty edits before changing songs; a failed save aborts the switch to avoid
    /// replacing the unsaved in-memory chart.
    /// </summary>
    private void SwitchSong(int index)
    {
        // Preserve edits before changing the selected song and replacing its in-memory chart.
        if (chartDirty && !SaveChart())
        {
            return;
        }

        selectedSongIndex = index;
        SetSelectedSong();
        scrollPosition = Vector2.zero;
        LoadChart();
    }

    /// <summary>
    /// Stops the old preview and assigns the selected clip at time zero without starting playback.
    /// </summary>
    private void SetSelectedSong()
    {
        if (previewAudioSource != null)
        {
            previewAudioSource.Stop();
            previewAudioSource.clip = SelectedSong;
            previewAudioSource.time = 0f;
        }
    }

    /// <summary>
    /// Changes visibility only when the requested state differs, unlocking the cursor while
    /// editing and restoring its previous visibility and lock mode when closed.
    /// </summary>
    private void SetEditorOpen(bool open)
    {
        if (editorOpen == open)
        {
            return;
        }

        if (open)
        {
            // The IMGUI editor needs an unlocked, visible cursor; restore the prior state on close.
            cursorWasVisible = Cursor.visible;
            previousCursorLockState = Cursor.lockState;
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
        }
        else
        {
            RestoreCursor();
        }

        editorOpen = open;
    }

    /// <summary>
    /// Restores the cursor visibility and lock mode captured when the editor was opened.
    /// </summary>
    private void RestoreCursor()
    {
        Cursor.visible = cursorWasVisible;
        Cursor.lockState = previousCursorLockState;
    }

    /// <summary>
    /// Serializes BPM, subdivision, and beat/lane notes to the selected song's JSON file.
    /// Returns false and reports the I/O failure rather than marking an unsaved chart clean.
    /// </summary>
    private bool SaveChart()
    {
        if (SelectedSong == null)
        {
            statusMessage = "Assign a song in the Inspector before saving a chart.";
            return false;
        }

        try
        {
            Directory.CreateDirectory(GetChartDirectory());
            // Persist musical coordinates rather than any screen-space grid positions.
            ChartData chart = new ChartData { bpm = bpm, subdivision = subdivision, notes = notes };
            File.WriteAllText(GetChartPath(), JsonUtility.ToJson(chart, true));
            chartDirty = false;
            statusMessage = "Chart saved to " + GetChartPath();
            return true;
        }
        catch (IOException exception)
        {
            statusMessage = "Could not save chart: " + exception.Message;
            Debug.LogError(statusMessage, this);
            return false;
        }
        catch (UnauthorizedAccessException exception)
        {
            statusMessage = "Could not save chart: " + exception.Message;
            Debug.LogError(statusMessage, this);
            return false;
        }
    }

    /// <summary>
    /// Resets current chart state, reads the selected song's JSON when present, validates
    /// timing and lane data, then rebuilds the non-serialized cell lookup.
    /// </summary>
    private void LoadChart()
    {
        ResetChart();
        if (SelectedSong == null)
        {
            statusMessage = "Assign songs in the Inspector to create charts.";
            return;
        }

        string path = ChartStorage.GetExistingChartPath(SelectedSong, editingDifficulty);
        if (!File.Exists(path))
        {
            statusMessage = "No saved chart for this song yet.";
            return;
        }

        try
        {
            ChartData chart = JsonUtility.FromJson<ChartData>(File.ReadAllText(path));
            if (chart == null || chart.bpm < 1 || chart.bpm > MaximumBpm
                || chart.subdivision < 1 || chart.subdivision > MaximumSubdivision
                || chart.notes == null)
            {
                throw new InvalidDataException("The chart has invalid BPM, subdivision, or note data.");
            }

            for (int i = 0; i < chart.notes.Count; i++)
            {
                ChartNote note = chart.notes[i];
                if (note == null || float.IsNaN(note.beat) || float.IsInfinity(note.beat)
                    || note.beat < 0f || note.lane < 0 || note.lane >= LaneCount)
                {
                    throw new InvalidDataException("The chart contains a note with an invalid beat or lane.");
                }
            }

            bpm = chart.bpm;
            subdivision = chart.subdivision;
            bpmInput = bpm.ToString(CultureInfo.InvariantCulture);
            notes.AddRange(chart.notes);
            // Rebuild the visual lookup from loaded beat/lane data; it is never serialized.
            RebuildNoteCellCache();
            chartDirty = false;
            statusMessage = "Chart loaded.";
        }
        catch (IOException exception)
        {
            statusMessage = "Could not load chart: " + exception.Message;
            Debug.LogError(statusMessage, this);
        }
        catch (UnauthorizedAccessException exception)
        {
            statusMessage = "Could not load chart: " + exception.Message;
            Debug.LogError(statusMessage, this);
        }
        catch (ArgumentException exception)
        {
            statusMessage = "Could not load chart: " + exception.Message;
            Debug.LogError(statusMessage, this);
        }
    }

    /// <summary>
    /// Clears notes and derived state and restores the editor's default timing settings.
    /// </summary>
    private void ResetChart()
    {
        bpm = 120;
        subdivision = 4;
        bpmInput = "120";
        notes.Clear();
        noteCells.Clear();
        noteIndicesByCell.Clear();
        totalStepsDirty = true;
        chartDirty = false;
    }

    /// <summary>
    /// Keeps persistent chart files under the application's writable data directory.
    /// </summary>
    private string GetChartDirectory()
    {
        return Path.Combine(Application.persistentDataPath, "Charts");
    }

    /// <summary>
    /// Creates a stable per-song JSON filename and replaces platform-invalid filename characters.
    /// </summary>
    private string GetChartPath()
    {
        return ChartStorage.GetChartPath(SelectedSong, editingDifficulty);
    }

    /// <summary>
    /// Serializable chart metadata used by the editor's JSON files.
    /// </summary>
    [Serializable]
    private sealed class ChartData
    {
        public int bpm;
        public int subdivision;
        public List<ChartNote> notes;
    }

    /// <summary>
    /// Serializable beat and lane coordinates used by an editor chart.
    /// </summary>
    [Serializable]
    private sealed class ChartNote
    {
        public float beat;
        public int lane;
    }
}
