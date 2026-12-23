using System;
using System.Collections.Generic;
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
    /// Minimap (corner from Interface.MinimapPosition, zoom, north-up or rotating) and the big map (M), drawn with the
    /// Graphics agent's <see cref="Minimap"/> widget from GameWorld.BuildMinimap (built once at load).
    /// This partial only gathers the markers (nest, items, NPCs, hostile NPCs, other players).
    /// </summary>
    public sealed partial class GameScene
    {
        MinimapImage _minimapImg;
        bool _minimapFailed, _bigMap, _showPlayerList;
        readonly List<MinimapMarker> _mapMarkers = new List<MinimapMarker>(256);

        RectF MinimapRect(float s, float W)
        {
            if (Phone) return Engine.Settings.Interface.MinimapPosition == MinimapPosition.Off ? new RectF(0, 0, 0, 0) : PhoneMapRect(s);
            return Minimap.CornerRect(Engine.UI, Engine.Settings.Interface.MinimapPosition);
        }

        bool EnsureMinimap()
        {
            if (_minimapImg != null) return true;
            if (_minimapFailed) return false;
            try
            {
                _minimapImg = _valley.BuildMinimap(256);
                Minimap.Invalidate();
                return true;
            }
            catch (Exception ex) { _minimapFailed = true; Log.Error("Minimap build failed", ex); return false; }
        }

        List<MinimapMarker> GatherMapMarkers(bool big)
        {
            var m = _mapMarkers;
            m.Clear();
            m.Add(new MinimapMarker(_nestPos, MinimapMarkerKind.Nest));
            float itemR = _species.Passive == PassiveKind.SharpSight ? 70f : 35f;
            foreach (var pt in _items.Points)
                if (pt.Active && Vector3.DistanceSquared(pt.Spawn.Position, _player.Position) <= itemR * itemR)
                    m.Add(new MinimapMarker(pt.Spawn.Position, MinimapMarkerKind.Item));
            foreach (var b in _npcs.Birds)
            {
                if (!NpcVisibleNet(b.Index) || b.KnockedOut) continue;
                bool hostile = b.State == NpcState.Attack;
                if (!hostile && (big || Vector3.DistanceSquared(b.Position, _player.Position) > 60f * 60f)) continue;
                m.Add(new MinimapMarker(b.Position, hostile ? MinimapMarkerKind.HostileNpc : MinimapMarkerKind.Npc, null, b.Yaw));
            }
            double now = NetNow;
            foreach (var rp in RemotePlayers())
            {
                var st = rp.Sample(now);
                m.Add(new MinimapMarker(st.Position, MinimapMarkerKind.OtherPlayer, rp.Info.Name, st.Yaw));
            }
            return m;
        }

        void DrawMinimap(UIRenderer ui, float s, RectF rect, bool big)
        {
            if (!EnsureMinimap()) return;
            var set = Engine.Settings.Interface;
            Minimap.Draw(ui, rect, _minimapImg, _player.Position, _player.Yaw, set.MinimapRotate, set.MinimapZoom, GatherMapMarkers(false));
            if (!Phone) ui.DrawTextShadow(Engine.Input.BindingName("Minimap") + " " + T("hud.map"), new Vector2(rect.Right - 4 * s, rect.Bottom + 2 * s), 11 * s, new Vector4(0.8f, 0.9f, 1f, 0.8f), TextAlign.Right, false, 1f);
        }

        void DrawBigMap(UIRenderer ui, float s, float W, float H)
        {
            if (!EnsureMinimap()) return;
            string title = T(_mapInfo != null ? _mapInfo.NameKey : "hud.forest_valley").ToUpperInvariant();
            Minimap.DrawBigMap(ui, _minimapImg, _player.Position, _player.Yaw, GatherMapMarkers(true), _time, 1f, default(Vector2), title);
        }
    }
}
