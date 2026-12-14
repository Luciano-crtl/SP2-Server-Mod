using System.Globalization;
using System.Text;
using UnityEngine;

using SP2ServerMod.MapView;

namespace SP2ServerMod.UI
{
    // The wide window that edits one match: its settings and the button to its map, where the spawns, the spawn types and the teams' vehicles are
    // set up. Every change is saved to the match's file at once (MatchEditing).
    public class MatchEditorScript : ModDialogScript
    {
        internal const string Blue = "#4DA3FF";
        internal const string Red = "#FF6B6B";

        // Nothing that a slider changes while it is dragged (the time limit, lives...) may be here: the window would be built again under the mouse.
        private protected override string Signature()
        {
            MatchDefinition match = ServerPanel.CurrentMatch;
            if (match == null) return "gone";
            StringBuilder text = new StringBuilder();
            text.Append(match.Id).Append('|').Append(match.Name).Append('|').Append(match.Mode).Append('|')
                .Append(PanelText.Spawns(match, 1)).Append('|').Append(PanelText.Spawns(match, 2)).Append('|').Append(PanelText.Problem(match));
            foreach (string warning in MatchRegistry.WarningsOf(match.Id)) text.Append('|').Append(warning);
            return text.ToString();
        }

        private protected override void Build(PanelBuilder builder)
        {
            MatchDefinition match = ServerPanel.CurrentMatch;
            if (match == null)
            {
                Title = "Match";
                builder.Line("This match is not in the list any more.");
                builder.Row(40, Cell.Button("< All matches", 12, ServerPanel.OpenMain));
                return;
            }

            Title = match.Name;
            builder.Row(38,
                Cell.Button("< All matches", 3, ServerPanel.OpenMain),
                Cell.Gap(9));

            string problem = PanelText.Problem(match);
            if (problem != null) builder.Line("Not in the activity list yet: " + problem + ".", PanelBuilder.Orange);
            foreach (string warning in MatchRegistry.WarningsOf(match.Id))
                builder.Paragraph("Warning: " + warning, 100, PanelBuilder.Orange);

            BuildSettings(builder, match);
            BuildMapButton(builder, match);
        }

        private void BuildSettings(PanelBuilder builder, MatchDefinition match)
        {
            builder.Header("Match settings");
            PanelBuilder[] columns = builder.Columns(2);

            columns[0].TextInput("Name", "The name in the game's activity list.", match.Name, 40, text =>
            {
                match.Name = text.Trim().Length == 0 ? match.Id : text.Trim();
                MatchEditing.Commit(match);
                Rebuild();
            });
            columns[0].LongTextInput("Description", "The description in the game's activity list.", match.Description, 500, 120, text =>
            {
                match.Description = text.Trim();
                MatchEditing.Commit(match);
            });
            columns[0].Toggle("Two teams", "Off: free for all, every player starts at the same spawns. On: two teams, each at its own spawns.",
                match.Mode == MatchMode.TeamDeathmatch, on =>
                {
                    MatchEditing.SetTeams(match, on);
                    Rebuild();
                });

            columns[1].Slider("Time limit", "How long the match lasts, in seconds.", 30f, 3600f, 358,
                match.TimerSeconds, "s",
                x => x.ToString("0", CultureInfo.InvariantCulture),
                x => match.TimerSeconds = Mathf.Clamp(Mathf.RoundToInt(x / 10f) * 10, 30, 3600),
                x => MatchEditing.Commit(match));
            columns[1].Slider("Lives (0 = no limit)", "Each death costs a life; at 0 the player cannot come back, and the match ends when only one player (or team) has lives. The server of the match enforces it.", 0f, 10f, 10,
                match.Lives, "",
                x => Mathf.RoundToInt(x).ToString(CultureInfo.InvariantCulture),
                x => match.Lives = Mathf.Clamp(Mathf.RoundToInt(x), 0, 10),
                x => MatchEditing.Commit(match));
            columns[1].Slider("Kill limit (0 = no limit)", "The match ends when a player (or, with two teams, a team) gets this many kills. The server of the match enforces it.", 0f, 100f, 20,
                match.KillLimit, "",
                x => Mathf.RoundToInt(x).ToString(CultureInfo.InvariantCulture),
                x => match.KillLimit = Mathf.Clamp(Mathf.RoundToInt(x / 5f) * 5, 0, 100),
                x => MatchEditing.Commit(match));

            builder.Row(38,
                Cell.Button("Duplicate", 3, () => ServerPanel.OpenEditor(MatchEditing.Duplicate(match).Id)),
                Cell.Gap(6),
                Cell.Button("Delete match", 3, () =>
                {
                    MatchEditing.DeleteMatch(match);
                    if (!MatchRegistry.Loaded.Contains(match)) ServerPanel.OpenMain();
                }, "btn-danger", "Its file is moved to the 'deleted' folder: nothing is lost."));
        }

        // Everything about spawns (where they are, their types, each team's vehicles) is set up on the map: one button opens it. In a column of
        // its own so that collapsing "Match settings" does not hide it.
        private void BuildMapButton(PanelBuilder builder, MatchDefinition match)
        {
            string id = match.Id;
            int count = PanelText.Spawns(match, 1) + PanelText.Spawns(match, 2);
            builder.Columns(1, true)[0].Row(46, Cell.Button("Open spawn map (" + count + (count == 1 ? " spawn)" : " spawns)"), 12,
                () => SpawnMap.Open(id), "btn-primary", "Spawns, spawn types and each team's vehicles, set up from above"));
        }
    }
}
