using System;
using System.IO;
using UnityEngine;

public enum ChartDifficulty
{
    Easy,
    Difficult
}

[Serializable]
public sealed class SongDefinition
{
    public string title;
    public AudioClip audioClip;
    public string easyChartPath;
    public string difficultChartPath;

    public string DisplayTitle
    {
        get { return string.IsNullOrWhiteSpace(title) && audioClip != null ? audioClip.name : title; }
    }
}

public static class ChartStorage
{
    private const string ChartDirectoryName = "Charts";

    public static string GetChartPath(AudioClip song, ChartDifficulty difficulty, SongDefinition definition = null)
    {
        if (song == null)
        {
            return string.Empty;
        }

        string configuredPath = difficulty == ChartDifficulty.Easy
            ? definition != null ? definition.easyChartPath : string.Empty
            : definition != null ? definition.difficultChartPath : string.Empty;
        if (!string.IsNullOrWhiteSpace(configuredPath))
        {
            return Path.IsPathRooted(configuredPath)
                ? configuredPath
                : Path.Combine(Application.persistentDataPath, configuredPath);
        }

        string songName = song.name;
        foreach (char invalidCharacter in Path.GetInvalidFileNameChars())
        {
            songName = songName.Replace(invalidCharacter, '_');
        }

        return Path.Combine(
            Application.persistentDataPath,
            ChartDirectoryName,
            songName + "_" + difficulty + ".json");
    }

    public static bool Exists(SongDefinition definition, ChartDifficulty difficulty)
    {
        return definition != null && definition.audioClip != null
            && File.Exists(GetExistingChartPath(definition.audioClip, difficulty, definition));
    }

    public static string GetExistingChartPath(AudioClip song, ChartDifficulty difficulty, SongDefinition definition = null)
    {
        string difficultyPath = GetChartPath(song, difficulty, definition);
        if (File.Exists(difficultyPath))
        {
            return difficultyPath;
        }

        // Legacy charts had no difficulty field; keep them readable as Easy without overwriting them.
        if (difficulty == ChartDifficulty.Easy && song != null && definition == null)
        {
            string legacySongName = song.name;
            foreach (char invalidCharacter in Path.GetInvalidFileNameChars())
            {
                legacySongName = legacySongName.Replace(invalidCharacter, '_');
            }

            string legacyPath = Path.Combine(
                Application.persistentDataPath,
                ChartDirectoryName,
                legacySongName + ".json");
            if (File.Exists(legacyPath))
            {
                return legacyPath;
            }
        }

        return difficultyPath;
    }
}
