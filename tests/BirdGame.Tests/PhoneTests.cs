using System.Numerics;
using System.Reflection;
using System.Threading;
using BirdEngine.Core;
using BirdEngine.Input;
using BirdGame.Common;
using Xunit;

namespace BirdGame.Tests
{
    public class PhoneTests
    {
        static readonly BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        static void Call(InputManager i, string m) { typeof(InputManager).GetMethod(m, Any).Invoke(i, null); }
        static void Begin(InputManager i) { Call(i, "BeginFrame"); Call(i, "BeginTouch"); }
        static void End(InputManager i) { Call(i, "EndFrame"); Call(i, "EndTouch"); }
        static InputManager New() { var i = new InputManager(null, new GameSettings()); Begin(i); End(i); return i; }

        [Fact]
        public void TapWithinOneFrameClicksOnceAtTheFinger()
        {
            var i = New();
            i.HostTouch(0, 5, 100, 50); i.HostTouch(2, 5, 101, 51);
            int pressed = 0, released = 0;
            for (int f = 0; f < 6; f++)
            {
                Begin(i);
                if (i.MousePressed(0)) { pressed++; Assert.Equal(new Vector2(100, 50), i.MousePosition); }
                if (i.MouseReleased(0)) { released++; Assert.Equal(1, pressed); Assert.Equal(new Vector2(100, 50), i.MousePosition); }
                End(i);
            }
            Assert.Equal(1, pressed); Assert.Equal(1, released);
            Assert.True(i.MousePosition.X < 0); // nothing stays highlighted
        }

        [Fact]
        public void VerticalDragScrollsAndDoesNotClick()
        {
            var i = New();
            i.HostTouch(0, 0, 200, 400); Begin(i); End(i);
            float scroll = 0;
            for (int f = 1; f <= 5; f++) { i.HostTouch(1, 0, 200, 400 - 30 * f); Begin(i); scroll += i.Scroll; Assert.False(i.MousePressed(0)); End(i); }
            i.HostTouch(2, 0, 200, 250); Begin(i); Assert.False(i.MouseReleased(0)); End(i);
            Assert.True(scroll < -1f);
        }

        [Fact]
        public void SidewaysDragHoldsTheButton()
        {
            var i = New();
            i.HostTouch(0, 0, 200, 400); Begin(i); End(i);
            i.HostTouch(1, 0, 260, 402); Begin(i); Assert.True(i.MousePressed(0)); Assert.Equal(200, i.MousePosition.X); End(i);
            i.HostTouch(1, 0, 300, 402); Begin(i); Assert.True(i.MouseDown(0)); Assert.Equal(300, i.MousePosition.X); End(i);
            i.HostTouch(2, 0, 300, 402); Begin(i); Assert.True(i.MouseReleased(0)); End(i);
        }

        [Fact]
        public void LongPressPressesBeforeTheFingerIsLifted()
        {
            var i = New();
            i.HostTouch(0, 0, 10, 10); Begin(i); End(i);
            bool down = false;
            for (int f = 0; f < 5 && !down; f++) { Thread.Sleep(80); Begin(i); down = i.MouseDown(0); End(i); }
            Assert.True(down);
        }

        [Fact]
        public void GameplayFingersNeverPressTheMouseAndButtonsHaveEdges()
        {
            var i = New(); i.CursorLocked = true;
            i.HostTouch(0, 0, 10, 10); i.HostTouch(0, 1, 500, 10); Begin(i);
            Assert.Equal(2, i.Touches.Count); Assert.False(i.MouseDown(0)); Assert.False(i.ActionDown("Attack"));
            i.SetVirtual("Attack", true); Assert.True(i.ActionPressed("Attack")); Assert.True(i.ActionDown("Attack")); End(i);
            Begin(i); i.SetVirtual("Attack", true); Assert.False(i.ActionPressed("Attack")); i.SetVirtual("Attack", false); Assert.True(i.ActionReleased("Attack")); End(i);
            i.SetVirtual("Fly", true); i.MoveOverride = Vector2.UnitY; i.CursorLocked = false; Begin(i);
            Assert.False(i.ActionDown("Fly")); Assert.Null(i.MoveOverride); // a menu opened: nothing stays held
        }

        [Fact]
        public void ResolutionFollowsTheSpeedOfThePhone()
        {
            var a = new AutoResolution();
            for (float t = 0; t < 30; t += 1f / 60) a.Update(1f / 60, 1f / 60, false);
            Assert.Equal(1f, a.Factor);
            // the graphics chip is the limit: frame time follows the number of pixels
            for (float t = 0; t < 60;) { float f = 0.028f * a.Factor * a.Factor; f = System.Math.Max(f, 1f / 60); a.Update(f, 1f / 60, false); t += f; }
            Assert.InRange(a.Factor, 0.5f, 0.85f);
            // the processor is the limit: a lower resolution does not help, so it stays (nearly) sharp
            var b = new AutoResolution(); float sharp = 0, all = 0;
            for (float t = 0; t < 120; t += 0.03f) { b.Update(0.03f, 1f / 60, false); all++; if (b.Factor > 0.95f) sharp++; }
            Assert.True(sharp / all > 0.8f);
            b.Update(0.016f, 1f / 60, true); Assert.True(b.Factor <= 0.8f);
            // 2 pictures per second: the resolution falls within seconds and the menus stop redrawing; a pause of the game does neither
            var c = new AutoResolution(); c.Update(9f, 1f / 60, false); Assert.False(c.TooSlow); Assert.Equal(1f, c.Factor);
            for (float t = 0; t < 12f;) { float f = 0.5f * c.Factor * c.Factor; c.Update(f, 1f / 60, false); t += f; }
            Assert.True(c.TooSlow); Assert.InRange(c.Factor, 0.4f, 0.65f);
        }
    }
}
