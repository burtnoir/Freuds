using Freuds.Core;

namespace Freuds.Game;

public enum SpriteKind
{
    Ship,
    Bolt,
    Prison,
    FuelDump,
    Hostage,
    GunTurret,
    Launcher,
    Field,
    Missile,
    EnemyBolt,
    Bomb,
    Blast,
    MotherShip,
    Flyer,
    Volcano,
}

/// <summary>A drawable stand-in for one model object. Rebuilt from the model every tick.</summary>
public sealed class Sprite
{
    public SpriteKind Kind;
    public Vec2 Position;
    public float Angle;
    public ShipLook ShipLook;
    public bool Thrusting;

    /// <summary>Ship: the shield is up.</summary>
    public bool ShieldUp;
    public float ThrustLevel;
    public float Radius;

    /// <summary>Graviton or repulsor: how far its field reaches.</summary>
    public float Range;

    /// <summary>Gun turret: the direction it is mounted in, which is the middle of its arc.</summary>
    public float Mount;

    /// <summary>Repulsor rather than graviton.</summary>
    public bool Repels;

    /// <summary>Fuel dump: fraction of its fuel left. Hostage: 1 when running, 0 when standing.</summary>
    public float Amount;

    /// <summary>Fuel dump: true while fuel is flowing to the ship.</summary>
    public bool Active;

    /// <summary>Fuel dump: where the ship is, so the pipe can reach it.</summary>
    public Vec2 Target;
}

public enum ShipLook
{
    Flying,
    Landed,
    Crashed,
    Captured,
}

/// <summary>
/// Reuses sprite objects between ticks so rebuilding the view does not allocate. Sprites of one kind differ
/// only by position and angle, so any pooled sprite can stand in for any model object.
/// </summary>
public sealed class SpritePool
{
    private readonly List<Sprite> _items = new();
    private int _count;

    public int Count => _count;

    public Sprite this[int index] => _items[index];

    /// <summary>Forget the sprites from the last tick. Objects stay in the pool for reuse.</summary>
    public void Reset() => _count = 0;

    public Sprite Next()
    {
        if (_count == _items.Count)
        {
            _items.Add(new Sprite());
        }
        return _items[_count++];
    }
}
