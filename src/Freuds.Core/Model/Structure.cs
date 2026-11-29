namespace Freuds.Core.Model;

/// <summary>
/// A fixed object on the level that the ship cannot fly through. The player's bolts damage it when it has
/// hit points. With no hit points it is indestructible but still stops bolts.
/// </summary>
public abstract class Structure : ScreenElement
{
    public bool Destroyed { get; private set; }

    public void Damage(int amount)
    {
        if (HitPoints is not { } hp)
        {
            return;
        }

        HitPoints = hp - amount;
        if (HitPoints <= 0)
        {
            Destroyed = true;
        }
    }
}
