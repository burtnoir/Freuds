using Freuds.Core;
using Freuds.Core.Events;
using Freuds.Core.Levels;
using Freuds.Core.Model;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Freuds.Game;

/// <summary>
/// Draws the model with placeholder shapes. On every tick it rebuilds its sprites from the model's
/// collections of moving things. The model never sends messages to the view.
/// </summary>
public sealed class GameView
{
    private readonly World _world;
    private readonly Texture2D _pixel;
    private readonly int _viewW;
    private readonly int _viewH;
    private readonly SpritePool _sprites = new();

    private readonly LevelData? _level;
    private readonly Texture2D?[] _tilesets;

    private readonly Texture2D?[] _images;
    private float _camCenterX;
    private float _camScrollX; // never wraps, so parallax does not jump at the world seam
    private bool _scrollReady;
    private float _camY;
    private bool _camReady;

    /// <param name="level">Optional imported level, used for background art and unit markers.</param>
    /// <param name="tilesets">One texture per tileset in the level. An entry may be null if its image is missing.</param>
    public GameView(EventManager events, World world, Texture2D pixel, int viewWidth, int viewHeight,
        LevelData? level = null, Texture2D?[]? tilesets = null, Texture2D?[]? images = null)
    {
        _level = level;
        _tilesets = tilesets ?? Array.Empty<Texture2D?>();
        _images = images ?? Array.Empty<Texture2D?>();
        _world = world;
        _pixel = pixel;
        _viewW = viewWidth;
        _viewH = viewHeight;

        // The model subscribed first, so by the time this runs the model has finished its update.
        events.Subscribe<TickEvent>(_ => Rebuild());
        Rebuild();
    }

    private void Rebuild()
    {
        var player = _world.Player;

        _sprites.Reset();

        foreach (var prison in _world.Prisons)
        {
            var sprite = _sprites.Next();
            sprite.Kind = SpriteKind.Prison;
            sprite.Position = prison.Position;
            sprite.Radius = prison.Radius;
        }

        foreach (var dump in _world.FuelDumps)
        {
            var sprite = _sprites.Next();
            sprite.Kind = SpriteKind.FuelDump;
            sprite.Position = dump.Position;
            sprite.Radius = dump.Radius;
            sprite.Amount = dump.Capacity > 0f ? dump.Fuel / dump.Capacity : 0f;
            sprite.Active = dump.Refuelling;
            sprite.Target = player.Position;
        }

        foreach (var hostage in _world.Hostages)
        {
            var sprite = _sprites.Next();
            sprite.Kind = SpriteKind.Hostage;
            sprite.Position = hostage.Position;
            sprite.Radius = hostage.Radius;
            sprite.Amount = hostage.Direction != 0 ? 1f : 0f;
        }

        foreach (var turret in _world.GunTurrets)
        {
            var sprite = _sprites.Next();
            sprite.Kind = SpriteKind.GunTurret;
            sprite.Position = turret.Position;
            sprite.Radius = turret.Radius;
            sprite.Angle = turret.Angle;
            sprite.Mount = turret.MountAngle;
            sprite.Active = turret.Tracking;
        }

        foreach (var launcher in _world.Launchers)
        {
            var sprite = _sprites.Next();
            sprite.Kind = SpriteKind.Launcher;
            sprite.Position = launcher.Position;
            sprite.Radius = launcher.Radius;
        }

        foreach (var flyer in _world.Flyers)
        {
            var sprite = _sprites.Next();
            sprite.Kind = SpriteKind.Flyer;
            sprite.Position = flyer.Position;
            sprite.Radius = flyer.Radius;
            sprite.Angle = flyer.Angle;
            sprite.Mount = flyer.AimAngle;
            sprite.Thrusting = flyer.Thrusting;
            sprite.Amount = flyer.Kind == FlyerKind.Launcher ? 1f : 0f;
            sprite.Active = flyer.State == FlyerState.Attack;
        }

        foreach (var volcano in _world.Volcanoes)
        {
            var sprite = _sprites.Next();
            sprite.Kind = SpriteKind.Volcano;
            sprite.Position = volcano.Position;
            sprite.Radius = volcano.Radius;
            sprite.Active = volcano.Active;
        }

        foreach (var field in _world.FieldUnits)
        {
            var sprite = _sprites.Next();
            sprite.Kind = SpriteKind.Field;
            sprite.Position = field.Position;
            sprite.Radius = field.Radius;
            sprite.Range = field.Range;
            sprite.Repels = field.Repels;
            sprite.Active = field.Active;
        }

        foreach (var missile in _world.Missiles)
        {
            var sprite = _sprites.Next();
            sprite.Kind = SpriteKind.Missile;
            sprite.Position = missile.Position;
            sprite.Radius = missile.Radius;
            sprite.Angle = missile.Angle;
        }

        foreach (var shot in _world.EnemyBolts)
        {
            var sprite = _sprites.Next();
            sprite.Kind = SpriteKind.EnemyBolt;
            sprite.Position = shot.Position;
            sprite.Radius = shot.Radius;
        }

        var ship = _sprites.Next();
        ship.Kind = SpriteKind.Ship;
        ship.Position = player.Position;
        ship.Angle = player.Angle;
        ship.Thrusting = player.Thrusting;
        ship.ThrustLevel = player.ThrustLevel;
        ship.ShieldUp = player.ShieldUp;
        ship.Radius = player.Radius;
        ship.ShipLook = player.State switch
        {
            ShipState.Landed => ShipLook.Landed,
            ShipState.Crashed => ShipLook.Crashed,
            ShipState.Captured => ShipLook.Captured,
            _ => ShipLook.Flying,
        };

        foreach (var bomb in _world.Bombs)
        {
            var sprite = _sprites.Next();
            sprite.Kind = SpriteKind.Bomb;
            sprite.Position = bomb.Position;
            sprite.Radius = bomb.Radius;
        }

        foreach (var blast in _world.Blasts)
        {
            var sprite = _sprites.Next();
            sprite.Kind = SpriteKind.Blast;
            sprite.Position = blast.Position;
            sprite.Radius = blast.Radius;
            sprite.Amount = blast.Progress;
        }

        if (_world.MotherShip.Visible)
        {
            var mother = _world.MotherShip;
            var sprite = _sprites.Next();
            sprite.Kind = SpriteKind.MotherShip;
            sprite.Position = mother.Position;
            sprite.Radius = mother.Radius;
            sprite.Target = player.Position;
            sprite.Active = mother.Phase is MotherShipPhase.Capturing or MotherShipPhase.Docked;
            sprite.Amount = mother.Phase == MotherShipPhase.Docked ? 1f : 0f;
        }

        foreach (var bolt in _world.Bolts)
        {
            var sprite = _sprites.Next();
            sprite.Kind = SpriteKind.Bolt;
            sprite.Position = bolt.Position;
            sprite.Angle = bolt.Angle;
        }

        // Horizontal scrolling follows the ship round the looping world. Vertical scrolling stops at the
        // lowest ground, and stops again once the ship is high enough for the mother ship to appear.
        float previousX = _camCenterX;
        _camCenterX = player.Position.X;
        _camScrollX = _scrollReady ? _camScrollX + _world.Terrain.WrapDelta(previousX, _camCenterX) : _camCenterX;
        _scrollReady = true;
        if (!_camReady || !_world.AtMotherShipHeight)
        {
            float target = player.Position.Y - _viewH / 2f;
            float lowest = _world.Terrain.HeightPx - _viewH;
            _camY = MathF.Min(target, lowest);
            _camReady = true;
        }
    }

    public void Draw(SpriteBatch batch)
    {
        DrawImages(batch);
        DrawBackground(batch);
        if (!HasArt)
        {
            DrawTerrain(batch);
        }
        DrawUnitMarkers(batch);

        for (int i = 0; i < _sprites.Count; i++)
        {
            var sprite = _sprites[i];
            switch (sprite.Kind)
            {
                case SpriteKind.Ship:
                    DrawShip(batch, sprite);
                    break;
                case SpriteKind.Bolt:
                    DrawBolt(batch, sprite);
                    break;
                case SpriteKind.Prison:
                    DrawPrison(batch, sprite);
                    break;
                case SpriteKind.FuelDump:
                    DrawFuelDump(batch, sprite);
                    break;
                case SpriteKind.Hostage:
                    DrawHostage(batch, sprite);
                    break;
                case SpriteKind.GunTurret:
                    DrawGunTurret(batch, sprite);
                    break;
                case SpriteKind.Launcher:
                    DrawLauncher(batch, sprite);
                    break;
                case SpriteKind.Field:
                    DrawField(batch, sprite);
                    break;
                case SpriteKind.Missile:
                    DrawMissile(batch, sprite);
                    break;
                case SpriteKind.EnemyBolt:
                    DrawEnemyBolt(batch, sprite);
                    break;
                case SpriteKind.Flyer:
                    DrawFlyer(batch, sprite);
                    break;
                case SpriteKind.Volcano:
                    DrawVolcano(batch, sprite);
                    break;
                case SpriteKind.Bomb:
                    DrawBomb(batch, sprite);
                    break;
                case SpriteKind.Blast:
                    DrawBlast(batch, sprite);
                    break;
                case SpriteKind.MotherShip:
                    DrawMotherShip(batch, sprite);
                    break;
            }
        }

        DrawHud(batch);
    }

    // With imported art the picture shows the ground, so the placeholder terrain blocks are only drawn without it.
    private bool HasArt => _level is { Background.Count: > 0 } && _tilesets.Any(t => t is not null);

    private void DrawImages(SpriteBatch batch)
    {
        if (_level is null)
        {
            return;
        }

        for (int i = 0; i < _level.Images.Count && i < _images.Length; i++)
        {
            if (_images[i] is not { } texture)
            {
                continue;
            }

            var img = _level.Images[i];
            float w = texture.Width;
            float h = texture.Height;
            float x = img.OffsetX - (_camScrollX - _viewW / 2f) * img.ParallaxX;
            float y = img.OffsetY - _camY * img.ParallaxY;
            var colour = Color.White * img.Opacity;

            if (img.RepeatX)
            {
                x -= MathF.Ceiling(x / w) * w;
                if (x > 0) x -= w;
            }
            if (img.RepeatY)
            {
                y -= MathF.Ceiling(y / h) * h;
                if (y > 0) y -= h;
            }

            for (float py = y; py < _viewH; py += h)
            {
                for (float px = x; px < _viewW; px += w)
                {
                    batch.Draw(texture, new Rectangle((int)MathF.Round(px), (int)MathF.Round(py), (int)w, (int)h), colour);
                    if (!img.RepeatX) break;
                }
                if (!img.RepeatY) break;
            }
        }
    }

    private void DrawBackground(SpriteBatch batch)
    {
        if (_level is null)
        {
            return;
        }

        var terrain = _world.Terrain;
        float left = _camCenterX - _viewW / 2f;

        foreach (var tile in _level.Background)
        {
            if (tile.Tileset >= _tilesets.Length || _tilesets[tile.Tileset] is not { } texture)
            {
                continue;
            }

            if (tile.Y + tile.Height < _camY || tile.Y > _camY + _viewH)
            {
                continue;
            }

            // The world loops, so find where this tile appears nearest the camera.
            float dx = terrain.WrapDelta(_camCenterX, tile.X + tile.Width / 2f) - tile.Width / 2f;
            float x = _viewW / 2f + dx;
            if (x + tile.Width < 0 || x > _viewW)
            {
                continue;
            }

            var set = _level.Tilesets[tile.Tileset];
            int srcX = tile.TileIndex % set.Columns * set.TileWidth;
            int srcY = tile.TileIndex / set.Columns * set.TileHeight;

            var effects = SpriteEffects.None;
            if (tile.FlipHorizontal)
            {
                effects |= SpriteEffects.FlipHorizontally;
            }
            if (tile.FlipVertical)
            {
                effects |= SpriteEffects.FlipVertically;
            }

            batch.Draw(
                texture,
                new Rectangle((int)MathF.Round(x), (int)MathF.Round(tile.Y - _camY), (int)tile.Width, (int)tile.Height),
                new Rectangle(srcX, srcY, set.TileWidth, set.TileHeight),
                Color.White,
                0f,
                new Vector2(0f, 0f),
                effects,
                0f);
        }
    }

    /// <summary>Placeholder markers for spawn points until each unit has its own art and behaviour.</summary>
    private void DrawUnitMarkers(SpriteBatch batch)
    {
        if (_level is null)
        {
            return;
        }

        foreach (var unit in _level.Units)
        {
            float x = ScreenX(unit.Position.X);
            float y = ScreenY(unit.Position.Y);
            if (x < -20 || x > _viewW + 20 || y < -20 || y > _viewH + 20)
            {
                continue;
            }

            // These are real objects now, drawn from the model.
            if (unit.Type is UnitType.Prison or UnitType.FuelDump or UnitType.GunTurret or UnitType.Launcher or UnitType.Graviton or UnitType.Repulsor
                or UnitType.FlyingTurret or UnitType.FlyingLauncher or UnitType.Volcano)
            {
                continue;
            }

            var color = unit.Type switch
            {
                UnitType.Prison => Color.LimeGreen,
                UnitType.FuelDump => Color.Cyan,
                UnitType.Graviton or UnitType.Repulsor => Color.Magenta,
                UnitType.Volcano => Color.Orange,
                _ => Color.Red,
            };
            batch.Draw(_pixel, new Rectangle((int)x - 6, (int)y - 6, 12, 12), color);
        }
    }

    private float ScreenX(float worldX) => _viewW / 2f + _world.Terrain.WrapDelta(_camCenterX, worldX);

    private float ScreenY(float worldY) => worldY - _camY;

    private void DrawTerrain(SpriteBatch batch)
    {
        var terrain = _world.Terrain;
        int size = (int)terrain.CellSize;
        float left = _camCenterX - _viewW / 2f;

        int colMin = (int)MathF.Floor(left / size);
        int colMax = (int)MathF.Floor((left + _viewW) / size);
        int rowMin = Math.Max(0, (int)MathF.Floor(_camY / size));
        int rowMax = Math.Min(terrain.Rows - 1, (int)MathF.Floor((_camY + _viewH) / size));

        var fill = new Color(70, 74, 92);
        var edge = new Color(150, 160, 190);

        for (int col = colMin; col <= colMax; col++)
        {
            for (int row = rowMin; row <= rowMax; row++)
            {
                if (!terrain.IsSolidCell(col, row))
                {
                    continue;
                }

                int x = (int)MathF.Round(col * size - left);
                int y = (int)MathF.Round(row * size - _camY);
                batch.Draw(_pixel, new Rectangle(x, y, size, size), fill);

                if (!terrain.IsSolidCell(col, row - 1))
                {
                    batch.Draw(_pixel, new Rectangle(x, y, size, 3), edge);
                }
            }
        }
    }

    private void DrawShip(SpriteBatch batch, Sprite sprite)
    {
        float r = _world.Config.ShipRadius;
        var color = sprite.ShipLook switch
        {
            ShipLook.Landed => Color.LimeGreen,
            ShipLook.Crashed => Color.Red,
            ShipLook.Captured => Color.Cyan,
            _ => Color.White,
        };

        var centre = new Vector2(ScreenX(sprite.Position.X), ScreenY(sprite.Position.Y));
        var nose = centre + Rotate(new Vector2(0f, -r * 1.3f), sprite.Angle);
        var left = centre + Rotate(new Vector2(-r * 0.9f, r), sprite.Angle);
        var right = centre + Rotate(new Vector2(r * 0.9f, r), sprite.Angle);

        DrawLine(batch, nose, left, color, 2f);
        DrawLine(batch, left, right, color, 2f);
        DrawLine(batch, right, nose, color, 2f);

        if (sprite.ShieldUp)
        {
            DrawRing(batch, centre, r * 1.9f, new Color(90, 190, 255), 2f);
        }

        if (sprite.Thrusting)
        {
            var baseMid = centre + Rotate(new Vector2(0f, r), sprite.Angle);
            var flame = centre + Rotate(new Vector2(0f, r * (1f + 1.2f * sprite.ThrustLevel)), sprite.Angle);
            DrawLine(batch, baseMid, flame, Color.Orange, 4f);
        }
    }

    private void DrawBolt(SpriteBatch batch, Sprite sprite)
    {
        float size = _world.Config.BoltRadius * 2f;
        float x = ScreenX(sprite.Position.X) - size / 2f;
        float y = ScreenY(sprite.Position.Y) - size / 2f;
        batch.Draw(_pixel, new Rectangle((int)x, (int)y, (int)size, (int)size), Color.Yellow);
    }

    private void DrawPrison(SpriteBatch batch, Sprite sprite)
    {
        int size = (int)(sprite.Radius * 2f);
        int x = (int)(ScreenX(sprite.Position.X) - sprite.Radius);
        int y = (int)(ScreenY(sprite.Position.Y) - sprite.Radius);
        batch.Draw(_pixel, new Rectangle(x, y, size, size), new Color(90, 90, 100));
        batch.Draw(_pixel, new Rectangle(x + 3, y + 3, size - 6, size - 6), new Color(30, 30, 40));
        for (int bar = 8; bar < size - 4; bar += 8)
        {
            batch.Draw(_pixel, new Rectangle(x + bar, y + 3, 3, size - 6), new Color(170, 170, 185));
        }
    }

    private void DrawFuelDump(SpriteBatch batch, Sprite sprite)
    {
        int size = (int)(sprite.Radius * 2f);
        float cx = ScreenX(sprite.Position.X);
        float cy = ScreenY(sprite.Position.Y);
        int x = (int)(cx - sprite.Radius);
        int y = (int)(cy - sprite.Radius);
        batch.Draw(_pixel, new Rectangle(x, y, size, size), new Color(80, 60, 50));

        // The core is red while there is fuel and shrinks as it runs out.
        int core = sprite.Amount > 0f ? Math.Max(4, (int)((size - 8) * (0.4f + 0.6f * sprite.Amount))) : 6;
        var coreColor = sprite.Amount > 0f ? new Color(230, 50, 40) : new Color(70, 70, 70);
        batch.Draw(_pixel, new Rectangle((int)cx - core / 2, (int)cy - core / 2, core, core), coreColor);

        if (sprite.Active)
        {
            var ship = new Vector2(ScreenX(sprite.Target.X), ScreenY(sprite.Target.Y));
            DrawLine(batch, new Vector2(cx, cy), ship, new Color(230, 90, 60), 3f);
        }
    }

    private void DrawGunTurret(SpriteBatch batch, Sprite sprite)
    {
        var centre = new Vector2(ScreenX(sprite.Position.X), ScreenY(sprite.Position.Y));
        int size = (int)(sprite.Radius * 2f);
        batch.Draw(_pixel, new Rectangle((int)centre.X - size / 2, (int)centre.Y - size / 2, size, size), new Color(100, 55, 55));

        // A foot on the mounting side shows which way the turret is attached.
        var foot = centre + Rotate(new Vector2(0f, sprite.Radius * 1.1f), sprite.Mount);
        DrawLine(batch, centre, foot, new Color(60, 35, 35), 9f);
        var barrel = centre + Rotate(new Vector2(0f, -sprite.Radius * 1.7f), sprite.Angle);
        DrawLine(batch, centre, barrel, sprite.Active ? Color.Red : new Color(190, 150, 150), 5f);
        batch.Draw(_pixel, new Rectangle((int)centre.X - 4, (int)centre.Y - 4, 8, 8), new Color(40, 30, 30));
    }

    private void DrawLauncher(SpriteBatch batch, Sprite sprite)
    {
        float cx = ScreenX(sprite.Position.X);
        float cy = ScreenY(sprite.Position.Y);
        int size = (int)(sprite.Radius * 2f);
        batch.Draw(_pixel, new Rectangle((int)cx - size / 2, (int)cy - size / 2, size, size), new Color(90, 70, 40));
        batch.Draw(_pixel, new Rectangle((int)cx - 4, (int)cy - size / 2 - 8, 8, 16), Color.Orange);
    }

    private void DrawFlyer(SpriteBatch batch, Sprite sprite)
    {
        var centre = new Vector2(ScreenX(sprite.Position.X), ScreenY(sprite.Position.Y));
        float r = sprite.Radius;
        bool launcher = sprite.Amount > 0.5f;
        var body = launcher ? new Color(240, 150, 60) : new Color(230, 70, 70);
        var outline = sprite.Active ? Color.Yellow : body;

        // The same arrow shape as the player's ship, in the enemy's colour.
        var nose = centre + Rotate(new Vector2(0f, -r * 1.3f), sprite.Angle);
        var left = centre + Rotate(new Vector2(-r, r), sprite.Angle);
        var right = centre + Rotate(new Vector2(r, r), sprite.Angle);
        var tail = centre + Rotate(new Vector2(0f, r * 0.5f), sprite.Angle);
        DrawLine(batch, nose, left, outline, 2f);
        DrawLine(batch, nose, right, outline, 2f);
        DrawLine(batch, left, tail, body, 2f);
        DrawLine(batch, right, tail, body, 2f);

        if (sprite.Thrusting)
        {
            DrawLine(batch, tail, centre + Rotate(new Vector2(0f, r * 1.9f), sprite.Angle), Color.Orange, 3f);
        }

        if (!launcher)
        {
            // The gun turns on its own, so show the barrel along its aim.
            var tip = centre + Rotate(new Vector2(0f, -r * 1.9f), sprite.Mount);
            DrawLine(batch, centre, tip, Color.White, 3f);
        }
        else
        {
            batch.Draw(_pixel, new Rectangle((int)centre.X - 3, (int)centre.Y - 3, 6, 6), Color.White);
        }
    }

    private void DrawVolcano(SpriteBatch batch, Sprite sprite)
    {
        float cx = ScreenX(sprite.Position.X);
        float cy = ScreenY(sprite.Position.Y);
        float r = sprite.Radius;
        float baseY = cy + r;

        // A cone built from stacked bars that narrow towards the crater.
        const int rows = 12;
        for (int i = 0; i < rows; i++)
        {
            float t = (float)i / rows;
            float half = r * (1.1f - 0.65f * t);
            int h = (int)(r * 2f / rows) + 1;
            batch.Draw(_pixel, new Rectangle((int)(cx - half), (int)(baseY - (i + 1) * (r * 2f / rows)), (int)(half * 2f), h), new Color(95 - i * 3, 45, 35));
        }

        var glow = sprite.Active ? Color.OrangeRed : new Color(120, 50, 30);
        batch.Draw(_pixel, new Rectangle((int)(cx - r * 0.45f), (int)(cy - r - 3f), (int)(r * 0.9f), 8), glow);
        if (sprite.Active)
        {
            batch.Draw(_pixel, new Rectangle((int)(cx - 4f), (int)(cy - r - 14f), 8, 12), Color.Yellow);
        }
    }

    private void DrawField(SpriteBatch batch, Sprite sprite)
    {
        var colour = sprite.Repels ? new Color(240, 140, 60) : new Color(170, 90, 240);
        float cx = ScreenX(sprite.Position.X);
        float cy = ScreenY(sprite.Position.Y);
        int size = (int)(sprite.Radius * 2f);
        batch.Draw(_pixel, new Rectangle((int)cx - size / 2, (int)cy - size / 2, size, size), colour);
        batch.Draw(_pixel, new Rectangle((int)cx - size / 4, (int)cy - size / 4, size / 2, size / 2), new Color(20, 20, 30));

        if (!sprite.Active)
        {
            return;
        }

        // The field ring shows how far it reaches while the ship is inside it.
        const int segments = 48;
        Vector2 previous = new Vector2(cx + sprite.Range, cy);
        for (int i = 1; i <= segments; i++)
        {
            float a = i * MathF.PI * 2f / segments;
            var next = new Vector2(cx + MathF.Cos(a) * sprite.Range, cy + MathF.Sin(a) * sprite.Range);
            DrawLine(batch, previous, next, colour, 2f);
            previous = next;
        }
    }

    private void DrawRing(SpriteBatch batch, Vector2 centre, float radius, Color colour, float thickness)
    {
        const int segments = 32;
        var previous = new Vector2(centre.X + radius, centre.Y);
        for (int i = 1; i <= segments; i++)
        {
            float a = i * MathF.PI * 2f / segments;
            var next = new Vector2(centre.X + MathF.Cos(a) * radius, centre.Y + MathF.Sin(a) * radius);
            DrawLine(batch, previous, next, colour, thickness);
            previous = next;
        }
    }

    private void DrawBomb(SpriteBatch batch, Sprite sprite)
    {
        int size = (int)(sprite.Radius * 2f) + 2;
        batch.Draw(_pixel, new Rectangle((int)ScreenX(sprite.Position.X) - size / 2, (int)ScreenY(sprite.Position.Y) - size / 2, size, size), Color.Orange);
    }

    private void DrawBlast(SpriteBatch batch, Sprite sprite)
    {
        var centre = new Vector2(ScreenX(sprite.Position.X), ScreenY(sprite.Position.Y));
        float fade = 1f - sprite.Amount;
        float radius = sprite.Radius * (0.5f + 0.5f * sprite.Amount);
        int size = (int)(radius * 2f);
        batch.Draw(_pixel, new Rectangle((int)centre.X - size / 2, (int)centre.Y - size / 2, size, size), Color.Yellow * (0.5f * fade));
        DrawRing(batch, centre, sprite.Radius, Color.OrangeRed * fade, 3f);
    }

    private void DrawMotherShip(SpriteBatch batch, Sprite sprite)
    {
        var cfg = _world.Config;
        float cx = ScreenX(sprite.Position.X);
        float cy = ScreenY(sprite.Position.Y);
        int halfW = (int)sprite.Radius;
        int halfH = (int)cfg.MotherShipHalfHeight;

        if (sprite.Active)
        {
            // Tractor beam down to the ship.
            var ship = new Vector2(ScreenX(sprite.Target.X), ScreenY(sprite.Target.Y));
            var top = new Vector2(cx, cy + halfH);
            var beam = new Color(120, 220, 255);
            DrawLine(batch, top + new Vector2(-24f, 0f), ship + new Vector2(-6f, 0f), beam, 2f);
            DrawLine(batch, top + new Vector2(24f, 0f), ship + new Vector2(6f, 0f), beam, 2f);
        }

        batch.Draw(_pixel, new Rectangle((int)cx - halfW, (int)cy - halfH / 2, halfW * 2, halfH), new Color(110, 115, 140));
        batch.Draw(_pixel, new Rectangle((int)cx - halfW / 2, (int)cy - halfH, halfW, halfH / 2 + 2), new Color(150, 155, 185));
        for (int i = -3; i <= 3; i++)
        {
            batch.Draw(_pixel, new Rectangle((int)cx + i * halfW / 4 - 3, (int)cy - 2, 6, 5), i % 2 == 0 ? Color.Yellow : Color.Magenta);
        }
    }

    private void DrawMissile(SpriteBatch batch, Sprite sprite)
    {
        var centre = new Vector2(ScreenX(sprite.Position.X), ScreenY(sprite.Position.Y));
        var nose = centre + Rotate(new Vector2(0f, -sprite.Radius * 1.8f), sprite.Angle);
        var tail = centre + Rotate(new Vector2(0f, sprite.Radius * 1.8f), sprite.Angle);
        DrawLine(batch, tail, nose, Color.OrangeRed, 5f);
        var flame = centre + Rotate(new Vector2(0f, sprite.Radius * 3.2f), sprite.Angle);
        DrawLine(batch, tail, flame, Color.Yellow, 3f);
    }

    private void DrawEnemyBolt(SpriteBatch batch, Sprite sprite)
    {
        int size = (int)(sprite.Radius * 2f);
        batch.Draw(_pixel, new Rectangle((int)(ScreenX(sprite.Position.X) - size / 2f), (int)(ScreenY(sprite.Position.Y) - size / 2f), size, size), Color.Red);
    }

    private void DrawHostage(SpriteBatch batch, Sprite sprite)
    {
        float x = ScreenX(sprite.Position.X);
        float y = ScreenY(sprite.Position.Y);
        int w = (int)(sprite.Radius * 1.6f);
        int h = (int)(sprite.Radius * 2f);
        batch.Draw(_pixel, new Rectangle((int)x - w / 2, (int)y - h / 2, w, h), Color.LimeGreen);
        batch.Draw(_pixel, new Rectangle((int)x - 2, (int)y - h / 2 - 3, 4, 4), Color.LimeGreen);
    }

    private void DrawHud(SpriteBatch batch)
    {
        var player = _world.Player;
        var cfg = _world.Config;

        // Fuel bar.
        batch.Draw(_pixel, new Rectangle(16, 16, 204, 16), new Color(40, 40, 50));
        int fuelWidth = (int)(200f * player.Fuel / cfg.MaxFuel);
        batch.Draw(_pixel, new Rectangle(18, 18, fuelWidth, 12), Color.Cyan);

        // One pip per bolt, dimmed while that bolt is in flight.
        int inFlight = _world.Bolts.Count;
        for (int i = 0; i < cfg.MaxBolts; i++)
        {
            var pip = i < cfg.MaxBolts - inFlight ? Color.Yellow : new Color(60, 60, 30);
            batch.Draw(_pixel, new Rectangle(16 + i * 10, 40, 8, 8), pip);
        }

        // One green pip per hostage on board, and a dim one per hostage still to rescue on the level.
        int carried = player.Hostages;
        int loose = _world.Hostages.Count;
        for (int i = 0; i < carried; i++)
        {
            batch.Draw(_pixel, new Rectangle(16 + i * 12, 54, 8, 12), Color.LimeGreen);
        }
        for (int i = 0; i < loose; i++)
        {
            batch.Draw(_pixel, new Rectangle(16 + (carried + i) * 12, 54, 8, 12), new Color(40, 90, 40));
        }

        // One orange pip per bomb in stock, and a blue bar for the shield.
        for (int i = 0; i < cfg.BombsMax; i++)
        {
            batch.Draw(_pixel, new Rectangle(16 + i * 16, 72, 12, 12), i < player.Bombs ? Color.Orange : new Color(70, 45, 20));
        }
        batch.Draw(_pixel, new Rectangle(16, 90, 204, 10), new Color(30, 40, 60));
        batch.Draw(_pixel, new Rectangle(18, 92, (int)(200f * player.ShieldEnergy / cfg.ShieldCapacity), 6),
            player.ShieldUp ? new Color(140, 220, 255) : new Color(70, 150, 230));

        if (player.State == ShipState.Crashed)
        {
            var red = new Color(200, 30, 30);
            batch.Draw(_pixel, new Rectangle(0, 0, _viewW, 6), red);
            batch.Draw(_pixel, new Rectangle(0, _viewH - 6, _viewW, 6), red);
            batch.Draw(_pixel, new Rectangle(0, 0, 6, _viewH), red);
            batch.Draw(_pixel, new Rectangle(_viewW - 6, 0, 6, _viewH), red);
        }
    }

    private static Vector2 Rotate(Vector2 v, float angle)
    {
        float cos = MathF.Cos(angle);
        float sin = MathF.Sin(angle);
        return new Vector2(v.X * cos - v.Y * sin, v.X * sin + v.Y * cos);
    }

    private void DrawLine(SpriteBatch batch, Vector2 a, Vector2 b, Color color, float thickness)
    {
        var d = b - a;
        float length = d.Length();
        if (length < 0.01f)
        {
            return;
        }
        float angle = MathF.Atan2(d.Y, d.X);
        batch.Draw(_pixel, a, null, color, angle, new Vector2(0f, 0.5f), new Vector2(length, thickness), SpriteEffects.None, 0f);
    }
}
