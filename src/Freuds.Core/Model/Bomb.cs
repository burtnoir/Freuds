namespace Freuds.Core.Model;

/// <summary>
/// An unguided bomb. It leaves the ship's nose slower than a bolt, so gravity bends its path. The world
/// detonates it when it touches terrain, a structure or a missile, or when its fuse runs out.
/// </summary>
public sealed class Bomb : MobileElement
{
    private float _age;

    public bool Detonated { get; set; }

    public Bomb(Vec2 position, Vec2 velocity, float radius)
    {
        Position = position;
        Velocity = velocity;
        Radius = radius;
    }

    public float Age => _age;

    public override void Update(float dt, World world)
    {
        if (Detonated)
        {
            return;
        }

        _age += dt;
        Velocity += new Vec2(0f, world.Config.Gravity) * dt;
        var next = Position + Velocity * dt;
        Position = new Vec2(world.Terrain.WrapX(next.X), next.Y);
    }
}

/// <summary>The flash left by a bomb going off. It only exists for the view to draw, and fades after a moment.</summary>
public sealed class Blast
{
    public Vec2 Position { get; }
    public float Radius { get; }
    public float Age { get; private set; }
    public float Life { get; }

    public Blast(Vec2 position, float radius, float life)
    {
        Position = position;
        Radius = radius;
        Life = life;
    }

    public bool Expired => Age >= Life;

    /// <summary>How far through its life the flash is, 0 to 1.</summary>
    public float Progress => Life <= 0f ? 1f : Math.Min(1f, Age / Life);

    public void Update(float dt) => Age += dt;
}
