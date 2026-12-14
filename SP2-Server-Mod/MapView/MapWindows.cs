using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Jundroo.Juicy.Widgets;
using SP2ServerMod.UI;
using UnityEngine;

namespace SP2ServerMod.MapView
{
    // The map's windows, made with the game's own controls (the game creates them from layouts in ServerPanel, like the mod's other windows).

    // At the top: the name of the match, the team of new spawns and the spawn types' window. Its close button closes the map. (The view is
    // turned with the middle button, and the rose at the top left puts north up again.)
    public class MapBarScript : ModDialogScript
    {
        // Its close button closes the whole map (the window goes with it).
        public override void Close()
        {
            SpawnMap.Close();
        }

        private protected override string Signature()
        {
            MatchDefinition match = SpawnMap.Match();
            return (match != null ? match.Name + match.Mode : "") + "|" + SpawnMap.TypesShown + "|" + SpawnMap.Team;
        }

        private protected override void Build(PanelBuilder builder)
        {
            MatchDefinition match = SpawnMap.Match();
            Title = match != null ? "Map: " + match.Name : "Map";

            // The team of the spawns added from now on.
            bool two = match != null && match.Mode == MatchMode.TeamDeathmatch;
            builder.Row(40,
                Cell.Label("Spawns for", 3, "The team of the spawns you add", "#F0F0F0"),
                Cell.Button("Team 1", 3, () => { SpawnMap.Team = 1; Rebuild(); }, SpawnMap.Team == 1 ? "btn-primary" : "btn-default"),
                Cell.Button("Team 2", 3, () => { SpawnMap.Team = 2; Rebuild(); }, SpawnMap.Team == 2 ? "btn-danger" : "btn-default",
                    two ? null : "Adding a spawn for team 2 turns the match into two teams"),
                Cell.Button("Types", 3, () => { SpawnMap.ToggleTypes(); Rebuild(); }, SpawnMap.TypesShown ? "btn-primary" : "btn-default",
                    "The spawn types and each team's vehicles"));
        }
    }

    // Top right: the spawn types, in a list. Clicking one opens, under it, its settings (name, icon, where it moves, delete) and the vehicles
    // each team may use with it. At the end, a button makes a new type.
    public class MapTypesScript : ModDialogScript
    {
        // Kept between openings: the open type, whether its icons are being chosen, and the type waiting for "yes, delete".
        private static string opened;
        private static bool pickingIcon, typingPath;
        private static string deleting;

        private protected override string Signature()
        {
            MatchDefinition match = SpawnMap.Match();
            if (match == null) return "gone";
            return match.Id + "|" + match.Mode + "|" + opened + "|" + pickingIcon + "|" + typingPath + "|" + deleting + "|" +
                   CraftRows.Signature(match, 1) + "|" + CraftRows.Signature(match, 2) + "|" + CraftRows.TypesSignature() +
                   (pickingIcon ? "|" + string.Join(",", KindIcons.OwnIcons().ToArray()) : "");
        }

        private protected override void Build(PanelBuilder builder)
        {
            MatchDefinition match = SpawnMap.Match();
            if (match == null) return;
            bool teams = match.Mode == MatchMode.TeamDeathmatch;

            foreach (SpawnType type in new List<SpawnType>(SpawnTypes.All))
            {
                string id = type.Id;
                bool open = opened == id;
                string details = teams
                    ? "T1: " + Count(match, 1, id) + "   T2: " + Count(match, 2, id)
                    : Count(match, 1, id);
                builder.TypeItem(type.Icon, type.Name, open ? "v" : ">", details, open, () =>
                {
                    opened = opened == id ? null : id;
                    pickingIcon = typingPath = false;
                    deleting = null;
                    MatchEditing.NewType = id;
                    Rebuild();
                });
                if (!open) continue;

                BuildSettings(builder, type);

                PanelBuilder[] sides = builder.Columns(2);
                sides[0].Title(teams ? "TEAM 1" : "EVERYONE", MatchEditorScript.Blue);
                CraftRows.Crafts(sides[0], match, 1, id, Rebuild);

                sides[1].Title("TEAM 2", MatchEditorScript.Red);
                if (teams) CraftRows.Crafts(sides[1], match, 2, id, Rebuild);
                else
                {
                    sides[1].Line("This match is free for all");
                    sides[1].Row(38, Cell.Button("Use two teams", 12, () =>
                    {
                        MatchEditing.SetTeams(match, true);
                        Rebuild();
                    }));
                }
            }

            if (SpawnTypes.All.Count < SpawnTypes.Max)
                builder.Row(42, Cell.Button("+ New spawn type", 12, () =>
                {
                    SpawnType made = MatchEditing.AddType();
                    if (made != null)
                    {
                        opened = made.Id;
                        pickingIcon = true;
                        typingPath = false;
                        deleting = null;
                    }
                    Rebuild();
                }, "btn-primary"));
        }

        // Name, icon, where it moves and delete, of the open type.
        private void BuildSettings(PanelBuilder builder, SpawnType type)
        {
            builder.TextInput("Name", "The name of this spawn type. Press Enter.", type.Name, SpawnTypes.MaxName, text =>
            {
                MatchEditing.RenameType(type, text);
                Rebuild();
            });

            Cell change = Cell.Icon(type.Icon, "Change icon", 6, () =>
            {
                pickingIcon = !pickingIcon;
                typingPath = false;
                if (pickingIcon) KindIcons.Forget();   // a picture may have been replaced in the folder
                Rebuild();
            }, pickingIcon ? "btn-primary" : "btn-default");
            if (SpawnTypes.All.Count > 1)
                builder.Row(42, change, Cell.Button("Delete type", 6, () =>
                {
                    deleting = type.Id;
                    Rebuild();
                }, "btn-danger", "Removes this spawn type (asks first)"));
            else builder.Row(42, change, Cell.Gap(6));

            if (deleting == type.Id) BuildDelete(builder, type);
            if (pickingIcon) BuildIcons(builder, type);

            builder.Row(38,
                Cell.Label("Moves in", 3, "Warns about ship spawns on land, and sets how fast a new velocity arrow is", "#F0F0F0"),
                Domain(type, SpawnDomain.Air, "Air"), Domain(type, SpawnDomain.Water, "Water"), Domain(type, SpawnDomain.Ground, "Ground"));
        }

        private Cell Domain(SpawnType type, SpawnDomain domain, string name)
        {
            return Cell.Button(name, 3, () =>
            {
                MatchEditing.SetTypeDomain(type, domain);
                Rebuild();
            }, type.Domain == domain ? "btn-primary" : "btn-default");
        }

        private void BuildDelete(PanelBuilder builder, SpawnType type)
        {
            int spawns, crafts, matches;
            MatchEditing.TypeUse(type.Id, out spawns, out crafts, out matches);
            string other = "";
            foreach (SpawnType candidate in SpawnTypes.All)
                if (candidate != type) { other = candidate.Id == SpawnTypes.Fighter || other.Length == 0 ? candidate.Name : other; }

            if (spawns + crafts == 0) builder.Line("Delete '" + type.Name + "'? No match uses it.", PanelBuilder.Orange);
            else
            {
                builder.Line("Delete '" + type.Name + "'? Used in " + matches + (matches == 1 ? " match:" : " matches:"), PanelBuilder.Orange);
                if (spawns > 0) builder.Line(spawns + (spawns == 1 ? " spawn becomes " : " spawns become ") + other + " (same place)", PanelBuilder.Orange);
                if (crafts > 0) builder.Line(crafts + (crafts == 1 ? " vehicle leaves" : " vehicles leave") + " the lists (files are kept)", PanelBuilder.Orange);
            }
            builder.Row(40,
                Cell.Button("Yes, delete", 6, () =>
                {
                    deleting = null;
                    opened = null;
                    MatchEditing.DeleteType(type.Id);
                    Rebuild();
                }, "btn-danger"),
                Cell.Button("Cancel", 6, () =>
                {
                    deleting = null;
                    Rebuild();
                }));
        }

        // The built-in drawings and the player's own pictures, six in a row, and the ways of adding one.
        private void BuildIcons(PanelBuilder builder, SpawnType type)
        {
            List<string> icons = new List<string>(KindShapes.BuiltIn);
            icons.AddRange(KindIcons.OwnIcons());
            for (int start = 0; start < icons.Count; start += 6)
            {
                List<Cell> cells = new List<Cell>();
                for (int i = start; i < icons.Count && i < start + 6; i++)
                {
                    string icon = icons[i];
                    cells.Add(Cell.Icon(icon, "", 2, () =>
                    {
                        MatchEditing.SetTypeIcon(type, icon);
                        pickingIcon = typingPath = false;
                        Rebuild();
                    }, icon == type.Icon ? "btn-primary" : "btn-default",
                        KindIcons.IsOwn(icon) ? icon.Substring(KindIcons.FilePrefix.Length) : icon));
                }
                builder.Row(46, cells.ToArray());
            }

            builder.Row(38,
                Cell.Button("+ My own picture", 6, () =>
                {
                    typingPath = !typingPath;
                    Rebuild();
                }, typingPath ? "btn-primary" : "btn-default", "A .png or .jpg of your own"),
                Cell.Button("Open icons folder", 6, () =>
                {
                    Directory.CreateDirectory(KindIcons.Folder);
                    Application.OpenURL(new Uri(KindIcons.Folder).AbsoluteUri);
                }, "btn-default", "Pictures put in this folder show up here"));

            if (!typingPath) return;
            builder.TextInput("Picture file", "Paste the full path of a .png or .jpg (Shift + right click on the file, 'Copy as path'), then press Enter.", "", 300, path =>
            {
                string error;
                string icon = KindIcons.AddOwn(path, out error);
                if (icon == null)
                {
                    Notifier.Say(error);
                    return;
                }
                MatchEditing.SetTypeIcon(type, icon);
                pickingIcon = typingPath = false;
                Rebuild();
            });
            builder.Line("Best: a white drawing on a transparent background");
        }

        // "2 spawns, 1 vehicle"
        private static string Count(MatchDefinition match, int number, string type)
        {
            TeamDefinition team = match.Team(number);
            int spawns = team == null ? 0 : team.SpawnsOf(type);
            int crafts = team == null ? 0 : team.CraftsFor(type).Count;
            return spawns + (spawns == 1 ? " spawn, " : " spawns, ") + crafts + (crafts == 1 ? " vehicle" : " vehicles");
        }
    }

    // The right click: a new spawn where the mouse was (its type), or the settings of the spawn that was under it (SpawnMap.MenuSpawn).
    public class MapMenuScript : ModDialogScript
    {
        private protected override void Build(PanelBuilder builder)
        {
            MatchDefinition match = SpawnMap.Match();
            if (match == null) return;

            TeamDefinition team;
            int index;
            SpawnPoint spawn = SpawnMap.MenuSpawn;
            if (spawn == null)
            {
                bool teams = match.Mode == MatchMode.TeamDeathmatch;
                Title = teams || SpawnMap.Team == 2 ? "New spawn, team " + SpawnMap.Team : "New spawn";
                if (!teams && SpawnMap.Team == 2) builder.Line("The match gets two teams", PanelBuilder.Orange);
                IList<SpawnType> types = SpawnTypes.All;
                for (int i = 0; i < types.Count; i += 2)
                    builder.Row(46, New(types[i]), i + 1 < types.Count ? New(types[i + 1]) : Cell.Gap(6));
                return;
            }

            if (!SpawnMap.Find(match, spawn, out team, out index))
            {
                Title = "Spawn";
                builder.Line("This spawn is not there any more.");
                return;
            }
            Title = (match.Mode == MatchMode.TeamDeathmatch ? "Team " + team.Number + ", spawn " : "Spawn ") + (index + 1) + ": " +
                    SpawnTypes.NameOf(spawn.TypeId);

            CraftRows.Types(builder, spawn.TypeId, type =>
            {
                MatchEditing.SetSpawnType(match, spawn, type);
                Rebuild();
            });

            float ground = MapWorld.GroundAt(spawn.Position), sea = MapSea.Level;
            builder.Row(40,
                Cell.Label("Height", 4, "AGL: above the ground (or the water). ASL: above sea level. It is also what stays the same when you move the spawn.", "#F0F0F0"),
                Reference(match, spawn, false, "AGL"), Reference(match, spawn, true, "ASL"));
            if (spawn.AboveSea)
                builder.Slider("Altitude above sea level", "Where the ground reaches this altitude, the craft stands on it.", 0f, SpawnMath.MaxAltitude, 500,
                    Mathf.Round(SpawnMath.AltitudeOf(spawn, sea)), "m",
                    x => x.ToString("0", CultureInfo.InvariantCulture),
                    x => SpawnMath.SetAltitude(spawn, Mathf.Round(x / 10f) * 10f, ground, sea),
                    x => MatchEditing.Commit(match));
            else
                builder.Slider("Above the " + (SpawnMath.OnWater(ground, sea) ? "water (0 = on it)" : "ground (0 = on it)"),
                    "How high above the ground (or the sea) the craft starts.", 0f, SpawnMath.MaxHeight, 300,
                    Mathf.Round(SpawnMath.HeightOf(spawn, ground, sea)), "m",
                    x => x.ToString("0", CultureInfo.InvariantCulture),
                    x => SpawnMath.SetHeight(spawn, Mathf.Round(x / 10f) * 10f, ground, sea),
                    x => MatchEditing.Commit(match));

            if (spawn.Speed > 0f)
            {
                builder.Slider("Start speed", "The same as the length of the arrow on the map.", 5f, 400f, 79,
                    spawn.Speed, "m/s",
                    x => x.ToString("0", CultureInfo.InvariantCulture),
                    x => spawn.Speed = Mathf.Clamp(Mathf.Round(x / 5f) * 5f, 5f, 400f),
                    x => MatchEditing.Commit(match));
                builder.Row(40, Cell.Button("Remove velocity arrow", 12, () =>
                {
                    spawn.Speed = 0f;
                    MatchEditing.Commit(match);
                    Rebuild();
                }, tooltip: "The craft starts standing still"));
            }
            else
            {
                builder.Row(40, Cell.Button("+ Velocity arrow", 12, () =>
                {
                    spawn.Speed = SpawnMath.FirstSpeed(SpawnTypes.DomainOf(spawn.TypeId), SpawnMath.HeightOf(spawn, ground, sea));
                    MatchEditing.Commit(match);
                    Rebuild();
                }, "btn-primary", "The craft starts moving: drag the arrow on the map to set where and how fast"));
            }

            builder.Slider("Spread", "Crafts that start at the same time are placed side by side, up to this many meters to each side.", 0f, 100f, 100,
                spawn.Spread, "m",
                x => x.ToString("0", CultureInfo.InvariantCulture),
                x => spawn.Spread = Mathf.Clamp(Mathf.Round(x), 0f, 100f),
                x => MatchEditing.Commit(match));
            builder.Row(40, Cell.Button(SpawnMap.ShowAreas ? "Hide spawn areas" : "Show spawn areas", 12, () =>
            {
                SpawnMap.ShowAreas = !SpawnMap.ShowAreas;
                Rebuild();
            }, SpawnMap.ShowAreas ? "btn-primary" : "btn-default", "A circle at every spawn, as wide as its spread. Zoom in to see small ones."));

            TeamDefinition owner = team;
            int at = index;
            builder.Row(40,
                Cell.Button("Go there", 6, () => SpawnMap.GoTo(spawn), tooltip: "Closes the map and takes your craft to this spawn"),
                Cell.Button("Delete spawn", 6, () =>
                {
                    MatchEditing.DeleteSpawn(match, owner, at);
                    SpawnMap.CloseMenu();
                }, "btn-danger"));
        }

        // One side of the AGL | ASL switch. Changing it does not move the spawn.
        private Cell Reference(MatchDefinition match, SpawnPoint spawn, bool aboveSea, string name)
        {
            return Cell.Button(name, 4, () =>
            {
                spawn.AboveSea = aboveSea;
                MatchEditing.Commit(match);
                Rebuild();
            }, spawn.AboveSea == aboveSea ? "btn-primary" : "btn-default");
        }

        private static Cell New(SpawnType type)
        {
            string id = type.Id;
            return Cell.Icon(type.Icon, type.Name, 6, () => SpawnMap.AddFromMenu(id));
        }
    }

    // At the bottom: what the mouse does, where it points, and what the mod has to say (the game's own messages are behind the map).
    public class MapStatusScript : ModDialogScript
    {
        private TextWidget status, message;

        private protected override void Build(PanelBuilder builder)
        {
            builder.LiveLine("Right click: add or edit a spawn  |  drag: move, turn  |  right-drag an arrow: speed  |  1-9: add a type");
            builder.LiveLine("Middle drag: rotate and tilt  |  wheel: zoom  |  H: my craft  |  F: all spawns  |  click the compass: north up");
            status = builder.LiveLine("", "#F0F0F0");
            message = builder.LiveLine("", PanelBuilder.Orange);
        }

        public void Say(string statusText, string messageText)
        {
            if (status != null && status.Text != statusText) status.Text = statusText;
            if (message != null && message.Text != messageText) message.Text = messageText;
        }
    }
}
