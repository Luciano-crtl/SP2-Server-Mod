using System;
using Assets.Scripts.Flight;
using Assets.Scripts.Flight.Combat.Teams;
using Assets.Scripts.Multiplayer.ActivityFramework;
using HarmonyLib;

namespace SP2ServerMod
{
    // In a team match of the mod, a player of the OTHER team is an enemy for the game's own player markers (red instead of blue).
    // The game colours the marker by TeamAggressionManager.GetAggressionLevel(myTeam, theirTeam); the two team ids of an activity
    // are only made hostile on the server, so here the answer is corrected on every machine from the activity's own team data.
    [HarmonyPatch(typeof(TeamAggressionManager), nameof(TeamAggressionManager.GetAggressionLevel))]
    internal static class EnemyTintPatch
    {
        private static int cachedFrame = -1;
        private static ushort teamOne, teamTwo;   // player team ids of the activity's Team1 and Team2 (0 = unknown)

        private static void Postfix(ushort teamId1, ushort teamId2, ref AggressionLevel __result)
        {
            if (__result == AggressionLevel.Hostile || teamId1 == teamId2 || !SP2ServerModPlugin.EnemyTint.Value) return;
            try
            {
                Refresh();
                if (teamOne == 0 || teamTwo == 0) return;
                if ((teamId1 == teamOne && teamId2 == teamTwo) || (teamId1 == teamTwo && teamId2 == teamOne))
                    __result = AggressionLevel.Hostile;
            }
            catch (Exception)
            {
                teamOne = teamTwo = 0;
            }
        }

        // Once per frame: finds the game's team ids of the two sides from the players of the local player's match.
        private static void Refresh()
        {
            int frame = UnityEngine.Time.frameCount;
            if (frame == cachedFrame) return;
            cachedFrame = frame;
            teamOne = teamTwo = 0;

            FlightSceneScript scene = FlightSceneScript.Instance;
            FlightScenePlayer local = scene != null ? scene.LocalPlayer : null;
            NetworkedActivityScript activity = local != null ? local.NetworkedActivity : null;
            if (!MatchRules.IsOurs(activity) || !MatchRules.IsTeamMatch(activity)) return;

            foreach (FlightScenePlayer player in scene.AllPlayers)
            {
                if (player == null || player.NetworkedActivity != activity) continue;
                NetworkedActivityPlayer member = activity.GetPlayer(player);
                if (member == null || member.Team == null) continue;
                if (member.Team.Id == NetworkedActivityTeamIds.Team1) teamOne = player.TeamId;
                else if (member.Team.Id == NetworkedActivityTeamIds.Team2) teamTwo = player.TeamId;
            }
        }
    }
}
