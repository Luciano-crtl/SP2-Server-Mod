using System;
using System.Collections.Generic;
using Assets.Scripts.Flight;
using Assets.Scripts.Flight.Combat.Teams;
using Assets.Scripts.Flight.UI.Targeting;
using Assets.Scripts.Multiplayer;
using Assets.Scripts.Multiplayer.ActivityFramework;
using HarmonyLib;

namespace SP2ServerMod
{
    // In a team match of the mod, the marker over another player follows the MATCH's teams: red for the other team, blue for yours.
    // The game colours the marker by the players' game team ids (blue = same id, green = neutral, red = hostile), and in play the two
    // sides still came out blue, so the ids are not trusted: the answer is taken from the activity's own team of each player and set
    // right before the marker reads it.
    [HarmonyPatch(typeof(TargetBoxScriptJuicy), "LateUpdate")]
    internal static class EnemyMarkerPatch
    {
        private static readonly Dictionary<int, string> logged = new Dictionary<int, string>();
        private static bool failed;

        private static void Prefix(TargetBoxScriptJuicy __instance)
        {
            if (failed || !SP2ServerModPlugin.EnemyTint.Value) return;
            try
            {
                Apply(__instance);
            }
            catch (Exception e)
            {
                failed = true;
                SP2ServerModPlugin.Log.LogWarning("[IFF] the team colours of the markers are off: " + e);
            }
        }

        private static void Apply(TargetBoxScriptJuicy box)
        {
            var tracked = box.TrackedTarget;
            PlayerTarget target = tracked != null ? tracked.Target as PlayerTarget : null;
            FlightScenePlayer other = target != null ? target.Player : null;
            if (other == null) return;

            FlightSceneScript scene = FlightSceneScript.Instance;
            FlightScenePlayer local = scene != null ? scene.LocalPlayer : null;
            NetworkedActivityScript activity = local != null ? local.NetworkedActivity : null;
            if (!MatchRules.IsOurs(activity) || !MatchRules.IsTeamMatch(activity)) return;

            NetworkedActivityPlayer me = activity.GetPlayer(local);
            NetworkedActivityPlayer them = activity.GetPlayer(other);
            if (me == null || me.Team == null || !IsSide(me.Team.Id)) return;
            if (them == null || them.Team == null || !IsSide(them.Team.Id))
            {
                LogOnce(other, "is not on a side of your match: marker left as the game has it");
                return;
            }

            AggressionLevel level = me.Team.Id == them.Team.Id ? AggressionLevel.Friendly : AggressionLevel.Hostile;
            LogOnce(other, "is on " + them.Team.Id + ", you are on " + me.Team.Id + ": marker " + level +
                           " (the game had " + tracked.AggressionLevel + "; game team ids: you " + local.TeamId +
                           ", player " + other.TeamId + ", marker " + target.TeamId + ")");
            tracked.AggressionLevel = level;
        }

        private static bool IsSide(NetworkedActivityTeamIds id)
        {
            return id == NetworkedActivityTeamIds.Team1 || id == NetworkedActivityTeamIds.Team2;
        }

        // One line per player, again only if the answer changes. The game rewrites its own level between frames, so the part about
        // what the game had is left out of the comparison.
        private static void LogOnce(FlightScenePlayer player, string text)
        {
            int cut = text.IndexOf(" (the game had", StringComparison.Ordinal);
            string key = cut < 0 ? text : text.Substring(0, cut);
            int id = player.NetworkPlayer.PlayerId;
            if (logged.TryGetValue(id, out string last) && last == key) return;
            logged[id] = key;
            SP2ServerModPlugin.Log.LogInfo("[IFF] '" + player.Name + "' " + text);
        }
    }
}
