using System;
using System.Collections.Generic;
using Assets.Scripts;
using Assets.Scripts.Flight;
using Assets.Scripts.Flight.Proximity;
using Assets.Scripts.Flight.Proximity.Occlusion;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SP2ServerMod.MapView
{
    // The map's own camera, drawing the world into a texture. While the map is open the flight camera draws nothing (that is what saves the
    // graphics card), and the settings that hide far detail are raised for the map. Everything is put back when the map closes.
    internal static class MapCamera
    {
        private static GameObject holder;
        private static Camera camera;
        private static RenderTexture texture;
        private static bool active;

        // The flight camera as it was.
        private static Camera main;
        private static int mainMask;
        private static CameraClearFlags mainClear;
        private static Color mainBackground;
        private static bool mainPostProcessing;

        private static float lodBias;
        private static bool occlusionWasOn;
        private static readonly List<Action> Restore = new List<Action>();

        // Changed only while the map camera draws.
        private static SphericalHarmonicsL2 ambient;
        private static bool fog;

        public static RenderTexture Texture
        {
            get { return texture; }
        }

        public static bool Open()
        {
            FlightSceneScript scene = FlightSceneScript.Instance;
            main = scene != null && scene.CameraScript != null ? scene.CameraScript.MainCamera : null;
            if (main == null) return false;

            mainMask = main.cullingMask != 0 ? main.cullingMask : ~0;
            mainClear = main.clearFlags;
            mainBackground = main.backgroundColor;
            mainPostProcessing = main.GetUniversalAdditionalCameraData().renderPostProcessing;
            lodBias = QualitySettings.lodBias;

            holder = new GameObject("SP2SM map camera");
            camera = holder.AddComponent<Camera>();
            camera.enabled = false;
            camera.orthographic = true;
            camera.nearClipPlane = 1f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = MapSea.Color;
            camera.useOcclusionCulling = false;
            UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            Resize();

            OcclusionManager occlusion = OcclusionManager.Instance;
            occlusionWasOn = occlusion != null && occlusion.enabled;
            if (occlusionWasOn) occlusion.enabled = false;   // it hides places the flight camera does not look at

            if (ProximityLoader.Instance != null)
                foreach (Terrain terrain in ProximityLoader.Instance.Terrains)
                {
                    if (terrain == null) continue;
                    Terrain t = terrain;
                    float pixelError = t.heightmapPixelError, basemap = t.basemapDistance;
                    Restore.Add(() =>
                    {
                        if (t == null) return;
                        t.heightmapPixelError = pixelError;
                        t.basemapDistance = basemap;
                    });
                    t.heightmapPixelError = Mathf.Min(pixelError, 5f);
                    t.basemapDistance = 20000f;
                }

            MapSea.Create();

            RenderPipelineManager.beginCameraRendering += OnBegin;
            RenderPipelineManager.endCameraRendering += OnEnd;
            active = true;
            return true;
        }

        public static void Resize()
        {
            if (camera == null) return;
            int width = Mathf.Max(64, Screen.width), height = Mathf.Max(64, Screen.height);
            if (texture != null && texture.width == width && texture.height == height) return;
            camera.targetTexture = null;
            Release();
            // A format without transparency: the world's shaders write anything in the alpha channel, and the picture must not let the screen
            // behind show through.
            texture = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RGB111110Float)
                ? new RenderTexture(width, height, 24, RenderTextureFormat.RGB111110Float)
                : new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            texture.Create();
            camera.targetTexture = texture;
        }

        // Called every frame while the map is open: keeps the flight camera dark and, when "draw" is true, has the map drawn this frame.
        public static void Frame(MapViewState view, bool draw)
        {
            if (!active) return;
            DarkenMain();
            if (draw)
            {
                QualitySettings.lodBias = view.HalfHeight < 700f ? Mathf.Max(lodBias, 40f) : view.HalfHeight < 2500f ? Mathf.Max(lodBias, 10f) : lodBias;

                Vector3 forward = view.Forward;
                float tilt = view.Pitch >= 89f ? 0f : view.HalfHeight / Mathf.Tan(view.Pitch * Mathf.Deg2Rad);
                float distance = (Mathf.Max(MapWorld.Top, view.Center.y) + 300f - view.Center.y) / -forward.y + tilt;
                camera.orthographicSize = view.HalfHeight;
                camera.aspect = (float)texture.width / texture.height;
                camera.farClipPlane = distance + tilt + (view.Center.y + 500f) / -forward.y;
                holder.transform.SetPositionAndRotation(Utility.ConvertAbsoluteToFloatingOriginPosition(view.Center - forward * distance),
                    Quaternion.LookRotation(forward, view.Up));
                camera.cullingMask = mainMask & ~(1 << 5) & ~MapSea.WaterLayerMask;   // what the flight shows, but the interface and the water
                MapSea.Place();
            }
            camera.enabled = draw;
        }

        public static void Close()
        {
            if (!active) return;
            active = false;
            RenderPipelineManager.beginCameraRendering -= OnBegin;
            RenderPipelineManager.endCameraRendering -= OnEnd;

            Try(() =>
            {
                if (main == null) return;
                main.cullingMask = mainMask;
                main.clearFlags = mainClear;
                main.backgroundColor = mainBackground;
                main.GetUniversalAdditionalCameraData().renderPostProcessing = mainPostProcessing;
            });
            Try(() => QualitySettings.lodBias = lodBias);
            Try(() =>
            {
                if (occlusionWasOn && OcclusionManager.Instance != null) OcclusionManager.Instance.enabled = true;
            });
            foreach (Action action in Restore) Try(action);
            Restore.Clear();
            Try(() =>
            {
                if (camera != null) camera.targetTexture = null;   // both are gone already if the flight was left
                if (holder != null) UnityEngine.Object.Destroy(holder);
            });
            Try(Release);
            Try(MapSea.Destroy);
            camera = null;
            holder = null;
            main = null;
        }

        private static void DarkenMain()
        {
            if (main == null) return;
            if (main.cullingMask != 0) mainMask = main.cullingMask;   // the game changed it meanwhile: keep the new value
            main.cullingMask = 0;
            main.clearFlags = CameraClearFlags.SolidColor;
            main.backgroundColor = Color.black;
            main.GetUniversalAdditionalCameraData().renderPostProcessing = false;
        }

        // The map is drawn without fog and with extra ambient light, so it can be read at night too.
        private static void OnBegin(ScriptableRenderContext context, Camera which)
        {
            if (which != camera) return;
            fog = RenderSettings.fog;
            RenderSettings.fog = false;
            ambient = RenderSettings.ambientProbe;
            SphericalHarmonicsL2 brighter = ambient;
            brighter.AddAmbientLight(new Color(0.3f, 0.3f, 0.33f));
            RenderSettings.ambientProbe = brighter;
        }

        private static void OnEnd(ScriptableRenderContext context, Camera which)
        {
            if (which != camera) return;
            RenderSettings.fog = fog;
            RenderSettings.ambientProbe = ambient;
        }

        private static void Release()
        {
            if (texture == null) return;
            texture.Release();
            UnityEngine.Object.Destroy(texture);
            texture = null;
        }

        private static void Try(Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                SP2ServerModPlugin.Log.LogWarning("Map: could not put a setting back: " + e.Message);
            }
        }
    }
}
