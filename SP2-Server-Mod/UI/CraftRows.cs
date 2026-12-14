using System;
using System.Collections.Generic;
using System.Text;

namespace SP2ServerMod.UI
{
    // The vehicles of one team for one spawn type, and the buttons that pick a type. The same rows in the match editor and on the map.
    internal static class CraftRows
    {
        // Which lists show the box for a link or a craft's name. Kept between openings.
        private static readonly HashSet<string> OpenBoxes = new HashSet<string>();

        // What these rows can show, so a window knows when to build them again.
        public static string Signature(MatchDefinition match, int number)
        {
            TeamDefinition team = match.Team(number);
            if (team == null) return "none";
            StringBuilder text = new StringBuilder();
            foreach (CraftChoice craft in team.AllCrafts()) text.Append(craft.TypeId).Append(craft.File).Append(craft.Title).Append(',');
            foreach (SpawnType type in SpawnTypes.All) text.Append(team.SpawnsOf(type.Id)).Append(';');
            return text.ToString();
        }

        // What the types look like, so a window that shows them knows when one changed.
        public static string TypesSignature()
        {
            StringBuilder text = new StringBuilder();
            foreach (SpawnType type in SpawnTypes.All) text.Append(type.Id).Append(type.Name).Append(type.Icon).Append(type.Domain).Append(';');
            return text.ToString();
        }

        // An icon button for each type, the chosen one highlighted, up to six in a row.
        public static void Types(PanelBuilder column, string chosen, Action<string> pick)
        {
            const int perRow = 6;
            IList<SpawnType> types = SpawnTypes.All;
            int span = 12 / Math.Min(perRow, types.Count);
            for (int start = 0; start < types.Count; start += perRow)
            {
                List<Cell> cells = new List<Cell>();
                for (int i = start; i < types.Count && i < start + perRow; i++)
                {
                    string id = types[i].Id;
                    cells.Add(Cell.Icon(types[i].Icon, "", span, () => pick(id), id == chosen ? "btn-primary" : "btn-default", types[i].Name));
                }
                column.Row(44, cells.ToArray());
            }
        }

        public static void Crafts(PanelBuilder column, MatchDefinition match, int number, string kind, Action rebuild)
        {
            TeamDefinition team = match.Team(number);
            List<CraftChoice> crafts = team == null ? null : team.CraftsFor(kind);
            int count = crafts == null ? 0 : crafts.Count;
            if (count == 0) column.Line("No vehicle chosen");

            for (int i = 0; i < count; i++)
            {
                CraftChoice craft = crafts[i];
                int at = i;
                column.Row(38,
                    Cell.Label(craft.Title + (craft.Site.Length > 0 ? "  (website)" : ""), 10, craft.File, "#F0F0F0"),
                    Cell.Delete(2, () =>
                    {
                        MatchEditing.RemoveCraft(match, number, kind, at);
                        rebuild();
                    }, "Remove this vehicle"));
            }

            if (count >= CraftList.Max)
            {
                column.Line(CraftList.Max + " is the most a list can have");
                return;
            }

            string key = match.Id + "|" + number + "|" + kind;
            bool open = OpenBoxes.Contains(key);
            column.Row(38, Cell.Button("+ The one I'm in", 12, () =>
            {
                MatchEditing.AddCraftFromFlying(match, number, kind);
                rebuild();
            }, tooltip: "Adds the craft you are flying, sailing or driving now"));
            column.Row(38, Cell.Button("+ Link or name", 12, () =>
            {
                if (!OpenBoxes.Remove(key)) OpenBoxes.Add(key);
                rebuild();
            }, open ? "btn-primary" : "btn-default", "A craft of the website (link or id) or of your own craft list (name)"));

            if (!open) return;
            column.TextInput("Link or name", "Paste the link of a craft on the SimplePlanes website (or its id), or type the name of a craft in your own list, then press Enter.", "", 200, text =>
            {
                if (text.Trim().Length == 0) return;
                OpenBoxes.Remove(key);
                MatchEditing.AddCraftFromText(match, number, kind, text);
                rebuild();
            });
        }
    }
}
