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

    // --- Mother ship, bombs and shield (milestone 6) ---

    public int BombsAtStart { get; set; } = 3;

    /// <summary>Most bombs the ship can carry.</summary>
    public int BombsMax { get; set; } = 5;

    /// <summary>Launch speed relative to the ship. Slower than a bolt, so gravity bends the path.</summary>
    public float BombSpeed { get; set; } = 140f;

    public float BombRadius { get; set; } = 3f;

    /// <summary>A bomb that hits nothing goes off after this many seconds.</summary>
    public float BombFuse { get; set; } = 4f;

    /// <summary>Shortest time between bombs.</summary>
    public float BombInterval { get; set; } = 0.4f;

    /// <summary>Blast reach from the bomb's centre. The spec says two ship radii.</summary>
    public float BombBlastRadius { get; set; } = 24f;

    /// <summary>How long the flash of a blast stays on screen.</summary>
    public float BlastDuration { get; set; } = 0.35f;

    public float ShieldCapacity { get; set; } = 100f;
    public float ShieldAtStart { get; set; } = 100f;

    /// <summary>Shield energy lost to one enemy bolt, one missile and one bomb blast.</summary>
    public float ShieldBoltDamage { get; set; } = 25f;
    public float ShieldMissileDamage { get; set; } = 40f;
    public float ShieldBlastDamage { get; set; } = 50f;

    /// <summary>Shield energy, and bombs, restored for each hostage delivered to the mother ship.</summary>
    public float ShieldPerHostage { get; set; } = 25f;

    /// <summary>Turn the mother ship off, for tests and levels that should not end by flying to the top.</summary>
    public bool MotherShipEnabled { get; set; } = true;

    public float MotherShipHalfWidth { get; set; } = 90f;
    public float MotherShipHalfHeight { get; set; } = 18f;

    /// <summary>How far above the trigger line the mother ship hovers.</summary>
    public float MotherShipHoverHeight { get; set; } = 140f;

    /// <summary>It slides in from this far above its hover height.</summary>
    public float MotherShipArriveDistance { get; set; } = 160f;

    public float MotherShipArriveSpeed { get; set; } = 240f;
    public float MotherShipTrackSpeed { get; set; } = 320f;

    /// <summary>How close sideways the ship must be before the mother ship grabs it.</summary>
    public float MotherShipCaptureWidth { get; set; } = 48f;

    public float MotherShipPullSpeed { get; set; } = 160f;

    /// <summary>Seconds the ship is held in the dock while it is unloaded and refuelled.</summary>
    public float MotherShipDockTime { get; set; } = 1.5f;

    /// <summary>Downward speed given to a ship put back out because hostages are still to be rescued.</summary>
    public float MotherShipReleaseSpeed { get; set; } = 50f;

    /// <summary>After a release, the mother ship will not grab again for at least this long unless the ship leaves the top first.</summary>
    public float MotherShipRearmTime { get; set; } = 4f;

    public float MotherShipDepartAccel { get; set; } = 400f;
    public float MotherShipDepartTime { get; set; } = 2.5f;

    // --- Flying enemies and volcanoes (milestone 7) ---

    public float FlyerRadius { get; set; } = 12f;

    /// <summary>Hit points of a flyer. Bombs destroy it outright.</summary>
    public int FlyerHitPoints { get; set; } = 2;

    /// <summary>How far away a flyer notices the ship, when the level does not say.</summary>
    public float FlyerDefaultRange { get; set; } = 500f;

    /// <summary>Flyer engine strength as a share of the player's, so a flyer is a little slower to turn the tide.</summary>
    public float FlyerThrustFactor { get; set; } = 0.8f;

    public float FlyerTurnRate { get; set; } = 3f;
    public float FlyerMaxSpeed { get; set; } = 170f;

    /// <summary>How hard the flyer corrects its velocity towards the one it wants, per second.</summary>
    public float FlyerGain { get; set; } = 2.5f;

    /// <summary>The engine fires only when the nose is within this many radians of where it needs to push.</summary>
    public float FlyerThrustTolerance { get; set; } = 0.5f;

    /// <summary>Terrain is felt this far around a flyer, and this far above the ground below it.</summary>
    public float FlyerAvoidDistance { get; set; } = 56f;
    public float FlyerClearance { get; set; } = 64f;
    public float FlyerAvoidAccel { get; set; } = 500f;

    /// <summary>Other enemies and structures are avoided inside their radius plus this margin.</summary>
    public float FlyerObjectMargin { get; set; } = 40f;

    /// <summary>Where a flyer likes to hover relative to the ship: this far to the side and this far above.</summary>
    public float FlyerTurretDistance { get; set; } = 240f;
    public float FlyerLauncherDistance { get; set; } = 380f;
    public float FlyerAttackHeight { get; set; } = 120f;

    /// <summary>A flyer within this distance of its hover spot, and in sight, is attacking.</summary>
    public float FlyerAttackSlack { get; set; } = 90f;

    /// <summary>After being hit a flyer breaks away for this long.</summary>
    public float FlyerEvadeTime { get; set; } = 1f;

    public float FlyerFireInterval { get; set; } = 1.8f;
    public float FlyerLauncherInterval { get; set; } = 5f;

    public float VolcanoRadius { get; set; } = 36f;
    public int VolcanoHitPoints { get; set; } = 6;
    public float VolcanoDefaultRange { get; set; } = 600f;

    /// <summary>Seconds between spawns of each kind. Aggression divides them.</summary>
    public float VolcanoTurretInterval { get; set; } = 15f;
    public float VolcanoLauncherInterval { get; set; } = 25f;
    public float VolcanoMissileInterval { get; set; } = 8f;

    /// <summary>Most flyers a volcano keeps alive at once, and most missiles it has in the air.</summary>
    public int VolcanoMaxFlyers { get; set; } = 3;
    public int VolcanoMaxMissiles { get; set; } = 2;

    /// <summary>A flyer from a volcano knows where the ship is from further away.</summary>
    public float VolcanoFlyerRange { get; set; } = 800f;

    /// <summary>Upward speed given to a flyer as it leaves the crater.</summary>
    public float VolcanoLaunchSpeed { get; set; } = 70f;
}
