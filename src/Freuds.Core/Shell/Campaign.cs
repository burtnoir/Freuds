using System.Text.Json;

namespace Freuds.Core.Shell;

/// <summary>One level in a campaign. The briefing comes from the campaign file, not from the map.</summary>
public sealed record CampaignLevel(string Title, string File, string Briefing);

/// <summary>
/// An ordered set of levels with progressive difficulty. A campaign is a folder holding a campaign.json that
/// lists its levels in play order, and optionally a Music folder.
/// </summary>
public sealed class Campaign
{
    public const string FileName = "campaign.json";

    /// <summary>A stable name for saved progress. For a campaign folder this is the folder's name.</summary>
    public string Id { get; }

    public string Name { get; }
    public string Description { get; }

    /// <summary>The campaign's folder. Level files are found relative to it.</summary>
    public string Folder { get; }

    public IReadOnlyList<CampaignLevel> Levels { get; }

    public Campaign(string id, string name, string description, string folder, IReadOnlyList<CampaignLevel> levels)
    {
        Id = id;
        Name = name;
        Description = description;
        Folder = folder;
        Levels = levels;
    }

    /// <summary>The map file of a level, or null for the built-in demo level (a level with no file).</summary>
    public string? LevelPath(int index)
    {
        string file = Levels[index].File;
        return file.Length == 0 ? null : Path.GetFullPath(Path.Combine(Folder, file));
    }

    /// <summary>The campaign's own music folder. It may not exist.</summary>
    public string MusicFolder => Path.Combine(Folder, "Music");

    /// <summary>A campaign of one level, for playing a single map file straight away.</summary>
    public static Campaign Single(string name, string? levelPath)
    {
        string folder = levelPath is null ? "" : Path.GetDirectoryName(Path.GetFullPath(levelPath)) ?? "";
        string file = levelPath is null ? "" : Path.GetFileName(levelPath);
        return new Campaign(name, name, "", folder, new[] { new CampaignLevel(name, file, "") });
    }
}

public sealed class CampaignFormatException : Exception
{
    public CampaignFormatException(string message) : base(message)
    {
    }
}

/// <summary>Reads campaign files and finds the campaigns in a Campaigns folder.</summary>
public static class CampaignLoader
{
    /// <summary>
    /// Reads a campaign.json. Level files are relative to the campaign folder, and every one must exist,
    /// so a typo is reported when the game starts and not when the player reaches that level.
    /// </summary>
    public static Campaign Load(string campaignFile)
    {
        string folder = Path.GetDirectoryName(Path.GetFullPath(campaignFile)) ?? "";
        string id = Path.GetFileName(folder);
        string json = File.ReadAllText(campaignFile);

        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(json, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        }
        catch (JsonException e)
        {
            throw new CampaignFormatException($"{campaignFile} is not valid JSON: {e.Message}");
        }

        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new CampaignFormatException($"{campaignFile} must hold a JSON object.");
            }

            string name = GetString(root, "name");
            if (name.Length == 0)
            {
                name = id;
            }

            if (!root.TryGetProperty("levels", out var levelArray) || levelArray.ValueKind != JsonValueKind.Array || levelArray.GetArrayLength() == 0)
            {
                throw new CampaignFormatException($"{campaignFile} needs a \"levels\" list with at least one level.");
            }

            var levels = new List<CampaignLevel>();
            int number = 0;
            foreach (var entry in levelArray.EnumerateArray())
            {
                number++;
                if (entry.ValueKind != JsonValueKind.Object)
                {
                    throw new CampaignFormatException($"Level {number} in {campaignFile} must be an object with a \"file\".");
                }

                string file = GetString(entry, "file");
                if (file.Length == 0)
                {
                    throw new CampaignFormatException($"Level {number} in {campaignFile} has no \"file\".");
                }

                string full = Path.GetFullPath(Path.Combine(folder, file));
                if (!File.Exists(full))
                {
                    throw new CampaignFormatException($"Level {number} in {campaignFile} uses {file}, which was not found ({full}).");
                }

                string title = GetString(entry, "title");
                if (title.Length == 0)
                {
                    title = Path.GetFileNameWithoutExtension(file);
                }

                levels.Add(new CampaignLevel(title, file, GetString(entry, "briefing")));
            }

            return new Campaign(id, name, GetString(root, "description"), folder, levels);
        }
    }

    /// <summary>
    /// Finds every Campaigns/&lt;folder&gt;/campaign.json under a root, in folder name order. A campaign that cannot be
    /// read is left out and described in the problems list, so one broken campaign does not hide the others.
    /// </summary>
    public static IReadOnlyList<Campaign> Discover(string campaignsRoot, List<string> problems)
    {
        var found = new List<Campaign>();
        if (!Directory.Exists(campaignsRoot))
        {
            return found;
        }

        var folders = Directory.GetDirectories(campaignsRoot).OrderBy(f => f, StringComparer.OrdinalIgnoreCase);
        foreach (var folder in folders)
        {
            string file = Path.Combine(folder, Campaign.FileName);
            if (!File.Exists(file))
            {
                continue;
            }

            try
            {
                found.Add(Load(file));
            }
            catch (CampaignFormatException e)
            {
                problems.Add(e.Message);
            }
            catch (IOException e)
            {
                problems.Add($"Could not read {file}: {e.Message}");
            }
        }
        return found;
    }

    private static string GetString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : "";
}
