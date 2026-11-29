namespace Freuds.Core.Model;

/// <summary>Holds hostages. A bolt destroys it and frees them. Solid for the ship.</summary>
public sealed class Prison : Structure
{
    public int Captives { get; }

    public Prison(Vec2 center, float radius, int captives)
    {
        Position = center;
        Radius = radius;
        Captives = captives;
    }

    public override void Update(float dt, World world)
    {
    }
}
