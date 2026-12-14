using System;
using System.Collections.Generic;
using System.Globalization;
using Assets.Scripts.Flight;
using Assets.Scripts.Flight.StartLocations;
using UnityEngine;

namespace SP2ServerMod
{
    // What the menu does to matches: create, duplicate, delete, change, add/move/delete spawns, go to a spawn. Every change is saved to the
    // match's file at once and the match is registered again in the game's activity list (Commit), so the file, the menu and the game agree.
    internal static class MatchEditing
    {
        // ---- Where the player is -------------------------------------------------------

        // A spawn at the player's position: the heading it looks along, on the ground if within 10 m of it (else in the air at its speed).
        public static bool ReadHere(out SpawnPoint spawn)
        {
            spawn = null;
            FlightSceneScript scene = FlightSceneScript.Instance;
            FlightScenePlayer player = scene != null ? scene.LocalPlayer : null;
            if (player == null) return false;

            float height = (player.Aircraft?.MainCockpit?.GetAltitudeAgl(1f)).GetValueOrDefault();
            bool onGround = height < 10f;
            spawn = new SpawnPoint
            {
                Position = player.GlobalPosition,
                Rotation = new Vector3(0f, player.Rotation.y, 0f),
                OnGround = onGround,
                Speed = onGround ? 0f : Mathf.Round(player.Velocity.magnitude * 10f) / 10f,
                Spread = 15f,
            };
            return true;
        }

        // ---- Matches ----------------------------------------------------------------------

        public static MatchDefinition CreateNew()
        {
            MatchDefinition match = new MatchDefinition
            {
                Id = MatchStore.FreeId("match"),
                Name = "New match",
                Description = "A match made with the SP2 Server Mod.",
            };
            match.GetOrAddTeam(1);
            MatchStore.Save(match);
            MatchRegistry.Add(match);
            Notifier.Say("Created '" + match.Name + "' (" + match.Id + "): add its spawns with '+ Spawn where I am'");
            return match;
        }

        public static MatchDefinition Duplicate(MatchDefinition source)
        {
            MatchDefinition copy = source.Clone();
            copy.Id = MatchStore.FreeId(source.Id + "-copy");
            copy.Name = (source.Name ?? source.Id) + " (copy)";
            copy.SourceFile = null;
            MatchStore.Save(copy);
            MatchRegistry.Add(copy);
            Notifier.Say("Duplicated as '" + copy.Name + "'");
            return copy;
        }

        public static void DeleteMatch(MatchDefinition match)
        {
            if (!MatchStore.Delete(match)) return;
            MatchRegistry.Remove(match);
            Notifier.Say("Deleted '" + match.Name + "' (its file was kept in the 'deleted' folder)");
        }

        // The match was changed: write it to its file and register it again.
        public static void Commit(MatchDefinition match)
        {
            if (!MatchStore.Save(match))
                Notifier.Say("Could not save '" + match.Name + "' (see the log)");
            MatchRegistry.Apply(match);
        }

        public static void SetTeams(MatchDefinition match, bool teams)
        {
            match.Mode = teams ? MatchMode.TeamDeathmatch : MatchMode.FreeForAll;
            if (teams) match.GetOrAddTeam(2);
            Commit(match);
        }

        // ---- Spawns -----------------------------------------------------------------------

        // The type given to a spawn added from the windows: the one picked last.
        private static string newType;

        public static string NewType
        {
            get { return newType != null && SpawnTypes.Find(newType) != null ? newType : SpawnTypes.All[0].Id; }
            set { newType = value; }
        }

        public static void AddSpawn(MatchDefinition match, int teamNumber, SpawnPoint spawn)
        {
            TeamDefinition team = match.GetOrAddTeam(teamNumber);
            team.Spawns.Add(spawn);
            Commit(match);
            Notifier.Say(SpawnTypes.NameOf(spawn.TypeId) + " spawn " + team.Spawns.Count + " added to team " + teamNumber + " of '" + match.Name + "'");
        }

        public static void DeleteSpawn(MatchDefinition match, TeamDefinition team, int index)
        {
            team.Spawns.RemoveAt(index);
            Commit(match);
            Notifier.Say("Spawn " + (index + 1) + " of team " + team.Number + " deleted");
        }

        public static void SetSpawnType(MatchDefinition match, SpawnPoint spawn, string type)
        {
            NewType = type;
            if (spawn.TypeId == type) return;
            spawn.TypeId = type;
            Commit(match);
            MatchRegistry.Touch();
        }

        // ---- The spawn types (the organizer's own list, shared by all matches) ------------------

        public static SpawnType AddType()
        {
            SpawnType type = SpawnTypes.Add("New type", "star", SpawnDomain.Air);
            if (type == null)
            {
                Notifier.Say(SpawnTypes.Max + " spawn types is the most there can be");
                return null;
            }
            NewType = type.Id;
            CommitTypes();
            Notifier.Say("New spawn type: give it a name and an icon");
            return type;
        }

        public static void RenameType(SpawnType type, string name)
        {
            string clean = SpawnTypes.CleanName(name);
            if (clean.Length == 0 || clean == type.Name) return;
            type.Name = clean;
            CommitTypes();
        }

        public static void SetTypeIcon(SpawnType type, string icon)
        {
            if (type.Icon == icon) return;
            type.Icon = icon;
            CommitTypes();
        }

        public static void SetTypeDomain(SpawnType type, SpawnDomain domain)
        {
            if (type.Domain == domain) return;
            type.Domain = domain;
            CommitTypes();
        }

        // How much of the matches hangs on a type.
        public static void TypeUse(string id, out int spawns, out int crafts, out int matches)
        {
            spawns = crafts = matches = 0;
            foreach (MatchDefinition match in MatchRegistry.Loaded)
            {
                int before = spawns + crafts;
                foreach (TeamDefinition team in match.Teams)
                {
                    spawns += team.SpawnsOf(id);
                    crafts += team.CraftsFor(id).Count;
                }
                if (spawns + crafts > before) matches++;
            }
        }

        // The type leaves the list and every match: its spawns become spawns of the first other type (the places are kept), its vehicle lists
        // go (the craft files stay in the crafts folder). Not the last type.
        public static void DeleteType(string id)
        {
            SpawnType type = SpawnTypes.Find(id);
            if (type == null) return;
            if (!SpawnTypes.Remove(id))
            {
                Notifier.Say("The last spawn type cannot be deleted");
                return;
            }
            string other = SpawnTypes.Fallback;
            foreach (MatchDefinition match in MatchRegistry.Loaded)
                foreach (TeamDefinition team in match.Teams)
                {
                    foreach (SpawnPoint spawn in team.Spawns)
                        if (spawn.TypeId == id) spawn.TypeId = other;
                    team.RemoveType(id);
                }
            CommitTypes();
            Notifier.Say("Deleted the spawn type '" + type.Name + "'");
        }

        // A type changed: save the list, and every match (its file describes the types it uses, its activity lists them).
        private static void CommitTypes()
        {
            MatchRegistry.SaveTypes();
            foreach (MatchDefinition match in MatchRegistry.Loaded) Commit(match);
            MatchRegistry.Touch();
        }

        // ---- The crafts of a team (phase F3; a list since F8) -------------------------------------

        // The craft the player is flying is added to the team's crafts: it is saved in the mod's crafts folder and its hash is written in the match.
        public static void AddCraftFromFlying(MatchDefinition match, int teamNumber, string kind)
        {
            CraftChoice craft;
            string error;
            if (!CraftProvider.SaveFlying(match, teamNumber, out craft, out error))
            {
                Notifier.Say(error);
                return;
            }
            AddCraft(match, teamNumber, kind, craft);
        }

        // A craft from the player's own craft list (by its name there) is added to the team's crafts.
        public static void AddCraftFromGame(MatchDefinition match, int teamNumber, string kind, string id)
        {
            CraftChoice craft;
            string error;
            if (!CraftProvider.CopyFromGame(id, match, teamNumber, out craft, out error))
            {
                Notifier.Say(error);
                return;
            }
            AddCraft(match, teamNumber, kind, craft);
        }

        // A craft published on the SimplePlanes website (a link or its id) is added to the team's crafts. It is downloaded now; the players that
        // do not have the file download it themselves when they enter the match.
        public static void AddCraftFromSite(MatchDefinition match, int teamNumber, string kind, string text)
        {
            string id = SiteCrafts.ParseId(text);
            if (id.Length == 0)
            {
                Notifier.Say("That is not a link or an id of a craft on the website");
                return;
            }
            Notifier.Say("Downloading craft " + id + " from the website...");
            SiteCrafts.Start(id, (craft, error) =>
            {
                if (error != null)
                {
                    Notifier.Say(error);
                    return;
                }
                AddCraft(match, teamNumber, kind, craft);
            });
        }

        public static void RemoveCraft(MatchDefinition match, int teamNumber, string kind, int index)
        {
            TeamDefinition team = match.Team(teamNumber);
            if (team == null || index < 0 || index >= team.CraftsFor(kind).Count) return;
            string title = team.CraftsFor(kind)[index].Title;
            team.CraftsFor(kind).RemoveAt(index);
            Commit(match);
            MatchRegistry.Touch();
            Notifier.Say("'" + title + "' is no longer one of team " + teamNumber + "'s crafts" + (team.HasCraft ? "" : ": the players fly their own crafts again"));
        }

        // One box for both ways of naming a craft: a link of the website, the name of a craft of the player's own list, or else an id of the
        // website.
        public static void AddCraftFromText(MatchDefinition match, int teamNumber, string kind, string text)
        {
            text = text.Trim();
            if (text.Length == 0) return;

            bool siteId = SiteCrafts.ParseId(text).Length > 0;
            bool link = siteId && text.IndexOf('/') >= 0;
            string name = CraftProvider.SafeName(text);
            Assets.Scripts.Craft.CraftFiles.CraftFileInfo info;
            if (!link && name.Length > 0 && Assets.Scripts.Game.Instance.CraftDatabase.TryGetCraft(name, out info))
                AddCraftFromGame(match, teamNumber, kind, text);
            else if (siteId)
                AddCraftFromSite(match, teamNumber, kind, text);
            else
                Notifier.Say("'" + text + "' is neither a craft in your list nor a link of the website");
        }

        private static void AddCraft(MatchDefinition match, int teamNumber, string kind, CraftChoice craft)
        {
            TeamDefinition team = match.GetOrAddTeam(teamNumber);
            List<CraftChoice> crafts = team.CraftsFor(kind);
            int same = CraftList.IndexOfHash(crafts, craft.Hash);
            if (same >= 0 && !string.Equals(crafts[same].File, craft.File, System.StringComparison.OrdinalIgnoreCase))
            {
                Notifier.Say("'" + crafts[same].Title + "' is already one of team " + teamNumber + "'s crafts");
                return;
            }
            if (!team.Add(kind, craft))
            {
                Notifier.Say("A team can have at most " + CraftList.Max + " vehicles of one type");
                return;
            }
            Commit(match);
            MatchRegistry.Touch();
            Notifier.Say("'" + craft.Title + "' added to team " + teamNumber + ", " + SpawnTypes.NameOf(kind) + " (" + crafts.Count + "). Give the files in " + CraftProvider.Folder + " to the players");
        }

        // ---- Going to a spawn ------------------------------------------------------------------

        // Teleports the player's own craft there, the way the game's teleport to a player does. Not inside an activity (it would be a way to
        // skip the activity's own start) and not where the server has switched teleporting off.
        public static bool GoTo(SpawnPoint spawn)
        {
            FlightSceneScript scene = FlightSceneScript.Instance;
            FlightScenePlayer player = scene != null ? scene.LocalPlayer : null;
            if (player == null)
            {
                Notifier.Say("You are not in a flight");
                return false;
            }
            if (player.NetworkedActivity != null)
            {
                Notifier.Say("Leave the activity first: you cannot go to a spawn from inside one");
                return false;
            }
            bool single = scene.FlightUI.MultiplayerState == Assets.Scripts.Flight.UI.FlightUIScript.MultiplayerStateType.SinglePlayer;
            if (!single && !scene.FlightSceneNetwork.IsTeleportToPlayerEnabled)
            {
                Notifier.Say("Teleportation has been disabled by the server");
                return false;
            }

            PositionUtility.TeleportPlayer(new StartLocation(spawn.Position, spawn.Rotation, spawn.Speed, spawn.OnGround));
            Notifier.Say("Teleported to the spawn at " + spawn.Position.x.ToString("0", CultureInfo.InvariantCulture) + ", " +
                         spawn.Position.y.ToString("0", CultureInfo.InvariantCulture) + ", " + spawn.Position.z.ToString("0", CultureInfo.InvariantCulture));
            return true;
        }
    }
}
