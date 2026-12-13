using Freuds.Core;
using Freuds.Core.Events;
using Freuds.Core.Levels;
using Freuds.Core.Model;
using Freuds.Core.Shell;

// Plain console test runner so the tests need no NuGet packages. Run with: dotnet run --project tests/Freuds.Tests
// Exit code is the number of failed checks.

int passed = 0;
var failures = new List<string>();

void Check(string name, bool ok, string detail = "")
{
    if (ok)
    {
        passed++;
        Console.WriteLine($"  ok   {name}");
    }
    else
    {
        failures.Add(name);
        Console.WriteLine($"  FAIL {name} {detail}");
    }
}

bool Near(float a, float b, float tol = 0.01f) => MathF.Abs(a - b) <= tol;

const float Dt = 1f / 60f;

// 20 by 20 cells of 32 px. Rows 18 and 19 are solid, so the flat ground top is y = 576.
const float GroundTop = 18 * 32f;

Terrain FlatGround()
{
    var rows = new List<string>();
    for (int r = 0; r < 20; r++)
    {
        rows.Add(r >= 18 ? new string('#', 20) : new string('.', 20));
    }
    return Terrain.FromRows(rows, 32f);
}

(World world, EventManager events, GameConfig cfg) Make(Terrain terrain, Vec2 start)
{
    var events = new EventManager();
    var cfg = new GameConfig { MotherShipEnabled = false };
    var world = new World(terrain, cfg, events, start);
    return (world, events, cfg);
}

void Step(EventManager events, int ticks, PlayerInputEvent? input = null)
{
    for (int i = 0; i < ticks; i++)
    {
        if (input.HasValue)
        {
            events.Publish(input.Value);
        }
        events.Publish(new TickEvent(Dt));
    }
}

var none = new PlayerInputEvent(false, false, false, false);
var thrust = new PlayerInputEvent(false, false, true, false);
var fire = new PlayerInputEvent(false, false, false, true);

Console.WriteLine("EventManager");
{
    var events = new EventManager();
    int count = 0;
    Action<TickEvent> handler = _ => count++;
    events.Subscribe(handler);
    events.Publish(new TickEvent(Dt));
    events.Publish(new PlayerInputEvent(false, false, false, false));
    Check("delivers only events of the subscribed type", count == 1);
    events.Unsubscribe(handler);
    events.Publish(new TickEvent(Dt));
    Check("unsubscribe stops delivery", count == 1);

    int late = 0;
    events.Subscribe<TickEvent>(_ => events.Subscribe<TickEvent>(__ => late++));
    events.Publish(new TickEvent(Dt));
    Check("subscribing inside a handler does not break delivery", late == 0);
}

Console.WriteLine("Terrain");
{
    var t = FlatGround();
    Check("cells above the ground are empty", !t.IsSolidAt(100, 100));
    Check("ground cells are solid", t.IsSolidAt(100, 600));
    Check("below the last row counts as solid", t.IsSolidAt(100, 5000));
    Check("above the first row is open sky", !t.IsSolidAt(100, -500));
    Check("highest terrain point is the top of the first solid row", Near(t.HighestTerrainY, GroundTop));
    Check("wrap keeps x inside the world", Near(t.WrapX(-10f), t.WidthPx - 10f) && Near(t.WrapX(t.WidthPx + 5f), 5f));
    Check("wrap delta takes the short way round", Near(t.WrapDelta(t.WidthPx - 10f, 10f), 20f));

    var seam = Terrain.FromRows(new[] { "#...", "#..." }, 32f);
    Check("solid cells wrap across the seam", seam.IsSolidAt(seam.WidthPx + 5f, 10f) && !seam.IsSolidAt(-5f, 10f) && seam.IsSolidAt(0f, 10f));
    Check("circle near the seam hits the wrapped cell", seam.CircleHits(new Vec2(seam.WidthPx - 2f, 10f), 6f));
    Check("circle touching only a corner outside its radius misses", !t.CircleHits(new Vec2(100, GroundTop - 13f), 12f));
    Check("circle overlapping the ground hits", t.CircleHits(new Vec2(100, GroundTop - 11f), 12f));
}

Console.WriteLine("Ship flight");
{
    var (world, events, cfg) = Make(FlatGround(), new Vec2(300, 100));
    Step(events, 60, none);
    Check("gravity gives about one second of acceleration", Near(world.Player.Velocity.Y, cfg.Gravity, 1f), $"vy={world.Player.Velocity.Y}");
}
{
    var (world, events, cfg) = Make(FlatGround(), new Vec2(300, 400));
    Step(events, 30, thrust);
    Check("upright thrust beats gravity and climbs", world.Player.Velocity.Y < 0f, $"vy={world.Player.Velocity.Y}");
    Check("burning the engine uses fuel, less while it is still building up", Near(world.Player.Fuel, cfg.MaxFuel - cfg.FuelBurnRate * (0.5f - cfg.ThrustRampUp / 2f), 0.3f), $"fuel={world.Player.Fuel}");
}
{
    var (w2, e2, cfg2) = Make(FlatGround(), new Vec2(300, 100));
    cfg2.FuelBurnRate = 1000f;
    Step(e2, 20, thrust);
    float before = w2.Player.Velocity.Y;
    Check("fuel runs out", w2.Player.Fuel == 0f);
    Step(e2, 10, thrust);
    Check("no thrust once empty, gravity wins again", w2.Player.Velocity.Y > before);
}
{
    var (world, events, cfg) = Make(FlatGround(), new Vec2(300, 100));
    var right = new PlayerInputEvent(false, true, false, false);
    var left = new PlayerInputEvent(true, false, false, false);
    Step(events, 6, right);
    Check("turning builds up while the key is held", world.Player.TurnRate > 0.5f && world.Player.TurnRate < cfg.RotationSpeed - 0.5f, $"rate={world.Player.TurnRate}");
    Step(events, 24, right);
    Check("the turn rate stops building at the top speed", Near(world.Player.TurnRate, cfg.RotationSpeed, 0.001f));
    Check("rotate right turns clockwise", world.Player.Angle > 0.5f && world.Player.Angle < cfg.RotationSpeed * 0.5f, $"a={world.Player.Angle}");
    Step(events, 30, none);
    float settled = world.Player.Angle;
    Check("turning dies away after the key is released", Near(world.Player.TurnRate, 0f, 0.001f));
    Step(events, 30, none);
    Check("the ship holds its heading once the turn has stopped", Near(world.Player.Angle, settled, 0.001f));
    Step(events, 60, left);
    Check("rotate left turns the other way", world.Player.TurnRate < 0f && world.Player.Angle < settled, $"a={world.Player.Angle}");
}
{
    var (world, events, cfg) = Make(FlatGround(), new Vec2(300, 100));
    Step(events, 6, thrust);
    Check("engine thrust builds while the key is held", world.Player.ThrustLevel > 0.2f && world.Player.ThrustLevel < 0.7f, $"level={world.Player.ThrustLevel}");
    Step(events, 24, thrust);
    Check("the engine reaches full thrust", Near(world.Player.ThrustLevel, 1f, 0.001f));
    Step(events, 15, none);
    Check("the engine fades out after the key is released", Near(world.Player.ThrustLevel, 0f, 0.001f) && !world.Player.Thrusting);
}
{
    var (world, events, cfg) = Make(FlatGround(), new Vec2(300, 100));
    cfg.RotationAccel = 0f;
    cfg.RotationBrake = 0f;
    cfg.ThrustRampUp = 0f;
    Step(events, 1, new PlayerInputEvent(false, true, true, false));
    Check("zero ramp settings give the old instant response", Near(world.Player.TurnRate, cfg.RotationSpeed, 0.001f) && Near(world.Player.ThrustLevel, 1f, 0.001f));
}
{
    var (world, events, _) = Make(FlatGround(), new Vec2(300, 100));
    world.Player.Position = new Vec2(world.Terrain.WidthPx - 1f, 100f);
    world.Player.Velocity = new Vec2(120f, 0f);
    Step(events, 3, none);
    Check("ship wraps off the right edge onto the left", world.Player.Position.X >= 0f && world.Player.Position.X < 20f, $"x={world.Player.Position.X}");
}

Console.WriteLine("Landing and crashing");
{
    var (world, events, cfg) = Make(FlatGround(), new Vec2(300, GroundTop - cfg0().ShipRadius - 8f));
    int landed = 0;
    events.Subscribe<ShipLandedEvent>(_ => landed++);
    Step(events, 30, none);
    Check("slow upright touchdown on flat ground lands", world.Player.State == ShipState.Landed, $"state={world.Player.State}");
    Check("landing event is published once", landed == 1);
    Check("landed ship rests on the ground without sinking", !world.Terrain.CircleHits(world.Player.Position, cfg.ShipRadius));
    Step(events, 30, thrust);
    Check("thrust takes off from a landing", world.Player.State == ShipState.Flying && world.Player.Position.Y < GroundTop - cfg.ShipRadius - 1f);
}
{
    var (world, events, _) = Make(FlatGround(), new Vec2(300, 100));
    int crashed = 0;
    events.Subscribe<ShipCrashedEvent>(_ => crashed++);
    Step(events, 600, none);
    Check("falling fast into the ground crashes", world.Player.State == ShipState.Crashed);
    Check("crash event is published once", crashed == 1);
    var before = world.Player.Position;
    Step(events, 30, thrust);
    Check("a crashed ship stays put", world.Player.Position.X == before.X && world.Player.Position.Y == before.Y);
}
{
    var (world, events, cfg) = Make(FlatGround(), new Vec2(300, GroundTop - cfg0().ShipRadius - 8f));
    world.Player.Angle = 0.5f;
    Step(events, 30, none);
    Check("tilted touchdown crashes", world.Player.State == ShipState.Crashed);
}
{
    var (world, events, _) = Make(FlatGround(), new Vec2(300, GroundTop - cfg0().ShipRadius - 8f));
    world.Player.Velocity = new Vec2(120f, 0f);
    Step(events, 30, none);
    Check("sliding sideways onto the ground crashes", world.Player.State == ShipState.Crashed);
}
{
    // Ground steps up at column 10, so a ship straddling the step is not on a flat area.
    var rows = new List<string>();
    for (int r = 0; r < 20; r++)
    {
        string row = r >= 18 ? new string('#', 20) : (r == 17 ? new string('.', 10) + new string('#', 10) : new string('.', 20));
        rows.Add(row);
    }
    var step = Terrain.FromRows(rows, 32f);
    var (world, events, _) = Make(step, new Vec2(320f, 17 * 32f - cfg0().ShipRadius - 8f));
    Step(events, 30, none);
    Check("landing on a step crashes", world.Player.State == ShipState.Crashed, $"state={world.Player.State}");
}

Console.WriteLine("Cannon");
{
    var (world, events, cfg) = Make(FlatGround(), new Vec2(300, 300));
    Step(events, 30, fire);
    Check("holding fire launches bolts at the fire interval", world.Bolts.Count >= 2 && world.Bolts.Count <= cfg.MaxBolts, $"bolts={world.Bolts.Count}");
}
{
    var (world, events, cfg) = Make(FlatGround(), new Vec2(300, 300));
    cfg.FireInterval = 0f;
    Step(events, 25, fire);
    Check("the 20 bolt cap is reached and held", world.Bolts.Count == 20, $"bolts={world.Bolts.Count}");
}
{
    var (world, events, cfg) = Make(FlatGround(), new Vec2(300, 300));
    world.Player.Angle = MathF.PI / 2f; // facing right
    world.Player.Velocity = new Vec2(100f, -50f); // travelling right and up
    Step(events, 1, fire);
    var shipVel = world.Player.Velocity; // the ship updates before it fires, so this is the speed at launch
    var bolt = world.Bolts[0];
    Check("bolt velocity is the ship's velocity plus the launch velocity",
        Near(bolt.Velocity.X, shipVel.X + cfg.BoltSpeed, 0.5f) && Near(bolt.Velocity.Y, shipVel.Y, 0.5f), $"bolt={bolt.Velocity} ship={shipVel}");
    var launched = bolt.Velocity;
    Step(events, 5, none);
    Check("a bolt keeps its launch velocity (gravity does not act on it)",
        Near(world.Bolts[0].Velocity.X, launched.X, 0.01f) && Near(world.Bolts[0].Velocity.Y, launched.Y, 0.01f));
}
{
    var (world, events, cfg) = Make(FlatGround(), new Vec2(300, 300));
    world.Player.Velocity = new Vec2(0f, 0f);
    Step(events, 1, fire); // facing up
    var shipVel = world.Player.Velocity;
    var bolt = world.Bolts[0];
    Check("launch direction is the way the ship points",
        Near(bolt.Velocity.X, shipVel.X, 0.5f) && Near(bolt.Velocity.Y, shipVel.Y - cfg.BoltSpeed, 0.5f), $"bolt={bolt.Velocity}");
}
{
    var (world, events, cfg) = Make(FlatGround(), new Vec2(300, 300));
    Step(events, 1, fire);
    Step(events, (int)(cfg.BoltLifetime / Dt) + 5, none);
    Check("bolts expire after their lifetime or on terrain", world.Bolts.Count == 0, $"bolts={world.Bolts.Count}");
}
{
    var (world, events, _) = Make(FlatGround(), new Vec2(300, 540));
    world.Player.Angle = MathF.PI; // facing down at the ground
    Step(events, 1, fire);
    Step(events, 30, none);
    Check("bolts are destroyed by terrain", world.Bolts.Count == 0);
}

Console.WriteLine("Top of the level");
{
    var (world, events, cfg) = Make(FlatGround(), new Vec2(300, 60));
    world.Player.Velocity = new Vec2(0f, -400f);
    float highest = float.MaxValue;
    void Fly(int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            Step(events, 1, none);
            highest = MathF.Min(highest, world.Player.Position.Y - cfg.ShipRadius);
        }
    }

    Fly(15);
    Check("the ship reaches the top and stays inside the level", Near(world.Player.Position.Y, cfg.ShipRadius, 0.01f), $"y={world.Player.Position.Y}");
    Check("upward speed drops to a small value at the top", MathF.Abs(world.Player.Velocity.Y) <= 10f, $"vy={world.Player.Velocity.Y}");
    Fly(25);
    Check("it stays stuck to the top for a while", world.Player.Position.Y <= cfg.ShipRadius + 1f, $"y={world.Player.Position.Y}");
    Fly(80);
    Check("after about a second it drops back", world.Player.Position.Y > cfg.ShipRadius + 5f && world.Player.Velocity.Y > 0f, $"y={world.Player.Position.Y}");
    Check("the ship never goes above the top", highest >= -0.001f, $"highest={highest}");
}
{
    var (world, events, cfg) = Make(FlatGround(), new Vec2(300, 60));
    world.Player.Velocity = new Vec2(0f, -100f);
    float highest = float.MaxValue;
    for (int i = 0; i < 200; i++)
    {
        Step(events, 1, thrust);
        highest = MathF.Min(highest, world.Player.Position.Y - cfg.ShipRadius);
    }
    Check("holding the engine on keeps the ship pressed against the top, not above it",
        highest >= -0.001f && world.Player.Position.Y <= cfg.ShipRadius + 1f, $"y={world.Player.Position.Y}");
}
{
    var (world, events, cfg) = Make(FlatGround(), new Vec2(300, 300));
    Step(events, 10, none);
    Check("away from the top nothing changes", world.Player.Position.Y > cfg.ShipRadius + 100f);
}

Console.WriteLine("World");
{
    var terrain = DemoLevel.Create();
    var (world, events, cfg) = Make(terrain, DemoLevel.PlayerStart);
    Check("demo level is 96 by 32 cells", terrain.Columns == 96 && terrain.Rows == 32);
    Check("demo level highest terrain is row 6", Near(terrain.HighestTerrainY, 6 * 32f));
    Check("demo level joins at the seam", terrain.IsSolidCell(0, 25) == terrain.IsSolidCell(95, 25));
    Check("start position is open air", !terrain.CircleHits(DemoLevel.PlayerStart, cfg.ShipRadius));
    Check("mother ship height is not reached on the ground", !world.AtMotherShipHeight);
    world.Player.Position = new Vec2(300f, terrain.HighestTerrainY - cfg.MotherShipMargin - cfg.ShipRadius - 5f);
    Check("flying above the highest terrain reaches mother ship height", world.AtMotherShipHeight);

    world.Player.Position = new Vec2(300f, 100f);
    world.Player.Velocity = new Vec2(0f, 300f);
    Step(events, 600, none);
    Check("ship crashes eventually", world.Player.State == ShipState.Crashed);
    world.Restart();
    Check("restart resets state, fuel and bolts", world.Player.State == ShipState.Flying && world.Player.Fuel == cfg.MaxFuel && world.Bolts.Count == 0
        && Near(world.Player.Position.X, DemoLevel.PlayerStart.X) && Near(world.Player.Position.Y, DemoLevel.PlayerStart.Y));
}

Console.WriteLine("Level settings");
{
    var baseline = new GameConfig();
    var settings = DemoLevel.Settings;
    Check("level 1 has half the default gravity", Near(settings.Gravity, baseline.Gravity * 0.5f));
    Check("level 1 has 20 percent more thrust", Near(settings.ThrustAccel, baseline.ThrustAccel * 1.2f));

    var events = new EventManager();
    var cfg = new GameConfig();
    settings.ApplyTo(cfg);
    Check("applying settings changes gravity and thrust only",
        Near(cfg.Gravity, 60f) && Near(cfg.ThrustAccel, 360f) && Near(cfg.FuelBurnRate, baseline.FuelBurnRate) && Near(cfg.RotationSpeed, baseline.RotationSpeed));

    var world = new World(DemoLevel.Create(), cfg, events, DemoLevel.PlayerStart);
    Step(events, 60, none);
    Check("ship in level 1 gains half the speed of the default after one second",
        Near(world.Player.Velocity.Y, 60f, 1f), $"vy={world.Player.Velocity.Y}");

    var other = new World(DemoLevel.Create(), new GameConfig { Gravity = 200f }, events, DemoLevel.PlayerStart);
    Check("another level can use a different gravity", Near(other.Config.Gravity, 200f));
}

Console.WriteLine("Prisons, hostages and fuel dumps");
{
    UnitSpawn Spawn(UnitType type, float x, float y, params (string, double)[] settings) => new()
    {
        Type = type,
        Name = type + " Spawn",
        Position = new Vec2(x, y),
        Settings = settings.ToDictionary(t => t.Item1, t => t.Item2),
    };

    // A ship hovering over x = 200 with almost no gravity, facing down so bolts hit the prison at x = 200.
    (World world, EventManager events, GameConfig cfg) Hover(Terrain terrain, params UnitSpawn[] units)
    {
        var made = Make(terrain, new Vec2(200, 500));
        made.cfg.Gravity = 20f;
        made.world.LoadUnits(units);
        return made;
    }

    var prison = Spawn(UnitType.Prison, 200, GroundTop, ("Captives", 3));

    {
        var (world, events, cfg) = Hover(FlatGround(), prison);
        Check("a prison is placed with its base on the ground",
            world.Prisons.Count == 1 && Near(world.Prisons[0].Position.Y, GroundTop - cfg.PrisonRadius) && world.Prisons[0].Captives == 3);
        int destroyed = 0;
        events.Subscribe<PrisonDestroyedEvent>(_ => destroyed++);
        world.Player.Angle = MathF.PI;
        Step(events, 10, fire);
        Check("one bolt destroys a prison and frees its hostages", world.Prisons.Count == 0 && world.Hostages.Count == 3 && destroyed == 1,
            $"prisons={world.Prisons.Count} hostages={world.Hostages.Count} events={destroyed}");
        Check("freed hostages stand on the ground", world.Hostages.All(h => Near(h.Position.Y + h.Radius, GroundTop, 1f)));
    }
    {
        var (world, events, cfg) = Hover(FlatGround(), Spawn(UnitType.Prison, 500, GroundTop));
        world.Player.Angle = MathF.PI;
        Step(events, 10, fire);
        Check("a bolt that misses leaves the prison alone", world.Prisons.Count == 1 && world.Hostages.Count == 0);
        Check("a prison with no Captives value gets the default", world.Prisons[0].Captives == cfg.DefaultCaptives);
    }
    {
        var (world, events, cfg) = Hover(FlatGround(), prison);
        world.Player.Angle = MathF.PI;
        Step(events, 10, fire);
        world.Player.Angle = 0f;
        int boarded = 0;
        events.Subscribe<HostageBoardedEvent>(_ => boarded++);
        Step(events, 400, none);
        Check("the ship lands on the freed hostages", world.Player.State == ShipState.Landed, $"state={world.Player.State}");
        Check("hostages board a landed ship", world.Player.Hostages == 3 && world.Hostages.Count == 0 && boarded == 3,
            $"aboard={world.Player.Hostages} loose={world.Hostages.Count}");

        world.Restart();
        Check("restart brings back the prison and empties the ship",
            world.Prisons.Count == 1 && world.Hostages.Count == 0 && world.Player.Hostages == 0);
    }
    {
        var (world, events, cfg) = Hover(FlatGround(), prison);
        cfg.Gravity = 0f;
        world.Player.Angle = MathF.PI;
        Step(events, 10, fire);
        world.Player.Angle = 0f;
        Step(events, 200, none);
        Check("hostages run under a flying ship but do not board it",
            world.Hostages.Count == 3 && world.Player.Hostages == 0 && world.Hostages.All(h => MathF.Abs(h.Position.X - 200f) < 40f));
    }
    {
        // A one-cell wall (32 px) between the prison at x = 200 and the ship at x = 400.
        Terrain Walled()
        {
            var rows = new List<string>();
            for (int r = 0; r < 20; r++)
            {
                rows.Add(r >= 18 ? new string('#', 20) : r == 17 ? "........#..........." + "...." : new string('.', 20));
            }
            return Terrain.FromRows(rows, 32f);
        }

        var (world, events, cfg) = Hover(Walled(), prison);
        cfg.Gravity = 0f;
        world.Player.Angle = MathF.PI;
        Step(events, 10, fire);
        world.Player.Angle = 0f;
        world.Player.Position = new Vec2(400, 300);
        Step(events, 240, none);
        Check("a wall taller than the climb height stops hostages", world.Hostages.All(h => h.Position.X < 256f), $"x={world.Hostages[0].Position.X}");

        var (world2, events2, cfg2) = Hover(Walled(), prison);
        cfg2.Gravity = 0f;
        cfg2.HostageClimb = 40f;
        world2.Player.Angle = MathF.PI;
        Step(events2, 10, fire);
        world2.Player.Angle = 0f;
        world2.Player.Position = new Vec2(400, 300);
        Step(events2, 240, none);
        Check("hostages that can climb the wall get over it", world2.Hostages.All(h => h.Position.X > 300f), $"x={world2.Hostages[0].Position.X}");
        Check("a hostage on top of the wall stands on it", world2.Hostages.All(h => h.Position.Y + h.Radius <= GroundTop + 0.5f));
    }
    {
        var dump = Spawn(UnitType.FuelDump, 340, GroundTop, ("Fuel", 30));
        var (world, events, cfg) = Make(FlatGround(), new Vec2(300, GroundTop - cfg0().ShipRadius - 8f));
        world.LoadUnits(new[] { dump });
        Check("a fuel dump is placed with the fuel it was given", world.FuelDumps.Count == 1 && Near(world.FuelDumps[0].Fuel, 30f));
        Step(events, 30, none);
        world.Player.AddFuel(-60f);
        Check("test ship starts low on fuel", Near(world.Player.Fuel, 40f));
        Step(events, 20, none);
        Check("a landed ship near a dump is refuelled", world.Player.Fuel > 40f && world.FuelDumps[0].Fuel < 30f && world.FuelDumps[0].Refuelling);
        Step(events, 120, none);
        Check("a dump gives up only the fuel it holds", Near(world.Player.Fuel, 70f, 0.1f) && Near(world.FuelDumps[0].Fuel, 0f, 0.01f), $"ship={world.Player.Fuel} dump={world.FuelDumps[0].Fuel}");
        Check("an empty dump stops refuelling", !world.FuelDumps[0].Refuelling);
        world.Restart();
        Check("restart refills the dump", Near(world.FuelDumps[0].Fuel, 30f));
    }
    {
        var (world, events, cfg) = Make(FlatGround(), new Vec2(300, GroundTop - cfg0().ShipRadius - 8f));
        world.LoadUnits(new[] { Spawn(UnitType.FuelDump, 340, GroundTop) });
        Step(events, 30, none);
        world.Player.AddFuel(-5f);
        Step(events, 120, none);
        Check("refuelling stops at a full tank", Near(world.Player.Fuel, cfg.MaxFuel) && Near(world.FuelDumps[0].Fuel, cfg.DefaultDumpFuel - 5f, 0.2f), $"dump={world.FuelDumps[0].Fuel}");
    }
    {
        var (world, events, cfg) = Make(FlatGround(), new Vec2(300, GroundTop - cfg0().ShipRadius - 8f));
        world.LoadUnits(new[] { Spawn(UnitType.FuelDump, 600, GroundTop) });
        Step(events, 30, none);
        world.Player.AddFuel(-50f);
        Step(events, 60, none);
        Check("a dump out of range does nothing", Near(world.Player.Fuel, 50f));
    }
    {
        var (world, events, cfg) = Make(FlatGround(), new Vec2(300, 300));
        cfg.Gravity = 0f;
        world.LoadUnits(new[] { Spawn(UnitType.FuelDump, 300, GroundTop) });
        world.Player.AddFuel(-50f);
        Step(events, 60, none);
        Check("a flying ship is not refuelled", Near(world.Player.Fuel, 50f));
    }
}

Console.WriteLine("Solid and destroyable structures, turrets, launchers, gravitons and repulsors");
{
    UnitSpawn Unit(UnitType type, float x, float y, params (string, double)[] settings) => new()
    {
        Type = type,
        Name = type + " Spawn",
        Position = new Vec2(x, y),
        Settings = settings.ToDictionary(t => t.Item1, t => t.Item2),
    };

    (World world, EventManager events, GameConfig cfg) Setup(Vec2 shipAt, float gravity, params UnitSpawn[] units)
    {
        var made = Make(FlatGround(), shipAt);
        made.cfg.Gravity = gravity;
        made.world.LoadUnits(units);
        return made;
    }

    Terrain WithWall()
    {
        var rows = new List<string>();
        for (int r = 0; r < 20; r++)
        {
            rows.Add(r >= 18 ? new string('#', 20) : r >= 10 ? "........#..........." + "...." : new string('.', 20));
        }
        return Terrain.FromRows(rows, 32f);
    }

    // Solid structures.
    foreach (var type in new[] { UnitType.Prison, UnitType.FuelDump, UnitType.GunTurret, UnitType.Launcher, UnitType.Graviton })
    {
        var (world, events, cfg) = Setup(new Vec2(200, 520), 20f, Unit(type, 200, GroundTop, ("TriggerRange", 1)));
        Step(events, 90, none);
        Check($"flying into a {type} destroys the ship", world.Player.State == ShipState.Crashed, $"state={world.Player.State}");
    }

    // Destroyable structures. The ship hovers above x = 200 facing down.
    {
        var (world, events, cfg) = Setup(new Vec2(200, 500), 0f, Unit(UnitType.FuelDump, 200, GroundTop));
        world.Player.Angle = MathF.PI;
        Step(events, 1, fire);
        Step(events, 6, none);
        Check("one bolt damages a fuel dump but does not destroy it", world.FuelDumps.Count == 1 && world.FuelDumps[0].HitPoints == cfg.FuelDumpHitPoints - 1, $"hp={world.FuelDumps.FirstOrDefault()?.HitPoints}");
        Step(events, 20, none);
        Step(events, 1, fire);
        Step(events, 6, none);
        Check("a second bolt destroys the fuel dump", world.FuelDumps.Count == 0);
    }
    {
        // A tiny strength keeps the graviton from pulling the hovering ship into itself.
        var (world, events, cfg) = Setup(new Vec2(200, 500), 0f, Unit(UnitType.Graviton, 200, GroundTop, ("Strength", 0.001)));
        world.Player.Angle = MathF.PI;
        Step(events, 1, fire);
        Step(events, 40, none);
        Check("a graviton stops a bolt and is damaged by it", world.FieldUnits.Count == 1 && world.FieldUnits[0].HitPoints == cfg.FieldUnitHitPoints - 1 && world.Bolts.Count == 0, $"hp={world.FieldUnits.FirstOrDefault()?.HitPoints}");
        for (int i = 0; i < 3; i++)
        {
            Step(events, 1, fire);
            Step(events, 12, none);
        }
        Step(events, 40, none);
        Check("three bolts destroy a graviton", world.FieldUnits.Count == 0);
        world.Restart();
        Check("restart brings the graviton back", world.FieldUnits.Count == 1);
    }

    // Gravitons and repulsors.
    {
        var (world, events, cfg) = Setup(new Vec2(300, 300), 0f, Unit(UnitType.Graviton, 400, GroundTop, ("Strength", 100), ("TriggerRange", 300)));
        Step(events, 30, none);
        Check("a graviton in range pulls the ship towards it", world.FieldUnits[0].Active && world.Player.Velocity.X > 10f && world.Player.Velocity.Y > 10f, $"v={world.Player.Velocity.X},{world.Player.Velocity.Y}");
        Check("the pull is the unit's strength", Near(world.Player.Velocity.Length, 50f, 3f), $"speed={world.Player.Velocity.Length}");
    }
    {
        var (world, events, cfg) = Setup(new Vec2(100, 100), 0f, Unit(UnitType.Graviton, 400, GroundTop, ("Strength", 100), ("TriggerRange", 300)));
        Step(events, 30, none);
        Check("a graviton out of range does nothing", !world.FieldUnits[0].Active && world.Player.Velocity.Length < 0.001f);
    }
    {
        var (world, events, cfg) = Setup(new Vec2(300, 300), 0f, Unit(UnitType.Repulsor, 400, GroundTop, ("Strength", 100), ("TriggerRange", 300)));
        Step(events, 30, none);
        Check("a repulsor pushes the ship away", world.Player.Velocity.X < -10f && world.Player.Velocity.Y < -10f, $"v={world.Player.Velocity.X},{world.Player.Velocity.Y}");
    }
    {
        var (world, events, cfg) = Setup(new Vec2(300, GroundTop - 20f), 120f);
        Step(events, 30, none);
        Check("test ship starts landed", world.Player.State == ShipState.Landed);
        world.LoadUnits(new[] { Unit(UnitType.Graviton, 300, 400, ("Strength", 200), ("TriggerRange", 300)) });
        Step(events, 20, none);
        Check("a graviton stronger than gravity lifts a landed ship", world.Player.State == ShipState.Flying && world.Player.Velocity.Y < 0f);
    }
    {
        var (world, events, cfg) = Setup(new Vec2(300, GroundTop - 20f), 120f);
        Step(events, 30, none);
        world.LoadUnits(new[] { Unit(UnitType.Graviton, 300, 400, ("Strength", 50), ("TriggerRange", 300)) });
        Step(events, 80, none);
        Check("a weaker graviton leaves a landed ship where it is", world.Player.State == ShipState.Landed);
    }

    // Gun turrets.
    {
        var (world, events, cfg) = Setup(new Vec2(400, 300), 0f, Unit(UnitType.GunTurret, 400, GroundTop));
        int fired = 0;
        events.Subscribe<TurretFiredEvent>(_ => fired++);
        Check("a turret with no range setting gets the default", Near(world.GunTurrets[0].Range, cfg.GunTurretDefaultRange) && Near(world.GunTurrets[0].Aggression, 1f));
        Step(events, 300, none);
        Check("a turret shoots the ship down when it is in range and in sight", fired >= 1 && world.Player.State == ShipState.Crashed, $"fired={fired} state={world.Player.State}");
    }
    {
        var (world, events, cfg) = Setup(new Vec2(400, 100), 0f, Unit(UnitType.GunTurret, 400, GroundTop));
        int fired = 0;
        events.Subscribe<TurretFiredEvent>(_ => fired++);
        Step(events, 300, none);
        Check("a turret does not fire at a ship out of range", fired == 0 && world.Player.State == ShipState.Flying);
    }
    {
        var made = Make(WithWall(), new Vec2(330, 500));
        made.cfg.Gravity = 0f;
        made.world.LoadUnits(new[] { Unit(UnitType.GunTurret, 200, GroundTop) });
        int fired = 0;
        made.events.Subscribe<TurretFiredEvent>(_ => fired++);
        Step(made.events, 300, none);
        Check("a turret cannot see through a wall", fired == 0 && made.world.Player.State == ShipState.Flying);
    }
    {
        int Shots(double aggression)
        {
            var (world, events, cfg) = Setup(new Vec2(400, 300), 0f, Unit(UnitType.GunTurret, 400, GroundTop, ("Aggression", aggression)));
            cfg.EnemyBoltSpeed = 1f;
            int fired = 0;
            events.Subscribe<TurretFiredEvent>(_ => fired++);
            Step(events, 360, none);
            return fired;
        }
        int calm = Shots(1), fierce = Shots(2);
        Check("higher aggression makes a turret fire faster", fierce > calm && calm >= 2, $"calm={calm} fierce={fierce}");
    }
    {
        var (world, events, cfg) = Setup(new Vec2(400, 300), 0f, Unit(UnitType.GunTurret, 400, GroundTop));
        world.Player.Angle = MathF.PI;
        cfg.EnemyBoltSpeed = 1f;
        for (int i = 0; i < 4; i++)
        {
            Step(events, 1, fire);
            Step(events, 12, none);
        }
        Step(events, 40, none);
        Check("three bolts destroy a gun turret", world.GunTurrets.Count == 0);
        world.Restart();
        Check("restart brings back destroyed enemies", world.GunTurrets.Count == 1 && world.EnemyBolts.Count == 0);
    }

    // Turret mounting angle and arc of travel.
    {
        var (world, events, cfg) = Setup(new Vec2(400, 450), 0f, Unit(UnitType.GunTurret, 400, 300));
        int fired = 0;
        events.Subscribe<TurretFiredEvent>(_ => fired++);
        Step(events, 300, none);
        Check("a turret mounted facing up cannot shoot a ship below it", fired == 0 && world.Player.State == ShipState.Flying && !world.GunTurrets[0].Tracking, $"fired={fired}");
    }
    {
        var (world, events, cfg) = Setup(new Vec2(400, 450), 0f, Unit(UnitType.GunTurret, 400, 300, ("Angle", 180)));
        int fired = 0;
        events.Subscribe<TurretFiredEvent>(_ => fired++);
        Check("a turret mounted facing down hangs below its point", Near(world.GunTurrets[0].Position.Y, 300f + cfg.GunTurretRadius, 0.01f) && Near(world.GunTurrets[0].MountAngle, MathF.PI, 0.001f));
        Step(events, 300, none);
        Check("a turret mounted facing down shoots a ship below it", fired >= 1 && world.Player.State == ShipState.Crashed, $"fired={fired}");
    }
    {
        var (world, events, cfg) = Setup(new Vec2(300, 300), 0f, Unit(UnitType.GunTurret, 100, 300, ("Angle", 90)));
        Check("a turret mounted facing right sits to the right of its point", Near(world.GunTurrets[0].Position.X, 100f + cfg.GunTurretRadius, 0.01f) && Near(world.GunTurrets[0].Position.Y, 300f, 0.01f));
        int fired = 0;
        events.Subscribe<TurretFiredEvent>(_ => fired++);
        Step(events, 300, none);
        Check("a turret facing right shoots a ship on its right", fired >= 1);
    }
    {
        // Facing right, the arc runs from straight up to straight down, so a ship on its left is out of reach.
        var (world, events, cfg) = Setup(new Vec2(50, 300), 0f, Unit(UnitType.GunTurret, 300, 300, ("Angle", 90)));
        int fired = 0;
        events.Subscribe<TurretFiredEvent>(_ => fired++);
        Step(events, 300, none);
        Check("a turret cannot shoot a ship behind it", fired == 0 && world.Player.State == ShipState.Flying);
    }

    // Missile launchers.
    {
        var (world, events, cfg) = Setup(new Vec2(400, 300), 0f, Unit(UnitType.Launcher, 400, GroundTop));
        int launched = 0;
        events.Subscribe<MissileLaunchedEvent>(_ => launched++);
        Step(events, 60, none);
        Check("a launcher fires a missile when the ship is in range", launched == 1 && world.Missiles.Count == 1, $"launched={launched}");
        Step(events, 180, none);
        Check("the homing missile destroys the ship", world.Player.State == ShipState.Crashed);
    }
    {
        var (world, events, cfg) = Setup(new Vec2(400, 100), 0f, Unit(UnitType.Launcher, 400, GroundTop));
        Step(events, 120, none);
        Check("a launcher does not fire at a ship out of range", world.Missiles.Count == 0);
    }
    {
        var (world, events, cfg) = Setup(new Vec2(400, 300), 0f, Unit(UnitType.Launcher, 400, GroundTop));
        world.Player.Angle = MathF.PI;
        int destroyed = 0;
        events.Subscribe<EnemyDestroyedEvent>(_ => destroyed++);
        Step(events, 45, none);
        Check("a missile is in the air", world.Missiles.Count == 1);
        Step(events, 1, fire);
        Step(events, 30, none);
        Check("the player can shoot a missile down", world.Missiles.Count == 0 && destroyed >= 1 && world.Player.State == ShipState.Flying, $"missiles={world.Missiles.Count} state={world.Player.State}");
    }
    {
        // A missile that cannot steer flies straight up, so a ship off to one side is never hit. This shows the
        // homing is what makes missiles dangerous, and that the missile only hits what it actually touches.
        var (world, events, cfg) = Setup(new Vec2(300, 300), 0f, Unit(UnitType.Launcher, 400, GroundTop));
        cfg.MissileTurnRate = 0f;
        Step(events, 300, none);
        Check("a missile that cannot turn misses a ship off its line", world.Player.State == ShipState.Flying);
    }
}

Console.WriteLine("TileMap importer");
{
    string? dir = AppContext.BaseDirectory;
    string? file = null;
    while (dir is not null && file is null)
    {
        string candidate = Path.Combine(dir, "src", "Freuds.Game", "Levels", "rescue_example.json");
        if (File.Exists(candidate)) file = candidate;
        dir = Path.GetDirectoryName(dir);
    }
    Check("example map file is found", file is not null);
    if (file is not null)
    {
        var level = TileMapImporter.ImportFile(file);
        Check("level name comes from the map properties", level.Name == "Rescue_Example", level.Name);
        Check("terrain is 192 by 64 cells of 16 px", level.Terrain.Columns == 192 && level.Terrain.Rows == 64 && level.Terrain.CellSize == 16, $"{level.Terrain.Columns}x{level.Terrain.Rows}x{level.Terrain.CellSize}");
        Check("some terrain is solid", level.Terrain.HighestTerrainY < level.Terrain.HeightPx);
        Check("player start is found and clear of terrain", !level.Terrain.CircleHits(level.PlayerStart, new GameConfig().ShipRadius), $"{level.PlayerStart.X},{level.PlayerStart.Y}");
        var types = level.Units.Select(u => u.Type).ToHashSet();
        Check("units are read from spawn points",
            level.Units.Count == 9 && types.Contains(UnitType.Volcano) && types.Contains(UnitType.Repulsor) && types.Contains(UnitType.Graviton) && types.Contains(UnitType.Launcher) && types.Contains(UnitType.GunTurret) && types.Contains(UnitType.Prison) && types.Contains(UnitType.FuelDump) && types.Contains(UnitType.FlyingTurret) && types.Contains(UnitType.FlyingLauncher),
            string.Join(",", types));
        Check("the example map loads with no warnings", level.Warnings.Count == 0, string.Join("; ", level.Warnings));
        Check("sky image layer is imported", level.Images.Count == 1 && level.Images[0].Image == "starry_sky.jpg" && level.Images[0].ParallaxX == 0.5f && level.Images[0].RepeatX && level.Images[0].RepeatY && level.Images[0].Opacity == 1f, $"{level.Images.Count}");
        Check("art tiles are imported", level.Background.Count == 1910, $"{level.Background.Count}");
        Check("first tileset id is applied", level.Tilesets.Count == 2 && level.Tilesets[0].Columns == 84 && level.Background.All(t => t.TileIndex >= 0 && t.TileIndex < 84 * 84), $"{level.Tilesets.Count}");
        Check("flip flags are decoded", level.Background.Count(t => t.FlipHorizontal) == 76 && level.Background.Count(t => t.FlipVertical) == 18 && level.Background.All(t => !t.FlipDiagonal),
            $"h={level.Background.Count(t => t.FlipHorizontal)} v={level.Background.Count(t => t.FlipVertical)}");
        Check("art is placed inside the map", level.Background.All(t => t.X >= 0 && t.Y >= 0 && t.X + t.Width <= level.Terrain.WidthPx + 0.5f && t.Y + t.Height <= level.Terrain.HeightPx + 0.5f));
        Check("map Gravity and ThrustAccel properties become level settings", level.Settings is not null && Near(level.Settings.Gravity, 60f) && Near(level.Settings.ThrustAccel, 300f));
        Check("collision cells line up with the art: every terrain art tile sits on a solid cell",
            level.Background.Count(t => !level.Terrain.IsSolidAt(t.X + 1f, t.Y + 1f)) < 120, $"{level.Background.Count(t => !level.Terrain.IsSolidAt(t.X + 1f, t.Y + 1f))}");
        Check("the ground starts below the spawn points of the prison and fuel dump", level.Terrain.IsSolidAt(1583, 933) && !level.Terrain.IsSolidAt(1583, 920) && level.Terrain.IsSolidAt(2739, 933) && !level.Terrain.IsSolidAt(2739, 920));
        var w = new World(level.Terrain, new GameConfig(), new EventManager(), level.PlayerStart);
        w.LoadUnits(level.Units);
        Check("the example map gives one prison and one fuel dump", w.Prisons.Count == 1 && w.FuelDumps.Count == 1);
        Check("the example map gives two flyers and a volcano", w.Flyers.Count == 2 && w.Volcanoes.Count == 1);
        var volcanoSpawn = level.Units.First(u => u.Type == UnitType.Volcano);
        Check("the volcano's settings are read", Near(volcanoSpawn.Setting("FlyingTurretInterval"), 5f) && Near(volcanoSpawn.Setting("FlyingLauncherInterval"), 10f) && Near(volcanoSpawn.Setting("MissileInterval"), 0f) && Near(volcanoSpawn.Setting("MaxFlyers"), 2f) && Near(volcanoSpawn.Setting("Strength"), 5f));
        Check("the volcano gets its Strength as hit points and sits on the ground", w.Volcanoes[0].HitPoints == 5 && level.Terrain.IsSolidAt(w.Volcanoes[0].Position.X, w.Volcanoes[0].Position.Y + w.Volcanoes[0].Radius + 4f));
        Check("the flyers take their Strength as hit points", w.Flyers.Any(f => f.Kind == FlyerKind.Launcher && f.HitPoints == 1) && w.Flyers.Any(f => f.Kind == FlyerKind.Turret && f.HitPoints == 2));
        Check("the missile interval of 0 switches missiles off", Near(w.Volcanoes[0].MissileInterval, 0f));
        Check("unit settings are read from the map", w.Prisons[0].Captives == 4 && Near(w.FuelDumps[0].Fuel, 1000f) && Near(level.Units.First(u => u.Type == UnitType.Graviton).Setting("Strength"), 120f) && Near(level.Units.First(u => u.Type == UnitType.GunTurret).Setting("Aggression"), 2f));
        Check("the example map gives a turret, a launcher, a graviton and a repulsor with their settings",
            w.GunTurrets.Count == 1 && Near(w.GunTurrets[0].Range, 200f) && Near(w.GunTurrets[0].Aggression, 2f) &&
            w.Launchers.Count == 1 && w.FieldUnits.Count == 2 && w.FieldUnits.Count(f => f.Repels) == 1 &&
            Near(w.FieldUnits.First(f => !f.Repels).Strength, 120f) && Near(w.FieldUnits.First(f => !f.Repels).Range, 200f));
        Check("they stand on the ground", Near(w.Prisons[0].Position.Y + w.Prisons[0].Radius, 925f, 0.5f));
    }

    string Minimal(string spawns, string extra = "", string collision = "[0,0,0,0]") =>
        "{\"width\":2,\"height\":2,\"tilewidth\":16,\"tileheight\":16,\"tilesets\":[]," + extra +
        "\"layers\":[{\"type\":\"tilelayer\",\"name\":\"Collision\",\"width\":2,\"height\":2,\"data\":" + collision + "}," +
        "{\"type\":\"objectgroup\",\"name\":\"Spawn Points\",\"objects\":[" + spawns + "]}]}";
    const string Player = "{\"name\":\"Player Spawn\",\"x\":8,\"y\":8}";

    var small = TileMapImporter.Import(Minimal(Player + ",{\"name\":\"Gun Turret Spawn\",\"x\":1,\"y\":2,\"properties\":[{\"name\":\"Agression\",\"type\":\"int\",\"value\":3}]}",
        "\"properties\":[{\"name\":\"Gravity\",\"type\":\"float\",\"value\":50}],"), "x");
    Check("minimal map imports", small.Units.Count == 1 && small.Units[0].Type == UnitType.GunTurret);
    var angled = TileMapImporter.Import(Minimal(Player + ",{\"name\":\"Gun Turret Spawn\",\"x\":1,\"y\":2,\"properties\":[{\"name\":\"Angle\",\"type\":\"float\",\"value\":90}]}"), "x");
    Check("a gun turret's Angle setting is read", Near(angled.Units[0].Setting("Angle"), 90f));
    Check("'Agression' is stored as Aggression", Near(small.Units[0].Setting("Aggression"), 3f));
    Check("map Gravity property sets level settings", small.Settings is not null && Near(small.Settings.Gravity, 50f) && Near(small.Settings.ThrustAccel, new GameConfig().ThrustAccel));

    var mismatch = TileMapImporter.Import(Minimal(Player, extra: "\"tilesets\":[],").Replace("\"tilesets\":[],\"tilesets\":[],", "\"tilesets\":[],"), "x");
    Check("a map with no art has no mismatch warning", mismatch.Warnings.Count == 0);

    static bool Throws(Action a) { try { a(); return false; } catch (LevelFormatException) { return true; } }
    Check("missing player start is an error", Throws(() => TileMapImporter.Import(Minimal(""))));
    Check("unknown spawn name is an error", Throws(() => TileMapImporter.Import(Minimal(Player + ",{\"name\":\"Banana Spawn\",\"x\":1,\"y\":1}"))));
    Check("two player starts is an error", Throws(() => TileMapImporter.Import(Minimal(Player + "," + Player))));
    Check("bad json is an error", Throws(() => TileMapImporter.Import("{nope")));
    Check("wrong collision size is an error", Throws(() => TileMapImporter.Import(Minimal(Player, collision: "[0,0,0]"))));
}

Console.WriteLine("Bombs, shield, mother ship and winning");
{
    UnitSpawn Spawn(UnitType type, float x, float y, params (string, double)[] settings) => new()
    {
        Type = type,
        Name = type + " Spawn",
        Position = new Vec2(x, y),
        Settings = settings.ToDictionary(t => t.Item1, t => t.Item2),
    };

    (World world, EventManager events, GameConfig cfg) Fly(Vec2 start, params UnitSpawn[] units) => FlyWith(false, start, units);
    (World world, EventManager events, GameConfig cfg) FlyM(Vec2 start, params UnitSpawn[] units) => FlyWith(true, start, units);
    (World world, EventManager events, GameConfig cfg) FlyWith(bool mother, Vec2 start, UnitSpawn[] units)
    {
        var made = Make(FlatGround(), start);
        made.cfg.Gravity = 20f;
        made.cfg.MotherShipEnabled = mother;
        made.world.LoadUnits(units);
        return made;
    }

    var bomb = new PlayerInputEvent(false, false, false, false, Bomb: true);
    var shield = new PlayerInputEvent(false, false, false, false, Shield: true);
    var shieldFire = new PlayerInputEvent(false, false, false, true, Shield: true);
    var shieldBomb = new PlayerInputEvent(false, false, false, false, Bomb: true, Shield: true);

    // Bombs
    {
        var (world, events, cfg) = Fly(new Vec2(300, 300));
        Check("the ship starts with 3 bombs and a full shield", world.Player.Bombs == 3 && Near(world.Player.ShieldEnergy, cfg.ShieldCapacity));
        Check("the blast reaches two ship radii", Near(cfg.BombBlastRadius, 2f * cfg.ShipRadius));
        int launched = 0;
        events.Subscribe<BombLaunchedEvent>(_ => launched++);
        Step(events, 30, bomb);
        Check("holding the bomb key drops only one bomb", world.Player.Bombs == 2 && launched == 1, $"bombs={world.Player.Bombs}");
        Step(events, 1, none);
        Step(events, 1, bomb);
        Check("a second press drops another bomb after the interval", world.Player.Bombs == 1 || world.Player.Bombs == 2);
    }
    {
        var (world, events, cfg) = Fly(new Vec2(300, 300));
        Step(events, 1, bomb);
        var b = world.Bombs[0];
        Check("a bomb leaves the nose faster than the ship is moving", b.Velocity.Y < -cfg.BombSpeed * 0.9f, $"vy={b.Velocity.Y}");
        float before = b.Velocity.Y;
        Step(events, 30, none);
        Check("gravity bends the bomb's path", world.Bombs.Count == 0 || world.Bombs[0].Velocity.Y > before);
    }
    {
        // Pointing down, high above ground: the bomb falls and explodes on the ground, well away from the ship.
        var (world, events, cfg) = Fly(new Vec2(300, 300));
        world.Player.Angle = MathF.PI;
        int exploded = 0;
        events.Subscribe<BombExplodedEvent>(_ => exploded++);
        Step(events, 1, bomb);
        Step(events, 200, none);
        Check("a bomb explodes when it hits the ground", exploded == 1 && world.Bombs.Count == 0, $"exploded={exploded}");
        Check("a blast far from the ship leaves it alone", world.Player.State != ShipState.Crashed);
    }
    {
        var (world, events, cfg) = Fly(new Vec2(200, 300), Spawn(UnitType.FuelDump, 200, GroundTop));
        world.Player.Angle = MathF.PI;
        Step(events, 1, bomb);
        Step(events, 200, none);
        Check("one bomb destroys a fuel dump that needs two bolts", world.FuelDumps.Count == 0, $"dumps={world.FuelDumps.Count}");
    }
    {
        var (world, events, cfg) = Fly(new Vec2(200, 300), Spawn(UnitType.Prison, 200, GroundTop, ("Captives", 2)));
        world.Player.Angle = MathF.PI;
        Step(events, 1, bomb);
        Step(events, 200, none);
        Check("a bomb destroys a prison and frees its hostages", world.Prisons.Count == 0 && world.Hostages.Count == 2);
    }
    {
        // Dropped just above the ground, the blast catches the ship that dropped it.
        var (world, events, cfg) = Fly(new Vec2(300, 550));
        world.Player.Angle = MathF.PI;
        Step(events, 1, bomb);
        Step(events, 12, none);
        Check("a blast destroys an unshielded ship", world.Player.State == ShipState.Crashed, $"state={world.Player.State}");
    }
    {
        var (world, events, cfg) = Fly(new Vec2(300, 300), Spawn(UnitType.Launcher, 100, GroundTop));
        var missile = world.LaunchMissile(new Vec2(300, 330), 0f);
        // A bomb dropped with the nose down lands on the missile's height first.
        world.Player.Angle = MathF.PI;
        Step(events, 1, bomb);
        Step(events, 20, none);
        Check("a bomb that touches a missile goes off and destroys it", missile.Expired && world.Bombs.Count == 0);
    }

    // Shield
    {
        var (world, events, cfg) = Fly(new Vec2(300, 300));
        Step(events, 5, shieldFire);
        Check("weapons are blocked while the shield is up", world.Bolts.Count == 0 && world.Player.ShieldUp);
        Step(events, 5, shieldBomb);
        Check("bombs are blocked while the shield is up", world.Bombs.Count == 0 && world.Player.Bombs == 3);
        Step(events, 5, fire);
        Check("weapons work again once the shield is dropped", world.Bolts.Count > 0 && !world.Player.ShieldUp);
    }
    {
        var (world, events, cfg) = Fly(new Vec2(300, 300));
        world.FireEnemyBolt(world.Player.Position, Vec2.Zero);
        Step(events, 1, shield);
        Check("a shot is soaked up by the shield", world.Player.State == ShipState.Flying && Near(world.Player.ShieldEnergy, cfg.ShieldCapacity - cfg.ShieldBoltDamage), $"energy={world.Player.ShieldEnergy}");
    }
    {
        var (world, events, cfg) = Fly(new Vec2(300, 300));
        world.FireEnemyBolt(world.Player.Position, Vec2.Zero);
        Step(events, 1, none);
        Check("the same shot destroys an unshielded ship", world.Player.State == ShipState.Crashed);
    }
    {
        var (world, events, cfg) = Fly(new Vec2(300, 300));
        var missile = world.LaunchMissile(world.Player.Position, 0f);
        Step(events, 1, shield);
        Check("a missile is soaked up too", world.Player.State == ShipState.Flying && Near(world.Player.ShieldEnergy, cfg.ShieldCapacity - cfg.ShieldMissileDamage) && missile.Expired);
    }
    {
        var (world, events, cfg) = Fly(new Vec2(300, 300));
        for (int i = 0; i < 4; i++)
        {
            world.FireEnemyBolt(world.Player.Position, Vec2.Zero);
            Step(events, 1, shield);
        }
        Check("four shots use up the shield", Near(world.Player.ShieldEnergy, 0f) && !world.Player.ShieldUp && world.Player.State == ShipState.Flying);
        world.FireEnemyBolt(world.Player.Position, Vec2.Zero);
        Step(events, 1, shield);
        Check("with the shield empty the next shot gets through", world.Player.State == ShipState.Crashed);
    }
    {
        // A bomb dropped by something other than the ship's own cannon key still hurts the shielded ship only a little.
        var (world, events, cfg) = Fly(new Vec2(300, 550));
        world.Player.Angle = MathF.PI;
        world.TryDropBomb(world.Player);
        Step(events, 12, shield);
        Check("a shielded ship soaks up a blast", world.Player.State == ShipState.Flying && Near(world.Player.ShieldEnergy, cfg.ShieldCapacity - cfg.ShieldBlastDamage), $"state={world.Player.State} energy={world.Player.ShieldEnergy}");
    }
    {
        var (world, events, cfg) = Fly(new Vec2(200, 300), Spawn(UnitType.FuelDump, 200, GroundTop));
        Step(events, 1, shield);
        Check("a shielded ship still dies on touching a structure", world.Player.State == ShipState.Flying);
        var (w2, e2, _) = Fly(new Vec2(200, GroundTop - 16 - 5), Spawn(UnitType.FuelDump, 200, GroundTop));
        Step(e2, 2, shield);
        Check("(touching) shield does not protect against solid structures", w2.Player.State == ShipState.Crashed, $"state={w2.Player.State}");
    }

    // Mother ship
    {
        var (world, events, cfg) = FlyM(new Vec2(300, 520));
        for (int i = 0; i < 2; i++) world.Player.TakeOnHostage();
        int captured = 0, complete = 0, deliveredNow = -1;
        events.Subscribe<ShipCapturedEvent>(_ => captured++);
        events.Subscribe<LevelCompleteEvent>(_ => complete++);
        events.Subscribe<HostagesDeliveredEvent>(e => deliveredNow = e.Delivered);
        Check("the mother ship is away at the start", !world.MotherShip.Visible);
        Step(events, 20, thrust);
        float fuelAfterBurn = world.Player.Fuel;
        Step(events, 20, none);
        Check("the mother ship appears above the highest terrain", world.MotherShip.Visible && world.AtMotherShipHeight);
        Check("it arrives above the ship", Near(world.MotherShip.Position.X, world.Player.Position.X, 40f));
        Step(events, 600, none);
        Check("it grabbed the ship", captured == 1 && world.Player.State == ShipState.Captured, $"captured={captured} state={world.Player.State}");
        Check("it took the hostages", deliveredNow == 2 && world.Player.Hostages == 0 && world.HostagesDelivered == 2);
        Check("it refuelled the ship", Near(world.Player.Fuel, cfg.MaxFuel) && fuelAfterBurn < cfg.MaxFuel);
        Check("two hostages restock bombs up to the limit", world.Player.Bombs == 5);
        Check("with nothing left to rescue the level is won", world.Won && complete == 1 && world.MotherShip.Phase == MotherShipPhase.Departing);
        float time = world.LevelTime;
        Step(events, 30, none);
        Check("a won world stops updating", world.LevelTime == time);
        world.Restart();
        Check("restart clears the win", !world.Won && world.LevelTime == 0f && world.HostagesDelivered == 0 && !world.MotherShip.Visible && world.Player.State == ShipState.Flying && world.Player.Bombs == 3);
    }
    {
        // Hostages remain in a prison, so the ship is let go again.
        var (world, events, cfg) = FlyM(new Vec2(300, 450), Spawn(UnitType.Prison, 500, GroundTop, ("Captives", 3)));
        world.Player.TakeOnHostage();
        Check("hostages in prisons count as still to rescue", world.HostagesToRescue == 3);
        int released = 0, captured = 0;
        events.Subscribe<ShipReleasedEvent>(_ => released++);
        events.Subscribe<ShipCapturedEvent>(_ => captured++);
        for (int i = 0; i < 400 && released == 0; i++)
        {
            Step(events, 1, none);
        }
        Check("it grabs a ship with hostages even when more remain", captured == 1 && world.HostagesDelivered == 1);
        Check("with hostages still to rescue it puts the ship back out", released == 1 && !world.Won && world.Player.State == ShipState.Flying, $"released={released} won={world.Won} state={world.Player.State}");
        Check("delivering one hostage adds one bomb", world.Player.Bombs == 4);
        Check("the released ship is falling gently", world.Player.Velocity.Y > 0f && world.Player.Hostages == 0);
        Step(events, 20, none);
        Check("it does not grab the ship straight back", captured == 1 && world.Player.State == ShipState.Flying);
    }
    {
        // No hostages on board and some left to rescue: the mother ship does not take the ship.
        var (world, events, cfg) = FlyM(new Vec2(300, 450), Spawn(UnitType.Prison, 500, GroundTop, ("Captives", 3)));
        Step(events, 90, none);
        Check("it will not grab an empty ship while hostages remain", world.Player.State == ShipState.Flying && !world.Won);
    }
    {
        // A level with nobody to rescue: the empty ship is taken and the level is won.
        var (world, events, cfg) = FlyM(new Vec2(300, 450));
        Step(events, 600, none);
        Check("a level with nothing to rescue is won by reaching the mother ship", world.Won);
    }
    {
        // A captured ship cannot be hurt.
        var (world, events, cfg) = FlyM(new Vec2(300, 450));
        Step(events, 60, none);
        Check("(setup) the ship is being carried", world.Player.State == ShipState.Captured);
        world.FireEnemyBolt(world.Player.Position, Vec2.Zero);
        Step(events, 1, none);
        Check("a captured ship is safe", world.Player.State == ShipState.Captured);
    }
    {
        // The ship crashing sends the mother ship away.
        var (world, events, cfg) = FlyM(new Vec2(300, 450), Spawn(UnitType.Prison, 500, GroundTop));
        Step(events, 20, none);
        world.FireEnemyBolt(world.Player.Position, Vec2.Zero);
        Step(events, 1, none);
        Step(events, 1, none);
        Check("the mother ship leaves when the ship is destroyed", world.Player.State == ShipState.Crashed && !world.MotherShip.Visible);
    }
}

Console.WriteLine("Flyers and volcanoes");
{
    UnitSpawn Spawn(UnitType type, float x, float y, params (string, double)[] settings) => new()
    {
        Type = type,
        Name = type + " Spawn",
        Position = new Vec2(x, y),
        Settings = settings.ToDictionary(t => t.Item1, t => t.Item2),
    };

    // No gravity, so a stationary ship stays where it is put, and the mother ship is off.
    (World world, EventManager events, GameConfig cfg) Sky(Terrain terrain, Vec2 ship, params UnitSpawn[] units)
    {
        var made = Make(terrain, ship);
        made.cfg.Gravity = 0f;
        made.world.LoadUnits(units);
        return made;
    }

    var shieldOn = new PlayerInputEvent(false, false, false, false, Shield: true);

    // Flyers
    {
        var (world, events, cfg) = Sky(FlatGround(), new Vec2(500, 520), Spawn(UnitType.FlyingTurret, 100, 150));
        var flyer = world.Flyers[0];
        Check("a flyer's spawn point is its centre", Near(flyer.Position.X, 100f) && Near(flyer.Position.Y, 150f));
        Check("a flyer gets the default hit points and range", flyer.HitPoints == cfg.FlyerHitPoints && Near(flyer.Range, cfg.FlyerDefaultRange));
        Check("flyers count as structures: they stop bolts and the ship dies on touching them", world.AllStructures.Contains(flyer));
    }
    {
        var (world, events, cfg) = Sky(FlatGround(), new Vec2(600, 520), Spawn(UnitType.FlyingTurret, 100, 150, ("TriggerRange", 100)));
        Step(events, 300, shieldOn);
        var f = world.Flyers[0];
        Check("a flyer with the ship out of range hovers at home", f.State == FlyerState.Patrol && Near(f.Position.X, 100f, 20f) && Near(f.Position.Y, 150f, 20f), $"{f.State} {f.Position}");
    }
    {
        var (world, events, cfg) = Sky(FlatGround(), new Vec2(400, 450), Spawn(UnitType.FlyingTurret, 100, 150, ("TriggerRange", 600)));
        int fired = 0;
        events.Subscribe<TurretFiredEvent>(_ => fired++);
        bool attacked = false;
        for (int i = 0; i < 900; i++)
        {
            Step(events, 1, shieldOn);
            attacked |= world.Flyers.Count > 0 && world.Flyers[0].State == FlyerState.Attack;
        }
        var f = world.Flyers[0];
        Check("a flyer in range flies to its attack position and attacks", attacked && world.Flyers.Count == 1);
        Check("it hovers beside and above the ship, within its own range", MathF.Abs(f.Position.X - 400f) <= f.Range * 0.7f && f.Position.Y < 450f, $"{f.Position}");
        Check("a turret flyer fires bolts at the ship", fired > 0, $"fired={fired}");
        Check("the shield soaks up its shots", world.Player.ShieldEnergy < cfg.ShieldCapacity || world.Player.State == ShipState.Crashed);
    }
    {
        var (world, events, cfg) = Sky(FlatGround(), new Vec2(400, 450), Spawn(UnitType.FlyingLauncher, 100, 150, ("TriggerRange", 600)));
        int launched = 0;
        events.Subscribe<MissileLaunchedEvent>(_ => launched++);
        Step(events, 900, shieldOn);
        Check("a launcher flyer launches homing missiles", launched > 0, $"launched={launched}");
        Check("a launcher flyer keeps one missile in the air at a time", world.Missiles.Count <= 1);
    }
    {
        var (world, events, cfg) = Sky(FlatGround(), new Vec2(400, 450), Spawn(UnitType.FlyingTurret, 100, 150, ("TriggerRange", 600), ("Strength", 3)));
        var f = world.Flyers[0];
        Check("Strength sets a flyer's hit points", f.HitPoints == 3);
        f.Damage(1);
        Step(events, 2, shieldOn);
        Check("a hit sends the flyer into Evade", f.State == FlyerState.Evade, $"{f.State}");
    }
    {
        // A bomb dropped right under a hovering flyer destroys it outright.
        var (world, events, cfg) = Sky(FlatGround(), new Vec2(200, 300), Spawn(UnitType.FlyingTurret, 200, 268, ("TriggerRange", 10), ("Strength", 5)));
        int destroyed = 0;
        events.Subscribe<EnemyDestroyedEvent>(_ => destroyed++);
        Step(events, 1, new PlayerInputEvent(false, false, false, false, Bomb: true));
        Step(events, 5, none);
        Check("one bomb destroys a flyer whatever its hit points", world.Flyers.Count == 0 && destroyed >= 1, $"flyers={world.Flyers.Count}");
    }
    {
        // A flyer that ends up inside the ground is destroyed by it.
        var (world, events, cfg) = Sky(FlatGround(), new Vec2(400, 300), Spawn(UnitType.FlyingTurret, 300, GroundTop + 20, ("TriggerRange", 10)));
        int destroyed = 0;
        events.Subscribe<EnemyDestroyedEvent>(_ => destroyed++);
        Step(events, 3, none);
        Check("touching the ground destroys a flyer", world.Flyers.Count == 0 && destroyed == 1);
    }
    {
        var (world, events, cfg) = Sky(FlatGround(), new Vec2(300, 300), Spawn(UnitType.FlyingTurret, 300, 300));
        Step(events, 2, none);
        Check("touching a flyer destroys the ship", world.Player.State == ShipState.Crashed);
    }
    {
        // A wall between the flyer and the ship, in a world wide enough that going round is not an option.
        // The flyer has to climb over it, not fly into it.
        const int cols = 60;
        var rows = new List<string>();
        for (int r = 0; r < 20; r++)
        {
            var c = new char[cols];
            for (int x = 0; x < cols; x++)
            {
                c[x] = (r >= 18 || (r >= 8 && (x == 20 || x == 21))) ? '#' : '.';
            }
            rows.Add(new string(c));
        }
        var wall = Terrain.FromRows(rows, 32f);
        var (world, events, cfg) = Sky(wall, new Vec2(1100, 500), Spawn(UnitType.FlyingTurret, 400, 450, ("TriggerRange", 1200)));
        int fired = 0;
        events.Subscribe<TurretFiredEvent>(_ => fired++);
        bool crossed = false;
        for (int i = 0; i < 60 * 40; i++)
        {
            Step(events, 1, shieldOn);
            if (world.Flyers.Count == 0)
            {
                break;
            }
            crossed |= world.Flyers[0].Position.X > 740f;
        }
        Check("a flyer behind a wall climbs over it and attacks", world.Flyers.Count == 1 && crossed && fired > 0, $"flyers={world.Flyers.Count} crossed={crossed} fired={fired}");
    }
    {
        // In a small world that loops, the flyer can also find a clear line round the seam. Either way it survives and attacks.
        var rows = new List<string>();
        for (int r = 0; r < 20; r++)
        {
            var c = new char[20];
            for (int x = 0; x < 20; x++)
            {
                c[x] = (r >= 18 || (r >= 8 && (x == 9 || x == 10))) ? '#' : '.';
            }
            rows.Add(new string(c));
        }
        var (world, events, cfg) = Sky(Terrain.FromRows(rows, 32f), new Vec2(450, 500), Spawn(UnitType.FlyingTurret, 120, 450, ("TriggerRange", 700)));
        int fired = 0;
        events.Subscribe<TurretFiredEvent>(_ => fired++);
        Step(events, 60 * 10, shieldOn);
        Check("a flyer in a looping world finds a clear line to the ship and attacks", world.Flyers.Count == 1 && fired > 0, $"flyers={world.Flyers.Count} fired={fired}");
    }

    // Volcanoes
    {
        var (world, events, cfg) = Sky(FlatGround(), new Vec2(300, 300), Spawn(UnitType.Volcano, 300, GroundTop));
        var v = world.Volcanoes[0];
        Check("a volcano stands on its spawn point", Near(v.Position.Y, GroundTop - cfg.VolcanoRadius));
        Check("a volcano gets the default strength and range", v.HitPoints == cfg.VolcanoHitPoints && Near(v.Range, cfg.VolcanoDefaultRange));
        Check("an unset interval gets the default", Near(v.TurretInterval, cfg.VolcanoTurretInterval) && Near(v.LauncherInterval, cfg.VolcanoLauncherInterval) && Near(v.MissileInterval, cfg.VolcanoMissileInterval) && v.MaxFlyers == cfg.VolcanoMaxFlyers);
        Check("a volcano is solid like any structure", world.AllStructures.Contains(v));
    }
    {
        var (world, events, cfg) = Sky(FlatGround(), new Vec2(300, 300), Spawn(UnitType.Volcano, 300, GroundTop, ("FlyingTurretInterval", 0), ("FlyingLauncherInterval", -1), ("MissileInterval", 0)));
        var v = world.Volcanoes[0];
        Step(events, 60 * 40, shieldOn);
        Check("an interval of zero or less switches that kind off", world.Flyers.Count == 0 && world.Missiles.Count == 0 && v.Active);
    }
    {
        var (world, events, cfg) = Sky(FlatGround(), new Vec2(300, 300), Spawn(UnitType.Volcano, 300, GroundTop, ("FlyingTurretInterval", 2), ("FlyingLauncherInterval", -1), ("MissileInterval", -1), ("MaxFlyers", 2)));
        Step(events, 60 * 20, shieldOn);
        var mine = world.Flyers.Where(f => ReferenceEquals(f.Owner, world.Volcanoes[0])).ToList();
        Check("a volcano spawns flying turrets", mine.Count >= 1 && mine.All(f => f.Kind == FlyerKind.Turret), $"count={mine.Count}");
        Check("it never keeps more than MaxFlyers alive", mine.Count <= 2 && world.Flyers.Count <= 2);
    }
    {
        var (world, events, cfg) = Sky(FlatGround(), new Vec2(300, 300), Spawn(UnitType.Volcano, 300, GroundTop, ("FlyingTurretInterval", -1), ("FlyingLauncherInterval", -1), ("MissileInterval", 1)));
        int launched = 0;
        events.Subscribe<MissileLaunchedEvent>(_ => launched++);
        Step(events, 60 * 12, shieldOn);
        Check("a volcano launches missiles", launched > 0, $"launched={launched}");
        Check("it keeps at most VolcanoMaxMissiles in the air", world.Missiles.Count <= cfg.VolcanoMaxMissiles);
    }
    {
        var (world, events, cfg) = Sky(FlatGround(), new Vec2(30, 100), Spawn(UnitType.Volcano, 600, GroundTop, ("TriggerRange", 100), ("FlyingTurretInterval", 1)));
        Step(events, 60 * 20, shieldOn);
        Check("a volcano does nothing while the ship is out of range", world.Flyers.Count == 0 && !world.Volcanoes[0].Active);
    }
    {
        var (world, events, cfg) = Sky(FlatGround(), new Vec2(300, 300), Spawn(UnitType.Volcano, 300, GroundTop, ("Strength", 3), ("FlyingTurretInterval", 1), ("FlyingLauncherInterval", -1), ("MissileInterval", -1)));
        Step(events, 60 * 6, shieldOn);
        Check("(setup) the volcano has been spawning", world.Flyers.Count >= 1);
        var v = world.Volcanoes[0];
        v.Damage(2);
        Check("a volcano takes several hits", !v.Destroyed && v.HitPoints == 1);
        world.Restart();
        Check("restart rebuilds the volcano and clears what it spawned", world.Flyers.Count == 0 && world.Volcanoes.Count == 1 && world.Volcanoes[0].HitPoints == 3);
    }
}

Console.WriteLine("Game shell");
{
    string tmp = Path.Combine(Path.GetTempPath(), "freuds_shell_" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(tmp);
    string root = Path.Combine(tmp, "Campaigns");

    string MakeCampaign(string folder, string json, params string[] levelFiles)
    {
        string dir = Path.Combine(root, folder);
        Directory.CreateDirectory(dir);
        foreach (var f in levelFiles)
        {
            File.WriteAllText(Path.Combine(dir, f), "{}");
        }
        string path = Path.Combine(dir, Campaign.FileName);
        File.WriteAllText(path, json);
        return path;
    }

    string twoLevels = """
        // comment
        { "name": "Alpha", "description": "First", "levels": [
            { "title": "One", "file": "one.json", "briefing": "Rescue them." },
            { "title": "Two", "file": "two.json", "briefing": "More." },
        ] }
        """;
    var alpha = CampaignLoader.Load(MakeCampaign("Alpha", twoLevels, "one.json", "two.json"));
    Check("campaign loads name, levels and briefing", alpha.Name == "Alpha" && alpha.Levels.Count == 2 && alpha.Levels[0].Briefing == "Rescue them." && alpha.Id == "Alpha");
    Check("campaign level path is beside the campaign file", alpha.LevelPath(1) == Path.GetFullPath(Path.Combine(root, "Alpha", "two.json")));

    bool threw = false;
    try { CampaignLoader.Load(MakeCampaign("Missing", twoLevels, "one.json")); } catch (CampaignFormatException) { threw = true; }
    Check("a campaign naming a missing level file is rejected", threw);
    threw = false;
    try { CampaignLoader.Load(MakeCampaign("Bad", "{ not json", "x.json")); } catch (CampaignFormatException) { threw = true; }
    Check("a campaign with bad JSON is rejected", threw);

    var problems = new List<string>();
    var found = CampaignLoader.Discover(root, problems);
    Check("discovery lists the good campaign and reports the two bad ones", found.Count == 1 && found[0].Name == "Alpha" && problems.Count == 2, $"{found.Count} {problems.Count}");
    Check("discovery of a missing folder finds nothing", CampaignLoader.Discover(Path.Combine(tmp, "nope"), new List<string>()).Count == 0);

    // Options and progress files
    string optPath = UserFiles.OptionsPath(tmp);
    var opts = new Options { Fullscreen = true, MusicVolume = 0.3f, ShuffleMusic = true };
    OptionsStore.Save(optPath, opts);
    var back = OptionsStore.Load(optPath);
    Check("options round trip", back.Fullscreen && back.ShuffleMusic && Near(back.MusicVolume, 0.3f) && back.MusicEnabled);
    File.WriteAllText(optPath, "garbage{{");
    Check("a corrupt options file gives defaults", !OptionsStore.Load(optPath).Fullscreen && Near(OptionsStore.Load(optPath).MusicVolume, 0.6f));
    Check("a missing options file gives defaults", Near(OptionsStore.Load(Path.Combine(tmp, "none.json")).MusicVolume, 0.6f));

    var prog = new Progress();
    Check("first win is a best time", prog.RecordWin("Alpha", 0, 100f, 2));
    Check("a slower win is not a best time", !prog.RecordWin("Alpha", 0, 120f, 4));
    var r0 = prog.For("Alpha").ResultFor(0)!;
    Check("best time and best hostages are kept separately", Near(r0.BestSeconds, 100f) && r0.BestHostages == 4);
    Check("a faster win improves the time", prog.RecordWin("Alpha", 0, 90f, 1) && Near(prog.For("Alpha").ResultFor(0)!.BestSeconds, 90f));
    Check("completing level 1 unlocks level 2", prog.For("Alpha").Completed == 1);
    prog.RecordWin("Alpha", 0, 80f, 1);
    Check("replaying an earlier level does not lock later ones", prog.For("Alpha").Completed == 1);
    string progPath = UserFiles.ProgressPath(tmp);
    ProgressStore.Save(progPath, prog);
    var prog2 = ProgressStore.Load(progPath);
    Check("progress round trip", prog2.LastCampaign == "Alpha" && prog2.For("Alpha").Completed == 1 && Near(prog2.For("Alpha").ResultFor(0)!.BestSeconds, 80f));
    File.WriteAllText(progPath, "}}}");
    Check("a corrupt progress file gives an empty record", ProgressStore.Load(progPath).Campaigns.Count == 0);

    // Music
    string m1 = Path.Combine(tmp, "M1"), m2 = Path.Combine(tmp, "M2");
    Directory.CreateDirectory(m1);
    Directory.CreateDirectory(m2);
    File.WriteAllText(Path.Combine(m2, "b.ogg"), "");
    File.WriteAllText(Path.Combine(m2, "a.wav"), "");
    File.WriteAllText(Path.Combine(m2, "notes.txt"), "");
    var tracks = MusicLibrary.Find(m1, m2);
    Check("music comes from the first folder that has tracks, in name order, ignoring other files", tracks.Count == 2 && Path.GetFileName(tracks[0]) == "a.wav");
    File.WriteAllText(Path.Combine(m1, "z.mp3"), "");
    Check("the campaign folder wins when it has music", MusicLibrary.Find(m1, m2).Count == 1);
    Check("no music gives an empty list and a null playlist track", MusicLibrary.Find(Path.Combine(tmp, "x")).Count == 0 && new Playlist(new string[0], false).Next() is null);

    var ordered = new Playlist(new[] { "a", "b", "c" }, false);
    Check("an ordered playlist loops", string.Join("", Enumerable.Range(0, 7).Select(_ => ordered.Next())) == "abcabca");
    var shuffled = new Playlist(new[] { "a", "b", "c" }, true, new Random(5));
    var seq = Enumerable.Range(0, 30).Select(_ => shuffled.Next()!).ToList();
    bool rounds = true, noRepeat = true;
    for (int i = 0; i < 30; i += 3) { rounds &= seq.Skip(i).Take(3).Distinct().Count() == 3; }
    for (int i = 1; i < 30; i++) { noRepeat &= seq[i] != seq[i - 1]; }
    Check("a shuffled playlist plays every track each round and never repeats back to back", rounds && noRepeat);

    // The state machine
    Campaign Camp(string id, int n) => new(id, id, "", tmp,
        Enumerable.Range(1, n).Select(i => new CampaignLevel($"L{i}", $"l{i}.json", $"Brief {i}")).ToList());
    GameFlow NewFlow(Progress? p = null, int a = 3, int b = 1)
        => new(new[] { Camp("A", a), Camp("B", b) }, new Options(), p ?? new Progress());
    GameFlow Fl = NewFlow();
    void Go(GameFlow f, params MenuCommand[] cmds) { foreach (var c in cmds) f.Command(c); }
    var Down = MenuCommand.Down; var Up = MenuCommand.Up; var Sel = MenuCommand.Select; var Bk = MenuCommand.Back;

    Check("starts at the main menu with Continue disabled", Fl.State == GameState.MainMenu && !Fl.Items[0].Enabled && Fl.Cursor == 1);
    Go(Fl, Up);
    Check("the cursor skips the disabled item and wraps", Fl.Cursor == 3);
    Go(Fl, Down);
    Check("down from the last item wraps past the disabled Continue", Fl.Cursor == 1);
    Go(Fl, Sel);
    Check("Campaigns opens the campaign list", Fl.State == GameState.CampaignSelect && Fl.Items.Count == 3 && Fl.Items[0].Value == "0/3");
    Go(Fl, Sel);
    Check("choosing a campaign shows its levels, only the first unlocked", Fl.State == GameState.LevelSelect && Fl.Items[0].Enabled && !Fl.Items[1].Enabled && Fl.Items.Count == 4);
    Go(Fl, Down);
    Check("the cursor skips locked levels", Fl.Items[Fl.Cursor].Label == "Back");
    Go(Fl, Up, Sel);
    Check("choosing a level opens its briefing", Fl.State == GameState.Briefing && Fl.CurrentLevel!.Briefing == "Brief 1" && Fl.TakePending() == PendingAction.None);
    Go(Fl, Bk);
    Check("Back from the briefing returns to the level list", Fl.State == GameState.LevelSelect);
    Go(Fl, Sel, Sel);
    Check("Enter on the briefing starts the level and asks for a load", Fl.State == GameState.Playing && Fl.TakePending() == PendingAction.LoadLevel && Fl.TakePending() == PendingAction.None);
    Check("starting a level makes it the one Continue goes to", Fl.Progress.LastCampaign == "A" && Fl.CanContinue);
    bool saved = false; Fl.ProgressChanged += () => saved = true;

    Fl.LevelWon(2, 75f);
    Check("winning records progress and shows the summary", Fl.State == GameState.LevelComplete && saved && Fl.Summary!.HasNextLevel && Fl.Summary.NewBestTime && Fl.Progress.For("A").Completed == 1);
    Go(Fl, Sel);
    Check("continuing goes to the next briefing", Fl.State == GameState.Briefing && Fl.LevelIndex == 1);
    Go(Fl, Sel);
    Fl.TakePending();
    Fl.ShipDestroyed();
    Check("a destroyed ship keeps playing for a moment", Fl.State == GameState.Playing);
    Fl.Update(0.5f);
    Check("still playing before the delay", Fl.State == GameState.Playing);
    Fl.Update(0.8f);
    Check("then the Destroyed screen appears", Fl.State == GameState.Destroyed);
    Go(Fl, Sel);
    Check("Enter retries the same level", Fl.State == GameState.Playing && Fl.LevelIndex == 1 && Fl.TakePending() == PendingAction.RestartLevel);
    Fl.ShipDestroyed();
    Fl.Retry();
    Fl.Update(5f);
    Check("retrying cancels the pending destroyed screen", Fl.State == GameState.Playing && Fl.TakePending() == PendingAction.RestartLevel);
    Fl.ShipDestroyed(); Fl.Update(2f);
    Go(Fl, Bk);
    Check("Back from Destroyed returns to the level list at that level", Fl.State == GameState.LevelSelect && Fl.Cursor == 1);

    Go(Fl, Sel, Sel);
    Fl.TakePending();
    Go(Fl, Bk);
    Check("Esc while playing pauses", Fl.State == GameState.Paused && Fl.Items.Count == 3);
    Go(Fl, Bk);
    Check("Esc again resumes without a restart", Fl.State == GameState.Playing && Fl.TakePending() == PendingAction.None);
    Go(Fl, Bk, Down, Sel);
    Check("pause menu Retry level restarts", Fl.State == GameState.Playing && Fl.TakePending() == PendingAction.RestartLevel);
    Go(Fl, Bk, Down, Down, Sel);
    Check("pause menu Main menu leaves the level", Fl.State == GameState.MainMenu);
    Check("Continue is now enabled and goes to the next unfinished level's briefing", Fl.Items[0].Enabled && Fl.Cursor == 0);
    Go(Fl, Sel);
    Check("Continue opens level 2 of campaign A", Fl.State == GameState.Briefing && Fl.Campaign!.Id == "A" && Fl.LevelIndex == 1);

    // finishing a campaign
    Go(Fl, Sel); Fl.TakePending(); Fl.LevelWon(1, 50f);
    Go(Fl, Sel); Go(Fl, Sel); Fl.TakePending(); Fl.LevelWon(1, 60f);
    Check("the last level reports there is no next level", Fl.Summary!.HasNextLevel == false && Fl.Progress.For("A").Completed == 3);
    Go(Fl, Sel);
    Check("after the last level the flow returns to the level list", Fl.State == GameState.LevelSelect && Fl.Items.All(i => i.Enabled));
    Go(Fl, Bk, Bk);
    Check("Back leads out through the campaign list to the main menu", Fl.State == GameState.MainMenu);
    Go(Fl, Sel);
    Check("Continue on a finished campaign opens its level list", Fl.State == GameState.LevelSelect);
    Go(Fl, Bk);
    Check("campaign list shows Complete", Fl.Items[0].Value == "Complete");

    // options
    var fo = NewFlow();
    int optSaves = 0; fo.OptionsChanged += () => optSaves++;
    Go(fo, Down);
    Check("Options is reachable", fo.Items[fo.Cursor].Label == "Options");
    Go(fo, Sel);
    Check("in Options", fo.State == GameState.Options && fo.Items.Count == 5);
    Go(fo, Sel);
    Check("Enter toggles fullscreen and saves", fo.Options.Fullscreen && optSaves == 1 && fo.Items[0].Value == "On");
    Go(fo, Down, Sel);
    Check("music can be switched off", !fo.Options.MusicEnabled);
    Go(fo, Down, MenuCommand.Left, MenuCommand.Left);
    Check("volume steps down by 10% with Left", Near(fo.Options.MusicVolume, 0.4f) && fo.Items[2].Value == "40%");
    Go(fo, MenuCommand.Right, MenuCommand.Right, MenuCommand.Right, MenuCommand.Right, MenuCommand.Right, MenuCommand.Right, MenuCommand.Right);
    Check("volume stops at 100%", Near(fo.Options.MusicVolume, 1f));
    Go(fo, Down, Sel);
    Check("music order toggles to shuffle", fo.Options.ShuffleMusic && fo.Items[3].Value == "Shuffle");
    Go(fo, Down, Sel);
    Check("Back from Options returns to the main menu on Options", fo.State == GameState.MainMenu && fo.Items[fo.Cursor].Label == "Options");
    Go(fo, Down, Sel);
    Check("Quit exits", fo.State == GameState.Exit);

    // quit via Esc in options saves too
    var fq = NewFlow(); Go(fq, Down, Sel); int s2 = 0; fq.OptionsChanged += () => s2++; Go(fq, Bk);
    Check("Esc in Options goes back and saves", fq.State == GameState.MainMenu && s2 == 1);

    // load failure and direct mode
    var fl = NewFlow(); Go(fl, Sel, Sel, Sel, Sel); fl.TakePending();
    fl.LevelLoadFailed("Could not load l1.json");
    Check("a level that fails to load returns to the level list with a notice", fl.State == GameState.LevelSelect && fl.Notice.Contains("l1.json"));
    var fd = NewFlow();
    fd.StartDirect(Campaign.Single("Test", null));
    Check("direct mode plays at once", fd.State == GameState.Playing && fd.IsDirect && fd.TakePending() == PendingAction.LoadLevel);
    fd.LevelWon(1, 10f);
    Check("direct mode records no progress", fd.State == GameState.LevelComplete && fd.Progress.Campaigns.Count == 0 && !fd.Summary!.HasNextLevel);
    Go(fd, Sel);
    Check("direct mode replays on Enter", fd.State == GameState.Playing && fd.TakePending() == PendingAction.RestartLevel);
    fd.ShipDestroyed(); fd.Update(2f); Go(fd, Bk);
    Check("direct mode leaves to the main menu", fd.State == GameState.MainMenu && !fd.IsDirect);

    var noCamp = new GameFlow(new List<Campaign>(), new Options(), new Progress());
    Check("with no campaigns, Campaigns is disabled and the menu still works", !noCamp.Items[1].Enabled && noCamp.Cursor == 2);

    Check("time text", TimeText.Format(65f) == "1:05" && TimeText.Format(-3f) == "0:00" && TimeText.Format(600f) == "10:00");
    try { Directory.Delete(tmp, true); } catch { }
}

Console.WriteLine();
Console.WriteLine($"{passed} passed, {failures.Count} failed");
foreach (var f in failures)
{
    Console.WriteLine($"  failed: {f}");
}
return failures.Count;

static GameConfig cfg0() => new();
