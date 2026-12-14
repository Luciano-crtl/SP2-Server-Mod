using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml.Linq;
using Assets.Scripts.Flight.StartLocations;
using Assets.Scripts.Multiplayer.ActivityFramework;
using UnityEngine;

// Round trip of the F2 model outside the game: build a match the way the menu does, save it, read it back, clone it, make the activity XML and
// feed that to the game's own parser. Uses the mod's real code through reflection (its types are internal).
internal static class Program
{
    private static Assembly mod;
    private static int failures;

    private static void Check(string what, bool ok)
    {
        Console.WriteLine((ok ? "  ok   " : "  FAIL ") + what);
        if (!ok) failures++;
    }

    private static object Clone0(Type matchType, object match)
    {
        object copy = matchType.GetMethod("Clone").Invoke(match, null);
        foreach (object team in (IList)Get(copy, "Teams"))
            foreach (object spawn in (IList)Get(team, "Spawns")) Set(spawn, "Speed", 0f);
        return copy;
    }

    // The mod's CompatibilityCheck against the game's real DLLs: the number of things it did not find.
    private static int RunCompat()
    {
        Type check = T("CompatibilityCheck");
        check.GetMethod("Run", BindingFlags.Public | BindingFlags.Static).Invoke(null, null);
        return (int)check.GetProperty("Missing", BindingFlags.Public | BindingFlags.Static).GetValue(null);
    }

    private static object Prop(object o, string prop)
    {
        return o.GetType().GetProperty(prop).GetValue(o);
    }

    // At most CraftList.Max crafts go in a list.
    private static bool MaxCraftsOk(Type craftList, Func<string, string, string, string, object> choice)
    {
        Type choiceType = choice("a.xml", "", "", "").GetType();
        IList list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(choiceType));
        int added = 0;
        for (int i = 0; i < 10; i++)
            if ((bool)Call(craftList, "Upsert", list, choice("c" + i + ".xml", "", "", ""))) added++;
        return added == 8 && list.Count == 8;
    }

    private static Type T(string name) { return mod.GetType("SP2ServerMod." + name); }
    private static object Get(object o, string prop)
    {
        FieldInfo field = o.GetType().GetField(prop);
        return field != null ? field.GetValue(o) : o.GetType().GetProperty(prop).GetValue(o);
    }
    private static void Set(object o, string prop, object value) { o.GetType().GetField(prop).SetValue(o, value); }
    private static object Call(Type t, string name, params object[] args)
    {
        return t.GetMethod(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, args);
    }

    // The geometry of the map's view (MapView/MapMath.cs): no part of the game in it.
    private static void MapGeometry()
    {
        Type type = T("MapView.MapViewState");
        const float w = 1600f, h = 900f;
        Func<float, float, object> make = (pitch, heading) =>
        {
            object made = Activator.CreateInstance(type);
            Set(made, "Center", new Vector3(8000f, 20f, -30000f));
            Set(made, "HalfHeight", 450f);
            Set(made, "Pitch", pitch);
            Set(made, "Heading", heading);
            return made;
        };
        Func<object, Vector3, Vector2> toScreen = (v, p) => (Vector2)type.GetMethod("WorldToScreen").Invoke(v, new object[] { p, w, h });
        Func<object, Vector2, Vector3> toPlane = (v, p) => (Vector3)type.GetMethod("ScreenToPlane").Invoke(v, new object[] { p, w, h });
        Func<Vector3, Vector3, bool> near = (a, b) => (a - b).magnitude < 0.05f;
        Func<Vector2, Vector2, bool> near2 = (a, b) => (a - b).magnitude < 0.05f;

        object top = make(90f, 0f);
        Vector3 center = (Vector3)Get(top, "Center");
        Check("the centre is in the middle of the screen", near2(toScreen(top, center), new Vector2(800f, 450f)));
        Check("top view, north up: 100 m north is 100 px up (1 m per pixel)", near2(toScreen(top, center + new Vector3(0f, 0f, 100f)), new Vector2(800f, 550f)));
        Check("top view: east is to the right", near2(toScreen(top, center + new Vector3(100f, 0f, 0f)), new Vector2(900f, 450f)));
        Check("top view: height does not move a point", near2(toScreen(top, center + new Vector3(0f, 500f, 0f)), new Vector2(800f, 450f)));

        foreach (float pitch in new[] { 90f, 45f })
            foreach (float heading in new[] { 0f, 45f, 90f, 225f })
            {
                object v = make(pitch, heading);
                Vector3 there = center + new Vector3(123f, 0f, -77f);
                Check("pitch " + pitch + ", heading " + heading + ": world to screen and back", near(toPlane(v, toScreen(v, there)), there));
            }

        object iso = make(45f, 0f);
        Check("isometric: a higher point is drawn higher on the screen", toScreen(iso, center + new Vector3(0f, 100f, 0f)).y > 500f);
        Check("isometric: the ground is foreshortened", Mathf.Abs(toScreen(iso, center + new Vector3(0f, 0f, 100f)).y - 520.71f) < 0.1f);

        object turned = make(90f, 90f);
        Check("turned 90: east is up", near2(toScreen(turned, center + new Vector3(100f, 0f, 0f)), new Vector2(800f, 550f)));

        foreach (float pitch in new[] { 90f, 45f })
        {
            object v = make(pitch, 45f);
            Vector2 from = new Vector2(300f, 200f), to = new Vector2(420f, 260f);
            Vector3 held = toPlane(v, from);
            type.GetMethod("Pan").Invoke(v, new object[] { from, to, w, h });
            Check("pitch " + pitch + ": dragging keeps the ground under the mouse", near2(toScreen(v, held), to));

            Vector2 cursor = new Vector2(1200f, 700f);
            Vector3 anchor = toPlane(v, cursor);
            type.GetMethod("Zoom").Invoke(v, new object[] { cursor, w, h, 0.8f });
            Check("pitch " + pitch + ": zooming keeps the ground under the mouse", near2(toScreen(v, anchor), cursor) && Mathf.Abs((float)Get(v, "HalfHeight") - 360f) < 0.01f);
        }

        object limits = make(90f, 0f);
        type.GetMethod("Zoom").Invoke(limits, new object[] { new Vector2(10f, 10f), w, h, 0.0001f });
        Check("the zoom stops at its closest", Mathf.Abs((float)Get(limits, "HalfHeight") - 50f) < 0.01f);
        type.GetMethod("Keep").Invoke(limits, new object[] { 0f, 100f, 0f, 100f });
        Vector3 kept = (Vector3)Get(limits, "Center");
        Check("the view stays inside the world", kept.x == 100f && kept.z == 0f);

        Check("heading to the east is 90", Mathf.Abs((float)Call(type, "HeadingFrom", center, center + new Vector3(10f, 0f, 0f)) - 90f) < 0.01f);
        Check("heading to the west is 270", Mathf.Abs((float)Call(type, "HeadingFrom", center, center + new Vector3(-10f, 0f, 0f)) - 270f) < 0.01f);

        // The middle button and the compass.
        Action<object, float, float> drag = (v, across, up) => type.GetMethod("Rotate").Invoke(v, new object[] { across, up, 0.5f });
        object spin = make(90f, 0f);
        drag(spin, 20f, 0f);
        Check("a drag across turns the map", (float)Get(spin, "Heading") == 10f && (float)Get(spin, "Pitch") == 90f);
        drag(spin, -40f, 0f);
        Check("the heading stays between 0 and 360", (float)Get(spin, "Heading") == 350f);
        drag(spin, 0f, 60f);
        Check("a drag up tilts the view", (float)Get(spin, "Pitch") == 60f);
        drag(spin, 0f, 1000f);
        Check("the view tilts no lower than 30 degrees", (float)Get(spin, "Pitch") == 30f);
        drag(spin, 0f, -1000f);
        Check("and back no further than straight down", (float)Get(spin, "Pitch") == 90f);
        object almost = make(87.5f, 358f);
        type.GetMethod("Settle").Invoke(almost, null);
        Check("almost straight down and almost north settle there", (float)Get(almost, "Pitch") == 90f && (float)Get(almost, "Heading") == 0f);
        object apart = make(70f, 20f);
        type.GetMethod("Settle").Invoke(apart, null);
        Check("anything else is left as it is", (float)Get(apart, "Pitch") == 70f && (float)Get(apart, "Heading") == 20f);

        Func<object, float, Vector2> at = (v, bearing) => (Vector2)type.GetMethod("CompassPoint").Invoke(v, new object[] { new Vector2(100f, 100f), 50f, bearing });
        Check("north up: N is above the compass, E to its right", near2(at(make(90f, 0f), 0f), new Vector2(100f, 150f)) && near2(at(make(90f, 0f), 90f), new Vector2(150f, 100f)));
        Check("facing east: E is above, N to the left", near2(at(make(90f, 90f), 90f), new Vector2(100f, 150f)) && near2(at(make(90f, 90f), 0f), new Vector2(50f, 100f)));
        object east = make(90f, 90f);
        Vector2 northward = toScreen(east, center + new Vector3(0f, 0f, 100f)) - toScreen(east, center);
        Check("the compass agrees with the map", (northward.normalized - (at(east, 0f) - new Vector2(100f, 100f)).normalized).magnitude < 0.01f);
    }

    private static IList Fighters(object team)
    {
        return ListOf(team, "fighter");
    }

    private static IList ListOf(object team, string type)
    {
        return (IList)team.GetType().GetMethod("CraftsFor").Invoke(team, new object[] { type });
    }

    private static XElement ActivityOf(Type matchType, object match)
    {
        return (XElement)T("MatchRegistry").GetMethod("BuildActivityXml", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null,
            new object[] { Clone0(matchType, match) });
    }

    private static IList Library() => (IList)T("SpawnTypes").GetProperty("All").GetValue(null);
    private static string[] LibraryIds() => Library().Cast<object>().Select(t => (string)Get(t, "Id")).ToArray();
    private static object Domain(string name) => Enum.Parse(T("SpawnDomain"), name);

    // The spawn types: a list of crafts for each type and team, a type on each spawn, the organizer's own list and the spawn a player is sent to.
    private static void SpawnTypeTests(Type matchType, Type store, Type craftList, Func<string, string, string, string, object> choice, object withCrafts)
    {
        Console.WriteLine("---- spawn types");
        Type types = T("SpawnTypes");
        Call(types, "Reset");
        Check("four types to start with: fighter, bomber, ship, land", LibraryIds().SequenceEqual(new[] { "fighter", "bomber", "ship", "land" }));
        Check("'aircraft' means fighter, ids are cleaned, nothing is nothing",
            (string)Call(types, "Parse", "Aircraft") == "fighter" && (string)Call(types, "Parse", " My Jet!<x> ") == "my-jetx" && (string)Call(types, "Parse", (string)null) == "");

        object match = Clone0(matchType, withCrafts);
        Set(match, "Id", "types");
        Set(match, "SourceFile", null);
        object team = matchType.GetMethod("Team").Invoke(match, new object[] { 1 });
        Func<object, string, object, bool> add = (t, type, craft) => (bool)t.GetType().GetMethod("Add").Invoke(t, new object[] { type, craft });
        Check("each type has its own list", add(team, "bomber", choice("b17.xml", "BOMB", "", "B-17")) && add(team, "ship", choice("boat.xml", "", "", "Boat")) &&
                                            ListOf(team, "fighter").Count == 3 && ListOf(team, "bomber").Count == 1 && ListOf(team, "ship").Count == 1 &&
                                            ListOf(team, "land").Count == 0);
        Check("the added craft knows its type", (string)Get(ListOf(team, "bomber")[0], "TypeId") == "bomber");
        Set(((IList)Get(team, "Spawns"))[1], "TypeId", "bomber");

        Set(((IList)Get(team, "Spawns"))[1], "AboveSea", true);
        Check("Save with spawn types", (bool)Call(store, "Save", match));
        object back = Call(store, "Load", (string)Get(match, "SourceFile"));
        object backTeam = matchType.GetMethod("Team").Invoke(back, new object[] { 1 });
        Func<object, int, string> spawnType = (t, i) => (string)Get(((IList)Get(t, "Spawns"))[i], "TypeId");
        Check("lists and spawn types survive the file",
            ListOf(backTeam, "fighter").Count == 3 && ListOf(backTeam, "bomber").Count == 1 && ListOf(backTeam, "ship").Count == 1 &&
            spawnType(backTeam, 0) == "fighter" && spawnType(backTeam, 1) == "bomber");
        Check("the same XML after the round trip", XNode.DeepEquals((XElement)Call(store, "ToXml", match), (XElement)Call(store, "ToXml", back)));
        Check("ASL is kept in the file, AGL is the default", (bool)Get(((IList)Get(backTeam, "Spawns"))[1], "AboveSea") && !(bool)Get(((IList)Get(backTeam, "Spawns"))[0], "AboveSea"));
        XElement written = (XElement)Call(store, "ToXml", back);
        Check("the file says what the types it uses are",
            written.Element("Types").Elements("Type").Select(e => (string)e.Attribute("id")).OrderBy(x => x).SequenceEqual(new[] { "bomber", "fighter", "ship" }));
        object cloned = matchType.GetMethod("Clone").Invoke(back, null);
        object clonedTeam = matchType.GetMethod("Team").Invoke(cloned, new object[] { 1 });
        Check("a copy of the match keeps lists and spawn types", ListOf(clonedTeam, "bomber").Count == 1 && spawnType(clonedTeam, 1) == "bomber");

        XElement activity = ActivityOf(matchType, back);
        var crafts = activity.Element("Data").Elements("Craft").Where(e => (string)e.Attribute("team") == "1").ToList();
        Check("every list goes into the match, with its type", crafts.Count == 5 && crafts.Count(e => (string)e.Attribute("type") == "bomber") == 1 &&
                                                               crafts.Count(e => (string)e.Attribute("type") == "ship") == 1);
        Check("the organizer's types go into the match", activity.Element("Data").Elements("SpawnType").Count() == 4);
        NetworkedActivityData data = NetworkedActivityData.LoadFromXml(activity);
        Check("the game's parser takes spawns and crafts with types", data != null);
        IList read = (IList)Call(craftList, "Read", data.XmlData, 1);
        Check("Read gives the crafts back with their types", read.Count == 5 && read.Cast<object>().Count(c => (string)Get(c, "TypeId") == "bomber") == 1);

        IList places = (IList)Call(T("TypedSpawns"), "PlaceTypes", data.XmlData, "Team1");
        Check("the type of each spawn, in the game's order", places.Count == ((IList)Get(backTeam, "Spawns")).Count && (string)places[0] == "fighter" && (string)places[1] == "bomber");
        var startPlaces = data.XmlData.Elements("StartLocations").Where(g => (string)g.Attribute("teamId") == "Team1").Elements()
            .Select(x => new StartLocationData(x, StartLocationType.Temp)).ToList();
        Check("the game reads the same number of start places", startPlaces.Count == places.Count);

        // The same file in two types of one team counts twice; a full list does not take more.
        XElement many = new XElement("Data");
        for (int i = 0; i < 10; i++) many.Add(new XElement("Craft", new XAttribute("team", "1"), new XAttribute("file", "f" + i + ".xml")));
        many.Add(new XElement("Craft", new XAttribute("team", "1"), new XAttribute("file", "f0.xml"), new XAttribute("type", "ship")));
        many.Add(new XElement("Craft", new XAttribute("team", "1"), new XAttribute("file", "f0.xml"), new XAttribute("type", "ship")));
        Check("at most 8 of each type, once per file and type", ((IList)Call(craftList, "Read", many, 1)).Count == 9);

        List<string> errors = new List<string>(), warnings = new List<string>();
        matchType.GetMethod("Validate").Invoke(back, new object[] { errors, warnings });
        Check("a warning for vehicles of a type with no spawn (ship)", warnings.Any(w => w.Contains("Ship") && w.Contains("team 1")));
        Check("no warning for a type that has a spawn (bomber)", !warnings.Any(w => w.Contains("Bomber")));

        // Which spawn a player is sent to.
        Type math = T("SpawnMath");
        List<string> order = new List<string> { "fighter", "ship", "bomber", "ship", "fighter" };
        Func<string, int, int> pick = (type, turn) => (int)Call(math, "PickSpawn", order, type, turn);
        Check("the spawns of a type take turns", pick("ship", 0) == 1 && pick("ship", 1) == 3 && pick("ship", 2) == 1 && pick("fighter", 1) == 4 && pick("bomber", 7) == 2);
        Check("no spawn of the type: none", pick("land", 0) == -1);

        string oldPath = Path.Combine(work2, "old-types.xml");
        File.WriteAllText(oldPath, "<Match id=\"old\"><Team id=\"1\" type=\"ship\"><Craft file=\"a.xml\"/><Craft file=\"c.xml\" type=\"aircraft\"/><Spawn position=\"1,2,3\"/></Team></Match>");
        object old = matchType.GetMethod("Team").Invoke(Call(store, "Load", oldPath), new object[] { 1 });
        Check("an older file is read: everything fighter", ListOf(old, "fighter").Count == 2 && spawnType(old, 0) == "fighter");

        OwnTypes(matchType, store, types, choice);
    }

    // Making, changing and deleting types; the file they are kept in; a match that brings types with it.
    private static void OwnTypes(Type matchType, Type store, Type types, Func<string, string, string, string, object> choice)
    {
        Console.WriteLine("---- the organizer's own types");
        Call(types, "Reset");
        object heli = Call(types, "Add", "Attack [Helicopter]", "helicopter", Domain("Air"));
        Check("a new type gets a clean name and an id from it", (string)Get(heli, "Id") == "attack-helicopter" && (string)Get(heli, "Name") == "Attack Helicopter");
        object again = Call(types, "Add", "Attack Helicopter", "star", Domain("Air"));
        Check("the same name gets another id", (string)Get(again, "Id") == "attack-helicopter2");
        while (Library().Count < 12) Call(types, "Add", "More", "star", Domain("Air"));
        Check("no more than 12 types", Call(types, "Add", "One too many", "star", Domain("Air")) == null);
        foreach (string id in LibraryIds().Skip(1).ToArray()) Call(types, "Remove", id);
        Check("any type can be deleted, but not the last", !(bool)Call(types, "Remove", "fighter") && LibraryIds().SequenceEqual(new[] { "fighter" }));

        // The file.
        Call(types, "Reset");
        Call(types, "Remove", "fighter");
        Call(types, "Add", "Tank destroyer", "file:td.png", Domain("Ground"));
        string path = Path.Combine(work2, "types", "spawntypes.xml");
        Call(types, "Save", path);
        Call(types, "Reset");
        Check("the list is read back from its file", Call(types, "Load", path) == null && LibraryIds().SequenceEqual(new[] { "bomber", "ship", "land", "tank-destroyer" }));
        object mine = Library()[3];
        Check("with icon and where it moves", (string)Get(mine, "Icon") == "file:td.png" && Get(mine, "Domain").Equals(Domain("Ground")));
        Check("with fighter deleted, a file without types means the first one", (string)types.GetProperty("Fallback").GetValue(null) == "bomber");
        File.WriteAllText(path, "<SpawnTypes><Type");
        string problem = (string)Call(types, "Load", path);
        Check("a broken file is kept aside and the four come back", problem != null && !File.Exists(path) && Library().Count == 4 &&
              Directory.GetFiles(Path.GetDirectoryName(path), "spawntypes.xml.broken-*").Length == 1);
        Check("no file: the four, and nothing to say", Call(types, "Load", path) == null && Library().Count == 4);

        // A match file from another computer.
        string foreign = Path.Combine(work2, "foreign.xml");
        File.WriteAllText(foreign, "<Match id=\"foreign\"><Types><Type id=\"heli\" name=\"Helicopter\" icon=\"helicopter\" domain=\"air\"/></Types>" +
                                   "<Team id=\"1\"><Craft file=\"h.xml\" type=\"heli\"/><Spawn position=\"1,2,3\" type=\"heli\"/><Spawn position=\"50,2,3\" type=\"ghost\"/></Team></Match>");
        object brought = Call(store, "Load", foreign);
        Check("a match brings the types this computer does not have", LibraryIds().Contains("heli") && LibraryIds().Contains("ghost") &&
              (string)Get(Call(types, "Find", "heli"), "Name") == "Helicopter" && (string)Get(Call(types, "Find", "ghost"), "Name") == "ghost");
        XElement data = ActivityOf(matchType, brought).Element("Data");
        Call(types, "Reset");
        Check("a player reads the organizer's names from the match", (string)Get(Call(types, "In", data, "heli"), "Name") == "Helicopter" &&
              (string)Get(Call(types, "In", data, "heli"), "Icon") == "helicopter" && (string)Get(Call(types, "In", data, "nothing"), "Name") == "nothing");

        // Deleting a type that matches use.
        Type editing = T("MatchEditing");
        Type registry = T("MatchRegistry");
        object used = Activator.CreateInstance(matchType);
        Set(used, "Id", "usesbomber");
        Set(used, "Name", "Uses bomber");
        object team = matchType.GetMethod("GetOrAddTeam").Invoke(used, new object[] { 1 });
        Type spawnClass = T("SpawnPoint");
        foreach (string type in new[] { "bomber", "ship", "bomber" })
        {
            object spawn = Activator.CreateInstance(spawnClass);
            Set(spawn, "Position", new Vector3(100f * ((IList)Get(team, "Spawns")).Count, 5f, 0f));
            Set(spawn, "TypeId", type);
            ((IList)Get(team, "Spawns")).Add(spawn);
        }
        team.GetType().GetMethod("Add").Invoke(team, new object[] { "bomber", choice("b17.xml", "", "", "B-17") });
        Call(registry, "Add", used);
        object[] use = { "bomber", 0, 0, 0 };
        editing.GetMethod("TypeUse").Invoke(null, use);
        Check("the question before deleting counts what uses the type", (int)use[1] == 2 && (int)use[2] == 1 && (int)use[3] == 1);
        Call(editing, "DeleteType", "bomber");
        var spawnTypes = ((IList)Get(team, "Spawns")).Cast<object>().Select(sp => (string)Get(sp, "TypeId")).ToArray();
        Check("its spawns stay, as the first type left; its vehicles leave the lists",
              spawnTypes.SequenceEqual(new[] { "fighter", "ship", "fighter" }) && ListOf(team, "bomber").Count == 0 && !LibraryIds().Contains("bomber"));
        XElement saved = XDocument.Load((string)Get(used, "SourceFile")).Root;
        Check("the match's file is written without it", !saved.Descendants().Attributes().Any(a => a.Value == "bomber"));
        Check("so is the types' file", !File.ReadAllText(Path.Combine((string)store.GetProperty("Folder").GetValue(null), "spawntypes.xml")).Contains("bomber"));
        Call(registry, "Remove", used);
        Call(types, "Reset");
    }

    private static string work2;

    // The icons of the spawn types and the compass: pictures written next to the test so they can be looked at.
    private static void Icons(string folder)
    {
        Console.WriteLine("---- spawn type icons and compass");
        Type shapes = T("KindShapes");
        string[] names = (string[])shapes.GetField("BuiltIn").GetValue(null);
        const int size = 64, gap = 8, perRow = 5;
        int rows = (names.Length + perRow - 1) / perRow;
        int width = perRow * (size + gap) + gap, height = rows * (size + gap) + gap;
        byte[] pixels = Blank(width, height);

        for (int n = 0; n < names.Length; n++)
        {
            float total = 0f, mirrored = 0f;
            for (int j = 0; j < size; j++)
                for (int i = 0; i < size; i++)
                {
                    float c = (float)Call(shapes, "Coverage", names[n], i, j, size);
                    float m = (float)Call(shapes, "Coverage", names[n], size - 1 - i, j, size);
                    total += c;
                    mirrored += Mathf.Abs(c - m);
                    int left = gap + (n % perRow) * (size + gap), top = gap + (n / perRow) * (size + gap);
                    Paint(pixels, width, left + i, top + size - 1 - j, new Color(1f, 1f, 1f, c));
                }
            float share = total / (size * size);
            Check(names[n] + " covers a fair part of its picture (" + (share * 100).ToString("0") + "%)", share > 0.1f && share < 0.62f);
            if (names[n] == "fighter" || names[n] == "bomber" || names[n] == "rocket" || names[n] == "anchor" || names[n] == "star")
                Check(names[n] + " is the same left and right", mirrored / (size * size) < 0.005f);
        }
        SaveBmp(Path.Combine(folder, "icons.bmp"), pixels, width, height);

        Type rose = T("MapView.CompassRose");
        const int big = 256;
        byte[] disc = Blank(big, big);
        for (int j = 0; j < big; j++)
            for (int i = 0; i < big; i++)
                Paint(disc, big, i, big - 1 - j, (Color)Call(rose, "Pixel", i, j, big));
        SaveBmp(Path.Combine(folder, "compass.bmp"), disc, big, big);

        Func<float, float, Color> at = (x, y) => (Color)Call(rose, "At", x, y);
        Check("the compass is a disc: nothing outside it", at(0.95f, 0.95f).a == 0f && at(0f, 0.5f).a > 0.9f);
        Check("north's point is red on both sides, dark and light", at(-0.03f, 0.4f).r > 0.4f && at(-0.03f, 0.4f).g < 0.2f && at(0.03f, 0.4f).r > at(-0.03f, 0.4f).r);
        Check("the east point has a dark and a light side", at(0.4f, 0.03f).r < 0.3f != at(0.4f, -0.03f).r < 0.3f);
        Check("the cardinal points are longer than the others", at(0f, -0.6f) != at(0.42f, 0.42f) && at(0.28f, 0.29f) != at(0.45f, 0.45f));
    }

    private static byte[] Blank(int width, int height)
    {
        byte[] pixels = new byte[width * height * 3];
        for (int p = 0; p < pixels.Length; p += 3) { pixels[p] = 150; pixels[p + 1] = 80; pixels[p + 2] = 30; }   // BGR: a dark blue
        return pixels;
    }

    // A colour over the pixel x, y (from the top left).
    private static void Paint(byte[] pixels, int width, int x, int y, Color color)
    {
        int at = (y * width + x) * 3;
        pixels[at] = (byte)(pixels[at] + (color.b * 255f - pixels[at]) * color.a);
        pixels[at + 1] = (byte)(pixels[at + 1] + (color.g * 255f - pixels[at + 1]) * color.a);
        pixels[at + 2] = (byte)(pixels[at + 2] + (color.r * 255f - pixels[at + 2]) * color.a);
    }

    // A 24 bit BMP; its rows go bottom-up.
    private static void SaveBmp(string path, byte[] pixels, int width, int height)
    {
        int stride = (width * 3 + 3) & ~3;
        using (BinaryWriter w = new BinaryWriter(File.Create(path)))
        {
            w.Write((byte)'B'); w.Write((byte)'M'); w.Write(54 + stride * height); w.Write(0); w.Write(54);
            w.Write(40); w.Write(width); w.Write(height); w.Write((short)1); w.Write((short)24); w.Write(0); w.Write(stride * height);
            w.Write(2835); w.Write(2835); w.Write(0); w.Write(0);
            for (int row = height - 1; row >= 0; row--)
            {
                w.Write(pixels, row * width * 3, width * 3);
                for (int pad = width * 3; pad < stride; pad++) w.Write((byte)0);
            }
        }
    }

    // Spawn heights over land and over water (Match/SpawnMath.cs).
    private static void SpawnHeights(Type spawnType)
    {
        Console.WriteLine("---- spawn heights");
        Type math = T("SpawnMath");
        object spawn = Activator.CreateInstance(spawnType);
        Set(spawn, "Position", new Vector3(100f, 0f, 200f));
        Func<float> y = () => ((Vector3)Get(spawn, "Position")).y;

        Call(math, "SetHeight", spawn, 0f, 25f, 0f);
        Check("height 0 on land: on the ground, a meter above it", (bool)Get(spawn, "OnGround") && Mathf.Approximately(y(), 26f) &&
                                                                   (float)Call(math, "HeightOf", spawn, 25f, 0f) == 0f);
        Call(math, "SetHeight", spawn, 0f, -40f, 0f);
        Check("height 0 over water: floats just above the sea, not put on the sea floor", !(bool)Get(spawn, "OnGround") && Mathf.Approximately(y(), 0.5f) &&
                                                                                          (float)Call(math, "HeightOf", spawn, -40f, 0f) == 0f);
        Call(math, "SetHeight", spawn, 500f, 25f, 0f);
        Check("500 m over land", !(bool)Get(spawn, "OnGround") && Mathf.Approximately(y(), 525f) && Mathf.Approximately((float)Call(math, "HeightOf", spawn, 25f, 0f), 500f));
        Call(math, "SetHeight", spawn, 500f, -40f, 0f);
        Check("500 m over the sea counts from the water", Mathf.Approximately(y(), 500f));
        Call(math, "SetHeight", spawn, 99999f, 25f, 0f);
        Check("the height has a limit", Mathf.Approximately(y(), 25f + 3000f));
        Check("x and z do not change", ((Vector3)Get(spawn, "Position")).x == 100f && ((Vector3)Get(spawn, "Position")).z == 200f);

        object ship = Domain("Water"), aircraft = Domain("Air");
        Check("a velocity arrow starts slow for a boat and fast for an aircraft in the air",
            (float)Call(math, "FirstSpeed", ship, 0f) < (float)Call(math, "FirstSpeed", aircraft, 0f) &&
            (float)Call(math, "FirstSpeed", aircraft, 0f) < (float)Call(math, "FirstSpeed", aircraft, 500f));

        Call(math, "SetAltitude", spawn, 800f, 250f, 0f);
        Check("800 m ASL over 250 m of ground: in the air at 800", !(bool)Get(spawn, "OnGround") && Mathf.Approximately(y(), 800f) &&
                                                                    Mathf.Approximately((float)Call(math, "AltitudeOf", spawn, 0f), 800f));
        Call(math, "SetAltitude", spawn, 800f, -40f, 100f);
        Check("ASL counts from the sea level", Mathf.Approximately(y(), 900f));
        Call(math, "SetAltitude", spawn, 100f, 250f, 0f);
        Check("an altitude below the ground puts the spawn on it", (bool)Get(spawn, "OnGround") && Mathf.Approximately(y(), 251f));
        Call(math, "SetAltitude", spawn, 0f, -40f, 0f);
        Check("altitude 0 over water floats on it", !(bool)Get(spawn, "OnGround") && Mathf.Approximately(y(), 0.5f));
        Call(math, "SetAltitude", spawn, 99999f, 25f, 0f);
        Check("the altitude has a limit", Mathf.Approximately(y(), 5000f));
    }

    // The windows' layouts are XML written in the mod: each must parse and name a window class that exists.
    private static void WindowLayouts()
    {
        Console.WriteLine("---- window layouts");
        Type panel = T("UI.ServerPanel");
        Type window = T("UI.ModDialogScript");
        foreach (string name in new[] { "Panel", "Editor", "MapBar", "MapTypes", "MapStatus", "MapMenu" })
        {
            XElement layout = (XElement)Call(panel, "BuildLayout", "Mods/SP2ServerMod/" + name);
            XElement instance = layout != null ? layout.Descendants("Instance").FirstOrDefault() : null;
            Type script = instance != null ? mod.GetType((string)instance.Attribute("script")) : null;
            Check("layout " + name + " opens a window of the mod", script != null && window.IsAssignableFrom(script));
        }
    }

    private static int Main(string[] args)
    {
        string work = Path.Combine(Path.GetTempPath(), "sp2sm-roundtrip-" + Guid.NewGuid().ToString("N").Substring(0, 6));
        Directory.CreateDirectory(work);
        string configPath = work;

        mod = Assembly.Load("SP2ServerMod");
        foreach (string dll in new[] { "Jundroo.Packages.dll", "Jundroo.Common.dll", "FishNet.Runtime.dll", "WaveHarmonic.Crest.dll" })
            Assembly.LoadFrom(Path.Combine(@"C:\Program Files (x86)\Steam\steamapps\common\SimplePlanes 2\SimplePlanes 2_Data\Managed", dll));

        // The plugin's logger, and BepInEx's config folder, which MatchStore.Folder reads.
        BepInEx.Logging.Logger.Listeners.Add(new Listener());
        T("SP2ServerModPlugin").GetField("Log", BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, BepInEx.Logging.Logger.CreateLogSource("SP2SM"));
        PropertyInfo cfg = typeof(BepInEx.Paths).GetProperty("ConfigPath");
        cfg.GetSetMethod(true).Invoke(null, new object[] { configPath });
        Console.WriteLine("config folder: " + configPath);

        Type store = T("MatchStore");
        Type matchType = T("MatchDefinition");
        Type spawnType = T("SpawnPoint");
        Type modeType = T("MatchMode");

        Console.WriteLine("---- build a match like the menu (New match, name, TDM, 2 spawns each, one in the air)");
        string id = (string)Call(store, "FreeId", "match");
        Check("FreeId gives 'match' in an empty folder (got '" + id + "')", id == "match");

        object match = Activator.CreateInstance(matchType);
        Set(match, "Id", id);
        Set(match, "Name", "Ilha & \"Teste\" <1>");
        Set(match, "Description", "Duas equipes. Acentuação: ção.");
        Set(match, "TimerSeconds", 420);
        Set(match, "Lives", 3);
        Set(match, "KillLimit", 25);
        matchType.GetMethod("GetOrAddTeam").Invoke(match, new object[] { 1 });
        Set(match, "Mode", Enum.Parse(modeType, "TeamDeathmatch"));
        object t1 = matchType.GetMethod("GetOrAddTeam").Invoke(match, new object[] { 1 });
        object t2 = matchType.GetMethod("GetOrAddTeam").Invoke(match, new object[] { 2 });
        Check("two teams exist", Get(match, "Teams") != null && ((IEnumerable)Get(match, "Teams")).Cast<object>().Count() == 2);

        Action<object, Vector3, float, bool, float, float> add = (team, pos, hdg, ground, speed, spread) =>
        {
            object s = Activator.CreateInstance(spawnType);
            Set(s, "Position", pos);
            Set(s, "Rotation", new Vector3(0f, hdg, 0f));
            Set(s, "OnGround", ground);
            Set(s, "Speed", speed);
            Set(s, "Spread", spread);
            ((IList)Get(team, "Spawns")).Add(s);
        };
        add(t1, new Vector3(12873.25f, 4.55f, -29883f), 45f, true, 0f, 15f);
        add(t1, new Vector3(12900.5f, 812.5f, -29850.25f), 90.5f, false, 135f, 30f);
        add(t2, new Vector3(13073f, 4.55f, -29683f), 225f, true, 0f, 15f);
        add(t2, new Vector3(13100f, 4.55f, -29600f), 270f, true, 0f, 0f);

        Console.WriteLine("---- save");
        Check("Save returns true", (bool)Call(store, "Save", match));
        string file = (string)Get(match, "SourceFile");
        Check("file is in the matches folder: " + file, file != null && file.StartsWith(Path.Combine(configPath, "sp2servermod")) && File.Exists(file));
        Check("no .tmp left behind", !File.Exists(file + ".tmp"));
        byte[] bytes = File.ReadAllBytes(file);
        Check("UTF-8 without BOM", !(bytes.Length > 2 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF));
        Console.WriteLine(File.ReadAllText(file));

        Console.WriteLine("---- save again (overwrite)");
        Set(match, "TimerSeconds", 600);
        Check("second Save returns true", (bool)Call(store, "Save", match));
        Check("no .tmp left behind", !File.Exists(file + ".tmp"));

        Console.WriteLine("---- read back");
        object back = Call(store, "Load", file);
        Check("Load returns a match", back != null);
        Check("id", (string)Get(back, "Id") == id);
        Check("name with & \" < > survived", (string)Get(back, "Name") == "Ilha & \"Teste\" <1>");
        Check("description with accents survived", (string)Get(back, "Description") == "Duas equipes. Acentuação: ção.");
        Check("mode TDM", Get(back, "Mode").ToString() == "TeamDeathmatch");
        Check("timer 600 (the overwrite)", (int)Get(back, "TimerSeconds") == 600);
        Check("lives 3", (int)Get(back, "Lives") == 3);
        Check("kill limit 25", (int)Get(back, "KillLimit") == 25);
        Check("same XML after the round trip", XNode.DeepEquals(
            (XElement)Call(store, "ToXml", match), (XElement)Call(store, "ToXml", back)));

        object bt1 = matchType.GetMethod("Team").Invoke(back, new object[] { 1 });
        object bt2 = matchType.GetMethod("Team").Invoke(back, new object[] { 2 });
        IList s1 = (IList)Get(bt1, "Spawns"), s2 = (IList)Get(bt2, "Spawns");
        Check("team 1 has 2 spawns, team 2 has 2", s1.Count == 2 && s2.Count == 2);
        Check("air spawn: position, heading, speed, spread",
            (Vector3)Get(s1[1], "Position") == new Vector3(12900.5f, 812.5f, -29850.25f) &&
            Mathf.Approximately(((Vector3)Get(s1[1], "Rotation")).y, 90.5f) &&
            !(bool)Get(s1[1], "OnGround") && Mathf.Approximately((float)Get(s1[1], "Speed"), 135f) &&
            Mathf.Approximately((float)Get(s1[1], "Spread"), 30f));
        Check("ground spawn with spread 0 kept 0", Mathf.Approximately((float)Get(s2[1], "Spread"), 0f));

        Console.WriteLine("---- FreeId with the file there");
        string next = (string)Call(store, "FreeId", id);
        Check("FreeId('match') is now 'match2' (got '" + next + "')", next == "match2");
        string dirty = (string)Call(store, "FreeId", "../Weird name!");
        Check("FreeId cleans a bad id ('" + dirty + "')", dirty.IndexOfAny(new[] { '/', '\\', ' ', '!' }) < 0);

        Console.WriteLine("---- Clone is deep");
        object copy = matchType.GetMethod("Clone").Invoke(back, null);
        Set(copy, "Id", "copy");
        object ct1 = matchType.GetMethod("Team").Invoke(copy, new object[] { 1 });
        ((IList)Get(ct1, "Spawns")).RemoveAt(0);
        Set(((IList)Get(ct1, "Spawns"))[0], "Speed", 999f);
        Check("original still has 2 spawns in team 1", ((IList)Get(bt1, "Spawns")).Count == 2);
        Check("original spawn speed untouched", Mathf.Approximately((float)Get(s1[1], "Speed"), 135f));

        Console.WriteLine("---- GetOrAddTeam / validation");
        System.Collections.Generic.List<string> errors = new System.Collections.Generic.List<string>(), warnings = new System.Collections.Generic.List<string>();
        matchType.GetMethod("Validate").Invoke(back, new object[] { errors, warnings });
        Check("a good match has no errors (" + string.Join("; ", errors) + ")", errors.Count == 0);
        Console.WriteLine("   warnings: " + (warnings.Count == 0 ? "(none)" : string.Join(" | ", warnings)));

        object empty = Activator.CreateInstance(matchType);
        Set(empty, "Id", "empty");
        Set(empty, "Name", "Empty");
        matchType.GetMethod("GetOrAddTeam").Invoke(empty, new object[] { 1 });
        errors.Clear(); warnings.Clear();
        matchType.GetMethod("Validate").Invoke(empty, new object[] { errors, warnings });
        Check("a new match without spawns is an error (" + string.Join("; ", errors) + ")", errors.Count > 0);

        Console.WriteLine("---- the activity XML and the game's parser");
        // Quaternion.Euler is a native Unity call and does not run outside the game, so the air spawn's speed is set to 0 for this part
        // (its velocity is the one line the game computes with Unity's math; everything else is plain XML).
        object forActivity = matchType.GetMethod("Clone").Invoke(back, null);
        Set(((IList)Get(matchType.GetMethod("Team").Invoke(forActivity, new object[] { 1 }), "Spawns"))[1], "Speed", 0f);
        XElement activity = (XElement)T("MatchRegistry").GetMethod("BuildActivityXml", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { forActivity });
        Console.WriteLine(activity);
        NetworkedActivityData data = NetworkedActivityData.LoadFromXml(activity);
        Check("parser accepted it: id " + data.Id, data.Id == "SP2SM." + id);
        Check("display name kept", data.DisplayName == "Ilha & \"Teste\" <1>");
        Check("timer 600, teamDeathmatch true, lives 3, killLimit 25 in <Data>",
            (string)data.XmlData.Attribute("timer") == "600" && (string)data.XmlData.Attribute("teamDeathmatch") == "true" &&
            (string)data.XmlData.Attribute("lives") == "3" && (string)data.XmlData.Attribute("killLimit") == "25");
        int locations = 0;
        foreach (XElement group in data.XmlData.Elements("StartLocations"))
            foreach (XElement location in group.Elements())
            {
                StartLocationData s = new StartLocationData(location, StartLocationType.Temp);
                locations++;
                Console.WriteLine("   team " + group.Attribute("teamId")?.Value + " pos=" + s.Position + " rot=" + s.Rotation + " onGround=" + s.StartOnGround + " vel=" + s.InitialVelocity + " spread=" + s.MaxDistributionAmount);
            }
        Check("4 start locations parsed by the game", locations == 4);
        XElement again = XElement.Parse(data.XmlData.ToString(SaveOptions.DisableFormatting));
        Check("network round trip identical", XNode.DeepEquals(again, data.XmlData));

        Console.WriteLine("---- the crafts of a team (a list)");
        Type provider = T("CraftProvider");
        Type craftList = T("CraftList");
        Type choiceType = T("CraftChoice");
        Check("SafeName keeps a plain name and adds .xml", (string)Call(provider, "SafeName", "Tank A") == "Tank A.xml");
        Check("SafeName drops folders", (string)Call(provider, "SafeName", @"..\..\evil\Tank.xml") == "Tank.xml");
        Check("SafeName of nothing is empty", (string)Call(provider, "SafeName", "  ") == "");
        Check("CleanLabel keeps a plain name", (string)Call(craftList, "CleanLabel", "Tank A (late)") == "Tank A (late)");
        Check("CleanLabel drops brackets, bars, tags and line breaks", (string)Call(craftList, "CleanLabel", "<b>[Tank]|A\n") == "bTankA");
        Check("CleanLabel is at most 24 characters", ((string)Call(craftList, "CleanLabel", new string('x', 60))).Length == 24);
        Check("CleanLabel of blank is empty", (string)Call(craftList, "CleanLabel", "   ") == "");

        // Craft files in the mod's crafts folder, as the menu's "Add the craft I'm flying" writes them.
        string craftsFolder = (string)provider.GetProperty("Folder", BindingFlags.Public | BindingFlags.Static).GetValue(null);
        Directory.CreateDirectory(craftsFolder);
        XElement craft = new XElement("Aircraft", new XAttribute("name", "Tank A"), new XElement("Parts", new XElement("Part", new XAttribute("id", 1))));
        craft.Save(Path.Combine(craftsFolder, "tank-a.xml"), SaveOptions.DisableFormatting);
        // HashOf is the game's own CraftDatabase.CompressCraftXml + ComputeHash, which start Unity's profiler (native): it only runs inside the
        // game. Here stand-in values are used to test how hashes are stored and carried.
        string hashA = "QUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUE=", hashB = "QkJCQkJCQkJCQkJCQkJCQkJCQkJCQkJCQkJCQkJCQkI=", hashC = "Q0NDQ0NDQ0NDQ0NDQ0NDQ0NDQ0NDQ0NDQ0NDQ0NDQ0M=";

        object[] loadArgs = { "tank-a", null, null };
        bool found = (bool)provider.GetMethod("TryLoad").Invoke(null, loadArgs);
        Check("TryLoad finds it by name without .xml, in the mod's folder", found && (string)loadArgs[2] == "the mod's crafts folder");
        object[] missingArgs = { "nothing-here.xml", null, null };
        Check("TryLoad of a missing craft is false", !(bool)provider.GetMethod("TryLoad").Invoke(null, missingArgs));

        Func<string, string, string, string, object> choice = (file, hash, siteId, label) =>
        {
            object c = Activator.CreateInstance(choiceType);
            Set(c, "File", file);
            Set(c, "Hash", hash);
            Set(c, "Site", siteId);
            Set(c, "Label", label);
            return c;
        };
        Func<object, object> team1Of = m => matchType.GetMethod("Team").Invoke(m, new object[] { 1 });
        Func<object, object> team2Of = m => matchType.GetMethod("Team").Invoke(m, new object[] { 2 });

        object multi = Clone0(matchType, back);
        Set(multi, "Id", "multi");
        Set(multi, "SourceFile", null);
        IList crafts1 = Fighters(team1Of(multi));
        IList crafts2 = Fighters(team2Of(multi));
        Check("a team starts with no crafts", crafts1.Count == 0 && !(bool)team1Of(multi).GetType().GetProperty("HasCraft").GetValue(team1Of(multi)));
        Check("Upsert adds three crafts", (bool)Call(craftList, "Upsert", crafts1, choice("tank-a.xml", hashA, "", "Tank A")) &&
                                          (bool)Call(craftList, "Upsert", crafts1, choice("site-AbC123xyz.xml", hashB, "AbC123xyz", "Heavy Tank")) &&
                                          (bool)Call(craftList, "Upsert", crafts1, choice("scout.xml", "", "", "")) && crafts1.Count == 3);
        Check("Upsert of the same file replaces it (case does not matter)", (bool)Call(craftList, "Upsert", crafts1, choice("TANK-A.xml", hashC, "", "Tank A2")) &&
                                                                             crafts1.Count == 3 && (string)Get(crafts1[0], "Hash") == hashC);
        Check("Upsert of the same file again to restore it", (bool)Call(craftList, "Upsert", crafts1, choice("tank-a.xml", hashA, "", "Tank A")) && (string)Get(crafts1[0], "Hash") == hashA);
        Check("IndexOfHash finds a craft by its hash", (int)Call(craftList, "IndexOfHash", crafts1, hashB) == 1 && (int)Call(craftList, "IndexOfHash", crafts1, "nope") == -1 &&
                                                       (int)Call(craftList, "IndexOfHash", crafts1, "") == -1);
        Check("a team has at most 8 crafts", MaxCraftsOk(craftList, choice));
        Call(craftList, "Upsert", crafts2, choice("tank-b.xml", hashB, "", "Tank B"));

        // The title: the craft's own name, or the file without .xml.
        Check("Title is the label, or the file name without .xml", (string)Prop(crafts1[0], "Title") == "Tank A" && (string)Prop(crafts1[2], "Title") == "scout");

        Console.WriteLine("---- saving and reading the list");
        Check("Save with crafts", (bool)Call(store, "Save", multi));
        object reread = Call(store, "Load", (string)Get(multi, "SourceFile"));
        IList r1 = Fighters(team1Of(reread)), r2 = Fighters(team2Of(reread));
        Check("three crafts of team 1 survive the file, in order, with every field",
            r1.Count == 3 && (string)Get(r1[0], "File") == "tank-a.xml" && (string)Get(r1[0], "Hash") == hashA && (string)Get(r1[0], "Label") == "Tank A" &&
            (string)Get(r1[1], "File") == "site-AbC123xyz.xml" && (string)Get(r1[1], "Site") == "AbC123xyz" && (string)Get(r1[1], "Label") == "Heavy Tank" &&
            (string)Get(r1[2], "File") == "scout.xml" && (string)Get(r1[2], "Hash") == "" && (string)Get(r1[2], "Site") == "");
        Check("team 2 has its one craft", r2.Count == 1 && (string)Get(r2[0], "File") == "tank-b.xml");
        Check("the same XML after the round trip", XNode.DeepEquals((XElement)Call(store, "ToXml", multi), (XElement)Call(store, "ToXml", reread)));
        Console.WriteLine(File.ReadAllText((string)Get(multi, "SourceFile")).Split('\n').Length + " lines in the file");
        Check("the old team without crafts stays without", (Fighters(team1Of(back))).Count == 0);

        // A file written by the first version: one craft as attributes of <Team>.
        string legacyPath = Path.Combine(work, "legacy.match.xml");
        File.WriteAllText(legacyPath, "<Match id=\"legacy\"><Team id=\"1\" craft=\"old.xml\" craftHash=\"" + hashA + "\" craftSite=\"AbC123xyz\"><Craft file=\"new.xml\" hash=\"" + hashB + "\"/><Spawn position=\"1,2,3\"/></Team></Match>");
        IList l1 = Fighters(team1Of(Call(store, "Load", legacyPath)));
        Check("an old single-craft file is read as the first craft of the list", l1.Count == 2 && (string)Get(l1[0], "File") == "old.xml" && (string)Get(l1[0], "Site") == "AbC123xyz" &&
                                                                                 (string)Get(l1[0], "Hash") == hashA && (string)Get(l1[1], "File") == "new.xml");
        string hostilePath = Path.Combine(work, "hostile.match.xml");
        File.WriteAllText(hostilePath, "<Match id=\"hostile\"><Team id=\"1\"><Craft file=\"evil.xml\"/><Craft file=\"..\\..\\evil.xml\" site=\"../../x\" label=\"&lt;b&gt;Hi\"/><Craft site=\"AbC123xyz\"/><Spawn position=\"1,2,3\"/></Team></Match>");
        IList h1 = Fighters(team1Of(Call(store, "Load", hostilePath)));
        Check("a hand-written file is cleaned: folders, ids, labels, doubles and a craft with no file", h1.Count == 1 && (string)Get(h1[0], "File") == "evil.xml" &&
                                                                                                         (string)Get(h1[0], "Site") == "" && (string)Get(h1[0], "Label") == "bHi");

        Console.WriteLine("---- the list is a copy of its own");
        object cloned = matchType.GetMethod("Clone").Invoke(reread, null);
        IList c1 = Fighters(team1Of(cloned));
        Check("Clone keeps the crafts", c1.Count == 3 && (string)Get(c1[1], "Site") == "AbC123xyz");
        c1.RemoveAt(0);
        Set(c1[0], "Label", "changed");
        Check("changing the clone leaves the original alone", r1.Count == 3 && (string)Get(r1[1], "Label") == "Heavy Tank");

        Console.WriteLine("---- checking a craft");
        Check("a craft whose file is missing says so: " + Call(provider, "Check", choice("tank-z.xml", "", "", "")),
            ((string)Call(provider, "Check", choice("tank-z.xml", "", "", "")) ?? "").Contains("was not found"));
        Check("a craft from the website that is not here yet has no warning", Call(provider, "Check", choice("site-AbC123xyz.xml", hashA, "AbC123xyz", "")) == null);
        Check("a craft that is here and has no hash has no warning", Call(provider, "Check", choice("tank-a.xml", "", "", "")) == null);
        Check("Available: a file that is here, a website craft, a missing file",
            (bool)Call(provider, "Available", choice("tank-a.xml", "", "", "")) && (bool)Call(provider, "Available", choice("nowhere.xml", "", "AbC123xyz", "")) &&
            !(bool)Call(provider, "Available", choice("nowhere.xml", "", "", "")));
        Check("NextFileName gives the first free <match>-team<N>-<k>.xml", (string)Call(provider, "NextFileName", multi, 1) == "multi-team1-1.xml");
        File.WriteAllText(Path.Combine(craftsFolder, "multi-team1-1.xml"), "<Aircraft/>");
        Check("NextFileName skips a file that exists", (string)Call(provider, "NextFileName", multi, 1) == "multi-team1-2.xml");

        Console.WriteLine("---- the crafts in the activity, the game's parser and the server's rule");
        XElement multiActivity = (XElement)T("MatchRegistry").GetMethod("BuildActivityXml", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null,
            new object[] { Clone0(matchType, reread) });
        Console.WriteLine(multiActivity.Element("Data").Elements("Craft").Count() + " <Craft> elements");
        NetworkedActivityData multiData = NetworkedActivityData.LoadFromXml(multiActivity);
        Check("the game's parser takes an activity whose <Data> has <Craft> elements", multiData != null && multiData.Id == "SP2SM.multi");
        Check("<Data> has four <Craft> elements (three for team 1, one for team 2)",
            multiData.XmlData.Elements("Craft").Count() == 4 && multiData.XmlData.Elements("Craft").Count(e => (string)e.Attribute("team") == "1") == 3);
        IList d1 = (IList)Call(craftList, "Read", multiData.XmlData, 1), d2 = (IList)Call(craftList, "Read", multiData.XmlData, 2);
        Check("Read gives back the crafts of each team, in order, with every field",
            d1.Count == 3 && (string)Get(d1[0], "File") == "tank-a.xml" && (string)Get(d1[1], "Site") == "AbC123xyz" && (string)Get(d1[1], "Label") == "Heavy Tank" &&
            (string)Get(d1[2], "Hash") == "" && d2.Count == 1 && (string)Get(d2[0], "File") == "tank-b.xml");
        Check("the crafts survive the network round trip", XNode.DeepEquals(XElement.Parse(multiData.XmlData.ToString(SaveOptions.DisableFormatting)), multiData.XmlData));
        Check("a match without crafts has no <Craft> elements", !data.XmlData.Elements("Craft").Any());
        object ffaMulti = Clone0(matchType, reread);
        Set(ffaMulti, "Mode", Enum.Parse(modeType, "FreeForAll"));
        NetworkedActivityData ffaMultiData = NetworkedActivityData.LoadFromXml((XElement)T("MatchRegistry").GetMethod("BuildActivityXml", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { ffaMulti }));
        Check("free for all only carries team 1's crafts", ffaMultiData.XmlData.Elements("Craft").Count() == 3 && ffaMultiData.XmlData.Elements("Craft").All(e => (string)e.Attribute("team") == "1"));
        XElement hostileData = new XElement("Data", new XElement("Craft", new XAttribute("team", "1"), new XAttribute("file", @"..\..\evil"), new XAttribute("site", "../x"), new XAttribute("label", "<b>[x]")),
                                                    new XElement("Craft", new XAttribute("team", "2"), new XAttribute("file", "ok.xml")));
        IList hostile = (IList)Call(craftList, "Read", hostileData, 1);
        Check("crafts that arrive over the network are cleaned", hostile.Count == 1 && (string)Get(hostile[0], "File") == "evil.xml" && (string)Get(hostile[0], "Site") == "" && (string)Get(hostile[0], "Label") == "bx");

        // The server accepts any craft of the team.
        Func<IEnumerable<object>, object> typed = items => { IList l = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(choiceType)); foreach (object o in items) l.Add(o); return l; };
        Check("Accepts: a team with no crafts takes anything", (bool)Call(craftList, "Accepts", typed(new object[0]), "whatever"));
        Check("Accepts: the first, the second craft of a team with hashes", (bool)Call(craftList, "Accepts", typed(d1.Cast<object>().Take(2)), hashA) &&
                                                                          (bool)Call(craftList, "Accepts", typed(d1.Cast<object>().Take(2)), hashB));
        Check("Accepts: another hash is refused", !(bool)Call(craftList, "Accepts", typed(d1.Cast<object>().Take(2)), hashC));
        Check("Accepts: a team with a craft that has no hash accepts anything (nothing to compare)", (bool)Call(craftList, "Accepts", d1, hashC));
        Check("Accepts: a hash the team does not have, when all have hashes, is refused", !(bool)Call(craftList, "Accepts", d2, hashA) && (bool)Call(craftList, "Accepts", d2, hashB));

        // The craft a player starts with: the first one they can use.
        Type funcType = typeof(Func<,>).MakeGenericType(choiceType, typeof(bool));
        System.Linq.Expressions.ParameterExpression p = System.Linq.Expressions.Expression.Parameter(choiceType, "c");
        Delegate notTankA = System.Linq.Expressions.Expression.Lambda(funcType,
            System.Linq.Expressions.Expression.NotEqual(System.Linq.Expressions.Expression.Field(p, "File"), System.Linq.Expressions.Expression.Constant("tank-a.xml")), p).Compile();
        Delegate none = System.Linq.Expressions.Expression.Lambda(funcType, System.Linq.Expressions.Expression.Constant(false), p).Compile();
        Check("DefaultIndex: the first craft they can use", (int)Call(craftList, "DefaultIndex", d1, notTankA) == 1 && (int)Call(craftList, "DefaultIndex", d1, none) == 0);

        work2 = work;
        SpawnTypeTests(matchType, store, craftList, choice, reread);
        Icons(AppContext.BaseDirectory);
        SpawnHeights(spawnType);

        WindowLayouts();

        Console.WriteLine("---- craft from the website");
        Type site = T("SiteCrafts");
        Check("ParseId of a link", (string)Call(site, "ParseId", "https://www.simpleplanes.com/a/AbC123xyz/Some-Tank") == "AbC123xyz");
        Check("ParseId of a feedback link", (string)Call(site, "ParseId", "https://www.simpleplanes.com/Feedback/View/Q9w8e7") == "Q9w8e7");
        Check("ParseId of a bare id", (string)Call(site, "ParseId", "  AbC123xyz ") == "AbC123xyz");
        Check("ParseId of nonsense is empty", (string)Call(site, "ParseId", "../../etc/passwd") == "" && (string)Call(site, "ParseId", "a b") == "" && (string)Call(site, "ParseId", "") == "");
        Check("FileFor", (string)Call(site, "FileFor", "AbC123xyz") == "site-AbC123xyz.xml");

        Console.WriteLine("---- delete keeps a copy");
        Check("Delete returns true", (bool)Call(store, "Delete", back));
        Check("file moved away", !File.Exists(file));
        string deleted = Path.Combine(configPath, "sp2servermod", "deleted");
        Check("a dated copy is in 'deleted'", Directory.Exists(deleted) && Directory.GetFiles(deleted).Length == 1);

        Console.WriteLine("---- an old file (no lives/killLimit) still loads");
        string oldFile = Path.Combine(work, "old.match.xml");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "test.match.xml"), oldFile, true);
        object old = Call(store, "Load", oldFile);
        Check("loads", old != null);
        Check("lives and killLimit default to 0", old != null && (int)Get(old, "Lives") == 0 && (int)Get(old, "KillLimit") == 0);

        Console.WriteLine("---- F4: the referee's decision");
        Type logic = T("RefereeLogic");
        Type entryType = T("RefereeEntry");
        Func<string, int, int, int, object> entry = (name, team, kills, deaths) =>
        {
            object e = Activator.CreateInstance(entryType);
            entryType.GetField("Name").SetValue(e, name);
            entryType.GetField("Team").SetValue(e, team);
            entryType.GetField("Kills").SetValue(e, kills);
            entryType.GetField("Deaths").SetValue(e, deaths);
            return e;
        };
        Func<object[], int, int, bool, int, string> decide = (list, lives, kills, teams, most) =>
        {
            Array array = Array.CreateInstance(entryType, list.Length);
            for (int i = 0; i < list.Length; i++) array.SetValue(list[i], i);
            return (string)logic.GetMethod("Decide").Invoke(null, new object[] { array, lives, kills, teams, most });
        };

        // No limits: the referee never ends the match (the timer does).
        Check("no lives, no kill limit: goes on", decide(new[] { entry("A", 1, 50, 50), entry("B", 1, 0, 90) }, 0, 0, false, 2) == null);
        // Free for all, lives.
        Check("FFA 1 life: both alive goes on", decide(new[] { entry("A", 1, 0, 0), entry("B", 1, 0, 0) }, 1, 0, false, 2) == null);
        Check("FFA 1 life: one dies, the other wins: " + decide(new[] { entry("A", 1, 1, 0), entry("B", 1, 0, 1) }, 1, 0, false, 2),
            (decide(new[] { entry("A", 1, 1, 0), entry("B", 1, 0, 1) }, 1, 0, false, 2) ?? "").StartsWith("A is the last"));
        Check("FFA 3 lives: 2 deaths is still alive", decide(new[] { entry("A", 1, 1, 0), entry("B", 1, 0, 2) }, 3, 0, false, 2) == null);
        Check("FFA 3 lives: 3 deaths is out", decide(new[] { entry("A", 1, 1, 0), entry("B", 1, 0, 3) }, 3, 0, false, 2) != null);
        Check("FFA 3 players, one out: goes on", decide(new[] { entry("A", 1, 0, 0), entry("B", 1, 0, 1), entry("C", 1, 0, 0) }, 1, 0, false, 3) == null);
        Check("a lone player is not 'the last one standing'", decide(new[] { entry("A", 1, 0, 0) }, 1, 0, false, 1) == null);
        Check("a player left alone after others left wins", decide(new[] { entry("A", 1, 0, 0) }, 1, 0, false, 3) != null);
        Check("the only player dies: everybody is out", (decide(new[] { entry("A", 1, 0, 1) }, 1, 0, false, 1) ?? "").Contains("Draw"));
        Check("all out at the same time: draw", (decide(new[] { entry("A", 1, 0, 1), entry("B", 1, 0, 1) }, 1, 0, false, 2) ?? "").Contains("Draw"));
        // Kill limit.
        Check("FFA kill limit not reached", decide(new[] { entry("A", 1, 9, 0), entry("B", 1, 3, 0) }, 0, 10, false, 2) == null);
        Check("FFA kill limit reached: " + decide(new[] { entry("A", 1, 10, 0), entry("B", 1, 3, 0) }, 0, 10, false, 2),
            (decide(new[] { entry("A", 1, 10, 0), entry("B", 1, 3, 0) }, 0, 10, false, 2) ?? "").StartsWith("A wins with 10"));
        Check("FFA kill limit: the higher one wins when both pass", (decide(new[] { entry("A", 1, 10, 0), entry("B", 1, 12, 0) }, 0, 10, false, 2) ?? "").StartsWith("B wins"));
        // Teams.
        Check("TDM kill limit: team kills add up", decide(new[] { entry("A", 1, 6, 0), entry("B", 1, 5, 0), entry("C", 2, 4, 0) }, 0, 10, true, 3) == "Team 1 wins with 11 kills!");
        Check("TDM kill limit not reached", decide(new[] { entry("A", 1, 4, 0), entry("B", 1, 5, 0), entry("C", 2, 4, 0) }, 0, 10, true, 3) == null);
        Check("TDM lives: team 1 all out, team 2 wins", decide(new[] { entry("A", 1, 0, 1), entry("B", 1, 0, 1), entry("C", 2, 0, 0) }, 1, 0, true, 3) == "Team 2 wins: team 1 has no lives left!");
        Check("TDM lives: one of team 1 alive goes on", decide(new[] { entry("A", 1, 0, 1), entry("B", 1, 0, 0), entry("C", 2, 0, 0) }, 1, 0, true, 3) == null);
        Check("TDM lives: nobody alive is a draw", (decide(new[] { entry("A", 1, 0, 1), entry("C", 2, 0, 1) }, 1, 0, true, 2) ?? "").Contains("Draw"));
        Check("TDM with only one team present does not end", decide(new[] { entry("A", 1, 0, 0), entry("B", 1, 0, 0) }, 1, 0, true, 2) == null);
        Check("nobody playing: nothing to decide", decide(new object[0], 1, 5, false, 0) == null);

        Console.WriteLine("---- F5: the messages");
        Func<int, string, int, int, int, object> entryId = (id, name, team, kills, deaths) =>
        {
            object e = entry(name, team, kills, deaths);
            entryType.GetField("Id").SetValue(e, id);
            return e;
        };
        Func<object[], object[], int, bool, string[]> changes = (before, after, lives, teams) =>
        {
            Type dictType = typeof(System.Collections.Generic.Dictionary<,>).MakeGenericType(typeof(int), entryType);
            object dict = Activator.CreateInstance(dictType);
            foreach (object b in before) dictType.GetMethod("set_Item").Invoke(dict, new object[] { entryType.GetField("Id").GetValue(b), b });
            Array array = Array.CreateInstance(entryType, after.Length);
            for (int i = 0; i < after.Length; i++) array.SetValue(after[i], i);
            object result = logic.GetMethod("Changes").Invoke(null, new object[] { dict, array, lives, teams });
            return ((System.Collections.Generic.List<string>)result).ToArray();
        };
        Check("start text: " + (string)logic.GetMethod("StartText").Invoke(null, new object[] { 300, 3, 10, true }),
            (string)logic.GetMethod("StartText").Invoke(null, new object[] { 300, 3, 10, true }) == "The match begins: time 5:00, two teams, 3 lives each, first to 10 kills.");
        Check("start text without limits", (string)logic.GetMethod("StartText").Invoke(null, new object[] { 90, 0, 0, false }) == "The match begins: time 1:30, every player for themselves.");
        string[] oneLeft = changes(new[] { entryId(1, "A", 1, 0, 0), entryId(2, "B", 1, 0, 0) }, new[] { entryId(1, "A", 1, 1, 0), entryId(2, "B", 1, 0, 1) }, 3, false);
        Check("a death with lives left names the killer and the lives: " + string.Join("|", oneLeft), oneLeft.Length == 1 && oneLeft[0] == "B was shot down by A: 2 lives left.");
        string[] lastLife = changes(new[] { entryId(1, "A", 1, 0, 0), entryId(2, "B", 1, 0, 0) }, new[] { entryId(1, "A", 1, 0, 0), entryId(2, "B", 1, 0, 1) }, 1, false);
        Check("a death on the last life: out, with who remains and no killer when nobody scored: " + string.Join("|", lastLife), lastLife.Length == 1 && lastLife[0] == "B is out of lives. 1 player left.");
        string[] outBy = changes(new[] { entryId(1, "A", 1, 0, 0), entryId(2, "B", 1, 0, 0), entryId(3, "C", 1, 0, 0) }, new[] { entryId(1, "A", 1, 1, 0), entryId(2, "B", 1, 0, 1), entryId(3, "C", 1, 0, 0) }, 1, false);
        Check("out of lives by a killer: " + string.Join("|", outBy), outBy.Length == 1 && outBy[0] == "B is out of lives (shot down by A). 2 players left.");
        string[] teamOut = changes(new[] { entryId(1, "A", 1, 0, 0), entryId(2, "B", 2, 0, 0), entryId(3, "C", 2, 0, 0) }, new[] { entryId(1, "A", 1, 0, 0), entryId(2, "B", 2, 0, 1), entryId(3, "C", 2, 0, 0) }, 1, true);
        Check("team match says who is alive per team: " + string.Join("|", teamOut), teamOut.Length == 1 && teamOut[0] == "B is out of lives. Alive: team 1 1, team 2 1.");
        Check("no lives: no death messages", changes(new[] { entryId(1, "A", 1, 0, 0) }, new[] { entryId(1, "A", 1, 0, 5) }, 0, false).Length == 0);
        Check("nothing happened: no messages", changes(new[] { entryId(1, "A", 1, 2, 1) }, new[] { entryId(1, "A", 1, 2, 1) }, 3, false).Length == 0);
        Check("a player who just joined says nothing", changes(new object[0], new[] { entryId(1, "A", 1, 0, 2) }, 3, false).Length == 0);
        string[] two = changes(new[] { entryId(1, "A", 1, 0, 0), entryId(2, "B", 1, 0, 0), entryId(3, "C", 1, 0, 0) }, new[] { entryId(1, "A", 1, 2, 1), entryId(2, "B", 1, 0, 1), entryId(3, "C", 1, 1, 0) }, 3, false);
        Check("two deaths at once name nobody: " + string.Join("|", two), two.Length == 2 && !two[0].Contains(" by ") && !two[1].Contains(" by "));

        Console.WriteLine("---- the craft link in the chat");
        string linkText = (string)logic.GetMethod("CraftLinkText").Invoke(null, new object[] { 2, "AbC123xyz", null, 1, 1 });
        Console.WriteLine("   " + linkText);
        Check("the link text names the team and the address", linkText.StartsWith("Team 2's craft: https://www.simpleplanes.com/a/AbC123xyz "));
        // The game's own chat code, which turns an address on simpleplanes.com into a clickable link.
        Type chatMessages = typeof(Assets.Scripts.Game).Assembly.GetType("Assets.Scripts.Multiplayer.ChatMessages");
        object chat = Activator.CreateInstance(chatMessages);
        string shown = (string)chatMessages.GetMethod("ReplaceUrlsInMessage", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(chat, new object[] { linkText });
        Console.WriteLine("   the chat shows: " + shown);
        Check("the game's chat makes it a link", shown.Contains("<link=https://www.simpleplanes.com/a/AbC123xyz>"));
        Check("the text after the address is untouched", shown.EndsWith("  (open it, download it, then Change craft and restart)"));
        string md = (string)chatMessages.GetMethod("ReplaceUrlsInMessage", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(chat, new object[] { "[Vehicle](https://www.simpleplanes.com/a/AbC123xyz)" });
        Console.WriteLine("   with a label the chat shows: " + md);
        Check("a label in [text](address) form is not supported by the chat: the address still shows in full", md.Contains(">https://www.simpleplanes.com/a/AbC123xyz</link>"));

        string manyText = (string)logic.GetMethod("CraftLinkText").Invoke(null, new object[] { 2, "AbC123xyz", "Heavy Tank", 2, 3 });
        Console.WriteLine("   " + manyText);
        Check("a team with several crafts gets a line for each, with the name and the number", manyText.StartsWith("Team 2 craft 2 of 3, Heavy Tank: https://www.simpleplanes.com/a/AbC123xyz "));
        string manyShown = (string)chatMessages.GetMethod("ReplaceUrlsInMessage", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(chat, new object[] { manyText });
        Check("the game's chat makes that one a link too", manyShown.Contains("<link=https://www.simpleplanes.com/a/AbC123xyz>") && manyShown.StartsWith("Team 2 craft 2 of 3, Heavy Tank: "));

        Console.WriteLine("---- F4: the rules about the match the game is running");
        Check("the mod's compatibility check, run against the real game files, finds the F4 members",
            RunCompat() == 0);

        Console.WriteLine("---- the map: screen and world");
        MapGeometry();

        Console.WriteLine(failures == 0 ? "ALL CHECKS PASSED" : failures + " CHECK(S) FAILED");
        try { Directory.Delete(work, true); } catch { }
        return failures == 0 ? 0 : 1;
    }

    private sealed class Listener : BepInEx.Logging.ILogListener
    {
        public void LogEvent(object sender, BepInEx.Logging.LogEventArgs e) { Console.WriteLine("   [log] " + e.Level + ": " + e.Data); }
        public void Dispose() { }
    }
}
