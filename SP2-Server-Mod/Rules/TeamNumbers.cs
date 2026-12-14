using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Assets.Scripts.Flight;
using Assets.Scripts.Flight.Combat.Teams;
using Assets.Scripts.Multiplayer;
using Assets.Scripts.Multiplayer.ActivityFramework;
using Assets.Scripts.Multiplayer.ActivityFramework.Activities.Deathmatch;
using HarmonyLib;

namespace SP2ServerMod
{
    // The game's weapons decide friend or foe by each player's GAME TEAM NUMBER: a missile does not lock on the same number. In a team
    // deathmatch the game gives both sides the number 0, because the server reserves the two numbers (ServerInitialize) before it knows the
    // deathmatch has two teams (it reads that later, with the data a client receives). Seen in the game: every player of both sides on team 0.
    //
    // Two repairs, both only in the mod's own matches:
    //  1. Where this game is the server: the deathmatch is told it has two teams before the numbers are reserved, so the game itself gives each
    //     side its number. It works for every player, with or without the mod.
    //  2. Where the server is somebody else's and both sides carry the same number: this computer alone gives each side a number of its own, so
    //     its radar, missiles and turrets treat the other side as the enemy. Nothing is sent to the server.
    internal static class TeamNumbers
    {
        // The numbers used on this computer only. The game gives players 11 to 99, the lowest free ones first, so these two are unused.
        private const ushort Side1 = 98;
        private const ushort Side2 = 99;

        private const float Interval = 0.25f;

        // The players whose number was replaced, and the number the server had given them.
        private static readonly Dictionary<NetworkPlayerScript, ushort> Replaced = new Dictionary<NetworkPlayerScript, ushort>();

        private static float nextCheck;
        private static bool failed;
        private static bool said;

        // The game's own handling of "this player is now on team N", as a client runs it when the server says so. Found by its start: the number
        // at the end of the name changes with game updates.
        private static readonly MethodInfo ApplyTeam = typeof(NetworkPlayerScript)
            .GetMethods(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
            .FirstOrDefault(method => method.Name.StartsWith("RpcLogic___ChangeTeamClientRpc___", StringComparison.Ordinal));

        public static bool AreTheTwoSides(ushort first, ushort second)
        {
            return (first == Side1 && second == Side2) || (first == Side2 && second == Side1);
        }

        public static void Tick()
        {
            if (failed || UnityEngine.Time.unscaledTime < nextCheck) return;
            nextCheck = UnityEngine.Time.unscaledTime + Interval;

            try
            {
                Apply(Wanted());
            }
            catch (Exception e)
            {
                failed = true;
                SP2ServerModPlugin.Log.LogWarning("Teams: the two sides cannot be told apart on this computer: " + e);
            }
        }

        public static void Shutdown()
        {
            if (!failed) Apply(new Dictionary<NetworkPlayerScript, ushort>());
            Replaced.Clear();
        }

        // Who must carry which number right now: everyone on the two sides of the local player's match, but only if the server's numbers do not
        // tell the sides apart. Empty otherwise.
        private static Dictionary<NetworkPlayerScript, ushort> Wanted()
        {
            Dictionary<NetworkPlayerScript, ushort> wanted = new Dictionary<NetworkPlayerScript, ushort>();
            if (!SP2ServerModPlugin.FixTeamNumbers.Value || ApplyTeam == null) return wanted;

            FlightSceneScript scene = FlightSceneScript.Instance;
            FlightScenePlayer local = scene != null ? scene.LocalPlayer : null;
            NetworkedActivityScript activity = local != null ? local.NetworkedActivity : null;
            if (!MatchRules.IsOurs(activity) || !MatchRules.IsTeamMatch(activity)) return wanted;

            List<NetworkPlayerScript> first = PlayersOf(activity, NetworkedActivityTeamIds.Team1);
            List<NetworkPlayerScript> second = PlayersOf(activity, NetworkedActivityTeamIds.Team2);
            if (!first.Select(ServerNumber).Intersect(second.Select(ServerNumber)).Any()) return wanted;

            if (!said)
            {
                said = true;
                SP2ServerModPlugin.Log.LogInfo("Teams: the server gave both sides the game team number " + ServerNumber(first.Concat(second).First()) +
                                               "; on this computer they are now " + Side1 + " and " + Side2 + ", so that weapons can lock on the other side");
            }
            foreach (NetworkPlayerScript player in first) wanted[player] = Side1;
            foreach (NetworkPlayerScript player in second) wanted[player] = Side2;
            return wanted;
        }

        private static List<NetworkPlayerScript> PlayersOf(NetworkedActivityScript activity, NetworkedActivityTeamIds side)
        {
            List<NetworkPlayerScript> players = new List<NetworkPlayerScript>();
            NetworkedActivityTeam team = activity.GetTeam(side);
            if (team == null) return players;
            foreach (NetworkedActivityPlayer member in team.Players)
            {
                NetworkPlayerScript player = member != null && member.Player != null ? member.Player.NetworkPlayer : null;
                if (player != null) players.Add(player);
            }
            return players;
        }

        // What the server says the player's number is, also while this computer shows another.
        private static ushort ServerNumber(NetworkPlayerScript player)
        {
            ushort given;
            if ((player.TeamId == Side1 || player.TeamId == Side2) && Replaced.TryGetValue(player, out given)) return given;
            return player.TeamId;
        }

        private static void Apply(Dictionary<NetworkPlayerScript, ushort> wanted)
        {
            foreach (KeyValuePair<NetworkPlayerScript, ushort> pair in wanted)
            {
                if (pair.Key.TeamId == pair.Value) continue;
                Replaced[pair.Key] = ServerNumber(pair.Key);   // the server may have changed it since the last look
                Set(pair.Key, pair.Value);
            }

            // Out of the match (or the server's numbers became good): give back the server's number, unless the server has sent a new one.
            foreach (NetworkPlayerScript player in Replaced.Keys.Where(player => !wanted.ContainsKey(player)).ToList())
            {
                if (player != null && (player.TeamId == Side1 || player.TeamId == Side2)) Set(player, Replaced[player]);
                Replaced.Remove(player);
            }
            if (Replaced.Count == 0) said = false;
        }

        private static void Set(NetworkPlayerScript player, ushort number)
        {
            ApplyTeam.Invoke(player, new object[] { number });
        }
    }

    // The two numbers of this computer are enemies. (Without this they are neutral: missiles would lock, but turrets would not fire.)
    [HarmonyPatch(typeof(TeamAggressionManager), "GetAggressionLevel")]
    internal static class LocalSidesHostilePatch
    {
        private static void Postfix(ushort teamId1, ushort teamId2, ref AggressionLevel __result)
        {
            if (TeamNumbers.AreTheTwoSides(teamId1, teamId2)) __result = AggressionLevel.Hostile;
        }
    }

    // Repair 1: the server of a two-team match of the mod learns that it has two teams before it reserves their numbers.
    [HarmonyPatch(typeof(NetworkedActivityScript), "ServerInitialize")]
    internal static class ServerTeamNumbersPatch
    {
        private static void Prefix(NetworkedActivityScript __instance, NetworkedActivityData activityData)
        {
            try
            {
                DeathmatchActivityScript deathmatch = __instance as DeathmatchActivityScript;
                if (deathmatch == null || !SP2ServerModPlugin.FixTeamNumbers.Value) return;
                if (activityData == null || activityData.Id == null || !activityData.Id.StartsWith(MatchRules.ActivityPrefix, StringComparison.Ordinal)) return;
                if ((bool?)activityData.XmlData.Attribute("teamDeathmatch") != true) return;

                MethodInfo setter = AccessTools.PropertySetter(typeof(DeathmatchActivityScript), "IsTeamBasedDeathmatch");
                setter.Invoke(deathmatch, new object[] { true });
                SP2ServerModPlugin.Log.LogInfo("Teams: this game is the server; the two sides of the match get their own game team numbers");
            }
            catch (Exception e)
            {
                SP2ServerModPlugin.Log.LogWarning("Teams: could not prepare the server's team numbers: " + e);
            }
        }
    }
}
