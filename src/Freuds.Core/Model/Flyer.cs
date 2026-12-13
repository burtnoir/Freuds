using Freuds.Core.Events;

namespace Freuds.Core.Model;

public enum FlyerKind
{
    /// <summary>Fires bolts from a gun that turns freely, like a ground turret.</summary>
    Turret,

    /// <summary>Fires homing missiles, one at a time.</summary>
    Launcher,
}

public enum FlyerState
{
    /// <summary>The ship is out of range. The flyer hovers at home.</summary>
    Patrol,

    /// <summary>Flying to its attack position beside and above the ship.</summary>
    Approach,

    /// <summary>At its attack position with the ship in sight. It fires.</summary>
    Attack,

    /// <summary>Just hit. It breaks away for a moment.</summary>
    Evade,
}

/// <summary>
/// An enemy ship with the player's kind of physics: gravity pulls on it, and it can only push in the direction
/// its nose points, which it has to turn first. Each tick the AI works out where it wants to accelerate, from
/// three sources: seek the attack position, avoid terrain, and avoid other objects. A controller then turns
/// that into a nose direction and engine push. Like a structure it can be shot or bombed, and touching it
/// destroys the player's ship. It is destroyed by touching terrain.
/// </summary>
public sealed class Flyer : Structure
{
    private float _cooldown;
    private float _evadeLeft;
    private int _lastHitPoints;
    private bool _wasAttacking;
    private float _side;
    private Missile? _live;

    public FlyerKind Kind { get; }
    public FlyerState State { get; private set; } = FlyerState.Patrol;
    public Vec2 Velocity { get; private set; }

    /// <summary>Nose direction. 0 points up and positive is clockwise.</summary>
    public float Angle { get; private set; }

    /// <summary>Where the gun points (turret flyers). 0 points up and positive is clockwise.</summary>
    public float AimAngle { get; private set; }

    public bool Thrusting { get; private set; }
    public float Range { get; }
    public float Aggression { get; }
    public Vec2 Home { get; }

    /// <summary>The volcano that made this flyer, if any.</summary>
    public Volcano? Owner { get; }

    public Flyer(Vec2 centre, float radius, FlyerKind kind, float range, float aggression, int hitPoints, Volcano? owner = null, Vec2? velocity = null)
    {
        Position = centre;
        Home = centre;
        Radius = radius;
        Kind = kind;
        Range = range;
        Aggression = aggression;
        HitPoints = hitPoints;
        _lastHitPoints = hitPoints;
        Owner = owner;
        Velocity = velocity ?? Vec2.Zero;
        _cooldown = 0.5f;
        _side = 0f;
    }

    public override void Update(float dt, World world)
    {
        var cfg = world.Config;
        var ship = world.Player;
        var terrain = world.Terrain;

        _cooldown = MathF.Max(0f, _cooldown - dt);
        _evadeLeft = MathF.Max(0f, _evadeLeft - dt);
        if (HitPoints is { } hp && hp < _lastHitPoints)
        {
            _lastHitPoints = hp;
            _evadeLeft = cfg.FlyerEvadeTime;
        }

        // What the flyer knows.
        bool shipLive = ship.State == ShipState.Flying || ship.State == ShipState.Landed;
        float dx = terrain.WrapDelta(Position.X, ship.Position.X);
        float dy = ship.Position.Y - Position.Y;
        float distance = MathF.Sqrt(dx * dx + dy * dy);
        bool chasing = shipLive && (distance <= Range || (State != FlyerState.Patrol && distance <= Range * 1.3f));
        bool sees = shipLive && distance <= Range * 1.3f && world.HasLineOfSight(Position, ship.Position);

        if (_side == 0f)
        {
            _side = dx > 0f ? -1f : 1f; // start on the side it is already on
        }

        var attackPos = AttackPosition(world);
        float toAttack = Distance(terrain, Position, attackPos);

        if (_evadeLeft > 0f && shipLive)
        {
            State = FlyerState.Evade;
        }
        else if (!chasing)
        {
            State = FlyerState.Patrol;
        }
        else
        {
            State = toAttack <= cfg.FlyerAttackSlack && sees ? FlyerState.Attack : FlyerState.Approach;
        }

        // Decide: a desired acceleration from seeking, avoiding terrain and avoiding objects.
        Vec2 seek = State switch
        {
            FlyerState.Patrol => Arrive(terrain, Home, cfg, 0.5f),
            FlyerState.Evade => Flee(dx, dy, cfg),
            _ => Arrive(terrain, attackPos, cfg, 1f),
        };
        // Where it is trying to go, for the terrain check: its goal, or away from the ship when evading.
        Vec2 goal = State == FlyerState.Patrol ? Home : State == FlyerState.Evade ? new Vec2(Position.X - dx, Position.Y - dy) : attackPos;
        var avoidGround = AvoidTerrain(world, goal);
        var avoidObjects = AvoidObjects(world);
        float groundShare = MathF.Min(1f, avoidGround.Length / cfg.FlyerAvoidAccel);
        var wanted = seek * (1f - 0.8f * groundShare) + avoidGround + avoidObjects;

        Act(wanted, dt, cfg);

        if (HitTerrain(terrain))
        {
            Damage(HitPoints ?? 1);
            world.Events.Publish(new EnemyDestroyedEvent(Position));
            return;
        }

        FireWeapon(dt, world, dx, dy, State == FlyerState.Attack && sees);
    }

    // --- Decide ---

    private Vec2 AttackPosition(World world)
    {
        var cfg = world.Config;
        float spread = Kind == FlyerKind.Turret ? cfg.FlyerTurretDistance : cfg.FlyerLauncherDistance;
        spread /= Math.Clamp(Aggression, 0.5f, 2f);

        // The hover spot has to be inside the flyer's own range, or it would lose the ship the moment it arrived.
        spread = MathF.Min(spread, Range * 0.6f);
        float height = MathF.Min(cfg.FlyerAttackHeight, Range * 0.4f);
        var ship = world.Player.Position;

        // Keep the current side while the ship can be seen from there. Otherwise try the other side, and then
        // straight above, so a flyer is not left sitting on the wrong side of a wall.
        var current = new Vec2(ship.X + _side * spread, ship.Y - height);
        if (CanSeeShipFrom(world, current))
        {
            return current;
        }

        var other = new Vec2(ship.X - _side * spread, ship.Y - height);
        if (CanSeeShipFrom(world, other))
        {
            _side = -_side;
            return other;
        }

        var above = new Vec2(ship.X, ship.Y - height * 1.5f);
        return CanSeeShipFrom(world, above) ? above : current;
    }

    private bool CanSeeShipFrom(World world, Vec2 spot) =>
        !world.Terrain.IsSolidAt(world.Terrain.WrapX(spot.X), spot.Y) && world.HasLineOfSight(spot, world.Player.Position);

    /// <summary>Acceleration that steers the velocity towards flying to the point and slowing down on arrival.</summary>
    private Vec2 Arrive(Terrain terrain, Vec2 target, GameConfig cfg, float speedShare)
    {
        float dx = terrain.WrapDelta(Position.X, target.X);
        float dy = target.Y - Position.Y;
        float distance = MathF.Sqrt(dx * dx + dy * dy);
        var desired = Vec2.Zero;
        if (distance > 1f)
        {
            float speed = MathF.Min(cfg.FlyerMaxSpeed * speedShare, distance * 1.5f);
            desired = new Vec2(dx / distance * speed, dy / distance * speed);
        }
        return (desired - Velocity) * cfg.FlyerGain;
    }

    private Vec2 Flee(float dxToShip, float dyToShip, GameConfig cfg)
    {
        float length = MathF.Sqrt(dxToShip * dxToShip + dyToShip * dyToShip);
        if (length < 1f)
        {
            length = 1f;
        }
        // Away from the ship, and up.
        var desired = new Vec2(-dxToShip / length * cfg.FlyerMaxSpeed, -dyToShip / length * cfg.FlyerMaxSpeed - cfg.FlyerMaxSpeed * 0.4f);
        return (desired - Velocity) * cfg.FlyerGain;
    }

    /// <summary>
    /// Pushes away from solid terrain close by, looks ahead along the velocity, and keeps a clearance above the
    /// ground below.
    /// </summary>
    private Vec2 AvoidTerrain(World world, Vec2 goal)
    {
        var cfg = world.Config;
        var terrain = world.Terrain;
        float reach = cfg.FlyerAvoidDistance;
        float px = 0f, py = 0f;

        for (int i = 0; i < 12; i++)
        {
            float a = i * MathF.PI * 2f / 12f;
            float ux = MathF.Sin(a), uy = -MathF.Cos(a);
            foreach (float r in new[] { reach * 0.5f, reach })
            {
                if (terrain.IsSolidAt(terrain.WrapX(Position.X + ux * r), Position.Y + uy * r))
                {
                    float weight = 1f - r / (reach * 1.5f);
                    px -= ux * weight;
                    py -= uy * weight;
                    break;
                }
            }
        }

        // Look ahead along the velocity, far enough to brake in. The flyer needs time to turn its nose round and
        // then to slow down, so the faster it goes the earlier it must start.
        float speed = Velocity.Length;
        float brake = cfg.ThrustAccel * cfg.FlyerThrustFactor * 0.5f;
        if (speed > 10f)
        {
            float ux = Velocity.X / speed, uy = Velocity.Y / speed;
            float d = DistanceToTerrain(terrain, ux, uy, 300f);
            if (d < 300f)
            {
                float margin = Radius + 16f + speed * 0.8f;
                float safeSpeed = MathF.Sqrt(2f * brake * MathF.Max(0f, d - margin));
                if (speed > safeSpeed)
                {
                    float over = MathF.Min(1f, (speed - safeSpeed) / (cfg.FlyerMaxSpeed * 0.5f));
                    px -= ux * over * 2f;
                    py -= uy * over * 2f;
                    py -= over * 1.2f;
                }
            }
        }

        // If the straight way to the goal is blocked, climb: flying over an obstacle beats flying round it.
        float gx = terrain.WrapDelta(Position.X, goal.X);
        float gy = goal.Y - Position.Y;
        float gl = MathF.Sqrt(gx * gx + gy * gy);
        if (gl > 24f)
        {
            float d = DistanceToTerrain(terrain, gx / gl, gy / gl, MathF.Min(gl, 200f));
            if (d < MathF.Min(gl, 200f))
            {
                py -= 1f - d / 200f;
            }
        }

        for (float k = Radius; k <= cfg.FlyerClearance; k += 8f)
        {
            if (terrain.IsSolidAt(Position.X, Position.Y + k))
            {
                py -= 1f - k / cfg.FlyerClearance;
                break;
            }
        }

        float length = MathF.Sqrt(px * px + py * py);
        if (length < 0.001f)
        {
            return Vec2.Zero;
        }
        float strength = MathF.Min(1f, length) * cfg.FlyerAvoidAccel;
        return new Vec2(px / length * strength, py / length * strength);
    }

    /// <summary>Distance along a direction to the first solid cell, or the full reach if there is none.</summary>
    private float DistanceToTerrain(Terrain terrain, float ux, float uy, float reach)
    {
        for (float d = 8f; d <= reach; d += 8f)
        {
            if (terrain.IsSolidAt(terrain.WrapX(Position.X + ux * d), Position.Y + uy * d))
            {
                return d;
            }
        }
        return reach;
    }

    /// <summary>Pushes away from other flyers and structures that are close, harder the closer they are.</summary>
    private Vec2 AvoidObjects(World world)
    {
        var cfg = world.Config;
        float px = 0f, py = 0f;
        foreach (var other in world.AllStructures)
        {
            if (ReferenceEquals(other, this) || other.Destroyed)
            {
                continue;
            }

            float dx = world.Terrain.WrapDelta(other.Position.X, Position.X);
            float dy = Position.Y - other.Position.Y;
            float safe = Radius + other.Radius + cfg.FlyerObjectMargin;
            float d2 = dx * dx + dy * dy;
            if (d2 >= safe * safe)
            {
                continue;
            }

            float d = MathF.Max(1f, MathF.Sqrt(d2));
            float weight = 1f - d / safe;
            px += dx / d * weight;
            py += dy / d * weight;
        }

        float length = MathF.Sqrt(px * px + py * py);
        if (length < 0.001f)
        {
            return Vec2.Zero;
        }
        float strength = MathF.Min(1f, length) * cfg.FlyerAvoidAccel;
        return new Vec2(px / length * strength, py / length * strength);
    }

    // --- Act ---

    /// <summary>Turns the desired acceleration into a nose direction and an engine push, then moves.</summary>
    private void Act(Vec2 wanted, float dt, GameConfig cfg)
    {
        float gravity = cfg.Gravity;
        float maxPush = cfg.ThrustAccel * cfg.FlyerThrustFactor;
        // The engine must supply the wanted acceleration and also cancel gravity.
        float tx = wanted.X;
        float ty = wanted.Y - gravity;
        float push = 0f;
        Thrusting = false;

        float length = MathF.Sqrt(tx * tx + ty * ty);
        float wantAngle = length > 1f ? AimMath.AngleOf(tx, ty) : Angle;
        Angle = AimMath.TurnToward(Angle, wantAngle, cfg.FlyerTurnRate * dt);
        float error = MathF.Abs(AimMath.Normalize(wantAngle - Angle));
        if (length > 1f && error <= cfg.FlyerThrustTolerance)
        {
            Thrusting = true;
            push = MathF.Min(length, maxPush) * MathF.Cos(error);
        }

        var heading = Vec2.FromAngle(Angle);
        var velocity = Velocity + new Vec2(heading.X * push, heading.Y * push + gravity) * dt;
        float speed = velocity.Length;
        if (speed > cfg.FlyerMaxSpeed)
        {
            velocity = velocity * (cfg.FlyerMaxSpeed / speed);
        }
        Velocity = velocity;
        Position = new Vec2(Position.X + Velocity.X * dt, Position.Y + Velocity.Y * dt);
    }

    private bool HitTerrain(Terrain terrain)
    {
        Position = new Vec2(terrain.WrapX(Position.X), Position.Y);
        float r = Radius * 0.8f;
        return terrain.IsSolidAt(Position.X, Position.Y)
            || terrain.IsSolidAt(Position.X + r, Position.Y)
            || terrain.IsSolidAt(Position.X - r, Position.Y)
            || terrain.IsSolidAt(Position.X, Position.Y + r)
            || terrain.IsSolidAt(Position.X, Position.Y - r);
    }

    private void FireWeapon(float dt, World world, float dx, float dy, bool attacking)
    {
        var cfg = world.Config;

        if (_live is { Expired: true })
        {
            _live = null;
        }

        float aim = AimMath.AngleOf(dx, dy);
        if (Kind == FlyerKind.Turret)
        {
            if (!attacking)
            {
                _wasAttacking = false;
                AimAngle = AimMath.TurnToward(AimAngle, Angle, cfg.TurretTurnRate * dt);
                return;
            }

            if (!_wasAttacking && _cooldown <= 0f)
            {
                _cooldown = cfg.FlyerFireInterval / Aggression * 0.5f;
            }
            _wasAttacking = true;

            AimAngle = AimMath.TurnToward(AimAngle, aim, cfg.TurretTurnRate * dt);
            if (_cooldown <= 0f && MathF.Abs(AimMath.Normalize(aim - AimAngle)) <= cfg.TurretAimTolerance)
            {
                _cooldown = cfg.FlyerFireInterval / Aggression;
                var dir = Vec2.FromAngle(AimAngle);
                world.FireEnemyBolt(Position + dir * (Radius + cfg.EnemyBoltRadius + 2f), dir * cfg.EnemyBoltSpeed);
            }
        }
        else if (attacking && _live is null && _cooldown <= 0f)
        {
            _cooldown = cfg.FlyerLauncherInterval / Aggression;
            var dir = Vec2.FromAngle(aim);
            _live = world.LaunchMissile(Position + dir * (Radius + cfg.MissileRadius + 2f), aim);
        }
    }

    private static float Distance(Terrain terrain, Vec2 a, Vec2 b)
    {
        float dx = terrain.WrapDelta(a.X, b.X);
        float dy = b.Y - a.Y;
        return MathF.Sqrt(dx * dx + dy * dy);
    }
}
