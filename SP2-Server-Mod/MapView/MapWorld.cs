using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Assets.Scripts;
using Assets.Scripts.Flight.Proximity;
using UnityEngine;

namespace SP2ServerMod.MapView
{
    // What the map needs to know about the world: where it ends, how high it is, what is under a point of the screen, and the loading of far
    // places (the game only keeps buildings and runways loaded near the player).
    internal static class MapWorld
    {
        public static float MinX = 0f, MaxX = 16200f, MinZ = -40500f, MaxZ = 8100f;
        public static float Top = 2500f;        // nothing of the terrain is higher than this

        private static GameObject loadPoint;
        private static Func<Transform> loadSource;
        private static Vector3 wanted;
        private static float wantedSince;
        private static readonly RaycastHit[] Hits = new RaycastHit[64];

        public static void ReadBounds()
        {
            ProximityLoader loader = ProximityLoader.Instance;
            if (loader == null || loader.Terrains == null) return;
            Vector3 offset = GameWorld.Instance.FloatingOriginOffset;
            float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue, top = 0f;
            foreach (Terrain terrain in loader.Terrains)
            {
                if (terrain == null || terrain.terrainData == null) continue;
                Vector3 at = terrain.transform.position + offset;
                Vector3 size = terrain.terrainData.size;
                minX = Mathf.Min(minX, at.x);
                maxX = Mathf.Max(maxX, at.x + size.x);
                minZ = Mathf.Min(minZ, at.z);
                maxZ = Mathf.Max(maxZ, at.z + size.z);
                top = Mathf.Max(top, at.y + size.y);
            }
            if (minX > maxX) return;
            MinX = minX;
            MaxX = maxX;
            MinZ = minZ;
            MaxZ = maxZ;
            Top = top;
        }

        // How high the ground (or a deck, a roof) is at this place; where there is none, deep under the sea.
        public static float GroundAt(Vector3 place)
        {
            Vector3 start = new Vector3(place.x, Top + 500f, place.z);
            int count = Physics.RaycastNonAlloc(Utility.ConvertAbsoluteToFloatingOriginPosition(start), Vector3.down, Hits, start.y + 2000f,
                Physics.DefaultRaycastLayers & ~MapSea.WaterLayerMask, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = Hits[i];
                if (hit.distance >= nearest || hit.collider.GetComponentInParent<Assets.Scripts.Craft.AircraftScript>() != null) continue;
                nearest = hit.distance;
            }
            return nearest < float.MaxValue ? start.y - nearest : MapSea.Level - 1000f;
        }

        // The first thing solid the line of sight through this screen point meets (ground, building, deck), never below the sea. The player's
        // own and other crafts are looked through.
        public static Vector3 Pick(MapViewState view, Vector2 screen, float width, float height)
        {
            Vector3 onPlane = view.ScreenToPlane(screen, width, height);
            Vector3 forward = view.Forward;
            float above = (Mathf.Max(Top, view.Center.y) + 500f - view.Center.y) / -forward.y;
            Vector3 start = onPlane - forward * above;
            float length = above + (view.Center.y + 500f) / -forward.y;

            int count = Physics.RaycastNonAlloc(Utility.ConvertAbsoluteToFloatingOriginPosition(start), forward, Hits, length, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = Hits[i];
                if (hit.distance >= nearest || hit.collider.GetComponentInParent<Assets.Scripts.Craft.AircraftScript>() != null) continue;
                nearest = hit.distance;
            }

            Vector3 point = nearest < float.MaxValue ? start + forward * nearest : start + forward * (start.y / -forward.y);
            if (point.y < 0f) point = start + forward * (start.y / -forward.y);   // under water: the surface of the sea
            return point;
        }

        // While "want" is on and the view stays put for a moment, its centre is added to the places the game loads around.
        public static void TickLoading(bool want, Vector3 center)
        {
            if (!want)
            {
                StopLoading();
                return;
            }
            Vector3 flat = new Vector3(center.x, 0f, center.z);
            if ((flat - wanted).sqrMagnitude > 300f * 300f)
            {
                wanted = flat;
                wantedSince = Time.unscaledTime;
            }
            if (Time.unscaledTime - wantedSince < 0.7f) return;

            List<Func<Transform>> points = LoadPoints();
            if (points == null) return;
            if (loadPoint == null)
            {
                loadPoint = new GameObject("SP2SM map load point");
                loadSource = () => loadPoint != null ? loadPoint.transform : null;
            }
            loadPoint.transform.position = Utility.ConvertAbsoluteToFloatingOriginPosition(new Vector3(center.x, 0f, center.z));
            if (!points.Contains(loadSource)) points.Add(loadSource);   // the game builds the list again when the player changes craft
        }

        public static bool Loading()
        {
            ProximityLoader loader = ProximityLoader.Instance;
            FieldInfo field = typeof(ProximityLoader).GetField("_proximityLoadedObjects", BindingFlags.Instance | BindingFlags.NonPublic);
            IList items = loader != null && field != null ? field.GetValue(loader) as IList : null;
            if (items == null) return false;
            foreach (object item in items)
            {
                ProximityLoader.ProximityLoaderItem entry = item as ProximityLoader.ProximityLoaderItem;
                if (entry != null && entry.State == ProximityLoader.ProximityLoaderItemState.Loading) return true;
            }
            return false;
        }

        public static void StopLoading()
        {
            wanted = new Vector3(float.MaxValue, 0f, 0f);
            if (loadPoint == null) return;
            List<Func<Transform>> points = LoadPoints();
            if (points != null) points.Remove(loadSource);
            UnityEngine.Object.Destroy(loadPoint);
            loadPoint = null;
            loadSource = null;
        }

        private static List<Func<Transform>> LoadPoints()
        {
            ProximityLoader loader = ProximityLoader.Instance;
            if (loader == null) return null;
            FieldInfo field = typeof(ProximityLoader).GetField("_playerTransforms", BindingFlags.Instance | BindingFlags.NonPublic);
            return field != null ? field.GetValue(loader) as List<Func<Transform>> : null;
        }
    }
}
