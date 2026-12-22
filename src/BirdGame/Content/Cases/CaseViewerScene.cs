using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Core;
using BirdEngine.Graphics;
using BirdEngine.UI;
using BirdGame.Core;

namespace BirdGame.Content.Cases
{
    /// <summary>Tool scene (--scene casemodels): --set case=case_epic --set play=unlock|shake|hover|open --set sheet=1 (all cases) --set yaw= --set pitch= --set zoom= --set icons=id,id,...</summary>
    public sealed class CaseViewerScene : Scene
    {
        readonly List<CaseStage> _stages = new List<CaseStage>(); bool _sheet; float _t; float[] _at; string[] _icons; string _log = "";
        public override void Enter()
        {
            var a = GameArgs.Current; _sheet = a.GetFloat("sheet", 0) > 0;
            if (a.Has("at")) _at = Array.ConvertAll(a.Get("at").Split(','), x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture));
            if (a.Has("icons")) { _icons = a.Get("icons").Split(','); return; }
            var ids = _sheet ? CaseModels.Ids : new[] { a.Get("case") ?? "case_common" };
            foreach (var id in ids)
            {
                if (!CaseModels.Exists(id)) continue;
                var s = new CaseStage(Engine); s.SetCase(id); s.Yaw = a.GetFloat("yaw", -24f); s.Pitch = a.GetFloat("pitch", 13f); s.Zoom = a.GetFloat("zoom", 1f); s.Sway = false; s.Backdrop = a.GetFloat("alpha", 0) <= 0;
                var n = id; s.Case.LatchClick += i => _log += " click" + i; s.Case.LidOpen += () => _log += " lid"; s.Case.Burst += () => _log += " burst"; s.Case.Opened += () => _log += " opened";
                CaseState st; if (Enum.TryParse(a.Get("play") ?? "idle", true, out st)) s.Case.Play(st);
                BirdGame.Common.Log.Info("Case " + id + ": " + s.Case.Model.TriangleCount + " triangles, " + s.Case.Model.Parts.Count + " parts"); _stages.Add(s);
            }
        }
        public override void Update(float dt) { _t += dt; float ca = GameArgs.Current.GetFloat("closeat", 0f); if (ca > 0 && _t >= ca && _t - dt < ca) foreach (var q in _stages) q.Case.Play(CaseState.Close); foreach (var s in _stages) s.Update(dt); }
        public override void Render(float dt)
        {
            if (_icons != null)
            {
                foreach (var id in _icons) IconRenderer.Shared.Get(id, 256); if (_t > 0.1f) IconRenderer.Shared.Pump(3);
                Engine.GL.ClearColor(0.16f, 0.19f, 0.24f, 1); Engine.GL.Clear(Silk.NET.OpenGL.ClearBufferMask.ColorBufferBit | Silk.NET.OpenGL.ClearBufferMask.DepthBufferBit); var u = Engine.UI; u.Begin(Engine.Width, Engine.Height); int cc = (int)GameArgs.Current.GetFloat("cols", 8), sz = Engine.Width / cc;
                for (int i = 0; i < _icons.Length; i++) { var r = new RectF(i % cc * sz + 4, i / cc * sz + 4, sz - 8, sz - 8); u.FillRectGradient(r, new Vector4(0.17f, 0.20f, 0.26f, 1), new Vector4(0.08f, 0.10f, 0.13f, 1)); var t = IconRenderer.Shared.Get(_icons[i], 256); if (t != null) u.DrawTexture(t, r, Vector4.One); }
                u.DrawTextShadow("pending " + IconRenderer.Shared.Pending, new Vector2(6, 4), 12, Vector4.One); u.End(); return;
            }
            int n = _stages.Count, cols = n > 1 ? 4 : 1, rows = (n + cols - 1) / cols, w = Engine.Width / cols, h = Engine.Height / Math.Max(1, rows);
            bool now = _at == null; if (_at != null) foreach (var x in _at) if (Math.Abs(_t - x) < 0.11f) now = true; // tool: draw only around the requested times
            foreach (var s in _stages) if (now || s.Texture == null) s.Render(w, h);
            Engine.GL.ClearColor(0.2f, 0.25f, 0.3f, 1); Engine.GL.Clear(Silk.NET.OpenGL.ClearBufferMask.ColorBufferBit | Silk.NET.OpenGL.ClearBufferMask.DepthBufferBit);
            var ui = Engine.UI; ui.Begin(Engine.Width, Engine.Height);
            for (int i = 0; i < n; i++) ui.DrawTexture(_stages[i].Texture, new RectF(i % cols * w, i / cols * h, w, h), Vector4.One);
            ui.DrawTextShadow(_t.ToString("0.0") + _log, new Vector2(8, 6), 14, Vector4.One); ui.End();
        }
        public override void Exit() { foreach (var s in _stages) s.Dispose(); CaseModels.ReleaseGpu(); }
    }
}
