using System;
using System.Numerics;
using BirdEngine.Graphics;
using BirdEngine.MathUtil;
using BirdEngine.UI;
using BirdGame.Common;
using BirdGame.Gameplay;
using BirdGame.UI;
using BirdGame.World;

namespace BirdGame.Scenes
{
    /// <summary>
    /// Minimap (corner from Interface.MinimapPosition, zoom, north-up or rotating) and the big map (M).
    /// Uses GameWorld.BuildMinimap. North = +Z at the top, east = -X on the right (same convention as the compass).
    /// </summary>
    public sealed partial class GameScene
    {
        Texture2D _minimapTex;
        MinimapImage _minimapImg;
        bool _minimapFailed, _bigMap, _showPlayerList;

        RectF MinimapRect(float s, float W)
        {
            var pos = Engine.Settings.Interface.MinimapPosition;
            if (pos == MinimapPosition.Off) return new RectF(0, 0, 0, 0);
            float size = 190 * s;
            float y = 52 * s; // below the compass row
            return pos == MinimapPosition.Left ? new RectF(16 * s, y, size, size) : new RectF(W - 16 * s - size, y, size, size);
        }

        bool EnsureMinimap()
        {
            if (_minimapTex != null) return true;
            if (_minimapFailed) return false;
            try
            {
                _minimapImg = _valley.BuildMinimap(256);
                _minimapTex = new Texture2D(Engine.GL, _minimapImg.Size, _minimapImg.Size, _minimapImg.Rgba, true, false);
                return true;
            }
            catch (Exception ex) { _minimapFailed = true; Log.Error("Minimap build failed", ex); return false; }
        }

        /// <summary>World offset (relative to the view centre) → screen offset in pixels.</summary>
        static Vector2 MapOffset(float dx, float dz, float rot, float scale)
        {
            float c = (float)Math.Cos(rot), sn = (float)Math.Sin(rot);
            return new Vector2(-dx * c + dz * sn, -dx * sn - dz * c) * scale;
        }

        void DrawMinimap(UIRenderer ui, float s, RectF rect, bool big)
        {
            var set = Engine.Settings.Interface;
            Vector3 center = _player.Position;
            float rot = 0f, scale;
            if (big)
            {
                center = Vector3.Zero;
                scale = Math.Min(rect.W / (_valley.HalfSizeX * 2f), rect.H / (_valley.HalfSizeZ * 2f));
            }
            else
            {
                float range = 90f / MathX.Clamp(set.MinimapZoom, 0.5f, 3f);
                scale = rect.W * 0.5f / range;
                if (set.MinimapRotate) rot = _tpc.Yaw;
            }
            ui.FillRoundedRect(rect.Inflate(4 * s), 12 * s, new Vector4(0.02f, 0.06f, 0.14f, 0.75f));
            ui.PushClip(rect);
            ui.FillRect(rect, new Vector4(0.12f, 0.2f, 0.12f, 1f));
            if (EnsureMinimap())
            {
                var img = _minimapImg;
                Vector2 mapCenterWorld = new Vector2((img.MinX + img.MaxX) * 0.5f, (img.MinZ + img.MaxZ) * 0.5f);
                Vector2 off = MapOffset(mapCenterWorld.X - center.X, mapCenterWorld.Y - center.Z, rot, scale);
                var size = new Vector2((img.MaxX - img.MinX) * scale, (img.MaxZ - img.MinZ) * scale);
                ui.DrawTextureRotated(_minimapTex, rect.Center + off, size, rot + MathX.Pi, Vector4.One);
            }
            // ---- markers ----
            float maxR = big ? 1e6f : rect.W * 0.5f - 4 * s;
            Func<Vector3, Vector2?> toScreen = w =>
            {
                var o = MapOffset(w.X - center.X, w.Z - center.Z, rot, scale);
                if (!big && o.Length() > maxR) return null;
                return rect.Center + o;
            };
            // nest
            var np = toScreen(_nestPos);
            if (np.HasValue) { ui.FillCircle(np.Value, 6 * s, new Vector4(0.2f, 0.12f, 0.05f, 1)); ui.FillCircle(np.Value, 4.5f * s, new Vector4(1f, 0.8f, 0.35f, 1)); }
            // items (close ones, or all with Sharp Sight)
            float itemR = _species.Passive == PassiveKind.SharpSight ? 70f : 35f;
            foreach (var pt in _items.Points)
            {
                if (!pt.Active || Vector3.DistanceSquared(pt.Spawn.Position, _player.Position) > itemR * itemR) continue;
                var ip = toScreen(pt.Spawn.Position);
                if (ip.HasValue) ui.FillCircle(ip.Value, 2.5f * s, new Vector4(1f, 0.92f, 0.45f, 0.95f));
            }
            // NPCs (hostile ones in red, others only nearby)
            foreach (var b in _npcs.Birds)
            {
                if (!NpcVisibleNet(b.Index) || b.KnockedOut) continue;
                bool hostile = b.State == NpcState.Attack;
                if (!hostile && Vector3.DistanceSquared(b.Position, _player.Position) > 60f * 60f && !big) continue;
                var bp = toScreen(b.Position);
                if (!bp.HasValue) continue;
                if (hostile) { ui.FillCircle(bp.Value, 4.5f * s, new Vector4(0.15f, 0, 0, 1)); ui.FillCircle(bp.Value, 3.5f * s, new Vector4(1f, 0.25f, 0.2f, 1)); }
                else if (!big) ui.FillCircle(bp.Value, 2f * s, new Vector4(0.9f, 0.9f, 0.95f, 0.8f));
            }
            // other players
            double now = NetNow;
            foreach (var rp in RemotePlayers())
            {
                var st = rp.Sample(now);
                var pp = toScreen(st.Position);
                if (!pp.HasValue) continue;
                Arrow(ui, pp.Value, st.Yaw, rot, 7 * s, new Vector4(0.35f, 0.75f, 1f, 1));
                if (big) ui.DrawTextShadow(rp.Info.Name, pp.Value + new Vector2(0, 8 * s), 12 * s, Vector4.One, TextAlign.Center, true, 1f);
            }
            // local player
            var me = toScreen(_player.Position);
            if (me.HasValue) Arrow(ui, me.Value, _player.Yaw, rot, 8 * s, new Vector4(1f, 1f, 1f, 1));
            ui.PopClip();
            ui.StrokeRoundedRect(rect, 4 * s, new Vector4(0.5f, 0.75f, 1f, 0.7f));
            // north marker
            var north = rect.Center + MapOffset(0, 1, rot, 1f) * (rect.W * 0.5f - 9 * s);
            if (!big)
            {
                ui.FillCircle(north, 8 * s, new Vector4(0.05f, 0.1f, 0.2f, 0.9f));
                ui.DrawText(T("hud.n"), new Vector2(north.X, north.Y - 8 * s), 13 * s, new Vector4(1f, 0.45f, 0.35f, 1), TextAlign.Center, true);
                ui.DrawTextShadow(Engine.Input.BindingName("Minimap") + " " + T("hud.map"), new Vector2(rect.Right - 4 * s, rect.Bottom + 4 * s), 11 * s, new Vector4(0.8f, 0.9f, 1f, 0.8f), TextAlign.Right, false, 1f);
            }
        }

        static void Arrow(UIRenderer ui, Vector2 at, float yaw, float rot, float size, Vector4 color)
        {
            var f = MapOffset((float)Math.Sin(yaw), (float)Math.Cos(yaw), rot, 1f);
            float fl = f.Length(); f = fl > 1e-4f ? f / fl : new Vector2(0, -1);
            var r = new Vector2(-f.Y, f.X);
            ui.FillTriangle(at + f * size * 1.3f + f * 1.5f, at - f * size * 0.8f + r * size * 0.95f, at - f * size * 0.8f - r * size * 0.95f, new Vector4(0, 0, 0, 0.8f));
            ui.FillTriangle(at + f * size * 1.1f, at - f * size * 0.6f + r * size * 0.75f, at - f * size * 0.6f - r * size * 0.75f, color);
        }

        void DrawBigMap(UIRenderer ui, float s, float W, float H)
        {
            UiKit.Dim(ui, W, H, 0.55f);
            float size = Math.Min(W, H) * 0.82f;
            var rect = RectF.Centered(new Vector2(W / 2, H / 2 + 10 * s), size, size);
            DrawMinimap(ui, s, rect, true);
            string title = T(_mapInfo != null ? _mapInfo.NameKey : "hud.forest_valley").ToUpperInvariant();
            ui.DrawTextShadow(title, new Vector2(W / 2, rect.Y - 40 * s), 26 * s, Vector4.One, TextAlign.Center, true, 2 * s);
            ui.DrawTextShadow(Localization.Format("hud.map_close", Engine.Input.BindingName("Minimap")), new Vector2(W / 2, rect.Bottom + 8 * s), 14 * s, new Vector4(0.85f, 0.9f, 1f, 0.9f), TextAlign.Center, false, 1f);
        }
    }
}
