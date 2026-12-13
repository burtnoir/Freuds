using Freuds.Core.Shell;
using Microsoft.Xna.Framework.Input;

namespace Freuds.Game;

/// <summary>
/// Edge-triggered menu keys: each press gives one command, however long the key is held. It must be polled every
/// frame, even while a level is being played, so a key that was already down when a screen appears does not fire.
/// </summary>
public sealed class MenuInput
{
    private readonly HashSet<Keys> _down = new();

    private static readonly (Keys Key, MenuCommand Command)[] Map =
    {
        (Keys.Up, MenuCommand.Up), (Keys.W, MenuCommand.Up),
        (Keys.Down, MenuCommand.Down), (Keys.S, MenuCommand.Down),
        (Keys.Left, MenuCommand.Left), (Keys.A, MenuCommand.Left),
        (Keys.Right, MenuCommand.Right), (Keys.D, MenuCommand.Right),
        (Keys.Enter, MenuCommand.Select), (Keys.Space, MenuCommand.Select),
        (Keys.Escape, MenuCommand.Back),
    };

    /// <summary>The commands pressed since the last poll, and whether R was pressed (retry).</summary>
    public (List<MenuCommand> Commands, bool Retry) Poll(GameState state)
    {
        var keys = Keyboard.GetState();
        var commands = new List<MenuCommand>();
        bool retry = false;

        // While flying, only Esc (pause) and R (retry) are menu keys. Space fires, and the arrows steer.
        // On the end-of-level screens only Enter selects, so a player still mashing fire does not skip them.
        bool flying = state == GameState.Playing;
        bool endScreen = state is GameState.LevelComplete or GameState.Destroyed or GameState.Briefing;

        foreach (var (key, command) in Map)
        {
            bool isDown = keys.IsKeyDown(key);
            bool pressed = isDown && !_down.Contains(key);
            if (isDown) { _down.Add(key); } else { _down.Remove(key); }

            if (!pressed)
            {
                continue;
            }

            if (flying && command != MenuCommand.Back)
            {
                continue;
            }

            if (endScreen && key == Keys.Space)
            {
                continue;
            }

            commands.Add(command);
        }

        bool rDown = keys.IsKeyDown(Keys.R);
        retry = rDown && !_down.Contains(Keys.R);
        if (rDown) { _down.Add(Keys.R); } else { _down.Remove(Keys.R); }

        return (commands, retry);
    }
}
