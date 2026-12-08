using Freuds.Core.Events;

namespace Freuds.Core.Model;

public enum MotherShipPhase
{
    /// <summary>Not on screen.</summary>
    Away,

    /// <summary>Arrived above the ship and following it sideways.</summary>
    Hovering,

    /// <summary>Pulling the ship up into its dock.</summary>
    Capturing,

    /// <summary>Holding the ship while hostages are delivered and the ship is refuelled.</summary>
    Docked,

    /// <summary>Flying off with the ship. The level is won when it has gone.</summary>
    Departing,
}

/// <summary>
/// The player's mother ship. It appears when the ship flies above the highest terrain and follows it
/// sideways. If the ship carries hostages (or nothing is left to rescue) it grabs the ship, takes the
/// hostages, refuels it and restocks bombs and shield. If hostages are still to be rescued it puts the ship
/// back out, otherwise it flies away with the ship and the level is won.
/// </summary>
public sealed class MotherShip : ScreenElement
{
    private float _timer;
    private float _speed;
    private bool _rearmed = true;
    private float _rearmTimer;

    public MotherShipPhase Phase { get; private set; } = MotherShipPhase.Away;

    public bool Visible => Phase != MotherShipPhase.Away;

    /// <summary>Where the ship sits while docked, relative to the mother ship's centre.</summary>
    public Vec2 DockOffset { get; private set; }

    public MotherShip(GameConfig config)
    {
        Radius = config.MotherShipHalfWidth;
        DockOffset = new Vec2(0f, config.MotherShipHalfHeight + config.ShipRadius + 6f);
    }

    public void Reset(GameConfig config)
    {
        Phase = MotherShipPhase.Away;
        _timer = 0f;
        _speed = 0f;
        _rearmed = true;
        _rearmTimer = 0f;
        Position = Vec2.Zero;
        Radius = config.MotherShipHalfWidth;
        DockOffset = new Vec2(0f, config.MotherShipHalfHeight + config.ShipRadius + 6f);
    }

    /// <summary>Height of the mother ship's centre while it hovers.</summary>
    public float HoverY(World world)
    {
        var cfg = world.Config;
        float trigger = world.Terrain.HighestTerrainY - cfg.MotherShipMargin;
        return MathF.Max(cfg.MotherShipHalfHeight + 10f, trigger - cfg.MotherShipHoverHeight);
    }

    public override void Update(float dt, World world)
    {
        var ship = world.Player;
        var cfg = world.Config;

        if (!cfg.MotherShipEnabled)
        {
            return;
        }

        switch (Phase)
        {
            case MotherShipPhase.Away:
                if ((ship.State == ShipState.Flying || ship.State == ShipState.Landed) && world.AtMotherShipHeight)
                {
                    Phase = MotherShipPhase.Hovering;
                    Position = new Vec2(ship.Position.X, HoverY(world) - cfg.MotherShipArriveDistance);
                    _rearmTimer = 0f;
                }
                break;

            case MotherShipPhase.Hovering:
                UpdateHovering(dt, world);
                break;

            case MotherShipPhase.Capturing:
                UpdateCapturing(dt, world);
                break;

            case MotherShipPhase.Docked:
                _timer += dt;
                if (_timer >= cfg.MotherShipDockTime)
                {
                    if (world.HostagesToRescue == 0)
                    {
                        Phase = MotherShipPhase.Departing;
                        _timer = 0f;
                        _speed = 0f;
                    }
                    else
                    {
                        // Hostages are still waiting, so the ship goes back out with a gentle push.
                        ship.Release(ship.Position, new Vec2(0f, cfg.MotherShipReleaseSpeed));
                        Phase = MotherShipPhase.Hovering;
                        _rearmed = false;
                        _rearmTimer = 0f;
                        world.Events.Publish(new ShipReleasedEvent());
                    }
                }
                break;

            case MotherShipPhase.Departing:
                _timer += dt;
                _speed += cfg.MotherShipDepartAccel * dt;
                Position = new Vec2(Position.X, Position.Y - _speed * dt);
                ship.Carry(Position + DockOffset);
                if (_timer >= cfg.MotherShipDepartTime)
                {
                    world.Win();
                }
                break;
        }
    }

    private void UpdateHovering(float dt, World world)
    {
        var ship = world.Player;
        var cfg = world.Config;

        if (ship.State == ShipState.Crashed || !world.AtMotherShipHeight)
        {
            Phase = MotherShipPhase.Away;
            _rearmed = true;
            return;
        }

        // After handing the ship back, the mother ship waits until it has left the top before it grabs again.
        _rearmTimer += dt;
        if (!_rearmed && _rearmTimer >= cfg.MotherShipRearmTime)
        {
            _rearmed = true;
        }

        float dx = world.Terrain.WrapDelta(Position.X, ship.Position.X);
        float step = MathF.Min(MathF.Abs(dx), cfg.MotherShipTrackSpeed * dt);
        float x = world.Terrain.WrapX(Position.X + MathF.Sign(dx) * step);
        float targetY = HoverY(world);
        float y = Position.Y < targetY ? MathF.Min(targetY, Position.Y + cfg.MotherShipArriveSpeed * dt) : targetY;
        Position = new Vec2(x, y);

        bool inPlace = MathF.Abs(y - targetY) < 0.5f && MathF.Abs(dx) <= cfg.MotherShipCaptureWidth;
        bool wantsShip = ship.Hostages > 0 || world.HostagesToRescue == 0;
        if (_rearmed && inPlace && wantsShip && ship.State == ShipState.Flying)
        {
            ship.BeginCapture();
            Phase = MotherShipPhase.Capturing;
            world.Events.Publish(new ShipCapturedEvent());
        }
    }

    private void UpdateCapturing(float dt, World world)
    {
        var ship = world.Player;
        var cfg = world.Config;

        var dock = Position + DockOffset;
        float dx = world.Terrain.WrapDelta(ship.Position.X, dock.X);
        float dy = dock.Y - ship.Position.Y;
        float distance = MathF.Sqrt(dx * dx + dy * dy);
        float step = cfg.MotherShipPullSpeed * dt;

        if (distance <= step || distance < 1f)
        {
            ship.Carry(dock);
            Phase = MotherShipPhase.Docked;
            _timer = 0f;
            world.DeliverHostages();
            return;
        }

        var next = new Vec2(ship.Position.X + dx / distance * step, ship.Position.Y + dy / distance * step);
        ship.Carry(new Vec2(world.Terrain.WrapX(next.X), next.Y));
    }
}
