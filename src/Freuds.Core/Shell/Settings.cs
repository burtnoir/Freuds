using System.Text.Json;

namespace Freuds.Core.Shell;

/// <summary>The player's options. They are read at boot and written when they change and when the game exits.</summary>
public sealed class Options
{
    public bool Fullscreen { get; set; }
    public bool MusicEnabled { get; set; } = true;

    /// <summary>0 to 1.</summary>
    public float MusicVolume { get; set; } = 0.6f;

    /// <summary>Play the music folder in random order instead of by file name.</summary>
    public bool ShuffleMusic { get; set; }

    public void Clamp() => MusicVolume = Math.Clamp(float.IsNaN(MusicVolume) ? 0.6f : MusicVolume, 0f, 1f);
}

/// <summary>Reads and writes small JSON files without ever failing the game: a bad file just means defaults.</summary>
internal static class JsonFile
{
    public static readonly JsonSerializerOptions Settings = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
    };

    public static T? TryRead<T>(string path) where T : class
    {
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize<T>(File.ReadAllText(path), Settings) : null;
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>Writes to a temporary file and then replaces the real one, so a crash cannot leave half a file.</summary>
    public static bool TryWrite<T>(string path, T value)
    {
        try
        {
            string? folder = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(folder))
            {
                Directory.CreateDirectory(folder);
            }

            string temp = path + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(value, Settings));
            File.Move(temp, path, overwrite: true);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return false;
        }
    }
}

public static class OptionsStore
{
    public static Options Load(string path)
    {
        var options = JsonFile.TryRead<Options>(path) ?? new Options();
        options.Clamp();
        return options;
    }

    public static bool Save(string path, Options options) => JsonFile.TryWrite(path, options);
}

/// <summary>The best result for one level.</summary>
public sealed class LevelResult
{
    public int Index { get; set; }
    public float BestSeconds { get; set; }
    public int BestHostages { get; set; }
}

public sealed class CampaignProgress
{
    /// <summary>How many levels, from the first, have been completed. The next one is at this index.</summary>
    public int Completed { get; set; }

    public List<LevelResult> Results { get; set; } = new();

    public LevelResult? ResultFor(int index) => Results.FirstOrDefault(r => r.Index == index);
}

/// <summary>The saved game: how far the player has got in each campaign, and which one they played last.</summary>
public sealed class Progress
{
    public string? LastCampaign { get; set; }
    public Dictionary<string, CampaignProgress> Campaigns { get; set; } = new();

    public CampaignProgress For(string campaignId)
    {
        if (!Campaigns.TryGetValue(campaignId, out var progress))
        {
            progress = new CampaignProgress();
            Campaigns[campaignId] = progress;
        }
        return progress;
    }

    /// <summary>Remembers that the player is playing this campaign, so Continue can find it.</summary>
    public void MarkPlayed(string campaignId)
    {
        LastCampaign = campaignId;
        For(campaignId);
    }

    /// <summary>Records a completed level. Keeps the fastest time, and the most hostages, for each level.</summary>
    public bool RecordWin(string campaignId, int levelIndex, float seconds, int hostages)
    {
        LastCampaign = campaignId;
        var progress = For(campaignId);
        progress.Completed = Math.Max(progress.Completed, levelIndex + 1);

        var result = progress.ResultFor(levelIndex);
        if (result is null)
        {
            progress.Results.Add(new LevelResult { Index = levelIndex, BestSeconds = seconds, BestHostages = hostages });
            return true;
        }

        bool better = seconds < result.BestSeconds;
        result.BestSeconds = MathF.Min(result.BestSeconds, seconds);
        result.BestHostages = Math.Max(result.BestHostages, hostages);
        return better;
    }
}

public static class ProgressStore
{
    public static Progress Load(string path)
    {
        var progress = JsonFile.TryRead<Progress>(path) ?? new Progress();
        progress.Campaigns ??= new Dictionary<string, CampaignProgress>();
        foreach (var campaign in progress.Campaigns.Values)
        {
            campaign.Results ??= new List<LevelResult>();
        }
        return progress;
    }

    public static bool Save(string path, Progress progress) => JsonFile.TryWrite(path, progress);
}

/// <summary>Where the player's files live.</summary>
public static class UserFiles
{
    /// <summary>The folder for options and saved games, under the player's application data folder.</summary>
    public static string Folder() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Freuds");

    public static string OptionsPath(string folder) => Path.Combine(folder, "options.json");
    public static string ProgressPath(string folder) => Path.Combine(folder, "progress.json");
}
