using Freuds.Core.Events;
using Freuds.Core.Levels;

namespace Freuds.Core.Model;

/// <summary>
/// The game model. It reacts to tick and input events and never talks to the view.
/// The view reads <see cref="Player"/> and <see cref="Bolts"/> each tick to rebuild its sprites.
/// </summary>
public sealed class World
{
    private readonly List<PlasmaBolt> _bolts = new();
    private readonly List<Prison> _prisons = new();
    private readonly List<FuelDump> _fuelDumps = new();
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
        _prisons.Clear();
        _fuelDumps.Clear();
        _hostages.Clear();

        foreach (var spawn in _spawns)
        {
            switch (spawn.Type)
            {
                case UnitType.Prison:
                {
                    int captives = (int)spawn.Setting("Captives");
                    if (captives <= 0)
                    {
                        captives = Config.DefaultCaptives;
                    }
                    var center = new Vec2(spawn.Position.X, spawn.Position.Y - Config.PrisonRadius);
                    _prisons.Add(new Prison(center, Config.PrisonRadius, captives));
                    break;
                }
                case UnitType.FuelDump:
                {
                    float fuel = spawn.Setting("Fuel");
                    if (fuel <= 0f)
                    {
                        fuel = Config.DefaultDumpFuel;
                    }
                    var center = new Vec2(spawn.Position.X, spawn.Position.Y - Config.FuelDumpRadius);
                    _fuelDumps.Add(new FuelDump(center, Config.FuelDumpRadius, fuel));
                    break;
                }
            }
        }
    }

    public void Update(float dt)
    {
        Player.Update(dt, this);

        foreach (var bolt in _bolts)
        {
            bolt.Update(dt, this);
        }

        HitPrisons();
        _bolts.RemoveAll(b => b.Expired);

        foreach (var dump in _fuelDumps)
        {
            dump.Update(dt, this);
        }

        foreach (var hostage in _hostages)
        {
            hostage.Update(dt, this);
        }
        BoardHostages();
    }

    private void HitPrisons()
    {
        for (int p = _prisons.Count - 1; p >= 0; p--)
        {
            var prison = _prisons[p];
            foreach (var bolt in _bolts)
            {
                if (bolt.Expired)
                {
                    continue;
                }

                float dx = Terrain.WrapDelta(prison.Position.X, bolt.Position.X);
                float dy = bolt.Position.Y - prison.Position.Y;
                float reach = prison.Radius + bolt.Radius;
                if (dx * dx + dy * dy > reach * reach)
                {
                    continue;
                }

                bolt.Expire();
                _prisons.RemoveAt(p);
                ReleaseHostages(prison);
                Events.Publish(new PrisonDestroyedEvent(prison.Position, prison.Captives));
                break;
            }
        }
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
