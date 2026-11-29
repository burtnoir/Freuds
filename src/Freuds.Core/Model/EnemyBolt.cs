namespace Freuds.Core.Model;

/// <summary>A turret's shot. Flies straight, destroys the ship on contact, and stops at terrain.</summary>
public sealed class EnemyBolt : MobileElement
{
    private float _age;

    public bool Expired { get; private set; }

    public EnemyBolt(Vec2 position, Vec2 velocity, float radius)
    {
        Position = position;
        Velocity = velocity;
        Radius = radius;
    }

    public void Expire() => Expired = true;

    public override void Update(float dt, World world)
    {
        if (Expired)
        {
            return;
        }

        _age += dt;
        var next = Position + Velocity * dt;
        Position = new Vec2(world.Terrain.WrapX(next.X), next.Y);
        if (_age >= world.Config.EnemyBoltLifetime || world.Terrain.IsSolidAt(Position.X, Position.Y))
        {
            Expired = true;
        }
    }
}
