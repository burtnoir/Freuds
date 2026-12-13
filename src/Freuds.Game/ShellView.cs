using Freuds.Core.Shell;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Freuds.Game;

/// <summary>
/// Draws the shell's screens from <see cref="GameFlow"/>: the menus, the briefing, the pause menu and the
/// level complete and destroyed panels. Placeholder graphics: text and boxes only. It never changes the flow.
/// </summary>
public sealed class ShellView
{
    private const int MaxRows = 9;

    private static readonly Color Back = new(8, 10, 24);
    private static readonly Color PanelFill = new(12, 16, 36);
    private static readonly Color PanelEdge = new(120, 220, 255);
    private static readonly Color Highlight = new(34, 56, 110);
    private static readonly Color Dim = new(110, 118, 140);
    private static readonly Color Hint = new(150, 170, 200);

    private readonly Texture2D _pixel;
    private readonly int _w;
    private readonly int _h;
    private readonly (int X, int Y, int Size)[] _stars;

    public ShellView(Texture2D pixel, int viewWidth, int viewHeight)
    {
        _pixel = pixel;
        _w = viewWidth;
        _h = viewHeight;
        var random = new Random(7);
        _stars = new (int, int, int)[160];
        for (int i = 0; i < _stars.Length; i++)
        {
            _stars[i] = (random.Next(_w), random.Next(_h), random.Next(4) == 0 ? 3 : 2);
        }
    }

    /// <summary>True for the states that are drawn over the level that was being played.</summary>
    public static bool IsOverlay(GameState state) =>
        state is GameState.Playing or GameState.Paused or GameState.LevelComplete or GameState.Destroyed;

    public void Draw(SpriteBatch batch, GameFlow flow)
    {
        switch (flow.State)
        {
            case GameState.MainMenu:
                Background(batch);
                Title(batch, "FREUDS", 10, 90);
                PixelFont.DrawCentered(batch, _pixel, "RESCUE THE PRISONERS", _w / 2, 190, 3, Dim);
                Menu(batch, flow, 260);
                Hints(batch, flow, "ARROWS: MOVE   ENTER: SELECT");
                break;

            case GameState.CampaignSelect:
                Background(batch);
                Title(batch, "CAMPAIGNS", 6, 60);
                Menu(batch, flow, 170);
                DescriptionOfSelection(batch, flow);
                Hints(batch, flow, "ENTER: SELECT   ESC: BACK");
                break;

            case GameState.LevelSelect:
                Background(batch);
                Title(batch, flow.Campaign?.Name ?? "LEVELS", 6, 60);
                Menu(batch, flow, 170);
                Hints(batch, flow, "ENTER: PLAY   ESC: BACK");
                break;

            case GameState.Options:
                Background(batch);
                Title(batch, "OPTIONS", 6, 60);
                Menu(batch, flow, 170);
                Hints(batch, flow, "LEFT/RIGHT OR ENTER: CHANGE   ESC: BACK");
                break;

            case GameState.Briefing:
                Background(batch);
                Briefing(batch, flow);
                break;

            case GameState.Paused:
                Veil(batch);
                Panel(batch, 520, 300, 215);
                PixelFont.DrawCentered(batch, _pixel, "PAUSED", _w / 2, 222, 5, Color.White);
                Menu(batch, flow, 300, 440);
                Hints(batch, flow, "ESC: RESUME");
                break;

            case GameState.LevelComplete:
                LevelComplete(batch, flow);
                break;

            case GameState.Destroyed:
                Veil(batch);
                Panel(batch, 560, 190, 265);
                PixelFont.DrawCentered(batch, _pixel, "SHIP DESTROYED", _w / 2, 295, 5, new Color(230, 70, 60));
                PixelFont.DrawCentered(batch, _pixel, "ENTER OR R: TRY AGAIN", _w / 2, 375, 3, Color.Yellow);
                PixelFont.DrawCentered(batch, _pixel, flow.IsDirect ? "ESC: MAIN MENU" : "ESC: LEVEL LIST", _w / 2, 415, 2, Hint);
                break;
        }
    }

    private void Background(SpriteBatch batch)
    {
        batch.Draw(_pixel, new Rectangle(0, 0, _w, _h), Back);
        foreach (var (x, y, size) in _stars)
        {
            batch.Draw(_pixel, new Rectangle(x, y, size, size), size == 3 ? new Color(190, 200, 230) : new Color(90, 100, 140));
        }
    }

    private void Veil(SpriteBatch batch) => batch.Draw(_pixel, new Rectangle(0, 0, _w, _h), new Color(0, 0, 0, 150));

    private void Panel(SpriteBatch batch, int width, int height, int top)
    {
        int x = (_w - width) / 2;
        batch.Draw(_pixel, new Rectangle(x - 4, top - 4, width + 8, height + 8), PanelEdge);
        batch.Draw(_pixel, new Rectangle(x, top, width, height), PanelFill);
    }

    private void Title(SpriteBatch batch, string text, int scale, int y)
    {
        // Shrink long campaign names until they fit.
        while (scale > 2 && PixelFont.Measure(text, scale) > _w - 80)
        {
            scale--;
        }
        PixelFont.DrawCentered(batch, _pixel, text, _w / 2 + scale, y + scale, scale, new Color(20, 60, 90));
        PixelFont.DrawCentered(batch, _pixel, text, _w / 2, y, scale, PanelEdge);
    }

    private void Menu(SpriteBatch batch, GameFlow flow, int top, int width = 760)
    {
        var items = flow.Items;
        int left = (_w - width) / 2;
        const int rowHeight = 42;

        int first = Math.Clamp(flow.Cursor - MaxRows / 2, 0, Math.Max(0, items.Count - MaxRows));
        int last = Math.Min(items.Count, first + MaxRows);

        if (first > 0)
        {
            PixelFont.DrawCentered(batch, _pixel, "...", _w / 2, top - 22, 2, Dim);
        }
        if (last < items.Count)
        {
            PixelFont.DrawCentered(batch, _pixel, "...", _w / 2, top + (last - first) * rowHeight, 2, Dim);
        }

        for (int i = first; i < last; i++)
        {
            var item = items[i];
            int y = top + (i - first) * rowHeight;
            bool selected = i == flow.Cursor;

            if (selected)
            {
                batch.Draw(_pixel, new Rectangle(left, y - 8, width, rowHeight - 4), Highlight);
                batch.Draw(_pixel, new Rectangle(left, y - 8, 6, rowHeight - 4), Color.Yellow);
            }

            Color colour = !item.Enabled ? new Color(70, 76, 96) : selected ? Color.Yellow : Color.White;
            PixelFont.Draw(batch, _pixel, item.Label, left + 24, y, 3, colour);
            if (item.Value.Length > 0)
            {
                int x = left + width - 20 - PixelFont.Measure(item.Value, 3);
                PixelFont.Draw(batch, _pixel, item.Value, x, y, 3, !item.Enabled ? colour : selected ? Color.LimeGreen : Hint);
            }
        }

        if (flow.Notice.Length > 0)
        {
            int y = _h - 120;
            foreach (var line in PixelFont.Wrap(flow.Notice, _w - 160, 2))
            {
                PixelFont.DrawCentered(batch, _pixel, line, _w / 2, y, 2, new Color(240, 110, 90));
                y += 20;
            }
        }
    }

    private void DescriptionOfSelection(SpriteBatch batch, GameFlow flow)
    {
        if (flow.Cursor >= flow.Campaigns.Count)
        {
            return;
        }

        string text = flow.Campaigns[flow.Cursor].Description;
        int y = _h - 220;
        foreach (var line in PixelFont.Wrap(text, _w - 240, 2).Take(4))
        {
            PixelFont.DrawCentered(batch, _pixel, line, _w / 2, y, 2, Hint);
            y += 20;
        }
    }

    private void Hints(SpriteBatch batch, GameFlow flow, string text) =>
        PixelFont.DrawCentered(batch, _pixel, text, _w / 2, _h - 40, 2, Dim);

    private void Briefing(SpriteBatch batch, GameFlow flow)
    {
        var level = flow.CurrentLevel;
        string heading = $"{flow.Campaign?.Name}  -  LEVEL {flow.LevelIndex + 1}".ToUpperInvariant();
        PixelFont.DrawCentered(batch, _pixel, heading, _w / 2, 70, 2, Dim);
        Title(batch, level?.Title ?? "", 6, 110);

        Panel(batch, 900, 300, 220);
        string text = level is null || level.Briefing.Length == 0 ? "No briefing for this level." : level.Briefing;
        int y = 244;
        foreach (var line in PixelFont.Wrap(text, 860, 3).Take(11))
        {
            PixelFont.Draw(batch, _pixel, line, (_w - 860) / 2, y, 3, Color.White);
            y += 24;
        }

        PixelFont.DrawCentered(batch, _pixel, "ENTER: LAUNCH", _w / 2, 570, 4, Color.Yellow);
        PixelFont.DrawCentered(batch, _pixel, "ESC: BACK", _w / 2, 625, 2, Dim);
    }

    private void LevelComplete(SpriteBatch batch, GameFlow flow)
    {
        var summary = flow.Summary;
        bool finished = summary is not null && !summary.HasNextLevel && !flow.IsDirect;

        Veil(batch);
        Panel(batch, 620, 270, 210);
        PixelFont.DrawCentered(batch, _pixel, "LEVEL COMPLETE", _w / 2, 235, 5, Color.LimeGreen);
        PixelFont.DrawCentered(batch, _pixel, $"HOSTAGES RESCUED: {summary?.Hostages ?? 0}", _w / 2, 305, 3, Color.White);
        PixelFont.DrawCentered(batch, _pixel, $"TIME: {TimeText.Format(summary?.Seconds ?? 0f)}", _w / 2, 345, 3, Color.White);
        if (summary is { NewBestTime: true } && !flow.IsDirect)
        {
            PixelFont.DrawCentered(batch, _pixel, "BEST TIME", _w / 2, 385, 2, Color.Orange);
        }
        if (finished)
        {
            PixelFont.DrawCentered(batch, _pixel, "CAMPAIGN COMPLETE!", _w / 2, 415, 3, Color.Orange);
        }

        string prompt = flow.IsDirect ? "ENTER: PLAY AGAIN" : finished ? "ENTER: LEVEL LIST" : "ENTER: NEXT LEVEL";
        PixelFont.DrawCentered(batch, _pixel, prompt, _w / 2, 450, 3, Color.Yellow);
        PixelFont.DrawCentered(batch, _pixel, flow.IsDirect ? "ESC: MAIN MENU" : "ESC: LEVEL LIST", _w / 2, 487, 2, Hint);
    }
}
