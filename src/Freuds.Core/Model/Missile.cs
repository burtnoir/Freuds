namespace Freuds.Core.Model;

/// <summary>
/// A homing missile. It steers towards the ship at a limited turn rate, so it can be out-flown, and the
/// player can shoot it down. Gravitons and repulsors push it sideways through <see cref="AddForce"/>.
/// </summary>
public sealed class Missile : MobileElement
{
    private float _age;
    private Vec2 _push;

    public bool Expired { get; private set; }

    public Missile(Vec2 position, float angle, float radius)
    {
        Position = position;
        Angle = angle;
        Radius = radius;
        HitPoints = 1;
    }

    public void Expire() => Expired = true;

    /// <summary>Damaged by a player's bolt.</summary>
    public void Hit() => Expired = true;

    public void AddForce(Vec2 accel, float dt) => _push += accel * dt;

    public override void Update(float dt, World world)
    {
        if (Expired)
        {
            return;
        }

        var cfg = world.Config;
        _age += dt;

        var ship = world.Player;
        if (ship.State != ShipState.Crashed)
        {
            float dx = world.Terrain.WrapDelta(Position.X, ship.Position.X);
            float dy = ship.Position.Y - Position.Y;
            Angle = AimMath.TurnToward(Angle, AimMath.AngleOf(dx, dy), cfg.MissileTurnRate * dt);
        }

        // Pushes fade, so a missile that leaves a field recovers its course.
        _push *= MathF.Max(0f, 1f - 1.5f * dt);
        Velocity = Vec2.FromAngle(Angle) * cfg.MissileSpeed + _push;

        var next = Position + Velocity * dt;
        Position = new Vec2(world.Terrain.WrapX(next.X), next.Y);

        if (_age >= cfg.MissileLifetime || world.Terrain.IsSolidAt(Position.X, Position.Y))
        {
            Expired = true;
        }
    }
}
