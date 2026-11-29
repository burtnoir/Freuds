using Freuds.Core.Events;

namespace Freuds.Core.Model;

public enum ShipState
{
    Flying,
    Landed,
    Crashed,
}

/// <summary>The player's ship: Asteroids / Thrust-style flight under gravity, with a cannon.</summary>
public sealed class Ship : MobileElement
{
    private float _maxFuel;
    private float _turnRate;
    private float _fireCooldown;
    private bool _touchingCeiling;
    private float _ceilingTimeLeft;

    public ShipState State { get; private set; } = ShipState.Flying;
    public float Fuel { get; private set; }
    public bool Thrusting { get; private set; }

    /// <summary>How hard the engine is working, 0 to 1. It builds while the key is held and fades after.</summary>
    public float ThrustLevel { get; private set; }

    /// <summary>Current turn rate in radians per second. Positive is clockwise.</summary>
    public float TurnRate => _turnRate;

    /// <summary>Hostages on board. They stay aboard until the mother ship takes them.</summary>
    public int Hostages { get; private set; }

    public Ship(Vec2 position, GameConfig config)
    {
        Radius = config.ShipRadius;
        Position = position;
        Fuel = config.MaxFuel;
        _maxFuel = config.MaxFuel;
    }

    public void ResetTo(Vec2 position, GameConfig config)
    {
        Position = position;
        Velocity = Vec2.Zero;
        Angle = 0f;
        Fuel = config.MaxFuel;
        Hostages = 0;
        _maxFuel = config.MaxFuel;
        State = ShipState.Flying;
        Thrusting = false;
        ThrustLevel = 0f;
        _turnRate = 0f;
        _fireCooldown = 0f;
        _touchingCeiling = false;
        _ceilingTimeLeft = 0f;
    }

    private static float MoveToward(float value, float target, float maxStep) =>
        value < target ? MathF.Min(value + maxStep, target) : MathF.Max(value - maxStep, target);

    /// <summary>Moves value towards target taking rampTime seconds to cover 0 to 1. A ramp time of 0 is instant.</summary>
    private static float Approach(float value, float target, float rampTime, float dt) =>
        rampTime <= 0f ? target : MoveToward(value, target, dt / rampTime);

    /// <summary>Adds fuel, never above the tank size.</summary>
    public void AddFuel(float amount) => Fuel = MathF.Min(_maxFuel, Fuel + amount);

    public void TakeOnHostage() => Hostages++;

    /// <summary>
    /// An outside pull or push in pixels per second squared, from a graviton or repulsor. A landed ship only
    /// lifts off if the push beats gravity.
    /// </summary>
    public void ApplyForce(Vec2 accel, float dt, GameConfig cfg)
    {
        if (State == ShipState.Crashed)
        {
            return;
        }

        if (State == ShipState.Landed)
        {
            if (accel.Y >= -cfg.Gravity)
            {
                return;
            }
            State = ShipState.Flying;
        }

        Velocity += accel * dt;
    }

    /// <summary>The ship is destroyed by something other than terrain: a shot, a missile or a structure.</summary>
    public void Destroy(World world)
    {
        if (State == ShipState.Crashed)
        {
            return;
        }

        Velocity = Vec2.Zero;
        State = ShipState.Crashed;
        world.Events.Publish(new ShipCrashedEvent());
    }

    public override void Update(float dt, World world)
    {
        if (State == ShipState.Crashed)
        {
            Thrusting = false;
            ThrustLevel = 0f;
            _turnRate = 0f;
            return;
        }

        var cfg = world.Config;
        var input = world.Input;

        // The engine builds up while the key is held and fades after it is released.
        bool burning = input.Thrust && Fuel > 0f;
        ThrustLevel = Approach(ThrustLevel, burning ? 1f : 0f, burning ? cfg.ThrustRampUp : cfg.ThrustRampDown, dt);
        Thrusting = ThrustLevel > 0.01f && Fuel > 0f;
        if (Thrusting)
        {
            Fuel = MathF.Max(0f, Fuel - cfg.FuelBurnRate * ThrustLevel * dt);
            if (Fuel <= 0f)
            {
                // The tank is empty, so the engine cuts out at once.
                ThrustLevel = 0f;
                Thrusting = false;
            }
            // A landed ship lifts off once the engine out-pulls gravity.
            if (State == ShipState.Landed && ThrustLevel * cfg.ThrustAccel > cfg.Gravity)
            {
                State = ShipState.Flying;
            }
        }

        if (State == ShipState.Flying)
        {
            // The turn rate builds while a rotate key is held and dies away after it is released.
            float turn = (input.RotateRight ? 1f : 0f) - (input.RotateLeft ? 1f : 0f);
            if (turn != 0f)
            {
                _turnRate = MoveToward(_turnRate, turn * cfg.RotationSpeed, cfg.RotationAccel <= 0f ? float.MaxValue : cfg.RotationAccel * dt);
            }
            else
            {
                _turnRate = MoveToward(_turnRate, 0f, cfg.RotationBrake * dt);
            }
            Angle = NormalizeAngle(Angle + _turnRate * dt);

            var accel = new Vec2(0f, cfg.Gravity);
            if (Thrusting)
            {
                accel += Vec2.FromAngle(Angle) * (cfg.ThrustAccel * ThrustLevel);
            }

            Velocity += accel * dt;
            var next = Position + Velocity * dt;
            Position = new Vec2(world.Terrain.WrapX(next.X), next.Y);

            ApplyCeiling(cfg, dt);

            if (world.Terrain.CircleHits(Position, Radius))
            {
                ResolveContact(world);
            }
        }

        if (State != ShipState.Flying)
        {
            _turnRate = 0f;
        }

        _fireCooldown = MathF.Max(0f, _fireCooldown - dt);
        if (State != ShipState.Crashed && input.Fire && _fireCooldown <= 0f && world.TryFireBolt(this))
        {
            _fireCooldown = cfg.FireInterval;
        }
    }

    /// <summary>
    /// The ship cannot leave the top of the level. On reaching it the ship is pinned there with only a small
    /// upward speed for <see cref="GameConfig.CeilingStickTime"/> seconds. After that, gravity can pull it back
    /// down, unless the player keeps the engine on, in which case it simply presses against the top.
    /// </summary>
    private void ApplyCeiling(GameConfig cfg, float dt)
    {
        float limit = Radius;

        if (Position.Y < limit)
        {
            Position = new Vec2(Position.X, limit);

            if (!_touchingCeiling)
            {
                _touchingCeiling = true;
                _ceilingTimeLeft = cfg.CeilingStickTime;
            }

            if (_ceilingTimeLeft > 0f)
            {
                _ceilingTimeLeft -= dt;
                Velocity = new Vec2(Velocity.X, -cfg.CeilingResidualSpeed);
            }
            else if (Velocity.Y < 0f)
            {
                Velocity = new Vec2(Velocity.X, 0f);
            }
        }
        else if (Position.Y > limit + 1f)
        {
            _touchingCeiling = false;
        }
    }

    private void ResolveContact(World world)
    {
        var cfg = world.Config;
        bool upright = MathF.Abs(Angle) <= cfg.LandingMaxAngle;
        bool slowEnough = Velocity.Y >= 0f
            && Velocity.Y <= cfg.LandingMaxVerticalSpeed
            && MathF.Abs(Velocity.X) <= cfg.LandingMaxHorizontalSpeed;

        if (upright && slowEnough && world.Terrain.IsFlatLandingSpot(Position, Radius) && TrySettle(world))
        {
            Velocity = Vec2.Zero;
            Angle = 0f;
            State = ShipState.Landed;
            world.Events.Publish(new ShipLandedEvent());
            return;
        }

        Velocity = Vec2.Zero;
        State = ShipState.Crashed;
        world.Events.Publish(new ShipCrashedEvent());
    }

    /// <summary>Lift the ship out of the ground a pixel at a time. Fails if it is wedged against a wall.</summary>
    private bool TrySettle(World world)
    {
        var pos = Position;
        for (int i = 0; i < 16; i++)
        {
            if (!world.Terrain.CircleHits(pos, Radius))
            {
                Position = pos;
                return true;
            }
            pos = new Vec2(pos.X, pos.Y - 1f);
        }
        return false;
    }

    private static float NormalizeAngle(float a)
    {
        while (a > MathF.PI) a -= 2f * MathF.PI;
        while (a < -MathF.PI) a += 2f * MathF.PI;
        return a;
    }
}
