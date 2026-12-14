using System;
using System.Globalization;
using System.Linq;
using Assets.Scripts.Flight;
using UnityEngine;

namespace SP2ServerMod.UI
{
    // The texts the mod's windows show about matches, spawns and players.
    internal static class PanelText
    {
        public static string Number(float value)
        {
            return value.ToString("0", CultureInfo.InvariantCulture);
        }

        // The same digits the .match.xml file has.
        public static string Vec(Vector3 v)
        {
            return v.x.ToString("0.##", CultureInfo.InvariantCulture) + ", " + v.y.ToString("0.##", CultureInfo.InvariantCulture) + ", " +
                   v.z.ToString("0.##", CultureInfo.InvariantCulture);
        }

        public static string Clock(int seconds)
        {
            return (seconds / 60).ToString(CultureInfo.InvariantCulture) + ":" + (seconds % 60).ToString("00", CultureInfo.InvariantCulture);
        }

        // "Two teams | 5:00 | 2 + 2 spawns"
        public static string Summary(MatchDefinition match)
        {
            int one = Spawns(match, 1);
            string spawns = match.Mode == MatchMode.TeamDeathmatch
                ? one + " + " + Spawns(match, 2) + " spawns"
                : one + (one == 1 ? " spawn" : " spawns");
            return (match.Mode == MatchMode.TeamDeathmatch ? "Two teams" : "Free for all") + " | " + Clock(match.TimerSeconds) + " | " + spawns;
        }

        // What keeps the match out of the game's activity list, in words that say what to do next; null when it is in it.
        public static string Problem(MatchDefinition match)
        {
            string status = MatchRegistry.StatusOf(match.Id);
            if (status.StartsWith("registered", StringComparison.Ordinal)) return null;
            bool teams = match.Mode == MatchMode.TeamDeathmatch;
            if (Spawns(match, 1) == 0) return teams ? "add a spawn for team 1" : "add a spawn";
            if (teams && Spawns(match, 2) == 0) return "add a spawn for team 2";
            return status;
        }

        public static int Spawns(MatchDefinition match, int teamNumber)
        {
            TeamDefinition team = match.Team(teamNumber);
            return team == null ? 0 : team.Spawns.Count;
        }

        public static FlightScenePlayer LocalPlayer()
        {
            FlightSceneScript scene = FlightSceneScript.Instance;
            return scene != null ? scene.LocalPlayer : null;
        }

        // What a spawn added now would save.
        public static string PlayerPosition()
        {
            FlightScenePlayer player = LocalPlayer();
            if (player == null) return "not in a flight";
            return Vec(player.GlobalPosition) + " | heading " + Number(player.Rotation.y);
        }

        // Who has said hello (the host's view).
        public static string ModdedPlayers()
        {
            FlightSceneScript scene = FlightSceneScript.Instance;
            if (scene == null || scene.LocalPlayer == null) return "not in a flight";
            int total = scene.AllPlayers.Count();
            if (total < 2) return "only you";
            int modded = 0;
            foreach (FlightScenePlayer player in scene.AllPlayers)
                if (player.NetworkPlayer != null && ModHello.IsModded(player.NetworkPlayer.PlayerId)) modded++;
            return modded + " of " + total + " (with you)";
        }
    }
}
