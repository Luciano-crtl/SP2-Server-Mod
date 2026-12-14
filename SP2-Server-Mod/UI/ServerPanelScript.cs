using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEngine;

namespace SP2ServerMod.UI
{
    // The mod's main window, kept short: the craft you fly while in a match, the list of matches (click one to edit it) and the general
    // settings, folded away.
    public class ServerPanelScript : ModDialogScript
    {
        private protected override void Build(PanelBuilder builder)
        {
            if (InMatch()) BuildThisMatch(builder);
            BuildMatches(builder);
            BuildScreenSettings(builder);
            BuildHostSettings(builder);
            BuildBeamsAndFiles(builder);
        }

        private protected override string Signature()
        {
            StringBuilder text = new StringBuilder();
            text.Append(InMatch()).Append('|').Append(TeamLoadout.ChoiceSignature).Append('\n');
            foreach (MatchDefinition match in MatchRegistry.Loaded)
                text.Append(match.Id).Append('|').Append(match.Name).Append('|').Append(PanelText.Summary(match)).Append('|').Append(PanelText.Problem(match)).Append('\n');
            return text.ToString();
        }

        private static bool InMatch()
        {
            var player = PanelText.LocalPlayer();
            return player != null && MatchRules.IsOurs(player.NetworkedActivity);
        }

        private void BuildThisMatch(PanelBuilder builder)
        {
            builder.Header("This match");
            Live(builder, "You", MatchRules.LocalSummary);
            Live(builder, "Your craft", () => TeamLoadout.Status == null || TeamLoadout.Status == "no loadout" ? "your own" : TeamLoadout.Status);

            // The player's own pick among the crafts of their team (only with two or more).
            IList<CraftChoice> options = TeamLoadout.Options;
            if (options == null) return;

            builder.Paragraph("Pick your craft. Before the match starts it is swapped at once; once it runs, at your next spawn.", 52);
            for (int start = 0; start < options.Count; start += 2)
            {
                List<Cell> row = new List<Cell>();
                for (int i = start; i < options.Count && i < start + 2; i++)
                {
                    int at = i;
                    CraftChoice craft = options[i];
                    row.Add(Cell.Icon(TeamLoadout.TypeInfo(craft.TypeId).Icon, craft.Title + (CraftProvider.Available(craft) ? "" : " (missing)"), 6, () =>
                    {
                        TeamLoadout.Select(at);
                        Rebuild();
                    }, at == TeamLoadout.OptionIndex ? "btn-primary" : "btn-default"));
                }
                builder.Row(40, row.ToArray());
            }
        }

        private void BuildMatches(PanelBuilder builder)
        {
            builder.Header("Matches");

            IList<MatchDefinition> matches = MatchRegistry.Loaded;
            if (matches.Count == 0) builder.Line("No match yet: make one with the button below.");

            foreach (MatchDefinition match in matches.ToList())
            {
                string id = match.Id;
                string problem = PanelText.Problem(match);
                builder.ListItem(match.Name, ">", PanelText.Summary(match), problem ?? "", () => ServerPanel.OpenEditor(id));
            }

            builder.Row(40, Cell.Button("+ New match", 12, () => ServerPanel.OpenEditor(MatchEditing.CreateNew().Id), "btn-primary"));
        }

        private void BuildScreenSettings(PanelBuilder builder)
        {
            builder.Header("My screen", true);
            builder.Toggle("Match bars", "Time left, lives, kills, who is alive and the score of the teams, in bars on the left of the flight screen during a match.",
                SP2ServerModPlugin.HudEnabled.Value, on => SP2ServerModPlugin.HudEnabled.Value = on);
            builder.Toggle("Spawn markers", "Before a match starts, marks the spawns of your team in the world, with the distance.",
                SP2ServerModPlugin.SpawnMarkersEnabled.Value, on => SP2ServerModPlugin.SpawnMarkersEnabled.Value = on);
            builder.Toggle("Spectator camera", "When you are out of lives in a match, the camera follows the players who are still alive. Next and previous player: the keys in the settings file (Spectator section; . and , by default).",
                SP2ServerModPlugin.SpectatorEnabled.Value, on => SP2ServerModPlugin.SpectatorEnabled.Value = on);
        }

        // The rules the server of the match applies (this computer, when it hosts).
        private void BuildHostSettings(PanelBuilder builder)
        {
            builder.Header("When I host", true);
            builder.Toggle("Referee", "Ends a match when the kill limit is reached or only one player (or team) still has lives.",
                SP2ServerModPlugin.Referee.Value, on => SP2ServerModPlugin.Referee.Value = on);
            builder.Toggle("No spawn without lives", "A player who is out of lives cannot spawn again, and a match with lives cannot be joined once it is running.",
                SP2ServerModPlugin.EnforceRespawn.Value, on => SP2ServerModPlugin.EnforceRespawn.Value = on);
            builder.Toggle("Announce on screen", "Says the start, who was shot down (with lives: how many are left) and who is out on everybody's screen, with the game's own messages, so players without the mod see them too.",
                SP2ServerModPlugin.Announce.Value, on => SP2ServerModPlugin.Announce.Value = on);
            builder.Toggle("Craft link in the chat", "When a player joins a team whose craft is on the website, writes the link in their chat (clickable). For players without the mod.",
                SP2ServerModPlugin.CraftLink.Value, on => SP2ServerModPlugin.CraftLink.Value = on);
            builder.Row(40,
                Cell.Label("Craft check", 3, "Compares each player's craft with the team's craft when the match starts. Use 'Log only' first and look for 'craft check' lines in the log: if the hashes match, switch to 'Enforce'.", PanelBuilder.Gray),
                CraftCheckButton("Off", CraftCheckMode.Off),
                CraftCheckButton("Log only", CraftCheckMode.Log),
                CraftCheckButton("Enforce", CraftCheckMode.Enforce));
            Live(builder, "Players with the mod", PanelText.ModdedPlayers);
        }

        private Cell CraftCheckButton(string text, CraftCheckMode mode)
        {
            return Cell.Button(text, 3, () =>
            {
                SP2ServerModPlugin.CraftCheck.Value = mode;
                Rebuild();
            }, SP2ServerModPlugin.CraftCheck.Value == mode ? "btn-primary" : "btn-default");
        }

        private void BuildBeamsAndFiles(PanelBuilder builder)
        {
            builder.Header("Spawn beams and files", true);
            builder.Toggle("Spawn beams", "In a match you created the activity of, a vertical beam at each of its spawns, seen only by you. Blue: team 1, red: team 2, orange: free for all.",
                SP2ServerModPlugin.BeamsEnabled.Value, on => SP2ServerModPlugin.BeamsEnabled.Value = on);
            builder.Slider("Beam height", "How high the beams reach.", 100f, 3000f, 59,
                SP2ServerModPlugin.BeamHeight.Value, "m",
                x => x.ToString("0", CultureInfo.InvariantCulture),
                SetBeamHeight,
                x => SP2ServerModPlugin.Instance.Config.Save());
            builder.Row(40,
                Cell.Button("Reload matches", 6, MatchRegistry.RequestReload, tooltip: "Reads the .match.xml files again"),
                Cell.Button("Copy spawn line", 6, SpawnMarker.Mark, tooltip: "Copies the <Spawn .../> line of where you are, to paste in a match file"));
            builder.Line(@"Files: BepInEx\config\sp2servermod");
            builder.Line("Version " + SP2ServerModPlugin.Version);
        }

        // While the slider is dragged the setting changes on every step; the file is written when it is released.
        private static void SetBeamHeight(float x)
        {
            BepInEx.Configuration.ConfigFile file = SP2ServerModPlugin.Instance.Config;
            bool original = file.SaveOnConfigSet;
            file.SaveOnConfigSet = false;
            try
            {
                SP2ServerModPlugin.BeamHeight.Value = Mathf.Clamp(Mathf.Round(x / 50f) * 50f, 100f, 3000f);
            }
            finally
            {
                file.SaveOnConfigSet = original;
            }
        }
    }
}
