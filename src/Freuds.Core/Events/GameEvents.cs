namespace Freuds.Core.Events;

/// <summary>Published once per fixed update by the game loop. The model and the view both react to it.</summary>
public readonly record struct TickEvent(float Dt);

/// <summary>The player's current controls, published every frame by the input controller.</summary>
public readonly record struct PlayerInputEvent(bool RotateLeft, bool RotateRight, bool Thrust, bool Fire);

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
