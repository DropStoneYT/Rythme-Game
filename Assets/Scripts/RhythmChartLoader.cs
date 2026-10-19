using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Serializable chart metadata and the notes that belong to a song.
/// </summary>
[Serializable]
public sealed class RhythmChartData
{
    public int bpm;
    public int subdivision;
    public List<RhythmChartNote> notes;
}

/// <summary>
/// A single chart note expressed as a beat position and lane index.
/// </summary>
[Serializable]
public sealed class RhythmChartNote
{
    public float beat;
    public int lane;
}

/// <summary>
/// Loads chart JSON files and validates their timing and lane data.
/// </summary>
public static class RhythmChartLoader
{
    private const int LaneCount = 4;

    /// <summary>
    /// Loads and validates the selected chart, returning a user-facing error on failure.
    /// </summary>
    public static bool TryLoad(AudioClip song, ChartDifficulty difficulty, SongDefinition definition,
        out RhythmChartData chart, out string error)
    {
        chart = null;
        error = string.Empty;

        if (song == null)
        {
            error = "No song was selected.";
            return false;
        }

        string path = ChartStorage.GetExistingChartPath(song, difficulty, definition);
        if (!File.Exists(path))
        {
            error = "Chart file was not found at " + path;
            return false;
        }

        try
        {
            chart = JsonUtility.FromJson<RhythmChartData>(File.ReadAllText(path));
        }
        catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException
            || exception is ArgumentException)
        {
            error = "Could not read chart: " + exception.Message;
            return false;
        }

        if (chart == null || chart.bpm <= 0 || chart.subdivision <= 0 || chart.notes == null)
        {
            error = "Chart has invalid BPM, subdivision, or note data.";
            chart = null;
            return false;
        }

        for (int i = 0; i < chart.notes.Count; i++)
        {
            RhythmChartNote note = chart.notes[i];
            if (note == null || float.IsNaN(note.beat) || float.IsInfinity(note.beat)
                || note.beat < 0f || note.lane < 0 || note.lane >= LaneCount)
            {
                error = "Chart contains an invalid note at index " + i + ".";
                chart = null;
                return false;
            }
        }

        chart.notes.Sort((left, right) => left.beat.CompareTo(right.beat));
        return true;
    }
}
