using System.Collections.Generic;
using Assets.Scripts.Flight;
using Assets.Scripts.Multiplayer.ActivityFramework;
using UnityEngine;
using UnityEngine.Rendering;

namespace SP2ServerMod
{
    // A tall vertical beam at each spawn of a match, to find them from far away. Only the player who created the match's activity sees them,
    // while in it, and only with the "Spawn beams" option on. Drawn with a LineRenderer in world space, repositioned every frame from the
    // spawn's absolute coordinates (the game moves its world around the player: "floating origin"), and thickened with the distance so it stays
    // visible from kilometers.
    internal static class SpawnBeams
    {
        private sealed class Beam
        {
            public GameObject Object;
            public LineRenderer Line;
        }

        private static readonly string[] ShaderNames =
        {
            "Sprites/Default",
            "Hidden/Internal-Colored",
            "Unlit/Color",
            "Universal Render Pipeline/Unlit",
            "UI/Default",
        };

        private static readonly List<Beam> Beams = new List<Beam>();
        private static Material material;
        private static bool shaderSearched;
        private static bool noShaderLogged;

        // Every frame.
        public static void Tick()
        {
            MatchDefinition match = Wanted();
            if (match == null)
            {
                Trim(0);
                return;
            }

            Camera camera = Assets.Scripts.Flight.Cameras.CameraManagerScript.Instance != null
                ? Assets.Scripts.Flight.Cameras.CameraManagerScript.Instance.MainCamera
                : null;
            if (camera == null) camera = Camera.main;
            Vector3 viewer = camera != null ? camera.transform.position : Vector3.zero;
            float height = SP2ServerModPlugin.BeamHeight.Value;

            int used = 0;
            foreach (TeamDefinition team in match.Teams)
                foreach (SpawnPoint spawn in team.Spawns)
                {
                    if (used == Beams.Count) Beams.Add(new Beam());
                    Beam beam = Beams[used++];
                    if (beam.Line == null && !Create(beam)) continue;

                    Color color = ColorOf(match, team.Number);
                    beam.Line.startColor = new Color(color.r, color.g, color.b, 0.95f);   // opaque at the foot, fading toward the sky
                    beam.Line.endColor = new Color(color.r, color.g, color.b, 0.12f);

                    Vector3 ground = Assets.Scripts.Utility.ConvertAbsoluteToFloatingOriginPosition(spawn.Position);
                    beam.Line.SetPosition(0, ground + Vector3.down * 3f);
                    beam.Line.SetPosition(1, ground + Vector3.up * height);

                    float width = Mathf.Max(0.6f, Vector3.Distance(viewer, ground) * 0.0035f);
                    beam.Line.startWidth = width;
                    beam.Line.endWidth = width;
                }
            Trim(used);
        }

        // The match whose spawns get beams now: the one of the local player's activity, when they created it. Else null.
        private static MatchDefinition Wanted()
        {
            if (!SP2ServerModPlugin.BeamsEnabled.Value) return null;
            FlightSceneScript scene = FlightSceneScript.Instance;
            FlightScenePlayer player = scene != null ? scene.LocalPlayer : null;
            NetworkedActivityScript activity = player != null ? player.NetworkedActivity : null;
            if (!MatchRules.IsOurs(activity) || !activity.IsActivityHost) return null;
            foreach (MatchDefinition match in MatchRegistry.Loaded)
                if (match.ActivityId == activity.Data.Id) return match;
            return null;
        }

        // The plugin is being unloaded: every beam and the material go.
        public static void Shutdown()
        {
            Trim(0);
            if (material != null) Object.Destroy(material);
            material = null;
            shaderSearched = false;
        }

        // Team 1 blue, team 2 red, a free-for-all match orange.
        public static Color ColorOf(MatchDefinition match, int team)
        {
            if (match.Mode == MatchMode.FreeForAll) return new Color(1f, 0.7f, 0.1f, 1f);
            return team == 2 ? new Color(1f, 0.25f, 0.2f, 1f) : new Color(0.2f, 0.6f, 1f, 1f);
        }

        // Keeps the first "count" beams and destroys the others.
        private static void Trim(int count)
        {
            while (Beams.Count > count)
            {
                Beam beam = Beams[Beams.Count - 1];
                if (beam.Object != null) Object.Destroy(beam.Object);
                Beams.RemoveAt(Beams.Count - 1);
            }
        }

        private static bool Create(Beam beam)
        {
            if (!EnsureMaterial()) return false;

            GameObject go = new GameObject("SP2ServerModSpawnBeam");
            int layer = LayerMask.NameToLayer("Mod Layer 1");   // an empty layer the game's main camera draws
            go.layer = layer >= 0 ? layer : 0;

            LineRenderer line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.numCapVertices = 0;
            line.alignment = LineAlignment.View;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.sharedMaterial = material;

            beam.Object = go;
            beam.Line = line;
            return true;
        }

        private static bool EnsureMaterial()
        {
            if (material != null) return true;
            if (shaderSearched) return false;
            shaderSearched = true;
            foreach (string name in ShaderNames)
            {
                Shader shader = Shader.Find(name);
                if (shader == null) continue;
                material = new Material(shader);
                material.color = Color.white;   // the beam's own color comes from the line
                SP2ServerModPlugin.Log.LogInfo("Spawn beams use shader '" + name + "'");
                return true;
            }
            if (!noShaderLogged)
            {
                noShaderLogged = true;
                SP2ServerModPlugin.Log.LogWarning("Spawn beams cannot be drawn: none of the tried shaders exists in this build");
            }
            return false;
        }
    }
}
