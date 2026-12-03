using System;

namespace Sandwright.Sim
{
    public struct ScreenRect
    {
        public float X;
        public float Y;
        public float W;
        public float H;

        public float Right { get { return X + W; } }
        public float Top { get { return Y + H; } }

        public bool Contains(float px, float py)
        {
            return px >= X && py >= Y && px <= Right && py <= Top;
        }
    }

    public enum PointerKind
    {
        None,
        Move,
        Look,
        Dig,
        Sprint,
        Interact,
        Journal,
        Pause
    }

    public sealed class HudLayout
    {
        public ScreenRect Move;
        public ScreenRect Dig;
        public ScreenRect Sprint;
        public ScreenRect Interact;
        public ScreenRect Look;
        public ScreenRect Journal;
        public ScreenRect Pause;
        public ScreenRect Panel;
        public bool InteractVisible;

        public static HudLayout Build(float sw, float sh, float safeL, float safeB, float safeR, float safeT)
        {
            var h = new HudLayout();
            const float m = 24f;
            h.Move = new ScreenRect { X = safeL + m, Y = safeB + m, W = 180f, H = 180f };
            h.Dig = new ScreenRect { X = sw - safeR - m - 140f, Y = safeB + m, W = 140f, H = 140f };
            h.Sprint = new ScreenRect { X = h.Dig.X - 16f - 100f, Y = safeB + m + 150f, W = 100f, H = 100f };
            h.Interact = new ScreenRect { X = sw * 0.5f - 110f, Y = safeB + m + 8f, W = 220f, H = 72f };
            h.Journal = new ScreenRect { X = safeL + m, Y = sh - safeT - m - 64f, W = 140f, H = 64f };
            h.Pause = new ScreenRect { X = sw - safeR - m - 64f, Y = sh - safeT - m - 64f, W = 64f, H = 64f };
            h.Look = new ScreenRect { X = sw * 0.38f, Y = safeB, W = sw * 0.62f, H = sh - safeB - safeT };
            h.Panel = JournalPanel(sw, sh, safeL, safeB, safeR, safeT);
            return h;
        }

        public static ScreenRect JournalPanel(float sw, float sh, float safeL, float safeB, float safeR, float safeT)
        {
            return new ScreenRect
            {
                X = safeL + 16f,
                Y = safeB + 16f,
                W = sw - safeL - safeR - 32f,
                H = sh - safeB - safeT - 32f
            };
        }
    }

    public static class TouchRouter
    {
        public static PointerKind Classify(float x, float y, HudLayout layout)
        {
            if (layout.Pause.Contains(x, y)) return PointerKind.Pause;
            if (layout.Journal.Contains(x, y)) return PointerKind.Journal;
            if (layout.Dig.Contains(x, y)) return PointerKind.Dig;
            if (layout.Sprint.Contains(x, y)) return PointerKind.Sprint;
            if (layout.InteractVisible && layout.Interact.Contains(x, y)) return PointerKind.Interact;
            if (layout.Move.Contains(x, y)) return PointerKind.Move;
            if (layout.Look.Contains(x, y)) return PointerKind.Look;
            return PointerKind.None;
        }
    }

    public static class Stick
    {
        public static void ApplyDeadzone(float x, float y, float dead, out float ox, out float oy)
        {
            float m = (float)Math.Sqrt(x * x + y * y);
            if (m < dead || m < 0.00001f)
            {
                ox = 0f;
                oy = 0f;
                return;
            }
            float span = 1f - dead;
            if (span < 0.0001f) span = 0.0001f;
            float s = (m - dead) / span;
            if (s < 0f) s = 0f;
            ox = x / m * s;
            oy = y / m * s;
        }
    }

    public sealed class Stamina
    {
        public float Current = 100f;
        public float Max = 100f;
        public float DrainPerSec = 25f;
        public float RegenPerSec = 15f;

        public bool CanSprint { get { return Current > 0.5f; } }

        public void Tick(bool sprintHeld, bool moving, float dt, float maxMul, float regenMul)
        {
            if (maxMul < 0.1f) maxMul = 0.1f;
            Max = 100f * maxMul;
            if (Current > Max) Current = Max;
            if (sprintHeld && moving && Current > 0f)
            {
                Current -= DrainPerSec * dt;
                if (Current < 0f) Current = 0f;
            }
            else
            {
                Current += RegenPerSec * regenMul * dt;
                if (Current > Max) Current = Max;
            }
        }
    }

    public static class Footing
    {
        public static float FloorY(SandField sand, float x, float z)
        {
            return sand.Sample(x, z);
        }
    }
}
