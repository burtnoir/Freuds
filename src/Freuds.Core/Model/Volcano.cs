namespace Freuds.Core.Model;

/// <summary>
/// An enemy base. While the ship is within range it keeps spawning flying turrets, flying launchers and
/// homing missiles out of its crater, each on its own timer, up to a limit on how many of its flyers and
/// missiles are alive at once. A rate of zero or less switches that kind off. It takes several shots, or
/// one bomb.
/// </summary>
public sealed class Volcano : Structure
{
    private readonly float[] _timers = new float[3];
    private readonly List<Missile> _missiles = new();

    public float Range { get; }
    public float Aggression { get; }

    /// <summary>Seconds between spawns for flying turrets, flying launchers and missiles. Zero or less means none.</summary>
    public float TurretInterval { get; }
    public float LauncherInterval { get; }
    public float MissileInterval { get; }

    public int MaxFlyers { get; }

    /// <summary>True while the ship is in range and the volcano is erupting.</summary>
    public bool Active { get; private set; }

    public Volcano(Vec2 centre, float radius, float range, float aggression,
        float turretInterval, float launcherInterval, float missileInterval, int maxFlyers)
    {
        Position = centre;
        Radius = radius;
        Range = range;
        Aggression = aggression;
        TurretInterval = turretInterval;
        LauncherInterval = launcherInterval;
        MissileInterval = missileInterval;
        MaxFlyers = maxFlyers;
        _timers[0] = turretInterval * 0.5f / aggression;
        _timers[1] = launcherInterval * 0.5f / aggression;
        _timers[2] = missileInterval * 0.5f / aggression;
    }

    public override void Update(float dt, World world)
    {
        var ship = world.Player;
        float dx = world.Terrain.WrapDelta(Position.X, ship.Position.X);
        float dy = ship.Position.Y - Position.Y;
        Active = (ship.State == ShipState.Flying || ship.State == ShipState.Landed) && dx * dx + dy * dy <= Range * Range;
        if (!Active)
        {
            return;
        }

        var cfg = world.Config;
        var mouth = new Vec2(Position.X, Position.Y - Radius - cfg.FlyerRadius - 2f);
        _missiles.RemoveAll(m => m.Expired);

        for (int i = 0; i < 3; i++)
        {
            float interval = i == 0 ? TurretInterval : i == 1 ? LauncherInterval : MissileInterval;
            if (interval <= 0f)
            {
                continue;
            }

            _timers[i] -= dt;
            if (_timers[i] > 0f)
            {
                continue;
            }

            if (i < 2)
            {
                if (world.CountFlyersOf(this) >= MaxFlyers)
                {
                    _timers[i] = 1f; // try again soon, once a flyer has gone
                    continue;
                }
                world.SpawnFlyer(this, i == 0 ? FlyerKind.Turret : FlyerKind.Launcher, mouth);
            }
            else
            {
                if (_missiles.Count >= cfg.VolcanoMaxMissiles)
                {
                    _timers[i] = 1f;
                    continue;
                }
                _missiles.Add(world.LaunchMissile(new Vec2(mouth.X, Position.Y - Radius - cfg.MissileRadius - 2f), 0f));
            }

            _timers[i] = interval / Aggression;
        }
    }
}
