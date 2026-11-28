namespace Freuds.Core.Model;

/// <summary>A store of fuel. A landed ship nearby is refuelled from it until the dump is empty.</summary>
public sealed class FuelDump : ScreenElement
{
    public float Capacity { get; }
    public float Fuel { get; private set; }

    /// <summary>True while fuel is flowing into the ship this tick. The view draws the pipe.</summary>
    public bool Refuelling { get; private set; }

    public FuelDump(Vec2 center, float radius, float fuel)
    {
        Position = center;
        Radius = radius;
        Capacity = fuel;
        Fuel = fuel;
    }

    public override void Update(float dt, World world)
    {
        Refuelling = false;
        var ship = world.Player;
        var cfg = world.Config;
        if (Fuel <= 0f || ship.State != ShipState.Landed || ship.Fuel >= cfg.MaxFuel)
        {
            return;
        }

        float dx = world.Terrain.WrapDelta(Position.X, ship.Position.X);
        float dy = ship.Position.Y - Position.Y;
        if (MathF.Abs(dx) > cfg.FuelDumpRange || MathF.Abs(dy) > Radius + ship.Radius + 8f)
        {
            return;
        }

        float amount = MathF.Min(cfg.FuelTransferRate * dt, MathF.Min(Fuel, cfg.MaxFuel - ship.Fuel));
        ship.AddFuel(amount);
        Fuel -= amount;
        Refuelling = amount > 0f;
    }
}
