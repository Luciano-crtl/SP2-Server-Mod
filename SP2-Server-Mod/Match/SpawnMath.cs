using UnityEngine;

namespace SP2ServerMod
{
    // The height of a spawn above what is under it (the ground, or the sea where the ground is lower). Nothing of the game in here (it is
    // tested outside it): whoever calls gives the height of the ground and of the sea at the spawn's place.
    internal static class SpawnMath
    {
        public const float MaxHeight = 3000f;

        public static bool OnWater(float ground, float sea)
        {
            return ground < sea;
        }

        // 0 for a spawn on the ground or on the water, else how high in the air it is.
        public static float HeightOf(SpawnPoint spawn, float ground, float sea)
        {
            if (spawn.OnGround) return 0f;
            float height = spawn.Position.y - Mathf.Max(ground, sea);
            return height < 2f ? 0f : height;
        }

        // Puts the spawn at this height at its place. At height 0: on the ground where there is land. Over water the craft is dropped from
        // half a meter instead ("on the ground" would let the game put it on the sea floor where it is shallow).
        public static void SetHeight(SpawnPoint spawn, float height, float ground, float sea)
        {
            bool water = OnWater(ground, sea);
            float surface = Mathf.Max(ground, sea);
            Vector3 position = spawn.Position;
            if (height < 1f)
            {
                spawn.OnGround = !water;
                position.y = surface + (water ? 0.5f : 1f);
            }
            else
            {
                spawn.OnGround = false;
                position.y = surface + Mathf.Min(height, MaxHeight);
            }
            spawn.Position = position;
        }

        public const float MaxAltitude = 5000f;

        // How high above the sea the spawn is (for a spawn set up in ASL).
        public static float AltitudeOf(SpawnPoint spawn, float sea)
        {
            return Mathf.Max(0f, spawn.Position.y - sea);
        }

        // Puts the spawn at this altitude above the sea. Where the ground (or the water) reaches that high, it stands on it.
        public static void SetAltitude(SpawnPoint spawn, float altitude, float ground, float sea)
        {
            float wanted = sea + Mathf.Clamp(altitude, 0f, MaxAltitude);
            if (wanted < Mathf.Max(ground, sea) + 2f)
            {
                SetHeight(spawn, 0f, ground, sea);
                return;
            }
            spawn.OnGround = false;
            spawn.Position = new Vector3(spawn.Position.x, wanted, spawn.Position.z);
        }

        // Which of a team's spawns a player of this type starts at: the spawns of the type take turns. places = the type of each spawn, in the
        // order the game has them; -1 when the team has no spawn of the type.
        public static int PickSpawn(System.Collections.Generic.IList<string> places, string kind, int turn)
        {
            int count = 0;
            for (int i = 0; i < places.Count; i++)
                if (places[i] == kind) count++;
            if (count == 0) return -1;

            int wanted = turn % count;
            for (int i = 0; i < places.Count; i++)
            {
                if (places[i] != kind) continue;
                if (wanted == 0) return i;
                wanted--;
            }
            return -1;
        }

        // The speed a velocity arrow starts with.
        public static float FirstSpeed(SpawnDomain domain, float height)
        {
            if (domain == SpawnDomain.Water) return 10f;
            if (domain == SpawnDomain.Ground) return 15f;
            return height >= 1f ? 80f : 30f;
        }
    }
}
