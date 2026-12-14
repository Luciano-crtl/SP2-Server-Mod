using System;
using System.Collections.Generic;
using System.Globalization;
using System.Xml.Linq;
using Assets.Scripts.Flight;
using Assets.Scripts.Flight.UI;
using Assets.Scripts.Multiplayer.ActivityFramework;
using Jundroo.Juicy.Widgets;
using SP2ServerMod.UI;
using UnityEngine;

namespace SP2ServerMod
{
    // Markers over the flight view (phase F5), for a player who has the mod: before the match starts, the spawns of the player's own team, with
    // the distance, so they can be found from the air. Read from the activity's own data (the StartLocations every player has) and shown with
    // the game's own widgets, under its menus. Gone as soon as the match starts (everybody is then taken to their spawn).
    internal static class SpawnMarkers
    {
        private const string IdPrefix = "sp2sm-marker-";
        private const float RefreshInterval = 0.25f;

        private sealed class Marker
        {
            public Widget Root;
            public TextWidget Text;
            public Vector3 Place;      // the absolute position
            public string Name, Icon;  // of its spawn type
        }

        private static readonly List<Marker> Markers = new List<Marker>();
        private static readonly List<Vector3> Places = new List<Vector3>();
        private static readonly List<SpawnType> Types = new List<SpawnType>();

        private static Widget parent;
        private static string color = "";
        private static float nextRefresh;
        private static bool placing, failed;

        public static void Tick()
        {
            if (failed || Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + RefreshInterval;
            try
            {
                string wanted = Read();
                if (wanted == null)
                {
                    Clear();
                    return;
                }

                Widget mainUi = MainUi();
                if (mainUi == null) return;
                if (mainUi != parent || Markers.Count != Places.Count || wanted != color || !SameTypes()) Build(mainUi, wanted);
                for (int i = 0; i < Markers.Count; i++) Markers[i].Place = Places[i];

                FlightScenePlayer player = FlightSceneScript.Instance.LocalPlayer;
                for (int i = 0; i < Markers.Count; i++)
                {
                    TextWidget text = Markers[i].Text;
                    string line = Markers[i].Name + " spawn " + (i + 1) + "  " + Distance(Vector3.Distance(player.GlobalPosition, Markers[i].Place));
                    if (text != null && text.Text != line) text.Text = line;
                }
            }
            catch (Exception e)
            {
                failed = true;
                SP2ServerModPlugin.Log.LogError("Spawn markers failed and are off until the game reloads the mod: " + e);
                Clear();
            }
        }

        // The spawns to show (in Places) and their colour; null when there is nothing to show.
        private static string Read()
        {
            if (!SP2ServerModPlugin.SpawnMarkersEnabled.Value) return null;
            FlightSceneScript scene = FlightSceneScript.Instance;
            FlightScenePlayer player = scene != null ? scene.LocalPlayer : null;
            NetworkedActivityScript activity = player != null ? player.NetworkedActivity : null;
            if (!MatchRules.IsOurs(activity)) return null;
            if (activity.State != NetworkedActivityState.Created && activity.State != NetworkedActivityState.Initialized) return null;

            NetworkedActivityPlayer member = activity.GetPlayer(player);
            string team = member != null && member.Team != null && member.Team.Id == NetworkedActivityTeamIds.Team2 ? "Team2" : "Team1";
            XElement data = activity.Data != null ? activity.Data.XmlData : null;
            if (data == null) return null;

            Places.Clear();
            Types.Clear();
            foreach (XElement group in data.Elements("StartLocations"))
            {
                if ((string)group.Attribute("teamId") != team) continue;
                foreach (XElement location in group.Elements("Location"))
                {
                    Vector3 position;
                    if (!TryParse((string)location.Attribute("position"), out position)) continue;
                    Places.Add(position);
                    Types.Add(SpawnTypes.In(data, SpawnTypes.Parse((string)location.Attribute(TypedSpawns.Attribute))));
                }
            }
            if (Places.Count == 0) return null;
            return team == "Team2" ? "#FF594D" : "#59B3FF";
        }

        private static bool SameTypes()
        {
            for (int i = 0; i < Markers.Count && i < Types.Count; i++)
                if (Markers[i].Name != Types[i].Name || Markers[i].Icon != Types[i].Icon) return false;
            return true;
        }

        private static void Build(Widget mainUi, string wanted)
        {
            Clear();
            for (int i = 0; i < Places.Count; i++)
            {
                XElement xml = XElement.Parse(
                    "<Empty id='" + IdPrefix + i + "' anchor='MiddleCenter' width='200' height='60'>" +
                    "<Image id='" + IdPrefix + "icon-" + i + "' anchor='MiddleCenter' width='34' height='34' color='" + wanted + "' />" +
                    "<Text id='" + IdPrefix + "text-" + i + "' anchor='MiddleCenter' position='0 -26' width='200' height='22' fontSize='16' " +
                    "fontStyle='Bold' alignment='Center' color='" + wanted + "' />" +
                    "</Empty>");
                Widget widget = mainUi.Context.CreateWidget(xml, mainUi, mainUi.Stylesheet);
                TextWidget text = widget.FindWidget<TextWidget>(IdPrefix + "text-" + i);
                KindIcons.Show(widget.FindWidget<ImageWidget>(IdPrefix + "icon-" + i), Types[i].Icon);
                if (text != null) text.TextMeshPro.raycastTarget = false;
                widget.transform.SetAsFirstSibling();   // under the game's other menus
                Markers.Add(new Marker { Root = widget, Text = text, Place = Places[i], Name = Types[i].Name, Icon = Types[i].Icon });
            }
            parent = mainUi;
            color = wanted;
            if (!placing)
            {
                Canvas.willRenderCanvases += Place;
                placing = true;
            }
        }

        // Right before the interface is drawn, when the camera has already moved: where each spawn is on the screen.
        private static void Place()
        {
            if (Markers.Count == 0) return;
            try
            {
                Camera camera = Assets.Scripts.Flight.Cameras.CameraManagerScript.Instance != null
                    ? Assets.Scripts.Flight.Cameras.CameraManagerScript.Instance.MainCamera
                    : null;
                if (camera == null) camera = Camera.main;
                RectTransform area = parent != null ? parent.Rect : null;
                Canvas canvas = area != null ? area.GetComponentInParent<Canvas>() : null;
                if (camera == null || canvas == null) return;
                Camera uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;

                foreach (Marker marker in Markers)
                {
                    if (marker.Root == null) continue;
                    Vector3 seen = camera.WorldToViewportPoint(Assets.Scripts.Utility.ConvertAbsoluteToFloatingOriginPosition(marker.Place));
                    bool shown = seen.z > 0f;
                    if (marker.Root.gameObject.activeSelf != shown) marker.Root.gameObject.SetActive(shown);
                    if (!shown) continue;

                    Vector2 local;
                    if (RectTransformUtility.ScreenPointToLocalPointInRectangle(area, new Vector2(seen.x * Screen.width, seen.y * Screen.height), uiCamera, out local))
                        marker.Root.Rect.localPosition = local;
                }
            }
            catch (Exception)
            {
                // the flight screen is going away: the next tick rebuilds or removes the markers
            }
        }

        // The game's flight screen: what is put there hides with the rest of the flight interface.
        private static Widget MainUi()
        {
            FlightSceneScript scene = FlightSceneScript.Instance;
            FlightUIScript ui = scene != null ? scene.FlightUI : null;
            Widget root = ui != null ? ui.RootWidget : null;
            return root != null ? root.FindWidget("main-ui") : null;
        }

        private static void Clear()
        {
            foreach (Marker marker in Markers)
            {
                try
                {
                    if (marker.Root != null) marker.Root.Destroy();
                }
                catch (Exception)
                {
                    // it went away with the flight screen
                }
            }
            Markers.Clear();
            parent = null;
        }

        private static string Distance(float meters)
        {
            return meters < 1000f ? meters.ToString("0", CultureInfo.InvariantCulture) + " m" : (meters / 1000f).ToString("0.0", CultureInfo.InvariantCulture) + " km";
        }

        private static bool TryParse(string text, out Vector3 value)
        {
            value = Vector3.zero;
            if (string.IsNullOrEmpty(text)) return false;
            string[] parts = text.Split(',');
            float x, y, z;
            if (parts.Length != 3 ||
                !float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x) ||
                !float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out y) ||
                !float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out z)) return false;
            value = new Vector3(x, y, z);
            return true;
        }

        public static void Shutdown()
        {
            if (placing) Canvas.willRenderCanvases -= Place;
            placing = false;
            Clear();
        }
    }
}
