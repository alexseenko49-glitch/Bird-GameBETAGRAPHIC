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
        readonly List<CaseStage> _stages = new List<CaseStage>(); bool _sheet; float _t; string _log = "";
        public override void Enter()
        {
            var a = GameArgs.Current; _sheet = a.GetFloat("sheet", 0) > 0;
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
        public override void Update(float dt) { _t += dt; foreach (var s in _stages) s.Update(dt); }
        public override void Render(float dt)
        {
            int n = _stages.Count, cols = n > 1 ? 4 : 1, rows = (n + cols - 1) / cols, w = Engine.Width / cols, h = Engine.Height / Math.Max(1, rows);
            foreach (var s in _stages) s.Render(w, h);
            Engine.GL.ClearColor(0.2f, 0.25f, 0.3f, 1); Engine.GL.Clear(Silk.NET.OpenGL.ClearBufferMask.ColorBufferBit | Silk.NET.OpenGL.ClearBufferMask.DepthBufferBit);
            var ui = Engine.UI; ui.Begin(Engine.Width, Engine.Height);
            for (int i = 0; i < n; i++) ui.DrawTexture(_stages[i].Texture, new RectF(i % cols * w, i / cols * h, w, h), Vector4.One);
            ui.DrawTextShadow(_t.ToString("0.0") + _log, new Vector2(8, 6), 14, Vector4.One); ui.End();
        }
        public override void Exit() { foreach (var s in _stages) s.Dispose(); CaseModels.ReleaseGpu(); }
    }
}
