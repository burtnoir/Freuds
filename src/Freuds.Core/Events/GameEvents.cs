namespace Freuds.Core.Events;

/// <summary>Published once per fixed update by the game loop. The model and the view both react to it.</summary>
public readonly record struct TickEvent(float Dt);

/// <summary>The player's current controls, published every frame by the input controller.</summary>
public readonly record struct PlayerInputEvent(
    bool RotateLeft, bool RotateRight, bool Thrust, bool Fire, bool Bomb = false, bool Shield = false);

/// <summary>Published by the model when the ship touches terrain badly. Useful for sound later.</summary>
public readonly record struct ShipCrashedEvent();

/// <summary>Published by the model when the ship settles on a flat landing area.</summary>
public readonly record struct ShipLandedEvent();

/// <summary>Published when a bolt destroys a prison. Useful for sound later.</summary>
public readonly record struct PrisonDestroyedEvent(Vec2 Position, int Captives);

/// <summary>Published when a hostage climbs aboard. Carried is how many are now on the ship.</summary>
public readonly record struct HostageBoardedEvent(int Carried);

/// <summary>Published when a turret fires. Useful for sound later.</summary>
public readonly record struct TurretFiredEvent(Vec2 Position);

/// <summary>Published when a launcher launches a missile.</summary>
public readonly record struct MissileLaunchedEvent(Vec2 Position);

/// <summary>Published when a player's bolt destroys a structure or shoots down a missile.</summary>
public readonly record struct EnemyDestroyedEvent(Vec2 Position);

/// <summary>Published when the player drops a bomb.</summary>
public readonly record struct BombLaunchedEvent(Vec2 Position);

/// <summary>Published when a bomb goes off.</summary>
public readonly record struct BombExplodedEvent(Vec2 Position, float Radius);

/// <summary>Published when a shot, missile or blast is soaked up by the shield.</summary>
public readonly record struct ShieldHitEvent(float Remaining);

/// <summary>Published when the mother ship takes hold of the ship.</summary>
public readonly record struct ShipCapturedEvent();

/// <summary>Published when the mother ship takes the hostages off the ship. Total counts all delivered this attempt.</summary>
public readonly record struct HostagesDeliveredEvent(int Delivered, int Total);

/// <summary>Published when the mother ship puts the ship back out because hostages are still to be rescued.</summary>
public readonly record struct ShipReleasedEvent();

/// <summary>Published once when the mother ship has carried the ship away and the level is won.</summary>
public readonly record struct LevelCompleteEvent(int HostagesDelivered, float Seconds);
