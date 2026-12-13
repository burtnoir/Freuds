namespace Freuds.Core.Shell;

/// <summary>Finds the music a player has put in the music folders.</summary>
public static class MusicLibrary
{
    public static readonly string[] Extensions = { ".ogg", ".wav", ".mp3" };

    /// <summary>
    /// Returns the tracks of the first folder that has any, so a campaign's own Music folder is used when it has
    /// music and the shared Music folder otherwise. Within a folder the tracks are in file name order.
    /// </summary>
    public static IReadOnlyList<string> Find(params string?[] foldersInOrder)
    {
        foreach (var folder in foldersInOrder)
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
            {
                continue;
            }

            var tracks = Directory.GetFiles(folder)
                .Where(f => Extensions.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase))
                .OrderBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (tracks.Count > 0)
            {
                return tracks;
            }
        }
        return Array.Empty<string>();
    }
}

/// <summary>Plays a list of tracks in order or shuffled, and starts again when it reaches the end.</summary>
public sealed class Playlist
{
    private readonly IReadOnlyList<string> _tracks;
    private readonly bool _shuffle;
    private readonly Random _random;
    private List<string> _queue = new();
    private string? _last;

    public Playlist(IReadOnlyList<string> tracks, bool shuffle, Random? random = null)
    {
        _tracks = tracks;
        _shuffle = shuffle;
        _random = random ?? new Random();
    }

    public int Count => _tracks.Count;

    /// <summary>The next track, or null when there is no music.</summary>
    public string? Next()
    {
        if (_tracks.Count == 0)
        {
            return null;
        }

        if (_queue.Count == 0)
        {
            _queue = _tracks.ToList();
            if (_shuffle)
            {
                // Fisher-Yates.
                for (int i = _queue.Count - 1; i > 0; i--)
                {
                    int j = _random.Next(i + 1);
                    (_queue[i], _queue[j]) = (_queue[j], _queue[i]);
                }

                // Do not start a new round with the track that ended the last one.
                if (_queue.Count > 1 && _queue[0] == _last)
                {
                    (_queue[0], _queue[^1]) = (_queue[^1], _queue[0]);
                }
            }
        }

        string next = _queue[0];
        _queue.RemoveAt(0);
        _last = next;
        return next;
    }
}
