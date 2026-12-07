using Freuds.Core.Events;
using Freuds.Core.Levels;

namespace Freuds.Core.Model;

/// <summary>
/// The game model. It reacts to tick and input events and never talks to the view.
/// The view reads the player and the model's collections of things each tick to rebuild its sprites.
/// </summary>
public sealed class World
{
    private readonly List<PlasmaBolt> _bolts = new();
    private readonly List<Structure> _structures = new();
    private readonly List<Prison> _prisons = new();
    private readonly List<FuelDump> _fuelDumps = new();
    private readonly List<GunTurret> _turrets = new();
    private readonly List<MissileLauncher> _launchers = new();
    private readonly List<FieldUnit> _fieldUnits = new();
    private readonly List<EnemyBolt> _enemyBolts = new();
    private readonly List<Missile> _missiles = new();
    private readonly List<Hostage> _hostages = new();
    private readonly List<UnitSpawn> _spawns = new();
    private readonly Vec2 _playerStart;

    public Terrain Terrain { get; }
    public GameConfig Config { get; }
    public EventManager Events { get; }
    public Ship Player { get; }
    public IReadOnlyList<PlasmaBolt> Bolts => _bolts;
    public IReadOnlyList<Prison> Prisons => _prisons;
    public IReadOnlyList<FuelDump> FuelDumps => _fuelDumps;
    public IReadOnlyList<GunTurret> GunTurrets => _turrets;
    public IReadOnlyList<MissileLauncher> Launchers => _launchers;

    /// <summary>Gravitons and repulsors.</summary>
    public IReadOnlyList<FieldUnit> FieldUnits => _fieldUnits;

    public IReadOnlyList<EnemyBolt> EnemyBolts => _enemyBolts;
    public IReadOnlyList<Missile> Missiles => _missiles;
    public IReadOnlyList<Hostage> Hostages => _hostages;

    /// <summary>The most recent controls published by the input controller.</summary>
    public PlayerInputEvent Input { get; private set; }

    public World(Terrain terrain, GameConfig config, EventManager events, Vec2 playerStart)
    {
        Terrain = terrain;
        Config = config;
        Events = events;
        _playerStart = playerStart;
        Player = new Ship(playerStart, config);

        events.Subscribe<PlayerInputEvent>(e => Input = e);
        events.Subscribe<TickEvent>(e => Update(e.Dt));
    }

    /// <summary>
    /// True once the ship's bottom is well above the highest terrain point. This is where the mother ship
    /// will appear and vertical scrolling stops.
    /// </summary>
    public bool AtMotherShipHeight =>
        Player.Position.Y + Player.Radius < Terrain.HighestTerrainY - Config.MotherShipMargin;

    /// <summary>
    /// Places the level's prisons and fuel dumps. A spawn point marks the base of a unit on the ground, so
    /// the unit's centre is one radius above it. Other unit types are ignored until they are built.
    /// </summary>
    public void LoadUnits(IEnumerable<UnitSpawn> spawns)
    {
        _spawns.Clear();
        _spawns.AddRange(spawns);
        CreateUnits();
    }

    private void CreateUnits()
    {
        _structures.Clear();
        _prisons.Clear();
        _fuelDumps.Clear();
        _turrets.Clear();
        _launchers.Clear();
        _fieldUnits.Clear();
        _enemyBolts.Clear();
        _missiles.Clear();
        _hostages.Clear();

        foreach (var spawn in _spawns)
        {
            // Every spawn point is the base of its unit, so the unit's centre is one radius above it.
            switch (spawn.Type)
            {
                case UnitType.Prison:
                {
                    int captives = (int)spawn.Setting("Captives");
                    if (captives <= 0)
                    {
                        captives = Config.DefaultCaptives;
                    }
                    var prison = new Prison(Centre(spawn, Config.PrisonRadius), Config.PrisonRadius, captives) { HitPoints = Config.PrisonHitPoints };
                    _prisons.Add(prison);
                    _structures.Add(prison);
                    break;
                }
                case UnitType.FuelDump:
                {
                    float fuel = spawn.Setting("Fuel");
                    if (fuel <= 0f)
                    {
                        fuel = Config.DefaultDumpFuel;
                    }
                    var dump = new FuelDump(Centre(spawn, Config.FuelDumpRadius), Config.FuelDumpRadius, fuel) { HitPoints = Config.FuelDumpHitPoints };
                    _fuelDumps.Add(dump);
                    _structures.Add(dump);
                    break;
                }
                case UnitType.GunTurret:
                {
                    // The Angle setting is in degrees clockwise from up. The turret stands on the point, facing that way.
                    float mount = spawn.Setting("Angle") * MathF.PI / 180f;
                    var centre = spawn.Position + Vec2.FromAngle(mount) * Config.GunTurretRadius;
                    var turret = new GunTurret(centre, Config.GunTurretRadius,
                        OrDefault(spawn.Setting("TriggerRange"), Config.GunTurretDefaultRange),
                        OrDefault(spawn.Setting("Aggression"), Config.DefaultAggression), mount) { HitPoints = Config.GunTurretHitPoints };
                    _turrets.Add(turret);
                    _structures.Add(turret);
                    break;
                }
                case UnitType.Launcher:
                {
                    var launcher = new MissileLauncher(Centre(spawn, Config.LauncherRadius), Config.LauncherRadius,
                        OrDefault(spawn.Setting("TriggerRange"), Config.LauncherDefaultRange),
                        OrDefault(spawn.Setting("Aggression"), Config.DefaultAggression)) { HitPoints = Config.LauncherHitPoints };
                    _launchers.Add(launcher);
                    _structures.Add(launcher);
                    break;
                }
                case UnitType.Graviton:
                case UnitType.Repulsor:
                {
                    var field = new FieldUnit(Centre(spawn, Config.FieldUnitRadius), Config.FieldUnitRadius,
                        spawn.Type == UnitType.Repulsor,
                        OrDefault(spawn.Setting("Strength"), Config.DefaultFieldStrength),
                        OrDefault(spawn.Setting("TriggerRange"), Config.DefaultFieldRange)) { HitPoints = Config.FieldUnitHitPoints };
                    _fieldUnits.Add(field);
                    _structures.Add(field);
                    break;
                }
            }
        }
    }

    private static Vec2 Centre(UnitSpawn spawn, float radius) => new(spawn.Position.X, spawn.Position.Y - radius);

    private static float OrDefault(float value, float fallback) => value > 0f ? value : fallback;

    /// <summary>True if no solid terrain lies on the straight line between the two points.</summary>
    public bool HasLineOfSight(Vec2 from, Vec2 to)
    {
        float dx = Terrain.WrapDelta(from.X, to.X);
        float dy = to.Y - from.Y;
        float length = MathF.Sqrt(dx * dx + dy * dy);
        int steps = Math.Max(1, (int)(length / 8f));
        for (int i = 1; i < steps; i++)
        {
            float t = (float)i / steps;
            if (Terrain.IsSolidAt(Terrain.WrapX(from.X + dx * t), from.Y + dy * t))
            {
                return false;
            }
        }
        return true;
    }

    public void FireEnemyBolt(Vec2 position, Vec2 velocity)
    {
        _enemyBolts.Add(new EnemyBolt(new Vec2(Terrain.WrapX(position.X), position.Y), velocity, Config.EnemyBoltRadius));
        Events.Publish(new TurretFiredEvent(position));
    }

    public Missile LaunchMissile(Vec2 position, float angle)
    {
        var missile = new Missile(new Vec2(Terrain.WrapX(position.X), position.Y), angle, Config.MissileRadius);
        _missiles.Add(missile);
        Events.Publish(new MissileLaunchedEvent(position));
        return missile;
    }

    public void Update(float dt)
    {
        Player.Update(dt, this);

        foreach (var bolt in _bolts)
        {
            bolt.Update(dt, this);
        }

        foreach (var structure in _structures)
        {
            structure.Update(dt, this);
        }

        foreach (var shot in _enemyBolts)
        {
            shot.Update(dt, this);
        }
        foreach (var missile in _missiles)
        {
            missile.Update(dt, this);
        }

        HitEnemies();
        HitPlayer();

        _bolts.RemoveAll(b => b.Expired);
        _enemyBolts.RemoveAll(b => b.Expired);
        _missiles.RemoveAll(m => m.Expired);
        RemoveDestroyed();

        foreach (var hostage in _hostages)
        {
            hostage.Update(dt, this);
        }
        BoardHostages();
    }

    /// <summary>The player's bolts stop at any structure, damage it, and can shoot down missiles.</summary>
    private void HitEnemies()
    {
        foreach (var bolt in _bolts)
        {
            if (bolt.Expired)
            {
                continue;
            }

            foreach (var structure in _structures)
            {
                if (structure.Destroyed || !Touching(bolt.Position, bolt.Radius, structure.Position, structure.Radius))
                {
                    continue;
                }

                bolt.Expire();
                structure.Damage(1);
                if (structure.Destroyed)
                {
                    OnStructureDestroyed(structure);
                }
                break;
            }

            if (bolt.Expired)
            {
                continue;
            }

            foreach (var missile in _missiles)
            {
                if (!missile.Expired && Touching(bolt.Position, bolt.Radius, missile.Position, missile.Radius))
                {
                    bolt.Expire();
                    missile.Hit();
                    Events.Publish(new EnemyDestroyedEvent(missile.Position));
                    break;
                }
            }
        }
    }

    private void OnStructureDestroyed(Structure structure)
    {
        if (structure is Prison prison)
        {
            ReleaseHostages(prison);
            Events.Publish(new PrisonDestroyedEvent(prison.Position, prison.Captives));
        }
        Events.Publish(new EnemyDestroyedEvent(structure.Position));
    }

    /// <summary>Enemy shots, missiles and solid structures destroy the ship on contact.</summary>
    private void HitPlayer()
    {
        if (Player.State == ShipState.Crashed)
        {
            return;
        }

        foreach (var shot in _enemyBolts)
        {
            if (!shot.Expired && Touching(shot.Position, shot.Radius, Player.Position, Player.Radius))
            {
                shot.Expire();
                Player.Destroy(this);
                return;
            }
        }

        foreach (var missile in _missiles)
        {
            if (!missile.Expired && Touching(missile.Position, missile.Radius, Player.Position, Player.Radius))
            {
                missile.Expire();
                Player.Destroy(this);
                return;
            }
        }

        foreach (var structure in _structures)
        {
            if (!structure.Destroyed && Touching(structure.Position, structure.Radius, Player.Position, Player.Radius))
            {
                Player.Destroy(this);
                return;
            }
        }
    }

    private bool Touching(Vec2 a, float ra, Vec2 b, float rb)
    {
        float dx = Terrain.WrapDelta(a.X, b.X);
        float dy = b.Y - a.Y;
        float reach = ra + rb;
        return dx * dx + dy * dy <= reach * reach;
    }

    private void RemoveDestroyed()
    {
        _structures.RemoveAll(s => s.Destroyed);
        _prisons.RemoveAll(s => s.Destroyed);
        _fuelDumps.RemoveAll(s => s.Destroyed);
        _turrets.RemoveAll(s => s.Destroyed);
        _launchers.RemoveAll(s => s.Destroyed);
        _fieldUnits.RemoveAll(s => s.Destroyed);
    }

    private void ReleaseHostages(Prison prison)
    {
        float baseY = prison.Position.Y + prison.Radius;
        for (int i = 0; i < prison.Captives; i++)
        {
            float offset = (i - (prison.Captives - 1) / 2f) * Config.HostageRadius * 2.5f;
            var center = new Vec2(Terrain.WrapX(prison.Position.X + offset), baseY - Config.HostageRadius);
            _hostages.Add(new Hostage(center, Config.HostageRadius));
        }
    }

    /// <summary>A landed ship takes on every hostage that has run underneath it.</summary>
    private void BoardHostages()
    {
        if (Player.State != ShipState.Landed)
        {
            return;
        }

        for (int i = _hostages.Count - 1; i >= 0; i--)
        {
            var hostage = _hostages[i];
            float dx = Terrain.WrapDelta(Player.Position.X, hostage.Position.X);
            float dy = hostage.Position.Y - Player.Position.Y;
            if (MathF.Abs(dx) <= Config.HostageBoardDistance && MathF.Abs(dy) <= Player.Radius + hostage.Radius + 6f)
            {
                _hostages.RemoveAt(i);
                Player.TakeOnHostage();
                Events.Publish(new HostageBoardedEvent(Player.Hostages));
            }
        }
    }

    /// <summary>
    /// Fires one bolt from the ship's nose if fewer than the maximum are in flight. The bolt launches in the
    /// direction the ship points, and its velocity is the ship's velocity plus the launch velocity.
    /// </summary>
    public bool TryFireBolt(Ship ship)
    {
        if (_bolts.Count >= Config.MaxBolts)
        {
            return false;
        }

        var dir = Vec2.FromAngle(ship.Angle);
        var start = ship.Position + dir * (ship.Radius + Config.BoltRadius + 2f);
        var velocity = ship.Velocity + dir * Config.BoltSpeed;
        _bolts.Add(new PlasmaBolt(new Vec2(Terrain.WrapX(start.X), start.Y), velocity, Config.BoltRadius)
        {
            Angle = ship.Angle,
        });
        return true;
    }

    public void Restart()
    {
        _bolts.Clear();
        CreateUnits();
        Player.ResetTo(_playerStart, Config);
    }
}
