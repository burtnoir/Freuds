namespace Freuds.Core.Model;

/// <summary>
/// A freed prisoner. Runs along the ground towards the ship when it is near, climbs small steps and drops
/// off ledges. Boarding is done by the world when the ship is landed.
/// </summary>
public sealed class Hostage : MobileElement
{
    public bool Aboard { get; set; }

    /// <summary>-1 running left, 1 running right, 0 standing.</summary>
    public int Direction { get; private set; }

    public Hostage(Vec2 center, float radius)
    {
        Position = center;
        Radius = radius;
    }

    public override void Update(float dt, World world)
    {
        var cfg = world.Config;
        var terrain = world.Terrain;
        var ship = world.Player;

        float dx = terrain.WrapDelta(Position.X, ship.Position.X);
        Direction = 0;
        if (ship.State != ShipState.Crashed && MathF.Abs(dx) <= cfg.HostageSenseRange && MathF.Abs(dx) > 2f)
        {
            Direction = dx > 0f ? 1 : -1;
        }

        float x = Position.X;
        if (Direction != 0)
        {
            float step = MathF.Min(cfg.HostageSpeed * dt, MathF.Abs(dx));
            float nx = terrain.WrapX(x + Direction * step);
            float feet = Position.Y + Radius;

            // Blocked if the cell at climbing height is solid: a wall taller than a hostage can climb.
            if (terrain.IsSolidAt(nx, feet - cfg.HostageClimb))
            {
                Direction = 0;
            }
            else
            {
                x = nx;
            }
        }

        float ground = GroundBelow(terrain, x, Position.Y + Radius - cfg.HostageClimb);
        float bottom = Position.Y + Radius;
        if (bottom < ground - 0.5f)
        {
            // Off a ledge: fall.
            Velocity = new Vec2(0f, Velocity.Y + cfg.Gravity * dt);
            bottom = MathF.Min(bottom + Velocity.Y * dt, ground);
        }
        else
        {
            Velocity = Vec2.Zero;
            bottom = ground;
        }

        Position = new Vec2(x, bottom - Radius);
    }

    private static float GroundBelow(Terrain terrain, float x, float fromY)
    {
        float y = fromY;
        while (y < terrain.HeightPx && !terrain.IsSolidAt(x, y))
        {
            y += 1f;
        }
        return y;
    }
}
