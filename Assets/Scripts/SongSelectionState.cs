using UnityEngine;

public static class SongSelectionState
{
    public static SongDefinition SelectedSong { get; private set; }
    public static ChartDifficulty SelectedDifficulty { get; private set; }

    public static void Set(SongDefinition song, ChartDifficulty difficulty)
    {
        SelectedSong = song;
        SelectedDifficulty = difficulty;
    }
}
