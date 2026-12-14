using System;
using System.Collections.Generic;
using System.Globalization;
using Assets.Scripts.Flight;
using Assets.Scripts.Flight.StartLocations;
using SP2ServerMod.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SP2ServerMod.MapView
{
    // The map, to set up a match (opened from the match's window): the world seen live from above or tilted. Right click on the map puts a new
    // spawn there, of the type chosen, for the team picked at the top; right click on a spawn opens its settings (type, height, velocity arrow,
    // go there, delete). Drag a spawn to move it, the arrow to turn it (for a velocity arrow, and with the right button, to set the speed too). Drag with the middle
    // button to turn and tilt the view; the compass at the top left turns with it and, clicked, puts north up. While the map is open the game
    // does not read the keyboard and the flight camera draws nothing.
    internal static class SpawnMap
    {
        private enum Drag
        {
            None,
            Pan,
            Move,
            Arrow,
            Rotate,
        }

        private struct Mark
        {
            public TeamDefinition Team;
            public int Index;
            public SpawnPoint Spawn;
            public Vector2 At, Tip, Direction;
        }

        private const float ZoomStep = 1.25f;
        private const float LoadBelow = 3000f;        // meters of half height under which far places are loaded
        private const float ArrowLength = 36f;        // of a spawn standing still, in the interface's units
        private const float VelocityStart = 40f;      // length of a velocity arrow at no speed
        private const float UnitsPerSpeed = 0.5f;     // and how much longer for each m/s
        private const float MaxSpeed = 400f;
        private const float RoseRadius = 82f;         // of the compass, in the interface's units
        private const float DegreesPerUnit = 0.3f;    // of a middle button drag

        private static MapScreen screen;
        private static MapViewState view;
        private static string matchId;

        private static Drag drag;
        private static Vector2 pressAt, lastMouse, grab;
        private static bool moved;
        private static SpawnPoint dragged;
        private static float draggedHeight, draggedAltitude;
        private static bool rightDrag;      // the arrow is being dragged with the right button: it becomes a velocity arrow

        // A circle at every spawn showing how far to the sides crafts are placed (switched from a spawn's menu). Kept between openings.
        public static bool ShowAreas;

        // The team of the spawns added from the map (the selector at the top). Kept between openings.
        public static int Team = 1;

        // The right click's window: where it was (for a new spawn) or which spawn it is about.
        private static Vector3 menuPoint;
        public static SpawnPoint MenuSpawn { get; private set; }

        private static MapViewState drawn;
        private static float drawnAt;
        private static int openFrames;

        private static float frameTime = 0.02f;
        private static float frameTimeBefore;
        private static float openedAt;
        private static bool speedLogged;
        private static bool loading;
        private static float loadingCheckedAt;

        private static readonly List<Mark> Marks = new List<Mark>();

        public static bool IsOpen
        {
            get { return screen != null; }
        }

        public static bool TypesShown
        {
            get { return screen != null && screen.TypesShown; }
        }

        // The match the map is setting up. By id: reading the files again makes new objects.
        public static MatchDefinition Match()
        {
            foreach (MatchDefinition match in MatchRegistry.Loaded)
                if (match.Id == matchId) return match;
            return null;
        }

        public static void Open(string match)
        {
            if (IsOpen) return;
            FlightScenePlayer player = Player();
            if (player == null)
            {
                Notifier.Say("The map opens during a flight");
                return;
            }
            try
            {
                matchId = match;
                if (Match() == null) return;
                frameTimeBefore = frameTime;
                MapWorld.ReadBounds();
                if (!MapCamera.Open()) return;
                view = new MapViewState { Center = player.GlobalPosition, HalfHeight = 1500f, Pitch = MapViewState.TopDown };
                screen = new MapScreen();
                FrameSpawns();

                drag = Drag.None;
                rightDrag = false;
                MenuSpawn = null;
                openFrames = 0;
                openedAt = Time.unscaledTime;
                speedLogged = false;
            }
            catch (Exception e)
            {
                SP2ServerModPlugin.Log.LogError("Couldn't open the map: " + e);
                Close();
            }
        }

        public static void Close()
        {
            if (drag == Drag.Move || drag == Drag.Arrow) EndDrag();
            drag = Drag.None;
            rightDrag = false;
            MenuSpawn = null;
            bool was = screen != null;
            if (screen != null)
            {
                screen.Destroy();
                screen = null;
            }
            MapWorld.StopLoading();
            MapCamera.Close();
            if (was) MatchRegistry.Touch();   // the mod's windows show the spawns as they are now
        }

        public static void Shutdown()
        {
            Close();
        }

        public static void Tick()
        {
            try
            {
                frameTime = Mathf.Lerp(frameTime, Time.unscaledDeltaTime, 0.05f);
                if (!IsOpen) return;
                if (Player() == null || Match() == null)
                {
                    Close();
                    return;
                }
                Run(Keyboard.current, Mouse.current);
            }
            catch (Exception e)
            {
                SP2ServerModPlugin.Log.LogError("Map: " + e);
                Close();   // whatever failed, the flight camera must come back
            }
        }

        // ---- What the map's windows ask for -----------------------------------------------

        private static void ShowMyCraft()
        {
            FlightScenePlayer player = Player();
            if (player != null) view.Center = player.GlobalPosition;
        }

        public static void ToggleTypes()
        {
            if (IsOpen) screen.ShowTypes(!screen.TypesShown);
        }

        private static void FrameSpawns()
        {
            MatchDefinition match = Match();
            if (match == null) return;
            bool any = false;
            Vector3 low = Vector3.zero, high = Vector3.zero;
            foreach (SpawnPoint spawn in match.AllSpawns())
            {
                low = any ? Vector3.Min(low, spawn.Position) : spawn.Position;
                high = any ? Vector3.Max(high, spawn.Position) : spawn.Position;
                any = true;
            }
            if (!any) return;
            float aspect = (float)Screen.width / Screen.height;
            float half = Mathf.Max((high.z - low.z) * 0.5f, (high.x - low.x) * 0.5f / aspect) * 1.6f;
            view.Center = (low + high) * 0.5f;
            view.HalfHeight = Mathf.Clamp(half, 500f, MapViewState.MaxHalfHeight);
        }

        public static bool Find(MatchDefinition match, SpawnPoint spawn, out TeamDefinition team, out int index)
        {
            foreach (TeamDefinition candidate in match.Teams)
            {
                index = candidate.Spawns.IndexOf(spawn);
                if (index < 0) continue;
                team = candidate;
                return true;
            }
            team = null;
            index = -1;
            return false;
        }

        public static void AddFromMenu(string type)
        {
            MatchDefinition match = Match();
            if (match == null) return;
            Add(match, type, menuPoint);
            CloseMenu();
        }

        public static void GoTo(SpawnPoint spawn)
        {
            if (MatchEditing.GoTo(spawn)) Close();
        }

        public static void CloseMenu()
        {
            MenuSpawn = null;
            if (screen != null) screen.CloseMenu();
        }

        // ---- One frame of the open map --------------------------------------------------------

        private static void Run(Keyboard keyboard, Mouse mouse)
        {
            MapCamera.Resize();
            float width = Screen.width, height = Screen.height;
            Vector2 at = mouse != null ? mouse.position.ReadValue() : new Vector2(width * 0.5f, height * 0.5f);
            MatchDefinition match = Match();

            screen.Update();
            BuildMarks(match, width, height);
            if (mouse != null) HandleMouse(mouse, match, at, width, height);
            if (!IsOpen) return;
            if (keyboard != null) HandleKeys(keyboard, match, at, width, height);

            view.Keep(MapWorld.MinX, MapWorld.MaxX, MapWorld.MinZ, MapWorld.MaxZ);
            openFrames++;
            bool draw = openFrames < 4 || drag != Drag.None || !Same(view, drawn) || Time.unscaledTime - drawnAt >= 0.1f;
            MapCamera.Frame(view, draw);
            if (draw)
            {
                drawn = view;
                drawnAt = Time.unscaledTime;
            }
            MapWorld.TickLoading(view.HalfHeight < LoadBelow, view.Center);

            BuildMarks(match, width, height);
            Paint(match, at, width, height);

            if (!speedLogged && Time.unscaledTime - openedAt > 6f)
            {
                speedLogged = true;
                SP2ServerModPlugin.Log.LogInfo("Map: " + Fps(frameTime) + " fps with the map open (" + Fps(frameTimeBefore) + " fps before opening it)");
            }
        }

        private static void HandleMouse(Mouse mouse, MatchDefinition match, Vector2 at, float width, float height)
        {
            bool over = screen.OverWindows(at);

            // The middle button turns and tilts the view, around what is in the middle of the screen.
            if (drag == Drag.Rotate)
            {
                Vector2 delta = (at - lastMouse) / screen.Scale;
                view.Rotate(delta.x, delta.y, DegreesPerUnit);
                lastMouse = at;
                if (!mouse.middleButton.isPressed)
                {
                    view.Settle();
                    drag = Drag.None;
                }
                return;
            }
            if (mouse.middleButton.wasPressedThisFrame && drag == Drag.None && !over)
            {
                CloseMenu();
                Recenter();
                drag = Drag.Rotate;
                lastMouse = at;
                return;
            }
            bool onRose = !over && drag == Drag.None && OnRose(at, height);

            float wheel = mouse.scroll.ReadValue().y;
            if (wheel != 0f && !over)
            {
                CloseMenu();
                view.Zoom(at, width, height, wheel > 0f ? 1f / ZoomStep : ZoomStep);
                Recenter();
            }

            if (mouse.rightButton.wasPressedThisFrame && drag == Drag.None && !over && !onRose)
            {
                Mark mark;
                bool onSpawn = SpawnAt(at, out mark);
                if (!onSpawn && ArrowAt(at, out mark))
                {
                    // Held and moved, the arrow gets a speed; let go where it was, the spawn's menu opens (when the button comes up).
                    CloseMenu();
                    drag = Drag.Arrow;
                    rightDrag = true;
                    dragged = mark.Spawn;
                    pressAt = lastMouse = at;
                    moved = false;
                }
                else
                {
                    MenuSpawn = onSpawn ? mark.Spawn : null;
                    if (!onSpawn) menuPoint = MapWorld.Pick(view, at, width, height);
                    screen.OpenMenu(at);
                }
            }

            if (mouse.leftButton.wasPressedThisFrame && onRose)
            {
                CloseMenu();
                Recenter();
                view.Heading = 0f;
                return;
            }

            if (mouse.leftButton.wasPressedThisFrame && drag == Drag.None && !over)
            {
                CloseMenu();
                pressAt = lastMouse = at;
                moved = false;
                Mark mark;
                if (ArrowAt(at, out mark))
                {
                    drag = Drag.Arrow;
                    dragged = mark.Spawn;
                }
                else if (SpawnAt(at, out mark))
                {
                    drag = Drag.Move;
                    dragged = mark.Spawn;
                    draggedHeight = SpawnMath.HeightOf(dragged, MapWorld.GroundAt(dragged.Position), MapSea.Level);
                    draggedAltitude = SpawnMath.AltitudeOf(dragged, MapSea.Level);
                    grab = mark.At - at;   // so the spawn does not jump under the mouse
                }
                else
                {
                    drag = Drag.Pan;
                    dragged = null;
                }
            }

            if (drag == Drag.None) return;
            if (!moved && (at - pressAt).magnitude > 5f * screen.Scale)
            {
                moved = true;
                if (rightDrag && dragged.Speed <= 0f) dragged.Speed = 5f;   // from here on the arrow's length is the speed
            }

            if (moved)
            {
                if (drag == Drag.Pan)
                {
                    view.Pan(lastMouse, at, width, height);
                    lastMouse = at;
                }
                else if (drag == Drag.Move)
                {
                    Place(dragged, MapWorld.Pick(view, at + grab, width, height), draggedHeight, draggedAltitude);
                }
                else DragArrow(at, width, height);
            }

            var button = rightDrag ? mouse.rightButton : mouse.leftButton;
            if (!button.wasReleasedThisFrame && button.isPressed) return;
            if (moved)
            {
                if (drag == Drag.Pan) Recenter();
                else EndDrag();
            }
            else if (rightDrag)
            {
                MenuSpawn = dragged;
                screen.OpenMenu(at);
            }
            drag = Drag.None;
            rightDrag = false;
        }

        // The arrow points where the mouse is; a velocity arrow is also as long as the mouse is far.
        private static void DragArrow(Vector2 at, float width, float height)
        {
            Vector3 onPlane = view.ScreenToPlane(at, width, height);
            Vector3 forward = view.Forward;
            Vector3 level = onPlane + forward * ((dragged.Position.y - onPlane.y) / forward.y);
            float heading = Mathf.Round(MapViewState.HeadingFrom(dragged.Position, level) / 5f) * 5f % 360f;
            dragged.Rotation = new Vector3(0f, heading, 0f);

            if (dragged.Speed <= 0f) return;
            float length = (at - view.WorldToScreen(dragged.Position, width, height)).magnitude / screen.Scale;
            dragged.Speed = Mathf.Clamp(Mathf.Round((length - VelocityStart) / UnitsPerSpeed / 5f) * 5f, 5f, MaxSpeed);
        }

        private static void HandleKeys(Keyboard keyboard, MatchDefinition match, Vector2 at, float width, float height)
        {
            if (UiFocus.TypingInATextField()) return;
            if (keyboard.hKey.wasPressedThisFrame) ShowMyCraft();
            if (keyboard.fKey.wasPressedThisFrame) FrameSpawns();

            // 1 to 9: a spawn of the first, second... spawn type of the list, at the mouse.
            int number = 0;
            UnityEngine.InputSystem.Controls.KeyControl[] digits =
            {
                keyboard.digit1Key, keyboard.digit2Key, keyboard.digit3Key, keyboard.digit4Key, keyboard.digit5Key, keyboard.digit6Key,
                keyboard.digit7Key, keyboard.digit8Key, keyboard.digit9Key,
            };
            UnityEngine.InputSystem.Controls.KeyControl[] pad =
            {
                keyboard.numpad1Key, keyboard.numpad2Key, keyboard.numpad3Key, keyboard.numpad4Key, keyboard.numpad5Key, keyboard.numpad6Key,
                keyboard.numpad7Key, keyboard.numpad8Key, keyboard.numpad9Key,
            };
            for (int i = 0; i < digits.Length; i++)
                if (digits[i].wasPressedThisFrame || pad[i].wasPressedThisFrame) number = i + 1;
            if (number == 0 || number > SpawnTypes.All.Count || drag != Drag.None || screen.OverWindows(at)) return;
            Add(match, SpawnTypes.All[number - 1].Id, MapWorld.Pick(view, at, width, height));
        }

        private static void Add(MatchDefinition match, string type, Vector3 point)
        {
            if (Team == 2 && match.Mode == MatchMode.FreeForAll) MatchEditing.SetTeams(match, true);
            TeamDefinition team = match.GetOrAddTeam(Team);
            float heading = team.Spawns.Count > 0 ? team.Spawns[team.Spawns.Count - 1].Rotation.y : view.Heading;
            SpawnPoint spawn = new SpawnPoint { Rotation = new Vector3(0f, heading, 0f), TypeId = type };
            MatchEditing.NewType = type;
            Place(spawn, point, 0f, 0f);
            MatchEditing.AddSpawn(match, Team, spawn);

            string wrong = Mismatch(team, spawn);
            if (wrong != null) Notifier.Say(wrong);
        }

        // Puts the spawn at this point of the map. In the air it keeps its height above what is under it (AGL) or, if set so, its altitude
        // above the sea (ASL); on the ground (height 0) it stays on the ground.
        private static void Place(SpawnPoint spawn, Vector3 point, float height, float altitude)
        {
            spawn.Position = new Vector3(point.x, spawn.Position.y, point.z);
            float ground = MapWorld.GroundAt(spawn.Position);
            if (spawn.AboveSea && height > 0f) SpawnMath.SetAltitude(spawn, altitude, ground, MapSea.Level);
            else SpawnMath.SetHeight(spawn, height, ground, MapSea.Level);
        }

        // A spawn of a water type on dry land, or of a ground type in the sea (at ground level: in the air it is the organizer's business).
        private static string Mismatch(TeamDefinition team, SpawnPoint spawn)
        {
            SpawnDomain domain = SpawnTypes.DomainOf(spawn.TypeId);
            if (domain == SpawnDomain.Air) return null;
            float ground = MapWorld.GroundAt(spawn.Position), sea = MapSea.Level;
            if (SpawnMath.HeightOf(spawn, ground, sea) > 0f) return null;
            bool water = SpawnMath.OnWater(ground, sea);
            string what = "A spawn of the type " + SpawnTypes.NameOf(spawn.TypeId) + " (team " + team.Number + ")";
            if (domain == SpawnDomain.Water && !water) return what + " is on land";
            if (domain == SpawnDomain.Ground && water) return what + " is on the water";
            return null;
        }

        // Moves the centre of the view along the line of sight to the ground under the middle of the screen (the picture does not change), so
        // that tilting and turning go around that point.
        private static void Recenter()
        {
            float width = Screen.width, height = Screen.height;
            view.Center = MapWorld.Pick(view, new Vector2(width * 0.5f, height * 0.5f), width, height);
        }

        // A spawn was dragged or its arrow was: save it.
        private static void EndDrag()
        {
            MatchDefinition match = Match();
            TeamDefinition team;
            int index;
            if (match == null || dragged == null || !moved || !Find(match, dragged, out team, out index)) return;
            MatchEditing.Commit(match);

            string what = drag == Drag.Move ? " moved" : " now points to " + dragged.Rotation.y.ToString("0", CultureInfo.InvariantCulture) + " degrees" +
                (dragged.Speed > 0f ? " at " + dragged.Speed.ToString("0", CultureInfo.InvariantCulture) + " m/s" : "");
            Notifier.Say((drag == Drag.Move ? Mismatch(team, dragged) : null) ?? "Spawn " + (index + 1) + " of team " + team.Number + what);
        }

        // ---- The marks -------------------------------------------------------------------

        private static void BuildMarks(MatchDefinition match, float width, float height)
        {
            Marks.Clear();
            foreach (TeamDefinition team in match.Teams)
                for (int i = 0; i < team.Spawns.Count; i++)
                {
                    SpawnPoint spawn = team.Spawns[i];
                    Vector2 at = view.WorldToScreen(spawn.Position, width, height);
                    Vector2 ahead = view.WorldToScreen(spawn.Position + MapViewState.HeadingVector(spawn.Rotation.y) * 100f, width, height) - at;
                    Vector2 direction = ahead.sqrMagnitude > 0.000001f ? ahead.normalized : Vector2.up;
                    float length = (spawn.Speed > 0f ? VelocityStart + spawn.Speed * UnitsPerSpeed : ArrowLength) * screen.Scale;
                    Marks.Add(new Mark { Team = team, Index = i, Spawn = spawn, At = at, Direction = direction, Tip = at + direction * length });
                }
        }

        private static bool SpawnAt(Vector2 at, out Mark found)
        {
            for (int i = Marks.Count - 1; i >= 0; i--)
                if ((Marks[i].At - at).magnitude <= 19f * screen.Scale)
                {
                    found = Marks[i];
                    return true;
                }
            found = default(Mark);
            return false;
        }

        private static bool ArrowAt(Vector2 at, out Mark found)
        {
            for (int i = Marks.Count - 1; i >= 0; i--)
                if ((Marks[i].Tip - at).magnitude <= 11f * screen.Scale)
                {
                    found = Marks[i];
                    return true;
                }
            found = default(Mark);
            return false;
        }

        private static void Paint(MatchDefinition match, Vector2 mouse, float width, float height)
        {
            float s = screen.Scale;
            screen.Picture(MapCamera.Texture);
            screen.BeginMarks();
            PaintPlaces(mouse, width, height);
            if (ShowAreas) PaintAreas(match, height);

            foreach (Mark mark in Marks)
            {
                if (!OnScreen(mark.At, width, height)) continue;
                Color color = SpawnBeams.ColorOf(match, mark.Team.Number);
                bool velocity = mark.Spawn.Speed > 0f;
                Color arrow = velocity ? new Color(1f, 0.85f, 0.2f) : color;
                screen.Line(mark.At, mark.Tip, (velocity ? 5f : 4f) * s, arrow);
                screen.Triangle(mark.Tip, 22f * s, mark.Direction, arrow);
                screen.Disc(mark.At, 36f * s, color);
                screen.Icon(mark.At, 27f * s, SpawnTypes.Find(mark.Spawn.TypeId)?.Icon ?? "star", Color.white);
                Vector2 corner = mark.At + new Vector2(17f, -15f) * s;
                screen.Disc(corner, 17f * s, new Color(0.12f, 0.12f, 0.12f));
                screen.Write(corner, (mark.Index + 1).ToString(CultureInfo.InvariantCulture), 12f, Color.white, true);
                if (velocity)
                    screen.Write(mark.Tip + mark.Direction * (24f * s), mark.Spawn.Speed.ToString("0", CultureInfo.InvariantCulture) + " m/s", 15f, arrow, true);
                if (!mark.Spawn.OnGround && mark.Spawn.Position.y >= 2f) screen.Write(mark.At + new Vector2(0f, -30f * s), "air", 14f, Color.white, true);
                if (Mismatch(mark.Team, mark.Spawn) != null) screen.Write(mark.At + new Vector2(0f, 30f * s), "!", 24f, new Color(1f, 0.75f, 0f), true);
            }

            FlightScenePlayer player = Player();
            Vector2 me = view.WorldToScreen(player.GlobalPosition, width, height);
            if (OnScreen(me, width, height))
            {
                Vector2 ahead = view.WorldToScreen(player.GlobalPosition + MapViewState.HeadingVector(player.Rotation.y) * 100f, width, height) - me;
                screen.Triangle(me, 26f * s, ahead.sqrMagnitude > 0.000001f ? ahead.normalized : Vector2.up, new Color(1f, 1f, 0.35f));
                screen.Write(me + new Vector2(0f, -24f * s), "you", 14f, Color.white, true);
            }
            PaintRose(mouse, height);
            screen.EndMarks();

            float perPixel = view.MetersPerPixel(height);
            float meters = Nice(perPixel * 160f * s);
            screen.SetScale(meters / perPixel, meters >= 1000f
                ? (meters / 1000f).ToString("0.#", CultureInfo.InvariantCulture) + " km"
                : meters.ToString("0", CultureInfo.InvariantCulture) + " m");

            if (Time.unscaledTime - loadingCheckedAt > 0.3f)
            {
                loadingCheckedAt = Time.unscaledTime;
                loading = MapWorld.Loading();
            }
            Vector3 under = view.ScreenToPlane(mouse, width, height);
            string status = "x " + under.x.ToString("0", CultureInfo.InvariantCulture) + "  z " + under.z.ToString("0", CultureInfo.InvariantCulture) +
                            "   |   " + Fps(frameTime) + " fps";
            if (loading) status += "   |   loading the area...";
            string problem = PanelText.Problem(match);
            IList<string> warnings = MatchRegistry.WarningsOf(match.Id);
            if (problem != null) status += "   |   not in the activity list yet: " + problem;
            else if (warnings.Count > 0) status += "   |   " + warnings[0];
            if (screen.Status != null) screen.Status.Say(status, Time.unscaledTime - Notifier.LastAt < 6f ? Notifier.LastText : "");
        }

        // The spawn areas, true to scale, lying on the map: the spread reaches that far to each side of the spawn.
        private static void PaintAreas(MatchDefinition match, float height)
        {
            float perPixel = view.MetersPerPixel(height), flat = Mathf.Sin(view.Pitch * Mathf.Deg2Rad);
            foreach (Mark mark in Marks)
            {
                float radius = mark.Spawn.Spread / perPixel;
                if (radius >= 1f) screen.Area(mark.At, new Vector2(radius * 2f, radius * 2f * flat), SpawnBeams.ColorOf(match, mark.Team.Number));
            }
        }

        // The compass at the top left: a rose that turns with the view, and its letters (upright).
        private static Vector2 RoseAt(float height)
        {
            float margin = (RoseRadius + 18f) * screen.Scale;
            return new Vector2(margin, height - margin);
        }

        private static bool OnRose(Vector2 at, float height)
        {
            return (at - RoseAt(height)).magnitude <= RoseRadius * screen.Scale;
        }

        private static readonly string[] Cardinals = { "N", "E", "S", "W" };
        private static readonly string[] Others = { "NE", "SE", "SW", "NW" };

        private static void PaintRose(Vector2 mouse, float height)
        {
            float radius = RoseRadius * screen.Scale;
            Vector2 center = RoseAt(height);
            bool hover = (mouse - center).magnitude <= radius;
            screen.Rose(center, radius * 2f, view.Heading, hover ? Color.white : new Color(0.93f, 0.93f, 0.93f, 1f));

            Color ink = new Color(0.1f, 0.11f, 0.14f), red = new Color(0.7f, 0.1f, 0.06f);
            for (int i = 0; i < 4; i++)
            {
                screen.Write(view.CompassPoint(center, radius * CompassRose.CardinalText, i * 90f), Cardinals[i], 17f, i == 0 ? red : ink, true, true);
                screen.Write(view.CompassPoint(center, radius * CompassRose.OtherText, i * 90f + 45f), Others[i], 11f, ink, true, true);
            }
            if (hover) screen.Write(center + new Vector2(0f, -radius - 14f * screen.Scale), "click: north up", 13f, Color.white, true);
        }

        // The game's own start places, to find one's way: a dot each, with the name when close enough or under the mouse.
        private static void PaintPlaces(Vector2 mouse, float width, float height)
        {
            StartLocationManagerScript manager = FlightSceneScript.Instance.StartLocationManager;
            if (manager == null) return;
            float s = screen.Scale;
            foreach (StartLocationData location in manager.Locations)
            {
                if (location == null || string.IsNullOrEmpty(location.DisplayName)) continue;
                Vector2 at = view.WorldToScreen(location.Position, width, height);
                if (!OnScreen(at, width, height)) continue;
                screen.Disc(at, 9f * s, new Color(0.85f, 0.85f, 0.85f));
                if (view.HalfHeight < 4000f || (at - mouse).magnitude < 12f * s)
                    screen.Write(at + new Vector2(10f * s, 0f), location.DisplayName, 14f, new Color(0.9f, 0.9f, 0.9f), false);
            }
        }

        // ---- Small things ---------------------------------------------------------------

        private static FlightScenePlayer Player()
        {
            FlightSceneScript scene = FlightSceneScript.Instance;
            return scene != null ? scene.LocalPlayer : null;
        }

        private static bool OnScreen(Vector2 at, float width, float height)
        {
            return at.x > -60f && at.x < width + 60f && at.y > -60f && at.y < height + 60f;
        }

        private static bool Same(MapViewState a, MapViewState b)
        {
            return a.Center == b.Center && a.HalfHeight == b.HalfHeight && a.Pitch == b.Pitch && a.Heading == b.Heading;
        }

        // 1, 2 or 5 times a power of ten, not above the given length.
        private static float Nice(float meters)
        {
            float power = Mathf.Pow(10f, Mathf.Floor(Mathf.Log10(Mathf.Max(1f, meters))));
            return meters >= 5f * power ? 5f * power : meters >= 2f * power ? 2f * power : power;
        }

        private static string Fps(float seconds)
        {
            return (1f / Mathf.Max(0.0001f, seconds)).ToString("0", CultureInfo.InvariantCulture);
        }
    }
}
