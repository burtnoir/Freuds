namespace Freuds.Core.Shell;

/// <summary>The states the game moves between. The level loop runs only in Playing.</summary>
public enum GameState
{
    MainMenu,
    CampaignSelect,
    LevelSelect,
    Options,
    Briefing,
    Playing,
    Paused,
    LevelComplete,
    Destroyed,
    Exit,
}

public enum MenuCommand
{
    Up,
    Down,
    Left,
    Right,
    Select,
    Back,
}

/// <summary>What the front end has to do about the level the flow has just moved to.</summary>
public enum PendingAction
{
    None,

    /// <summary>Load the current level of the current campaign and start it.</summary>
    LoadLevel,

    /// <summary>Put the level that is already loaded back to its start.</summary>
    RestartLevel,
}

public sealed record MenuItem(string Label, string Value = "", bool Enabled = true);

/// <summary>What the player achieved in the level they just finished.</summary>
public sealed record LevelSummary(float Seconds, int Hostages, bool NewBestTime, bool HasNextLevel);

/// <summary>
/// The shell's state machine: main menu, campaign and level choice, options, briefing, playing, pause, and the
/// level complete and destroyed screens. It holds no graphics, so every transition can be tested. The front end
/// feeds it menu commands and level events, draws whatever state it is in, and does what <see cref="TakePending"/>
/// asks for.
/// </summary>
public sealed class GameFlow
{
    /// <summary>The wreck stays on screen this long before the Destroyed screen appears.</summary>
    public const float DestroyedDelay = 1.2f;

    private readonly IReadOnlyList<Campaign> _campaigns;
    private PendingAction _pending;
    private float _destroyedTimer;

    public GameFlow(IReadOnlyList<Campaign> campaigns, Options options, Progress progress)
    {
        _campaigns = campaigns;
        Options = options;
        Progress = progress;
        Cursor = FirstEnabled();
    }

    public Options Options { get; }
    public Progress Progress { get; }
    public IReadOnlyList<Campaign> Campaigns => _campaigns;

    public GameState State { get; private set; } = GameState.MainMenu;
    public int Cursor { get; private set; }

    public Campaign? Campaign { get; private set; }
    public int LevelIndex { get; private set; }

    /// <summary>True when a single map was started straight from the command line, with no campaign progress kept.</summary>
    public bool IsDirect { get; private set; }

    public LevelSummary? Summary { get; private set; }

    /// <summary>A message for the player, such as a level that failed to load. It is shown on the current menu.</summary>
    public string Notice { get; set; } = "";

    public CampaignLevel? CurrentLevel => Campaign is null ? null : Campaign.Levels[LevelIndex];

    public event Action? OptionsChanged;
    public event Action? ProgressChanged;

    /// <summary>Returns what the front end must do now, and clears it.</summary>
    public PendingAction TakePending()
    {
        var pending = _pending;
        _pending = PendingAction.None;
        return pending;
    }

    // --- Starting points ---

    /// <summary>Plays a single level at once, as when a map file is named on the command line.</summary>
    public void StartDirect(Campaign single)
    {
        IsDirect = true;
        Campaign = single;
        LevelIndex = 0;
        Summary = null;
        _destroyedTimer = 0f;
        Enter(GameState.Playing);
        _pending = PendingAction.LoadLevel;
    }

    public bool CanContinue => FindCampaign(Progress.LastCampaign) is not null;

    // --- Level events from the game ---

    /// <summary>The mother ship has carried the ship away.</summary>
    public void LevelWon(int hostages, float seconds)
    {
        if (State != GameState.Playing || Campaign is null)
        {
            return;
        }

        bool best = true;
        if (!IsDirect)
        {
            best = Progress.RecordWin(Campaign.Id, LevelIndex, seconds, hostages);
            ProgressChanged?.Invoke();
        }

        Summary = new LevelSummary(seconds, hostages, best, !IsDirect && LevelIndex + 1 < Campaign.Levels.Count);
        _destroyedTimer = 0f;
        Enter(GameState.LevelComplete);
    }

    /// <summary>The ship was destroyed. The Destroyed screen follows after a short pause.</summary>
    public void ShipDestroyed()
    {
        if (State == GameState.Playing)
        {
            _destroyedTimer = DestroyedDelay;
        }
    }

    /// <summary>The level could not be loaded. Go back to a menu and say why.</summary>
    public void LevelLoadFailed(string message)
    {
        Notice = message;
        _destroyedTimer = 0f;
        if (IsDirect)
        {
            IsDirect = false;
            Enter(GameState.MainMenu);
        }
        else if (Campaign is not null)
        {
            Enter(GameState.LevelSelect);
        }
        else
        {
            Enter(GameState.MainMenu);
        }
    }

    public void Update(float dt)
    {
        if (State == GameState.Playing && _destroyedTimer > 0f)
        {
            _destroyedTimer -= dt;
            if (_destroyedTimer <= 0f)
            {
                _destroyedTimer = 0f;
                Enter(GameState.Destroyed);
            }
        }
    }

    /// <summary>Starts the level again (the R key). Works while playing and from the Destroyed screen.</summary>
    public void Retry()
    {
        if (State == GameState.Playing || State == GameState.Destroyed)
        {
            _destroyedTimer = 0f;
            Enter(GameState.Playing);
            _pending = PendingAction.RestartLevel;
        }
    }

    // --- Menus ---

    public IReadOnlyList<MenuItem> Items
    {
        get
        {
            switch (State)
            {
                case GameState.MainMenu:
                    return new[]
                    {
                        new MenuItem("Continue", FindCampaign(Progress.LastCampaign)?.Name ?? "", CanContinue),
                        new MenuItem("Campaigns", "", _campaigns.Count > 0),
                        new MenuItem("Options"),
                        new MenuItem("Quit"),
                    };

                case GameState.CampaignSelect:
                    return _campaigns.Select(c => new MenuItem(c.Name, ProgressText(c))).Append(new MenuItem("Back")).ToList();

                case GameState.LevelSelect:
                    return LevelItems();

                case GameState.Options:
                    return new[]
                    {
                        new MenuItem("Fullscreen", OnOff(Options.Fullscreen)),
                        new MenuItem("Music", OnOff(Options.MusicEnabled)),
                        new MenuItem("Music volume", $"{(int)MathF.Round(Options.MusicVolume * 100f)}%"),
                        new MenuItem("Music order", Options.ShuffleMusic ? "Shuffle" : "In order"),
                        new MenuItem("Back"),
                    };

                case GameState.Paused:
                    return new[] { new MenuItem("Resume"), new MenuItem("Retry level"), new MenuItem("Main menu") };

                default:
                    return Array.Empty<MenuItem>();
            }
        }
    }

    public void Command(MenuCommand command)
    {
        switch (State)
        {
            case GameState.MainMenu:
                MenuMove(command);
                if (command == MenuCommand.Select)
                {
                    MainMenuSelect();
                }
                break;

            case GameState.CampaignSelect:
                MenuMove(command);
                if (command == MenuCommand.Select)
                {
                    CampaignSelectChoose();
                }
                else if (command == MenuCommand.Back)
                {
                    Enter(GameState.MainMenu);
                }
                break;

            case GameState.LevelSelect:
                MenuMove(command);
                if (command == MenuCommand.Select)
                {
                    LevelSelectChoose();
                }
                else if (command == MenuCommand.Back)
                {
                    Enter(GameState.CampaignSelect, Campaign is null ? 0 : _campaigns.ToList().IndexOf(Campaign));
                }
                break;

            case GameState.Options:
                MenuMove(command);
                OptionsCommand(command);
                break;

            case GameState.Briefing:
                if (command == MenuCommand.Select)
                {
                    Notice = "";
                    Enter(GameState.Playing);
                    _pending = PendingAction.LoadLevel;
                    if (Campaign is not null)
                    {
                        Progress.MarkPlayed(Campaign.Id);
                        ProgressChanged?.Invoke();
                    }
                }
                else if (command == MenuCommand.Back)
                {
                    Enter(GameState.LevelSelect, LevelIndex);
                }
                break;

            case GameState.Playing:
                if (command == MenuCommand.Back)
                {
                    Enter(GameState.Paused);
                }
                break;

            case GameState.Paused:
                MenuMove(command);
                if (command == MenuCommand.Back)
                {
                    Enter(GameState.Playing);
                }
                else if (command == MenuCommand.Select)
                {
                    PausedChoose();
                }
                break;

            case GameState.LevelComplete:
                if (command == MenuCommand.Select)
                {
                    LevelCompleteContinue();
                }
                else if (command == MenuCommand.Back)
                {
                    LeaveLevel();
                }
                break;

            case GameState.Destroyed:
                if (command == MenuCommand.Select)
                {
                    Retry();
                }
                else if (command == MenuCommand.Back)
                {
                    LeaveLevel();
                }
                break;
        }
    }

    // --- Transitions ---

    private void Enter(GameState state, int? cursor = null)
    {
        State = state;
        Cursor = cursor ?? FirstEnabled();
        var items = Items;
        if (items.Count > 0)
        {
            Cursor = Math.Clamp(Cursor, 0, items.Count - 1);
            if (!items[Cursor].Enabled)
            {
                Cursor = FirstEnabled();
            }
        }
    }

    private void MainMenuSelect()
    {
        switch (Cursor)
        {
            case 0:
                var last = FindCampaign(Progress.LastCampaign);
                if (last is null)
                {
                    return;
                }

                int completed = Progress.For(last.Id).Completed;
                if (completed >= last.Levels.Count)
                {
                    EnterLevelSelect(last);
                }
                else
                {
                    StartLevel(last, completed);
                }
                break;
            case 1:
                var last2 = FindCampaign(Progress.LastCampaign);
                Enter(GameState.CampaignSelect, last2 is null ? 0 : _campaigns.ToList().IndexOf(last2));
                break;
            case 2:
                Enter(GameState.Options);
                break;
            case 3:
                OptionsChanged?.Invoke();
                Enter(GameState.Exit);
                break;
        }
    }

    private void CampaignSelectChoose()
    {
        if (Cursor < _campaigns.Count)
        {
            EnterLevelSelect(_campaigns[Cursor]);
        }
        else
        {
            Enter(GameState.MainMenu);
        }
    }

    private void EnterLevelSelect(Campaign campaign)
    {
        Campaign = campaign;
        IsDirect = false;
        int next = Math.Min(Progress.For(campaign.Id).Completed, campaign.Levels.Count - 1);
        LevelIndex = next;
        Enter(GameState.LevelSelect, next);
    }

    private void LevelSelectChoose()
    {
        if (Campaign is null)
        {
            return;
        }

        if (Cursor < Campaign.Levels.Count)
        {
            StartLevel(Campaign, Cursor);
        }
        else
        {
            Enter(GameState.CampaignSelect, _campaigns.ToList().IndexOf(Campaign));
        }
    }

    private void StartLevel(Campaign campaign, int index)
    {
        Campaign = campaign;
        LevelIndex = index;
        IsDirect = false;
        Summary = null;
        Notice = "";
        Enter(GameState.Briefing);
    }

    private void PausedChoose()
    {
        switch (Cursor)
        {
            case 0:
                Enter(GameState.Playing);
                break;
            case 1:
                Enter(GameState.Playing);
                _pending = PendingAction.RestartLevel;
                break;
            case 2:
                IsDirect = false;
                _destroyedTimer = 0f;
                Enter(GameState.MainMenu);
                break;
        }
    }

    private void LevelCompleteContinue()
    {
        if (Campaign is null)
        {
            Enter(GameState.MainMenu);
        }
        else if (IsDirect)
        {
            Enter(GameState.Playing);
            _pending = PendingAction.RestartLevel;
        }
        else if (LevelIndex + 1 < Campaign.Levels.Count)
        {
            StartLevel(Campaign, LevelIndex + 1);
        }
        else
        {
            EnterLevelSelect(Campaign);
        }
    }

    /// <summary>Leaves a finished or destroyed level: back to the level list, or the main menu for a direct start.</summary>
    private void LeaveLevel()
    {
        if (IsDirect || Campaign is null)
        {
            IsDirect = false;
            Enter(GameState.MainMenu);
        }
        else
        {
            EnterLevelSelect(Campaign);
            Enter(GameState.LevelSelect, LevelIndex);
        }
    }

    private void OptionsCommand(MenuCommand command)
    {
        int step = command switch
        {
            MenuCommand.Left => -1,
            MenuCommand.Right => 1,
            MenuCommand.Select => 1,
            _ => 0,
        };

        if (command == MenuCommand.Back || (command == MenuCommand.Select && Cursor == 4))
        {
            OptionsChanged?.Invoke();
            Enter(GameState.MainMenu, 2);
            return;
        }

        if (step == 0)
        {
            return;
        }

        switch (Cursor)
        {
            case 0:
                Options.Fullscreen = !Options.Fullscreen;
                break;
            case 1:
                Options.MusicEnabled = !Options.MusicEnabled;
                break;
            case 2:
                float volume = MathF.Round(Options.MusicVolume * 10f) + step;
                if (command == MenuCommand.Select && volume > 10f)
                {
                    volume = 0f;
                }
                Options.MusicVolume = Math.Clamp(volume / 10f, 0f, 1f);
                break;
            case 3:
                Options.ShuffleMusic = !Options.ShuffleMusic;
                break;
        }

        Options.Clamp();
        OptionsChanged?.Invoke();
    }

    // --- Menu helpers ---

    private void MenuMove(MenuCommand command)
    {
        var items = Items;
        if (items.Count == 0 || (command != MenuCommand.Up && command != MenuCommand.Down))
        {
            return;
        }

        int direction = command == MenuCommand.Down ? 1 : -1;
        int next = Cursor;
        for (int i = 0; i < items.Count; i++)
        {
            next = (next + direction + items.Count) % items.Count;
            if (items[next].Enabled)
            {
                Cursor = next;
                return;
            }
        }
    }

    private int FirstEnabled()
    {
        var items = Items;
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i].Enabled)
            {
                return i;
            }
        }
        return 0;
    }

    private IReadOnlyList<MenuItem> LevelItems()
    {
        var items = new List<MenuItem>();
        if (Campaign is null)
        {
            items.Add(new MenuItem("Back"));
            return items;
        }

        var progress = Progress.For(Campaign.Id);
        for (int i = 0; i < Campaign.Levels.Count; i++)
        {
            bool unlocked = i <= progress.Completed;
            var result = progress.ResultFor(i);
            string value = result is null ? "" : $"{TimeText.Format(result.BestSeconds)}  {result.BestHostages} rescued";
            items.Add(unlocked
                ? new MenuItem($"{i + 1}. {Campaign.Levels[i].Title}", value)
                : new MenuItem($"{i + 1}. Locked", "", false));
        }
        items.Add(new MenuItem("Back"));
        return items;
    }

    private string ProgressText(Campaign campaign)
    {
        int completed = Progress.Campaigns.TryGetValue(campaign.Id, out var p) ? p.Completed : 0;
        return completed >= campaign.Levels.Count ? "Complete" : $"{completed}/{campaign.Levels.Count}";
    }

    private Campaign? FindCampaign(string? id) =>
        id is null ? null : _campaigns.FirstOrDefault(c => string.Equals(c.Id, id, StringComparison.OrdinalIgnoreCase));

    private static string OnOff(bool value) => value ? "On" : "Off";
}

/// <summary>Formats times for the screens.</summary>
public static class TimeText
{
    /// <summary>Seconds as minutes and seconds, for example 1:05.</summary>
    public static string Format(float seconds)
    {
        int total = Math.Max(0, (int)seconds);
        return $"{total / 60}:{total % 60:00}";
    }
}
