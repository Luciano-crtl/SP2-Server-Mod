using System;
using System.Reflection;
using Assets.Scripts;
using UnityEngine;

namespace SP2ServerMod.MapView
{
    // The sea of the map: one flat blue surface at sea level. The game's own water builds its waves around the flight camera, so seen from the
    // map's camera it changes shade from picture to picture; the map's camera does not draw it (WaterLayers) and draws this instead.
    internal static class MapSea
    {
        public static readonly Color Color = new Color(0.16f, 0.33f, 0.52f, 1f);

        private static GameObject sheet;
        private static Mesh mesh;
        private static Material material;

        public static float Level
        {
            get { return GameWorld.Instance != null ? GameWorld.Instance.SeaLevel.GetValueOrDefault() : 0f; }
        }

        private static int? waterMask;

        // The layers the game draws water on: the map's camera leaves them out, and the ground is looked for under them.
        public static int WaterLayerMask
        {
            get { return waterMask ?? (waterMask = WaterLayers()).Value; }
        }

        private static int WaterLayers()
        {
            int mask = 0;
            int named = LayerMask.NameToLayer("Water");
            if (named >= 0) mask |= 1 << named;
            try
            {
                Type type = Type.GetType("WaveHarmonic.Crest.WaterRenderer, WaveHarmonic.Crest");
                UnityEngine.Object water = type != null ? UnityEngine.Object.FindFirstObjectByType(type) : null;
                object surface = water != null ? type.GetProperty("Surface")?.GetValue(water) : null;
                PropertyInfo layer = surface != null ? surface.GetType().GetProperty("Layer") : null;
                if (layer != null) mask |= 1 << (int)layer.GetValue(surface);
            }
            catch (Exception e)
            {
                SP2ServerModPlugin.Log.LogWarning("Map: the water's layer could not be read: " + e.Message);
            }
            return mask;
        }

        public static void Create()
        {
            Destroy();
            waterMask = null;   // read again for this flight
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null)
            {
                SP2ServerModPlugin.Log.LogWarning("Map: no shader for the sea; the sea floor will show");
                return;
            }
            material = new Material(shader) { color = Color };

            const float margin = 3000f;
            float x0 = MapWorld.MinX - margin, x1 = MapWorld.MaxX + margin, z0 = MapWorld.MinZ - margin, z1 = MapWorld.MaxZ + margin;
            float halfX = (x1 - x0) * 0.5f, halfZ = (z1 - z0) * 0.5f;
            mesh = new Mesh();
            mesh.vertices = new[]
            {
                new Vector3(-halfX, 0f, -halfZ), new Vector3(-halfX, 0f, halfZ), new Vector3(halfX, 0f, halfZ), new Vector3(halfX, 0f, -halfZ),
            };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            mesh.uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
            mesh.RecalculateBounds();

            sheet = new GameObject("SP2SM map sea");
            sheet.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = sheet.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            Place();
        }

        // The game moves the world around the player: the sheet follows.
        public static void Place()
        {
            if (sheet == null) return;
            Vector3 center = new Vector3((MapWorld.MinX + MapWorld.MaxX) * 0.5f, Level, (MapWorld.MinZ + MapWorld.MaxZ) * 0.5f);
            sheet.transform.position = Utility.ConvertAbsoluteToFloatingOriginPosition(center);
        }

        public static void Destroy()
        {
            if (sheet != null) UnityEngine.Object.Destroy(sheet);
            if (mesh != null) UnityEngine.Object.Destroy(mesh);
            if (material != null) UnityEngine.Object.Destroy(material);
            sheet = null;
            mesh = null;
            material = null;
        }
    }
}
