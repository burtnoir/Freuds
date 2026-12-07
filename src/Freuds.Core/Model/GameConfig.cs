namespace Freuds.Core.Model;

/// <summary>
/// Tunable game constants. Distances are in pixels and times in seconds.
/// All values are placeholders to be adjusted by play testing, not figures from the old spec.
/// </summary>
public sealed class GameConfig
{
    /// <summary>Downward pull on the ship, roughly moon-like.</summary>
    public float Gravity { get; set; } = 120f;

    /// <summary>Acceleration from the main engine. Must exceed gravity or the ship cannot climb.</summary>
    public float ThrustAccel { get; set; } = 300f;

    /// <summary>Rotation speed in radians per second.</summary>
    /// <summary>Fastest the ship can turn, in radians per second.</summary>
    public float RotationSpeed { get; set; } = 3.0f;

    /// <summary>How quickly the turn rate builds while a rotate key is held, in radians per second squared.</summary>
    public float RotationAccel { get; set; } = 10f;

    /// <summary>How quickly the turn rate dies away once the keys are released. 0 means the ship keeps spinning.</summary>
    public float RotationBrake { get; set; } = 15f;

    /// <summary>Seconds for the engine to build from off to full thrust while the key is held. 0 means instant.</summary>
    public float ThrustRampUp { get; set; } = 0.25f;

    /// <summary>Seconds for the engine to die from full thrust to off after the key is released. 0 means instant.</summary>
    public float ThrustRampDown { get; set; } = 0.15f;

    public float MaxFuel { get; set; } = 100f;

    /// <summary>Fuel used per second of engine burn.</summary>
    public float FuelBurnRate { get; set; } = 8f;

    public float ShipRadius { get; set; } = 12f;

    public float BoltSpeed { get; set; } = 520f;
    public float BoltLifetime { get; set; } = 1.6f;
    public float BoltRadius { get; set; } = 2f;

    /// <summary>Game rule from the spec: at most this many energy bolts in flight.</summary>
    public int MaxBolts { get; set; } = 20;

    /// <summary>Minimum time between shots.</summary>
    public float FireInterval { get; set; } = 0.15f;

    /// <summary>Largest tilt, in radians, that still counts as vertical for landing.</summary>
    public float LandingMaxAngle { get; set; } = 0.12f;

    public float LandingMaxVerticalSpeed { get; set; } = 70f;
    public float LandingMaxHorizontalSpeed { get; set; } = 40f;

    /// <summary>How long, in seconds, the ship stays pinned to the top of the level before it can fall back.</summary>
    public float CeilingStickTime { get; set; } = 1f;

    /// <summary>The small upward speed the ship keeps while pinned to the top of the level.</summary>
    public float CeilingResidualSpeed { get; set; } = 8f;

    /// <summary>
    /// How far above the highest terrain point the ship's bottom must be for the mother ship to appear.
    /// </summary>
    public float MotherShipMargin { get; set; } = 64f;

    // --- Prisons, hostages and fuel dumps (milestone 4) ---

    public float PrisonRadius { get; set; } = 16f;

    /// <summary>Hostages in a prison whose map point gives no Captives value.</summary>
    public int DefaultCaptives { get; set; } = 3;

    public float HostageRadius { get; set; } = 4f;

    /// <summary>Running speed of a freed hostage, in pixels per second.</summary>
    public float HostageSpeed { get; set; } = 45f;

    /// <summary>Tallest step a hostage can climb while running.</summary>
    public float HostageClimb { get; set; } = 20f;

    /// <summary>Hostages only run towards the ship when it is within this distance.</summary>
    public float HostageSenseRange { get; set; } = 500f;

    /// <summary>A hostage boards when it is this close, sideways, to a landed ship.</summary>
    public float HostageBoardDistance { get; set; } = 6f;

    public float FuelDumpRadius { get; set; } = 16f;

    /// <summary>Fuel in a dump whose map point gives no Fuel value.</summary>
    public float DefaultDumpFuel { get; set; } = 200f;

    /// <summary>How far sideways a landed ship can be from a dump and still refuel.</summary>
    public float FuelDumpRange { get; set; } = 64f;

    /// <summary>Fuel moved from a dump to a landed ship per second.</summary>
    public float FuelTransferRate { get; set; } = 40f;

    // --- Stationary enemies (milestone 5). A map value of 0 for range, strength or aggression means "use the default". ---

    public int PrisonHitPoints { get; set; } = 1;
    public int FuelDumpHitPoints { get; set; } = 2;

    public float GunTurretRadius { get; set; } = 14f;
    public int GunTurretHitPoints { get; set; } = 3;
    public float GunTurretDefaultRange { get; set; } = 300f;

    /// <summary>Turret turn speed in radians per second.</summary>
    public float TurretTurnRate { get; set; } = 2f;

    /// <summary>Seconds between turret shots at aggression 1. Higher aggression shortens it.</summary>
    public float TurretBaseInterval { get; set; } = 2f;

    /// <summary>The turret fires once its aim is within this many radians of the ship.</summary>
    public float TurretAimTolerance { get; set; } = 0.1f;

    public float EnemyBoltSpeed { get; set; } = 240f;
    public float EnemyBoltLifetime { get; set; } = 3f;
    public float EnemyBoltRadius { get; set; } = 3f;

    public float LauncherRadius { get; set; } = 16f;
    public int LauncherHitPoints { get; set; } = 3;
    public float LauncherDefaultRange { get; set; } = 400f;

    /// <summary>Seconds between launches at aggression 1. A launcher only has one missile in flight at a time.</summary>
    public float LauncherBaseInterval { get; set; } = 4f;

    public float MissileSpeed { get; set; } = 150f;

    /// <summary>How fast a homing missile can turn, in radians per second.</summary>
    public float MissileTurnRate { get; set; } = 1.5f;

    public float MissileLifetime { get; set; } = 6f;
    public float MissileRadius { get; set; } = 4f;

    /// <summary>Graviton and repulsor body size.</summary>
    public float FieldUnitRadius { get; set; } = 14f;

    /// <summary>Gravitons and repulsors can be destroyed, like a turret.</summary>
    public int FieldUnitHitPoints { get; set; } = 3;

    /// <summary>Total travel of a gun turret, in radians, centred on its mounting angle. 180 degrees by default.</summary>
    public float TurretTravel { get; set; } = MathF.PI;

    /// <summary>Pull or push in pixels per second squared when the map gives no Strength.</summary>
    public float DefaultFieldStrength { get; set; } = 100f;

    public float DefaultFieldRange { get; set; } = 200f;

    /// <summary>Aggression when the map gives none.</summary>
    public float DefaultAggression { get; set; } = 1f;
}
