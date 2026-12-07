namespace Freuds.Core.Model;

/// <summary>
/// A fixed gun. When the ship is in range, in line of sight and inside the turret's arc of travel, it turns to
/// face it and fires bolts. The arc is 180 degrees centred on the mounting angle (0 is straight up), so a turret
/// on a drop-off cannot shoot back through the ground it stands on. Aggression shortens the time between shots.
/// </summary>
public sealed class GunTurret : Structure
{
    private float _cooldown;
    private bool _wasTracking;

    public float Range { get; }
    public float Aggression { get; }

    /// <summary>The direction the turret is mounted in, which is the middle of its arc. 0 is up, positive clockwise.</summary>
    public float MountAngle { get; }

    /// <summary>Barrel direction. 0 points up and positive is clockwise.</summary>
    public float Angle { get; private set; }

    /// <summary>True while the turret has the ship in range and sight.</summary>
    public bool Tracking { get; private set; }

    public GunTurret(Vec2 center, float radius, float range, float aggression, float mountAngle = 0f)
    {
        Position = center;
        Radius = radius;
        Range = range;
        Aggression = aggression;
        MountAngle = mountAngle;
        Angle = mountAngle;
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

        // The aim is limited to the turret's arc. A ship outside it cannot be tracked or shot at.
        float wanted = AimMath.AngleOf(dx, dy);
        float half = cfg.TurretTravel / 2f;
        float offset = AimMath.Normalize(wanted - MountAngle);
        if (MathF.Abs(offset) > half)
        {
            float edge = MountAngle + MathF.Sign(offset) * half;
            Angle = AimMath.TurnToward(Angle, edge, cfg.TurretTurnRate * dt);
            return;
        }

        if (!_wasTracking && _cooldown <= 0f)
        {
            // Give the player a moment before the first shot after being spotted.
            _cooldown = cfg.TurretBaseInterval / Aggression * 0.5f;
        }
        Tracking = true;

        float target = wanted;
        Angle = AimMath.TurnToward(Angle, target, cfg.TurretTurnRate * dt);

        if (_cooldown <= 0f && MathF.Abs(AimMath.Normalize(target - Angle)) <= cfg.TurretAimTolerance)
        {
            _cooldown = cfg.TurretBaseInterval / Aggression;
            var dir = Vec2.FromAngle(Angle);
            world.FireEnemyBolt(Position + dir * (Radius + cfg.EnemyBoltRadius + 2f), dir * cfg.EnemyBoltSpeed);
        }
    }
}
