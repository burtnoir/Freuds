namespace Freuds.Core.Model;

/// <summary>
/// A fixed launcher. When the ship is in range it fires a homing missile, then waits for that missile to
/// be gone before launching another. Aggression shortens the wait.
/// </summary>
public sealed class MissileLauncher : Structure
{
    private float _cooldown;
    private Missile? _live;

    public float Range { get; }
    public float Aggression { get; }

    public MissileLauncher(Vec2 center, float radius, float range, float aggression)
    {
        Position = center;
        Radius = radius;
        Range = range;
        Aggression = aggression;
        _cooldown = 0.5f;
    }

    public override void Update(float dt, World world)
    {
        var cfg = world.Config;
        var ship = world.Player;
        _cooldown = MathF.Max(0f, _cooldown - dt);

        if (_live is { Expired: true })
        {
            _live = null;
        }

        if (ship.State == ShipState.Crashed || _live is not null || _cooldown > 0f)
        {
            return;
        }

        float dx = world.Terrain.WrapDelta(Position.X, ship.Position.X);
        float dy = ship.Position.Y - Position.Y;
        if (dx * dx + dy * dy > Range * Range)
        {
            return;
        }

        _cooldown = cfg.LauncherBaseInterval / Aggression;
        // Missiles leave pointing straight up and then turn towards the ship.
        _live = world.LaunchMissile(new Vec2(Position.X, Position.Y - Radius - cfg.MissileRadius - 2f), 0f);
    }
}
