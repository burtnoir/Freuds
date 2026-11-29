namespace Freuds.Core.Model;

/// <summary>
/// A graviton (pulls) or repulsor (pushes). It switches on when the ship comes within range and then acts on
/// the ship and on missiles in range, with a constant acceleration towards or away from the unit.
/// </summary>
public sealed class FieldUnit : Structure
{
    public bool Repels { get; }
    public float Strength { get; }
    public float Range { get; }

    /// <summary>True while the ship is in range. The view draws the field then.</summary>
    public bool Active { get; private set; }

    public FieldUnit(Vec2 center, float radius, bool repels, float strength, float range)
    {
        Position = center;
        Radius = radius;
        Repels = repels;
        Strength = strength;
        Range = range;
    }

    public override void Update(float dt, World world)
    {
        var ship = world.Player;
        Active = ship.State != ShipState.Crashed && Reaches(world.Terrain, ship.Position);
        if (!Active)
        {
            return;
        }

        ship.ApplyForce(ForceAt(world.Terrain, ship.Position), dt, world.Config);
        foreach (var missile in world.Missiles)
        {
            if (!missile.Expired && Reaches(world.Terrain, missile.Position))
            {
                missile.AddForce(ForceAt(world.Terrain, missile.Position), dt);
            }
        }
    }

    private bool Reaches(Terrain terrain, Vec2 point)
    {
        float dx = terrain.WrapDelta(Position.X, point.X);
        float dy = point.Y - Position.Y;
        return dx * dx + dy * dy <= Range * Range;
    }

    private Vec2 ForceAt(Terrain terrain, Vec2 point)
    {
        float dx = terrain.WrapDelta(point.X, Position.X);
        float dy = Position.Y - point.Y;
        float length = MathF.Sqrt(dx * dx + dy * dy);
        if (length < 1f)
        {
            return Vec2.Zero;
        }

        float sign = Repels ? -1f : 1f;
        return new Vec2(dx / length, dy / length) * (Strength * sign);
    }
}
