using UnityEngine;

namespace SP2ServerMod.MapView
{
    // What the map is looking at, and the conversions between the screen and the world. Nothing of the game in here (it is tested outside it).
    // The view is orthographic: from straight down (pitch 90) to tilted (pitch 30), turned by "heading". Screen points are in pixels from the
    // bottom left corner; world points are absolute (the same numbers as the spawns).
    internal struct MapViewState
    {
        public const float MinHalfHeight = 50f;
        public const float MaxHalfHeight = 26000f;
        public const float TopDown = 90f;
        public const float MinPitch = 30f;          // as low as the view tilts

        public Vector3 Center;      // the point of the world in the middle of the screen
        public float HalfHeight;    // meters from the middle of the screen to its top edge
        public float Pitch;         // degrees down from the horizon
        public float Heading;       // degrees; 0 = north up

        public Vector3 Forward
        {
            get
            {
                float p = Pitch * Mathf.Deg2Rad, h = Heading * Mathf.Deg2Rad;
                return new Vector3(Mathf.Sin(h) * Mathf.Cos(p), -Mathf.Sin(p), Mathf.Cos(h) * Mathf.Cos(p));
            }
        }

        public Vector3 Right
        {
            get
            {
                float h = Heading * Mathf.Deg2Rad;
                return new Vector3(Mathf.Cos(h), 0f, -Mathf.Sin(h));
            }
        }

        public Vector3 Up
        {
            get
            {
                float p = Pitch * Mathf.Deg2Rad, h = Heading * Mathf.Deg2Rad;
                return new Vector3(Mathf.Sin(h) * Mathf.Sin(p), Mathf.Cos(p), Mathf.Cos(h) * Mathf.Sin(p));
            }
        }

        public float MetersPerPixel(float screenHeight)
        {
            return HalfHeight * 2f / screenHeight;
        }

        public Vector2 WorldToScreen(Vector3 world, float width, float height)
        {
            Vector3 d = world - Center;
            float pixels = height * 0.5f / HalfHeight;
            return new Vector2(width * 0.5f + Vector3.Dot(d, Right) * pixels, height * 0.5f + Vector3.Dot(d, Up) * pixels);
        }

        // The point of the horizontal plane at the centre's height that is drawn at this screen point. The line of sight through it has the
        // direction Forward.
        public Vector3 ScreenToPlane(Vector2 screen, float width, float height)
        {
            float meters = MetersPerPixel(height);
            Vector3 onScreen = Center + Right * ((screen.x - width * 0.5f) * meters) + Up * ((screen.y - height * 0.5f) * meters);
            Vector3 forward = Forward;
            return onScreen - forward * ((onScreen.y - Center.y) / forward.y);
        }

        // The map is dragged: the ground that was under "from" ends up under "to".
        public void Pan(Vector2 from, Vector2 to, float width, float height)
        {
            Center -= ScreenToPlane(to, width, height) - ScreenToPlane(from, width, height);
        }

        // A drag with the middle button: across turns the map (its lower half follows the mouse), up and down tilts it.
        public void Rotate(float across, float up, float degreesPerUnit)
        {
            Heading = Mathf.Repeat(Heading + across * degreesPerUnit, 360f);
            Pitch = Mathf.Clamp(Pitch - up * degreesPerUnit, MinPitch, TopDown);
        }

        // When the button is let go: almost straight down is straight down, almost north is north.
        public void Settle()
        {
            if (Pitch > TopDown - 4f) Pitch = TopDown;
            if (Heading < 3f || Heading > 357f) Heading = 0f;
        }

        // Where on the screen a bearing of the world points to from a compass at "center" (0 = north, 90 = east).
        public Vector2 CompassPoint(Vector2 center, float radius, float bearing)
        {
            float angle = (bearing - Heading) * Mathf.Deg2Rad;
            return center + new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * radius;
        }

        // factor < 1 comes closer. The ground under the given screen point stays there.
        public void Zoom(Vector2 screen, float width, float height, float factor)
        {
            Vector3 anchor = ScreenToPlane(screen, width, height);
            float half = Mathf.Clamp(HalfHeight * factor, MinHalfHeight, MaxHalfHeight);
            float applied = half / HalfHeight;
            Center = anchor + (Center - anchor) * applied;
            HalfHeight = half;
        }

        public void Keep(float minX, float maxX, float minZ, float maxZ)
        {
            Center.x = Mathf.Clamp(Center.x, minX, maxX);
            Center.z = Mathf.Clamp(Center.z, minZ, maxZ);
        }

        // The heading (0 = north, 90 = east, as the game's) from one point of the world to another.
        public static float HeadingFrom(Vector3 from, Vector3 to)
        {
            float degrees = Mathf.Atan2(to.x - from.x, to.z - from.z) * Mathf.Rad2Deg;
            return degrees < 0f ? degrees + 360f : degrees;
        }

        public static Vector3 HeadingVector(float heading)
        {
            float h = heading * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(h), 0f, Mathf.Cos(h));
        }
    }
}
