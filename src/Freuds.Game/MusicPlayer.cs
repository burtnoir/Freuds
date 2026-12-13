using Freuds.Core.Shell;
using Microsoft.Xna.Framework.Media;
using Playlist = Freuds.Core.Shell.Playlist;

namespace Freuds.Game;

/// <summary>
/// Plays the tracks found in the music folders, one after another. Best effort: if the platform cannot play a
/// file or has no audio, music is quietly switched off for the rest of the run and the game carries on.
/// The playlist and settings logic is in Core (<see cref="MusicLibrary"/>, <see cref="Playlist"/>) where it is tested.
/// </summary>
public sealed class MusicPlayer
{
    private readonly Options _options;
    private string _key = "";
    private Playlist? _playlist;
    private bool _shuffle;
    private bool _failed;
    private bool _wasEnabled;

    public MusicPlayer(Options options)
    {
        _options = options;
    }

    /// <summary>
    /// Call every frame. <paramref name="folders"/> are searched in order and the first with tracks wins.
    /// The playlist is rebuilt only when the tracks or the order setting change, so moving between screens
    /// does not restart the song that is playing.
    /// </summary>
    public void Update(IReadOnlyList<string?> folders)
    {
        if (_failed)
        {
            return;
        }

        try
        {
            if (!_options.MusicEnabled)
            {
                if (_wasEnabled)
                {
                    MediaPlayer.Stop();
                    _wasEnabled = false;
                }
                return;
            }

            _wasEnabled = true;
            MediaPlayer.Volume = _options.MusicVolume;

            var tracks = MusicLibrary.Find(folders.ToArray());
            string key = string.Join("|", tracks);
            if (key != _key || _shuffle != _options.ShuffleMusic)
            {
                bool sameTracks = key == _key;
                _key = key;
                _shuffle = _options.ShuffleMusic;
                _playlist = new Playlist(tracks, _shuffle);
                if (!sameTracks)
                {
                    MediaPlayer.Stop();
                }
            }

            if (_playlist is null || _playlist.Count == 0)
            {
                return;
            }

            if (MediaPlayer.State == MediaState.Stopped)
            {
                string? next = _playlist.Next();
                if (next is not null)
                {
                    MediaPlayer.Play(Song.FromUri(Path.GetFileNameWithoutExtension(next), new Uri(Path.GetFullPath(next))));
                }
            }
        }
        catch (Exception e)
        {
            _failed = true;
            Console.Error.WriteLine($"Music switched off: {e.Message}");
        }
    }

    public void Stop()
    {
        if (_failed)
        {
            return;
        }

        try
        {
            MediaPlayer.Stop();
        }
        catch (Exception)
        {
            // nothing to do: the game is closing
        }
    }
}
