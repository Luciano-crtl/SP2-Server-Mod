using UnityEngine;

namespace SP2ServerMod.MapView
{
    // The drawing of the map's compass, as on a technical drawing: a disc of paper with a ring, a long star for the cardinal points and a short
    // one for the ones between them, each point shaded on one side. North's point is red. Nothing of the game in here (it is checked outside it);
    // the letters are written over it by the map, so that they stay upright.
    internal static class CompassRose
    {
        public const float CardinalTip = 0.66f;
        public const float OtherTip = 0.43f;
        public const float CardinalText = 0.815f;     // where the letters go, as parts of the radius
        public const float OtherText = 0.61f;

        private static readonly Color Paper = new Color(0.93f, 0.92f, 0.88f, 0.92f);
        private static readonly Color Ink = new Color(0.13f, 0.14f, 0.17f, 1f);
        private static readonly Color Light = new Color(1f, 1f, 1f, 1f);
        private static readonly Color RedDark = new Color(0.55f, 0.09f, 0.07f, 1f);
        private static readonly Color RedLight = new Color(0.9f, 0.3f, 0.22f, 1f);

        // x and y from -1 to 1, y up (north).
        public static Color At(float x, float y)
        {
            float r = Mathf.Sqrt(x * x + y * y);
            if (r > 1f) return new Color(0f, 0f, 0f, 0f);
            if (r > 0.955f) return Ink;                              // the rim
            if (r > 0.925f) return Paper;
            if (r > 0.91f) return Ink;                               // the inner ring

            if (r < 0.06f) return Ink;                               // the pin in the middle
            if (r < 0.1f) return Light;

            Color point;
            // The cardinal star lies over the other one.
            if (Star(x, y, 0f, CardinalTip, 0.2f, out point)) return point;
            if (Star(x, y, 45f, OtherTip, 0.17f, out point)) return point;
            if (Mathf.Abs(r - 0.34f) < 0.008f) return Ink;           // a thin circle through the points
            return Paper;
        }

        // A star of four points: the tips at `first`, first+90..., "tip" far; the corners between them "waist" far, 45 degrees off. Each point is
        // two triangles from the middle: the side turned counterclockwise is dark, the other light, and an ink line goes round it.
        private static bool Star(float x, float y, float first, float tip, float waist, out Color color)
        {
            color = Paper;
            for (int i = 0; i < 4; i++)
            {
                float bearing = (first + i * 90f) * Mathf.Deg2Rad;
                Vector2 axis = new Vector2(Mathf.Sin(bearing), Mathf.Cos(bearing));
                Vector2 side = new Vector2(axis.y, -axis.x);             // to the clockwise side
                Vector2 p = new Vector2(x, y);
                float along = Vector2.Dot(p, axis), across = Vector2.Dot(p, side);

                // The corners of this point, in (along, across): the tip, and the waist at 45 degrees on each side.
                float corner = waist * 0.7071f;
                if (along < 0f || along > tip) continue;
                float width = along <= corner ? along : corner * (tip - along) / (tip - corner);
                float off = Mathf.Abs(across);
                if (off > width) continue;

                bool north = first == 0f && i == 0;
                bool edge = along > corner && width - off < 0.014f;
                color = edge ? Ink : across < 0f ? (north ? RedDark : Ink) : (north ? RedLight : Light);
                return true;
            }
            return false;
        }

        // One pixel of a size x size picture (j = 0 is the bottom row), smoothed.
        public static Color Pixel(int i, int j, int size)
        {
            const int steps = 3;
            float red = 0f, green = 0f, blue = 0f, alpha = 0f;
            for (int a = 0; a < steps; a++)
                for (int b = 0; b < steps; b++)
                {
                    Color c = At((i + (a + 0.5f) / steps) / size * 2f - 1f, (j + (b + 0.5f) / steps) / size * 2f - 1f);
                    red += c.r * c.a;
                    green += c.g * c.a;
                    blue += c.b * c.a;
                    alpha += c.a;
                }
            if (alpha <= 0f) return new Color(0f, 0f, 0f, 0f);
            return new Color(red / alpha, green / alpha, blue / alpha, alpha / (steps * steps));
        }
    }
}
