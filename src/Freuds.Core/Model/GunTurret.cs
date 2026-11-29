namespace Freuds.Core.Model;

/// <summary>
/// A fixed gun. When the ship is in range and in line of sight it turns to face it and fires bolts.
/// Aggression shortens the time between shots.
/// </summary>
public sealed class GunTurret : Structure
{
    private float _cooldown;
    private bool _wasTracking;

    public float Range { get; }
    public float Aggression { get; }

    /// <summary>Barrel direction. 0 points up and positive is clockwise.</summary>
    public float Angle { get; private set; }

    /// <summary>True while the turret has the ship in range and sight.</summary>
    public bool Tracking { get; private set; }

    public GunTurret(Vec2 center, float radius, float range, float aggression)
    {
        Position = center;
        Radius = radius;
        Range = range;
        Aggression = aggression;
    }

    public override void Update(float dt, World world)
    {
        var cfg = world.Config;
        var ship = world.Player;
        _cooldown = MathF.Max(0f, _cooldown - dt);

        _wasTracking = Tracking;
        Tracking = false;
        if (ship.State == ShipState.Crashed)
        {
            return;
        }

        float dx = world.Terrain.WrapDelta(Position.X, ship.Position.X);
        float dy = ship.Position.Y - Position.Y;
        if (dx * dx + dy * dy > Range * Range || !world.HasLineOfSight(Position, ship.Position))
        {
            return;
        }

        if (!_wasTracking && _cooldown <= 0f)
        {
            // Give the player a moment before the first shot after being spotted.
            _cooldown = cfg.TurretBaseInterval / Aggression * 0.5f;
        }
        Tracking = true;

        float target = AimMath.AngleOf(dx, dy);
        Angle = AimMath.TurnToward(Angle, target, cfg.TurretTurnRate * dt);

        if (_cooldown <= 0f && MathF.Abs(AimMath.Normalize(target - Angle)) <= cfg.TurretAimTolerance)
        {
            _cooldown = cfg.TurretBaseInterval / Aggression;
            var dir = Vec2.FromAngle(Angle);
            world.FireEnemyBolt(Position + dir * (Radius + cfg.EnemyBoltRadius + 2f), dir * cfg.EnemyBoltSpeed);
        }
    }
}
