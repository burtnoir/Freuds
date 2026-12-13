using Freuds.Core.Events;
using Microsoft.Xna.Framework.Input;

namespace Freuds.Game;

/// <summary>
/// Turns the flight keys into events while a level is being played. It never touches the model directly: the
/// model listens for <see cref="PlayerInputEvent"/> through the event manager. Menu keys are <see cref="MenuInput"/>'s job.
/// </summary>
public sealed class InputController
{
    private readonly EventManager _events;

    public InputController(EventManager events)
    {
        _events = events;
    }

    public void Poll()
    {
        var keys = Keyboard.GetState();

        _events.Publish(new PlayerInputEvent(
            RotateLeft: keys.IsKeyDown(Keys.Left) || keys.IsKeyDown(Keys.A),
            RotateRight: keys.IsKeyDown(Keys.Right) || keys.IsKeyDown(Keys.D),
            Thrust: keys.IsKeyDown(Keys.Up) || keys.IsKeyDown(Keys.W),
            Fire: keys.IsKeyDown(Keys.Space),
            Bomb: keys.IsKeyDown(Keys.B) || keys.IsKeyDown(Keys.LeftControl),
            Shield: keys.IsKeyDown(Keys.Down) || keys.IsKeyDown(Keys.S) || keys.IsKeyDown(Keys.LeftShift)));
    }
}
