using System;
using System.Collections.Generic;
using System.Reflection;
using System.Xml.Linq;
using Assets.Scripts.Flight;
using Assets.Scripts.Multiplayer.ActivityFramework;
using HarmonyLib;

namespace SP2ServerMod
{
    // Each player starts at a spawn of the type of their vehicle. The game picks the place on the server of the match, taking the team's spawns in
    // turn: just before it picks, this moves its "next" to the next spawn of the player's type. So only the host needs the mod.
    //
    // The type of a player's vehicle: what the host's own loadout chose; what a player with the mod said (ModHello); else the list that has the
    // craft the player loaded (by its hash). A player flying something that is in no list starts at a spawn of the first type of the organizer's
    // list, when the team has lists.
    internal static class TypedSpawns
    {
        public const string Attribute = "sp2smType";   // on each <Location> of the activity

        private static readonly Dictionary<int, string> LoadedHash = new Dictionary<int, string>();
        private static readonly Dictionary<string, int> Turns = new Dictionary<string, int>();   // activity|team|type
        private static FieldInfo nextIndex;
        private static bool failureLogged;

        // The server got a player's craft (ServerCraftCheck).
        public static void CraftSeen(int playerId, string hash)
        {
            LoadedHash[playerId] = hash;
        }

        public static void Shutdown()
        {
            LoadedHash.Clear();
            Turns.Clear();
        }

        // The type of each spawn of a team, in the order the game has them (it reads the same elements, in this order).
        public static List<string> PlaceTypes(XElement data, string team)
        {
            List<string> types = new List<string>();
            if (data == null) return types;
            foreach (XElement group in data.Elements("StartLocations"))
            {
                if ((string)group.Attribute("teamId") != team) continue;
                foreach (XElement location in group.Elements())
                    types.Add(SpawnTypes.Parse((string)location.Attribute(Attribute)));
            }
            return types;
        }

        // Called right before the game picks a place for this player.
        public static void Aim(NetworkedActivityScript activity, NetworkedActivityPlayer player)
        {
            try
            {
                if (!MatchRules.IsOurs(activity) || player == null || player.Team == null) return;
                int team = player.Team.Id == NetworkedActivityTeamIds.Team1 ? 1 : player.Team.Id == NetworkedActivityTeamIds.Team2 ? 2 : 0;
                if (team == 0) return;

                XElement data = activity.Data.XmlData;
                List<string> places = PlaceTypes(data, team == 2 ? "Team2" : "Team1");
                if (places.Count < 2) return;

                string type = TypeOf(data, team, player.PlayerId);
                bool known = type != null;
                if (!known)
                {
                    if (CraftList.Read(data, team).Count == 0) return;   // no vehicles chosen: any spawn, as the game does
                    List<SpawnType> types = SpawnTypes.Read(data, "SpawnType");
                    type = types.Count > 0 ? types[0].Id : SpawnTypes.Fighter;
                }

                string key = activity.Data.Id + "|" + team + "|" + type;
                int turn;
                Turns.TryGetValue(key, out turn);
                int index = SpawnMath.PickSpawn(places, type, turn);
                if (index < 0) return;   // no spawn of this type: any spawn

                if (nextIndex == null)
                    nextIndex = typeof(NetworkedActivityScript).GetField("_startLocationsNextIndex", BindingFlags.Instance | BindingFlags.NonPublic);
                object next = nextIndex.GetValue(activity);
                next.GetType().GetProperty("Item").SetValue(next, index, new object[] { player.Team.Id });
                Turns[key] = turn + 1;

                SP2ServerModPlugin.Log.LogInfo("[spawn] " + player.Name + " (team " + team + ", " + (known ? SpawnTypes.In(data, type).Name : "vehicle not in a list") +
                                               ") starts at spawn " + (index + 1));
            }
            catch (Exception e)
            {
                if (!failureLogged)
                {
                    failureLogged = true;
                    SP2ServerModPlugin.Log.LogError("Spawns by type failed (said once), the game picks the place: " + e);
                }
            }
        }

        // Null when it cannot be told.
        private static string TypeOf(XElement data, int team, int playerId)
        {
            FlightScenePlayer local = FlightSceneScript.Instance != null ? FlightSceneScript.Instance.LocalPlayer : null;
            if (local != null && local.NetworkPlayer != null && local.NetworkPlayer.PlayerId == playerId && TeamLoadout.CurrentType != null)
                return TeamLoadout.CurrentType;

            string type;
            if (ModHello.TryGetType(playerId, out type)) return type;

            string hash;
            if (LoadedHash.TryGetValue(playerId, out hash) && !string.IsNullOrEmpty(hash))
                foreach (CraftChoice craft in CraftList.Read(data, team))
                    if (craft.Hash == hash) return craft.TypeId;
            return null;
        }
    }

    // The first spawn of each player, when the match starts (or when somebody joins it).
    [HarmonyPatch(typeof(NetworkedActivityScript), "RegisterPlayerWithInitialStartLocation")]
    internal static class TypedFirstSpawnPatch
    {
        private static void Prefix(NetworkedActivityScript __instance, NetworkedActivityPlayer __0)
        {
            TypedSpawns.Aim(__instance, __0);
        }
    }

    // Every spawn after that. (__1 = "this is the first spawn", whose place was already picked.)
    [HarmonyPatch(typeof(NetworkedActivityScript), "GetPlayerSpawnLocation")]
    internal static class TypedRespawnPatch
    {
        private static void Prefix(NetworkedActivityScript __instance, NetworkedActivityPlayer __0, bool __1)
        {
            if (!__1) TypedSpawns.Aim(__instance, __0);
        }
    }
}
