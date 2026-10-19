using UnityEngine;

/// <summary>
/// Holds the song and difficulty selected while transitioning from the menu to gameplay.
/// </summary>
public static class SongSelectionState
{
    /// <summary>
    /// Gets the song selected for the next gameplay scene.
    /// </summary>
    public static SongDefinition SelectedSong { get; private set; }

    /// <summary>
    /// Gets the difficulty selected for the next gameplay scene.
    /// </summary>
    public static ChartDifficulty SelectedDifficulty { get; private set; }

    /// <summary>
    /// Stores the current song and difficulty selection.
    /// </summary>
    public static void Set(SongDefinition song, ChartDifficulty difficulty)
    {
        SelectedSong = song;
        SelectedDifficulty = difficulty;
    }
}
