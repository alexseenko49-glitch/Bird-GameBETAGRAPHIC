using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Graphics;
using BirdEngine.UI;
using BirdGame.Common;
using BirdGame.World;

namespace BirdGame.UI
{
    public enum MinimapMarkerKind { Player, OtherPlayer, Npc, HostileNpc, Item, Nest, Water, Objective }

    /// <summary>One icon on the minimap / big map. Yaw (radians, same convention as birds: forward = (sin, 0, cos)) is used for player arrows.</summary>
    public struct MinimapMarker
    {
        public Vector3 Position;
        public MinimapMarkerKind Kind;
        /// <summary>Tint; Vector4.Zero = default color for the kind.</summary>
        public Vector4 Color;
        /// <summary>Optional label (other players' names, objectives). Shown on the big map, and on the minimap for players/objectives.</summary>
        public string Label;
        public float Yaw;

        public MinimapMarker(Vector3 position, MinimapMarkerKind kind, string label = null, float yaw = 0f)
        {
            Position = position; Kind = kind; Color = Vector4.Zero; Label = label; Yaw = yaw;
        }
    }

    /// <summary>
    /// Minimap widget (Graphics agent). Circular corner minimap (north-up or rotating with the player) and a full-screen
    /// big map (M key). The world image comes from GameWorld.BuildMinimap (row 0 = MinZ, column 0 = MinX; +Z = north).
    /// Screen convention matches the HUD compass: +Z is up (north) and +X is to the left (west) on a north-up map.
    /// Typical HUD use:
    ///   var r = Minimap.CornerRect(ui, settings.Interface.MinimapPosition);   // RectF.W == 0 when Off
    ///   if (r.W > 0) Minimap.Draw(ui, r, img, player.Position, player.Yaw, settings.Interface.MinimapRotate, settings.Interface.MinimapZoom, markers);
    ///   if (bigMapOpen) Minimap.DrawBigMap(ui, img, player.Position, player.Yaw, markers, time);
    /// All methods allocate nothing per frame (the map texture is created once per MinimapImage).
    /// </summary>
    public static class Minimap
    {
        /// <summary>World radius (m) shown by the corner minimap at zoom 1.</summary>
        public const float BaseRadius = 130f;

        static MinimapImage _img;
        static Texture2D _tex;
        static bool _iconsLoaded;
        static Texture2D _frame, _arrow, _other, _npc, _hostile, _item, _nest, _water;

        /// <summary>Default rect for the corner minimap (top-right or top-left, scaled with the UI). W = 0 when the minimap is off.</summary>
        public static RectF CornerRect(UIRenderer ui, MinimapPosition position)
        {
            if (position == MinimapPosition.Off) return new RectF(0, 0, 0, 0);
            float s = ui.Scale;
            float size = 190f * s, m = 18f * s;
            float x = position == MinimapPosition.Left ? m : ui.Width - m - size;
            return new RectF(x, m, size, size);
        }

        /// <summary>Releases the cached map texture (call when the world changes; a new MinimapImage instance also refreshes it).</summary>
        public static void Invalidate()
        {
            if (_tex != null) { _tex.Dispose(); _tex = null; }
            _img = null;
        }

        static Texture2D MapTexture(MinimapImage img)
        {
            if (img == null || img.Rgba == null || img.Size <= 0) return null;
            if (!ReferenceEquals(img, _img) || _tex == null)
            {
                if (_tex != null) _tex.Dispose();
                _tex = new Texture2D(GLDevice.Gl, img.Size, img.Size, img.Rgba, true, false, false, true);
                _img = img;
            }
            return _tex;
        }

        static void LoadIcons(UIRenderer ui)
        {
            if (_iconsLoaded) return;
            _iconsLoaded = true;
            var a = ui.Assets;
            if (a == null) return;
            try
            {
                _frame = a.OptionalTexture("textures/ui/minimap/frame.png", false);
                _arrow = a.OptionalTexture("textures/ui/minimap/player_arrow.png", false);
                _other = a.OptionalTexture("textures/ui/minimap/other_player.png", false);
                _npc = a.OptionalTexture("textures/ui/minimap/npc.png", false);
                _hostile = a.OptionalTexture("textures/ui/minimap/npc_hostile.png", false);
                _item = a.OptionalTexture("textures/ui/minimap/item.png", false);
                _nest = a.OptionalTexture("textures/ui/minimap/nest.png", false);
                _water = a.OptionalTexture("textures/ui/minimap/water.png", false);
            }
            catch (Exception ex) { Log.Error("Minimap icons failed to load - using shapes", ex); }
        }

        static Vector4 DefaultColor(MinimapMarkerKind k)
        {
            switch (k)
            {
                case MinimapMarkerKind.Player: return new Vector4(1f, 0.92f, 0.35f, 1f);
                case MinimapMarkerKind.OtherPlayer: return new Vector4(0.35f, 0.8f, 1f, 1f);
                case MinimapMarkerKind.Npc: return new Vector4(0.85f, 0.95f, 0.8f, 1f);
                case MinimapMarkerKind.HostileNpc: return new Vector4(1f, 0.32f, 0.25f, 1f);
                case MinimapMarkerKind.Item: return new Vector4(1f, 0.85f, 0.3f, 1f);
                case MinimapMarkerKind.Nest: return new Vector4(0.95f, 0.75f, 0.45f, 1f);
                case MinimapMarkerKind.Water: return new Vector4(0.45f, 0.75f, 1f, 1f);
                default: return new Vector4(1f, 0.55f, 0.15f, 1f);
            }
        }

        static Texture2D IconFor(MinimapMarkerKind k)
        {
            switch (k)
            {
                case MinimapMarkerKind.Player: return _arrow;
                case MinimapMarkerKind.OtherPlayer: return _other;
                case MinimapMarkerKind.Npc: return _npc;
                case MinimapMarkerKind.HostileNpc: return _hostile;
                case MinimapMarkerKind.Item: return _item;
                case MinimapMarkerKind.Nest: return _nest;
                case MinimapMarkerKind.Water: return _water;
                default: return null;
            }
        }

        // Map basis: screen = (dot(d, R), -dot(d, F)) * scale, F = (sin yaw, cos yaw), R = (-cos yaw, sin yaw) in (x, z).
        struct Basis
        {
            public Vector2 C, F, R; public float Scale; public Vector2 Origin;
            public Vector2 ToScreen(float x, float z)
            {
                float dx = x - Origin.X, dz = z - Origin.Y;
                return C + new Vector2(dx * R.X + dz * R.Y, -(dx * F.X + dz * F.Y)) * Scale;
            }
            public Vector2 Dir(float x, float z) { return new Vector2(x * R.X + z * R.Y, -(x * F.X + z * F.Y)); }
        }

        static Basis MakeBasis(Vector2 center, Vector2 origin, float yaw, float scale)
        {
            float s = (float)Math.Sin(yaw), c = (float)Math.Cos(yaw);
            return new Basis { C = center, Origin = origin, F = new Vector2(s, c), R = new Vector2(-c, s), Scale = scale };
        }

        static void DrawMapImage(UIRenderer ui, Texture2D tex, MinimapImage img, Basis b, Vector4 tint, bool circle, Vector2 maskC, float maskR)
        {
            Vector2 p0 = b.ToScreen(img.MinX, img.MinZ), p1 = b.ToScreen(img.MaxX, img.MinZ), p2 = b.ToScreen(img.MaxX, img.MaxZ), p3 = b.ToScreen(img.MinX, img.MaxZ);
            Vector2 u0 = new Vector2(0, 0), u1 = new Vector2(1, 0), u2 = new Vector2(1, 1), u3 = new Vector2(0, 1);
            if (circle) ui.DrawQuadCircleMasked(tex, p0, p1, p2, p3, u0, u1, u2, u3, tint, maskC, maskR);
            else ui.DrawQuad(tex, p0, p1, p2, p3, u0, u1, u2, u3, tint);
        }

        static void DrawArrow(UIRenderer ui, Vector2 c, float size, float screenAngle, Vector4 color, Texture2D icon)
        {
            if (icon != null) { ui.DrawTextureRotated(icon, c, new Vector2(size, size), screenAngle, color); return; }
            float sn = (float)Math.Sin(screenAngle), cs = (float)Math.Cos(screenAngle);
            Vector2 up = new Vector2(sn, -cs), right = new Vector2(cs, sn);
            float h = size * 0.5f;
            Vector2 tip = c + up * h, l = c - up * h * 0.75f - right * h * 0.7f, r = c - up * h * 0.75f + right * h * 0.7f, notch = c - up * h * 0.35f;
            ui.FillTriangle(tip + up * 1.5f, l - right * 1.2f - up * 1.2f, notch - up * 1.5f, new Vector4(0, 0, 0, 0.6f * color.W));
            ui.FillTriangle(tip + up * 1.5f, notch - up * 1.5f, r + right * 1.2f - up * 1.2f, new Vector4(0, 0, 0, 0.6f * color.W));
            ui.FillTriangle(tip, l, notch, color);
            ui.FillTriangle(tip, notch, r, color * new Vector4(0.8f, 0.8f, 0.8f, 1f));
        }

        static void DrawMarkerShape(UIRenderer ui, MinimapMarkerKind kind, Vector2 p, float size, Vector4 col, float screenAngle)
        {
            Texture2D icon = IconFor(kind);
            if (kind == MinimapMarkerKind.Player || kind == MinimapMarkerKind.OtherPlayer)
            {
                DrawArrow(ui, p, size * (kind == MinimapMarkerKind.Player ? 1.35f : 1.1f), screenAngle, col, kind == MinimapMarkerKind.Player ? _arrow : null);
                return;
            }
            if (icon != null) { ui.DrawTexture(icon, new RectF(p.X - size * 0.5f, p.Y - size * 0.5f, size, size), col); return; }
            float r = size * 0.32f;
            switch (kind)
            {
                case MinimapMarkerKind.Item:
                    ui.FillTriangle(p + new Vector2(0, -r * 1.3f), p + new Vector2(r * 1.1f, 0), p + new Vector2(0, r * 1.3f), col);
                    ui.FillTriangle(p + new Vector2(0, -r * 1.3f), p + new Vector2(0, r * 1.3f), p + new Vector2(-r * 1.1f, 0), col);
                    break;
                case MinimapMarkerKind.Objective:
                    ui.FillCircle(p, r * 1.5f, new Vector4(0, 0, 0, 0.5f * col.W));
                    ui.FillCircle(p, r * 1.2f, col);
                    ui.FillCircle(p, r * 0.5f, new Vector4(1, 1, 1, col.W));
                    break;
                default:
                    ui.FillCircle(p, r + 1.5f, new Vector4(0, 0, 0, 0.55f * col.W));
                    ui.FillCircle(p, r, col);
                    break;
            }
        }

        /// <summary>
        /// Corner minimap (circular). rotate = map turns so the player's heading points up; zoom 0.5..3 (higher = closer).
        /// markers may be null. The local player is drawn at the center from playerPos/playerYaw (no Player marker needed).
        /// </summary>
        public static void Draw(UIRenderer ui, RectF rect, MinimapImage img, Vector3 playerPos, float playerYaw, bool rotate, float zoom, IList<MinimapMarker> markers)
        {
            if (rect.W <= 4f || rect.H <= 4f) return;
            LoadIcons(ui);
            float s = ui.Scale;
            Vector2 c = rect.Center;
            float R = Math.Min(rect.W, rect.H) * 0.5f;
            float inner = R * (_frame != null ? 0.865f : 0.94f);
            zoom = Math.Max(0.25f, Math.Min(4f, zoom));
            float worldR = BaseRadius / zoom;
            float mapYaw = rotate ? playerYaw : 0f;
            var b = MakeBasis(c, new Vector2(playerPos.X, playerPos.Z), mapYaw, inner / worldR);

            // drop shadow + backdrop
            ui.FillCircle(c + new Vector2(0, 3f * s), R + 2f * s, new Vector4(0, 0, 0, 0.35f));
            ui.FillCircle(c, inner, new Vector4(0.08f, 0.12f, 0.1f, 0.92f));
            Texture2D tex = MapTexture(img);
            if (tex != null) DrawMapImage(ui, tex, img, b, new Vector4(1, 1, 1, 0.97f), true, c, inner);

            // markers
            float iconSize = 15f * s;
            if (markers != null)
            {
                for (int i = 0; i < markers.Count; i++)
                {
                    var m = markers[i];
                    if (m.Kind == MinimapMarkerKind.Player) continue;
                    Vector2 p = b.ToScreen(m.Position.X, m.Position.Z);
                    Vector2 d = p - c;
                    float dl = d.Length();
                    bool edge = false;
                    float lim = inner - iconSize * 0.45f;
                    if (dl > lim)
                    {
                        if (m.Kind != MinimapMarkerKind.OtherPlayer && m.Kind != MinimapMarkerKind.Objective && m.Kind != MinimapMarkerKind.HostileNpc) continue;
                        if (m.Kind == MinimapMarkerKind.HostileNpc && dl > inner * 1.6f) continue;
                        p = c + d / dl * lim; edge = true;
                    }
                    Vector4 col = m.Color.W > 0f ? m.Color : DefaultColor(m.Kind);
                    if (edge) col.W *= 0.7f;
                    float ang = -(m.Yaw - mapYaw);
                    DrawMarkerShape(ui, m.Kind, p, m.Kind == MinimapMarkerKind.Npc ? iconSize * 0.75f : iconSize, col, ang);
                }
            }
            // player (center)
            DrawArrow(ui, c, 22f * s, rotate ? 0f : -playerYaw, DefaultColor(MinimapMarkerKind.Player), _arrow);

            // frame
            if (_frame != null) ui.DrawTexture(_frame, new RectF(c.X - R, c.Y - R, 2 * R, 2 * R), new Vector4(1, 1, 1, 1));
            else
            {
                ui.StrokeRoundedRect(new RectF(c.X - inner, c.Y - inner, inner * 2, inner * 2), inner, new Vector4(1, 1, 1, 0.85f));
                ui.StrokeRoundedRect(new RectF(c.X - R, c.Y - R, R * 2, R * 2), R, new Vector4(0.2f, 0.45f, 0.85f, 0.9f));
            }
            // cardinal letters (N highlighted); they orbit the rim when rotating
            DrawCardinal(ui, b, c, R * (_frame != null ? 0.93f : 0.97f), "N", 0f, 1f, 13f * s, true);
            if (rotate)
            {
                DrawCardinal(ui, b, c, R * 0.93f, "E", -1f, 0f, 10f * s, false);
                DrawCardinal(ui, b, c, R * 0.93f, "S", 0f, -1f, 10f * s, false);
                DrawCardinal(ui, b, c, R * 0.93f, "W", 1f, 0f, 10f * s, false);
            }
        }

        static void DrawCardinal(UIRenderer ui, Basis b, Vector2 c, float radius, string letter, float wx, float wz, float size, bool north)
        {
            Vector2 d = b.Dir(wx, wz);
            if (d.LengthSquared() < 1e-6f) return;
            d = Vector2.Normalize(d);
            Vector2 p = c + d * radius;
            float r = size * 0.85f;
            ui.FillCircle(p, r, north ? new Vector4(0.75f, 0.12f, 0.1f, 0.95f) : new Vector4(0.05f, 0.1f, 0.2f, 0.8f));
            ui.DrawText(letter, new Vector2(p.X, p.Y - ui.LineHeight(size, true) * 0.5f), size, new Vector4(1, 1, 1, 1), TextAlign.Center, true);
        }

        /// <summary>
        /// Full-screen map (M key): whole world north-up, dimmed background, markers with labels, legend and close hint.
        /// time = seconds (for the pulsing player marker). zoom 1 fits the whole map; pan is in world metres.
        /// </summary>
        public static void DrawBigMap(UIRenderer ui, MinimapImage img, Vector3 playerPos, float playerYaw, IList<MinimapMarker> markers, float time, float zoom = 1f, Vector2 pan = default(Vector2), string title = null)
        {
            LoadIcons(ui);
            float s = ui.Scale, W = ui.Width, H = ui.Height;
            ui.FillRect(new RectF(0, 0, W, H), new Vector4(0.01f, 0.02f, 0.04f, 0.72f));
            float size = Math.Min(W - 360f * s, H - 140f * s);
            size = Math.Max(200f * s, size);
            var area = new RectF((W - size) * 0.5f - 90f * s, (H - size) * 0.5f + 20f * s, size, size);
            if (area.X < 20f * s) area.X = 20f * s;

            // panel
            ui.FillRoundedRect(new RectF(area.X - 14f * s, area.Y - 14f * s, area.W + 28f * s, area.H + 28f * s), 16f * s, new Vector4(0.1f, 0.16f, 0.28f, 0.96f), new Vector4(0.05f, 0.08f, 0.16f, 0.96f));
            ui.StrokeRoundedRect(new RectF(area.X - 14f * s, area.Y - 14f * s, area.W + 28f * s, area.H + 28f * s), 16f * s, new Vector4(0.55f, 0.75f, 1f, 0.5f));
            float worldW = img != null ? Math.Max(img.MaxX - img.MinX, img.MaxZ - img.MinZ) : 800f;
            zoom = Math.Max(1f, Math.Min(6f, zoom));
            Vector2 mid = img != null ? new Vector2((img.MinX + img.MaxX) * 0.5f, (img.MinZ + img.MaxZ) * 0.5f) : Vector2.Zero;
            var b = MakeBasis(area.Center, mid + pan, 0f, area.W / worldW * zoom);

            ui.PushClip(area);
            ui.FillRect(area, new Vector4(0.08f, 0.12f, 0.1f, 1f));
            Texture2D tex = MapTexture(img);
            if (tex != null) DrawMapImage(ui, tex, img, b, new Vector4(1, 1, 1, 1), false, Vector2.Zero, 0f);
            // grid every 100 m
            if (img != null)
            {
                var gc = new Vector4(1, 1, 1, 0.08f);
                for (float x = (float)Math.Ceiling(img.MinX / 100f) * 100f; x <= img.MaxX; x += 100f)
                {
                    Vector2 a0 = b.ToScreen(x, img.MinZ), a1 = b.ToScreen(x, img.MaxZ);
                    ui.FillRect(new RectF(a0.X - 0.5f, Math.Min(a0.Y, a1.Y), 1f, Math.Abs(a1.Y - a0.Y)), gc);
                }
                for (float z = (float)Math.Ceiling(img.MinZ / 100f) * 100f; z <= img.MaxZ; z += 100f)
                {
                    Vector2 a0 = b.ToScreen(img.MinX, z), a1 = b.ToScreen(img.MaxX, z);
                    ui.FillRect(new RectF(Math.Min(a0.X, a1.X), a0.Y - 0.5f, Math.Abs(a1.X - a0.X), 1f), gc);
                }
            }
            float iconSize = 20f * s;
            if (markers != null)
            {
                for (int i = 0; i < markers.Count; i++)
                {
                    var m = markers[i];
                    if (m.Kind == MinimapMarkerKind.Player) continue;
                    Vector2 p = b.ToScreen(m.Position.X, m.Position.Z);
                    Vector4 col = m.Color.W > 0f ? m.Color : DefaultColor(m.Kind);
                    DrawMarkerShape(ui, m.Kind, p, m.Kind == MinimapMarkerKind.Npc ? iconSize * 0.7f : iconSize, col, -m.Yaw);
                    if (!string.IsNullOrEmpty(m.Label))
                        ui.DrawTextShadow(m.Label, new Vector2(p.X, p.Y + iconSize * 0.6f), 13f * s, new Vector4(1, 1, 1, 0.95f), TextAlign.Center, true, 1.2f * s);
                }
            }
            Vector2 pp = b.ToScreen(playerPos.X, playerPos.Z);
            float pulse = 0.5f + 0.5f * (float)Math.Sin(time * 4f);
            ui.FillCircle(pp, (14f + pulse * 8f) * s, new Vector4(1f, 0.9f, 0.35f, 0.25f * (1f - pulse * 0.6f)));
            DrawArrow(ui, pp, 28f * s, -playerYaw, DefaultColor(MinimapMarkerKind.Player), _arrow);
            ui.PopClip();

            // title + compass
            string t = title ?? Localization.T("minimap.title");
            ui.DrawTextOutlined(t, new Vector2(area.Center.X, area.Y - 60f * s), 30f * s, new Vector4(1, 1, 1, 1), new Vector4(0.8f, 0.88f, 1f, 1f),
                new Vector4(0.02f, 0.05f, 0.12f, 0.9f), 1.5f * s, TextAlign.Center, true, 2f * s, 2f * s);
            Vector2 cp = new Vector2(area.Right - 34f * s, area.Y + 34f * s);
            ui.FillCircle(cp, 22f * s, new Vector4(0.05f, 0.08f, 0.16f, 0.85f));
            DrawArrow(ui, cp + new Vector2(0, -3f * s), 22f * s, 0f, new Vector4(0.9f, 0.2f, 0.15f, 1f), null);
            ui.DrawText("N", new Vector2(cp.X, cp.Y + 6f * s), 12f * s, new Vector4(1, 1, 1, 1), TextAlign.Center, true);

            // legend
            float lx = area.Right + 34f * s, ly = area.Y + 4f * s;
            if (lx + 220f * s <= W)
            {
                ui.FillRoundedRect(new RectF(lx - 14f * s, ly - 10f * s, 230f * s, 300f * s), 12f * s, new Vector4(0.06f, 0.1f, 0.2f, 0.9f));
                ui.DrawText(Localization.T("minimap.legend"), new Vector2(lx, ly), 18f * s, new Vector4(1f, 0.86f, 0.45f, 1f), TextAlign.Left, true);
                ly += 34f * s;
                LegendRow(ui, ref ly, lx, s, MinimapMarkerKind.Player, "minimap.legend.you");
                LegendRow(ui, ref ly, lx, s, MinimapMarkerKind.OtherPlayer, "minimap.legend.players");
                LegendRow(ui, ref ly, lx, s, MinimapMarkerKind.Npc, "minimap.legend.npc");
                LegendRow(ui, ref ly, lx, s, MinimapMarkerKind.HostileNpc, "minimap.legend.hostile");
                LegendRow(ui, ref ly, lx, s, MinimapMarkerKind.Item, "minimap.legend.item");
                LegendRow(ui, ref ly, lx, s, MinimapMarkerKind.Nest, "minimap.legend.nest");
                LegendRow(ui, ref ly, lx, s, MinimapMarkerKind.Water, "minimap.legend.water");
                LegendRow(ui, ref ly, lx, s, MinimapMarkerKind.Objective, "minimap.legend.objective");
            }
            ui.DrawTextShadow(Localization.T("minimap.close_hint"), new Vector2(area.Center.X, area.Bottom + 24f * s), 16f * s, new Vector4(1, 1, 1, 0.8f), TextAlign.Center, false, 1.2f * s);
        }

        static void LegendRow(UIRenderer ui, ref float y, float x, float s, MinimapMarkerKind kind, string key)
        {
            Vector2 p = new Vector2(x + 10f * s, y + 10f * s);
            DrawMarkerShape(ui, kind, p, 20f * s, DefaultColor(kind), 0f);
            if (kind == MinimapMarkerKind.Player) DrawArrow(ui, p, 22f * s, 0f, DefaultColor(kind), _arrow);
            ui.DrawText(Localization.T(key), new Vector2(x + 30f * s, y), 15f * s, new Vector4(1, 1, 1, 0.92f), TextAlign.Left, false);
            y += 31f * s;
        }
    }
}
