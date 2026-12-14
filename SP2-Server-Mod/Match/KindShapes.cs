using System.Collections.Generic;
using UnityEngine;

namespace SP2ServerMod
{
    // The built-in icons of the spawn types, as War Thunder does with its spawn icons: aircraft seen from above, ships and vehicles from the
    // side. Our own shapes. Nothing of the game in here (the pictures can be checked outside it).
    internal static class KindShapes
    {
        public static readonly string[] BuiltIn =
            { "fighter", "bomber", "helicopter", "rocket", "ship", "submarine", "tank", "truck", "anchor", "star" };

        // x and y from -1 to 1, y up. What is symmetric is drawn as its right half (the left is its mirror).
        private static readonly Vector2[] Fighter =
        {
            V(0f, 0.97f), V(0.09f, 0.74f), V(0.13f, 0.24f), V(0.92f, -0.22f), V(0.92f, -0.42f), V(0.15f, -0.24f), V(0.11f, -0.56f),
            V(0.46f, -0.78f), V(0.46f, -0.93f), V(0f, -0.82f),
        };

        private static readonly Vector2[] Bomber =
        {
            V(0f, 0.93f), V(0.11f, 0.84f), V(0.15f, 0.62f), V(0.15f, 0.22f), V(0.98f, 0.06f), V(0.98f, -0.16f), V(0.15f, -0.14f),
            V(0.11f, -0.6f), V(0.48f, -0.7f), V(0.48f, -0.9f), V(0.07f, -0.84f), V(0f, -0.95f),
        };

        private static readonly Vector2[][] Ship =
        {
            // the hull, the two decks of the bridge, the funnel, the mast, a gun fore and one aft
            new[] { V(-0.98f, -0.08f), V(0.98f, -0.08f), V(0.64f, -0.5f), V(-0.82f, -0.5f) },
            Box(-0.42f, -0.08f, 0.26f, 0.18f),
            Box(-0.24f, 0.18f, 0.12f, 0.42f),
            Box(-0.4f, 0.18f, -0.28f, 0.46f),
            Box(-0.09f, 0.42f, -0.01f, 0.82f),
            Box(0.42f, -0.08f, 0.62f, 0.1f),
            Box(0.6f, -0.01f, 0.9f, 0.05f),
            Box(-0.74f, -0.08f, -0.56f, 0.1f),
        };

        private static readonly Vector2[][] Tank =
        {
            // the track, the hull above it, the turret and the gun
            new[] { V(-0.97f, -0.3f), V(-0.78f, -0.08f), V(0.78f, -0.08f), V(0.97f, -0.3f), V(0.76f, -0.56f), V(-0.76f, -0.56f) },
            new[] { V(-0.74f, -0.02f), V(0.74f, -0.02f), V(0.56f, 0.16f), V(-0.62f, 0.16f) },
            new[] { V(-0.42f, 0.16f), V(0.24f, 0.16f), V(0.12f, 0.46f), V(-0.3f, 0.46f) },
            Box(0.14f, 0.25f, 0.98f, 0.35f),
        };

        // The tank's wheels, cut out of the track.
        private static readonly float[] Wheels = { -0.62f, -0.21f, 0.21f, 0.62f };

        private static readonly Vector2[][] Helicopter =
        {
            // the rotor and its mast, the tail boom, the fin, the two legs and the skid
            Box(-0.92f, 0.5f, 0.6f, 0.6f),
            Box(-0.24f, 0.28f, -0.12f, 0.52f),
            new[] { V(0.1f, 0.1f), V(0.82f, 0.08f), V(0.82f, -0.06f), V(0.1f, -0.22f) },
            new[] { V(0.74f, -0.02f), V(0.86f, 0.42f), V(0.98f, 0.42f), V(0.92f, -0.06f) },
            Box(-0.42f, -0.58f, -0.32f, -0.3f),
            Box(0.02f, -0.58f, 0.12f, -0.3f),
            Box(-0.68f, -0.66f, 0.38f, -0.55f),
        };

        private static readonly Vector2[] Rocket =
        {
            V(0f, 0.97f), V(0.14f, 0.74f), V(0.2f, 0.46f), V(0.2f, -0.34f), V(0.52f, -0.68f), V(0.52f, -0.94f), V(0.2f, -0.78f),
            V(0.14f, -0.86f), V(0f, -0.86f),
        };

        private static readonly Vector2[][] Submarine =
        {
            // the conning tower, its periscope and the fins at the stern
            new[] { V(-0.2f, 0.02f), V(0.3f, 0.02f), V(0.24f, 0.38f), V(-0.08f, 0.38f) },
            Box(0.04f, 0.36f, 0.12f, 0.66f),
            Box(0.04f, 0.58f, 0.32f, 0.66f),
            new[] { V(-0.98f, 0.14f), V(-0.84f, 0.14f), V(-0.7f, -0.18f), V(-0.84f, -0.5f), V(-0.98f, -0.5f) },
        };

        private static readonly Vector2[][] Truck =
        {
            // the cargo box, the cab and the chassis
            Box(-0.97f, -0.26f, 0.2f, 0.52f),
            new[] { V(0.28f, -0.26f), V(0.28f, 0.3f), V(0.7f, 0.3f), V(0.97f, -0.02f), V(0.97f, -0.26f) },
            Box(-0.97f, -0.38f, 0.97f, -0.24f),
        };

        private static readonly float[] TruckWheels = { -0.66f, -0.24f, 0.64f };

        private static readonly Vector2[] Flukes = { V(0.5f, -0.2f), V(0.92f, -0.08f), V(0.82f, -0.52f) };

        private static readonly Vector2[] Star = MakeStar();

        public static bool IsBuiltIn(string icon)
        {
            return System.Array.IndexOf(BuiltIn, icon) >= 0;
        }

        public static bool Covered(string icon, float x, float y)
        {
            float side = Mathf.Abs(x);
            switch (icon)
            {
                case "fighter":
                    return Inside(Fighter, side, y);
                case "bomber":
                {
                    // two engines on each wing, sticking out ahead of it
                    bool engine = y > 0f && y < 0.38f && (Mathf.Abs(side - 0.4f) < 0.065f || Mathf.Abs(side - 0.7f) < 0.065f);
                    return engine || Inside(Bomber, side, y);
                }
                case "helicopter":
                    if (Ellipse(x, y, -0.42f, 0f, 0.2f, 0.16f) && x < -0.34f) return false;   // the window
                    return Ellipse(x, y, -0.18f, -0.06f, 0.52f, 0.36f) || Any(Helicopter, x, y);
                case "rocket":
                    if (Disc(x, y, 0f, 0.3f, 0.09f)) return false;   // a porthole
                    return Inside(Rocket, side, y);
                case "ship":
                    return Any(Ship, x, y);
                case "submarine":
                    return Ellipse(x, y, 0.06f, -0.18f, 0.9f, 0.27f) || Any(Submarine, x, y);
                case "tank":
                    foreach (float wheel in Wheels)
                        if (Disc(x, y, wheel, -0.32f, 0.12f)) return false;
                    return Any(Tank, x, y);
                case "truck":
                    foreach (float wheel in TruckWheels)
                    {
                        if (Disc(x, y, wheel, -0.46f, 0.08f)) return false;          // the hub
                        if (Disc(x, y, wheel, -0.46f, 0.2f)) return true;            // the tyre
                        if (Disc(x, y, wheel, -0.46f, 0.26f)) return false;          // the gap around it
                    }
                    if (x > 0.42f && x < 0.72f && y > 0f && y < 0.2f) return false;  // the window
                    return Any(Truck, x, y);
                case "anchor":
                {
                    float ring = Mathf.Sqrt(x * x + (y - 0.7f) * (y - 0.7f));
                    if (ring < 0.24f && ring > 0.11f) return true;
                    if (side < 0.09f && y < 0.5f && y > -0.9f) return true;          // the shank
                    if (side < 0.45f && y < 0.34f && y > 0.18f) return true;         // the stock
                    float arc = Mathf.Sqrt(x * x + (y + 0.14f) * (y + 0.14f));
                    if (y < -0.24f && arc < 0.8f && arc > 0.62f) return true;        // the arms
                    return Inside(Flukes, side, y);
                }
                default:
                    return Inside(Star, x, y);
            }
        }

        // How much of the pixel (i, j) of a size x size picture the drawing covers, 0 to 1 (j = 0 is the bottom row).
        public static float Coverage(string icon, int i, int j, int size)
        {
            const int steps = 4;
            int inside = 0;
            for (int a = 0; a < steps; a++)
                for (int b = 0; b < steps; b++)
                {
                    float x = (i + (a + 0.5f) / steps) / size * 2f - 1f;
                    float y = (j + (b + 0.5f) / steps) / size * 2f - 1f;
                    if (Covered(icon, x, y)) inside++;
                }
            return inside / (float)(steps * steps);
        }

        private static Vector2[] MakeStar()
        {
            Vector2[] points = new Vector2[10];
            for (int i = 0; i < points.Length; i++)
            {
                float angle = i * Mathf.PI / 5f;
                float radius = i % 2 == 0 ? 0.97f : 0.4f;
                points[i] = V(Mathf.Sin(angle) * radius, Mathf.Cos(angle) * radius);
            }
            return points;
        }

        private static bool Any(IEnumerable<Vector2[]> shapes, float x, float y)
        {
            foreach (Vector2[] shape in shapes)
                if (Inside(shape, x, y)) return true;
            return false;
        }

        private static bool Disc(float x, float y, float centerX, float centerY, float radius)
        {
            return (x - centerX) * (x - centerX) + (y - centerY) * (y - centerY) < radius * radius;
        }

        private static bool Ellipse(float x, float y, float centerX, float centerY, float radiusX, float radiusY)
        {
            float a = (x - centerX) / radiusX, b = (y - centerY) / radiusY;
            return a * a + b * b < 1f;
        }

        // Even-odd rule.
        private static bool Inside(Vector2[] shape, float x, float y)
        {
            bool inside = false;
            for (int i = 0, j = shape.Length - 1; i < shape.Length; j = i++)
            {
                Vector2 a = shape[i], b = shape[j];
                if (a.y > y != b.y > y && x < (b.x - a.x) * (y - a.y) / (b.y - a.y) + a.x) inside = !inside;
            }
            return inside;
        }

        private static Vector2 V(float x, float y)
        {
            return new Vector2(x, y);
        }

        private static Vector2[] Box(float left, float bottom, float right, float top)
        {
            return new[] { V(left, bottom), V(right, bottom), V(right, top), V(left, top) };
        }
    }
}
