namespace Freuds.Core.Model;

/// <summary>Holds hostages. One bolt destroys it and frees them. Not solid for the ship yet.</summary>
public sealed class Prison : ScreenElement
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
