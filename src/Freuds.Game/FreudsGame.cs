using System.IO;
using Freuds.Core;
using Freuds.Core.Events;
using Freuds.Core.Levels;
using Freuds.Core.Model;
using Freuds.Core.Shell;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Freuds.Game;

/// <summary>
/// The game shell. <see cref="GameFlow"/> decides which screen the player is on; this class reads the keys,
/// loads each level into a fresh model, view and event manager, draws, plays music, and saves the options and
/// progress files when they change.
/// </summary>
public sealed class FreudsGame : Microsoft.Xna.Framework.Game
{
    private const int ViewWidth = 1280;
    private const int ViewHeight = 720;
    private const string ExampleLevel = "rescue_example.json";

    private readonly GraphicsDeviceManager _graphics;
    private readonly MenuInput _menuInput = new();
    private readonly string _userFolder = UserFiles.Folder();
    private readonly string _sharedMusic = Path.Combine(AppContext.BaseDirectory, "Music");

    private SpriteBatch _batch = null!;
    private Texture2D _pixel = null!;
    private ShellView _shell = null!;
    private MusicPlayer _music = null!;
    private GameFlow _flow = null!;
    private Options _options = null!;
    private Progress _progress = null!;

    // The level being played. All of it is replaced when a level is loaded.
    private EventManager? _events;
    private World? _world;
    private InputController? _input;
    private GameView? _view;
    private readonly List<Texture2D> _levelTextures = new();

    public FreudsGame()
    {
        _graphics = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = ViewWidth,
            PreferredBackBufferHeight = ViewHeight,
        };
        IsMouseVisible = true;

        // Fixed 60 Hz update so physics behaves the same on every machine.
        IsFixedTimeStep = true;
        TargetElapsedTime = TimeSpan.FromSeconds(1.0 / 60.0);
        Window.Title = "Freuds";
    }

    protected override void LoadContent()
    {
        _batch = new SpriteBatch(GraphicsDevice);
        _pixel = new Texture2D(GraphicsDevice, 1, 1);
        _pixel.SetData(new[] { Color.White });
        _shell = new ShellView(_pixel, ViewWidth, ViewHeight);

        // Boot: read the options and progress files (missing or damaged files just give defaults).
        _options = OptionsStore.Load(UserFiles.OptionsPath(_userFolder));
        _progress = ProgressStore.Load(UserFiles.ProgressPath(_userFolder));
        _music = new MusicPlayer(_options);

        var problems = new List<string>();
        var campaigns = CampaignLoader.Discover(Path.Combine(AppContext.BaseDirectory, "Campaigns"), problems).ToList();
        foreach (var problem in problems)
        {
            Console.Error.WriteLine($"Campaign problem: {problem}");
        }

        if (campaigns.Count == 0)
        {
            // No campaigns shipped: offer the example map (or the built-in demo level) as a one-level campaign.
            string example = Path.Combine(AppContext.BaseDirectory, "Levels", ExampleLevel);
            campaigns.Add(Campaign.Single("Example level", File.Exists(example) ? example : null));
        }

        _flow = new GameFlow(campaigns, _options, _progress);
        if (problems.Count > 0)
        {
            _flow.Notice = problems[0];
        }
        _flow.OptionsChanged += SaveOptions;
        _flow.ProgressChanged += SaveProgress;
        ApplyFullscreen();

        // A map named on the command line is played at once, with no progress kept.
        var args = Environment.GetCommandLineArgs();
        if (args.Length > 1)
        {
            _flow.StartDirect(Campaign.Single(Path.GetFileNameWithoutExtension(args[1]), args[1]));
        }
    }

    // --- Saving ---

    private void SaveOptions()
    {
        ApplyFullscreen();
        OptionsStore.Save(UserFiles.OptionsPath(_userFolder), _options);
    }

    private void SaveProgress() => ProgressStore.Save(UserFiles.ProgressPath(_userFolder), _progress);

    private void ApplyFullscreen()
    {
        if (_graphics.IsFullScreen != _options.Fullscreen)
        {
            _graphics.IsFullScreen = _options.Fullscreen;
            _graphics.ApplyChanges();
        }
    }

    protected override void UnloadContent()
    {
        // Exit: write the options and progress, so a crash earlier never loses them but a clean exit always saves.
        SaveOptions();
        SaveProgress();
        _music.Stop();
        base.UnloadContent();
    }

    // --- Loading a level ---

    private void LoadLevel()
    {
        var campaign = _flow.Campaign!;
        string? path = campaign.LevelPath(_flow.LevelIndex);

        LevelData? level = null;
        if (path is not null)
        {
            if (!File.Exists(path))
            {
                _flow.LevelLoadFailed($"Level file not found: {Path.GetFileName(path)}");
                return;
            }

            try
            {
                level = TileMapImporter.ImportFile(path);
                foreach (var warning in level.Warnings)
                {
                    Console.Error.WriteLine($"Level warning: {warning}");
                }
            }
            catch (Exception e) when (e is LevelFormatException or IOException)
            {
                _flow.LevelLoadFailed($"Could not load {Path.GetFileName(path)}: {e.Message}");
                return;
            }
        }

        DisposeLevel();

        var config = new GameConfig();
        Texture2D?[]? tilesets = null;
        Texture2D?[]? images = null;
        Terrain terrain;
        Vec2 start;

        if (level is not null)
        {
            // Map properties may set gravity and thrust. Otherwise level 1's tuned values are used.
            (level.Settings ?? DemoLevel.Settings).ApplyTo(config);
            terrain = level.Terrain;
            start = level.PlayerStart;
            string dir = Path.GetDirectoryName(Path.GetFullPath(path!)) ?? "";
            tilesets = LoadTilesets(level, dir);
            images = LoadImages(level, dir);
        }
        else
        {
            DemoLevel.Settings.ApplyTo(config);
            terrain = DemoLevel.Create();
            start = DemoLevel.PlayerStart;
        }

        // A new event manager per level, so nothing from the last level can still be listening.
        // Order matters: the model subscribes to the tick event before the view does.
        _events = new EventManager();
        _world = new World(terrain, config, _events, start);
        if (level is not null)
        {
            _world.LoadUnits(level.Units);
        }
        _input = new InputController(_events);
        _view = new GameView(_events, _world, _pixel, ViewWidth, ViewHeight, level, tilesets, images);
        _events.Subscribe<LevelCompleteEvent>(e => _flow.LevelWon(e.HostagesDelivered, e.Seconds));
        _events.Subscribe<ShipCrashedEvent>(_ => _flow.ShipDestroyed());
    }

    private void DisposeLevel()
    {
        foreach (var texture in _levelTextures)
        {
            texture.Dispose();
        }
        _levelTextures.Clear();
        _events = null;
        _world = null;
        _input = null;
        _view = null;
    }

    private Texture2D? LoadTexture(string file, string what)
    {
        if (!File.Exists(file))
        {
            Console.Error.WriteLine($"{what} not found: {file}.");
            return null;
        }

        using var stream = File.OpenRead(file);
        var texture = Texture2D.FromStream(GraphicsDevice, stream);
        _levelTextures.Add(texture);
        return texture;
    }

    private Texture2D?[] LoadTilesets(LevelData level, string dir)
    {
        var result = new Texture2D?[level.Tilesets.Count];
        for (int i = 0; i < result.Length; i++)
        {
            if (level.Tilesets[i].Image.Length == 0)
            {
                continue; // an image-collection tileset: its pictures are placed as image layers instead
            }

            result[i] = LoadTexture(Path.Combine(dir, level.Tilesets[i].Image), "Tileset image");
        }
        return result;
    }

    private Texture2D?[] LoadImages(LevelData level, string dir)
    {
        var result = new Texture2D?[level.Images.Count];
        for (int i = 0; i < result.Length; i++)
        {
            result[i] = LoadTexture(Path.Combine(dir, level.Images[i].Image), "Background image");
        }
        return result;
    }

    // --- The loop ---

    private void DoPending()
    {
        switch (_flow.TakePending())
        {
            case PendingAction.LoadLevel:
                LoadLevel();
                break;
            case PendingAction.RestartLevel:
                if (_world is null)
                {
                    LoadLevel();
                }
                else
                {
                    _world.Restart();
                }
                break;
        }
    }

    protected override void Update(GameTime gameTime)
    {
        float dt = (float)TargetElapsedTime.TotalSeconds;

        // Menu keys are read every frame, so a key held down when a screen appears does not fire.
        var (commands, retry) = _menuInput.Poll(_flow.State);
        foreach (var command in commands)
        {
            _flow.Command(command);
        }
        if (retry)
        {
            _flow.Retry();
        }
        DoPending();
        _flow.Update(dt);

        if (_flow.State == GameState.Exit)
        {
            Exit();
            return;
        }

        if (_flow.State == GameState.Playing && _world is not null && _events is not null)
        {
            _input!.Poll();
            _events.Publish(new TickEvent(dt));

            var ship = _world.Player;
            Window.Title = $"Freuds - {ship.State}  fuel {ship.Fuel:0}  hostages {ship.Hostages}  bombs {ship.Bombs}  shield {ship.ShieldEnergy:0}  |  arrows/WASD fly, space fires, B bomb, S or Down shield, R retries, Esc pauses";
        }
        else
        {
            Window.Title = "Freuds";
        }

        _music.Update(MusicFolders());
        base.Update(gameTime);
    }

    /// <summary>Music comes from the campaign's own folder while its levels are on, otherwise from the shared folder.</summary>
    private IReadOnlyList<string?> MusicFolders() =>
        _flow.State is GameState.Briefing or GameState.Playing or GameState.Paused or GameState.LevelComplete or GameState.Destroyed
            ? new[] { _flow.Campaign?.MusicFolder, _sharedMusic }
            : new[] { _sharedMusic };

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(new Color(8, 10, 24));
        _batch.Begin(samplerState: SamplerState.PointClamp);
        if (ShellView.IsOverlay(_flow.State) && _view is not null)
        {
            _view.Draw(_batch);
        }
        _shell.Draw(_batch, _flow);
        _batch.End();

        base.Draw(gameTime);
    }
}
