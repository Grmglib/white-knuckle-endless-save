using System;
using System.Reflection;
using System.Threading.Tasks;
using HarmonyLib;

namespace EndlessSave.Patches
{
    [HarmonyPatch]
    public static class LeaderboardPatches
    {
        private static bool _temporarilyDisabledLeaderboard;
        private static bool _previousAllowLeaderboardScoring;
        private static bool _runUsedModdedSave;

        public static void MarkRunUsedModdedSave()
        {
            _runUsedModdedSave = true;
        }

        public static void ResetState()
        {
            _temporarilyDisabledLeaderboard = false;
            _previousAllowLeaderboardScoring = false;
            _runUsedModdedSave = false;
        }

        private static bool ShouldBlockLeaderboard()
        {
            return _runUsedModdedSave ||
                   CL_SaveManager.IsInSavedRun() ||
                   CL_SaveManager.HasAnySaves() ||
                   (StatManager.sessionStats != null &&
                    StatManager.GetStatisticInt(StatManager.sessionStats, "revives") > 0);
        }

        [HarmonyPatch(typeof(M_Gamemode), nameof(M_Gamemode.StartFreshGamemode))]
        [HarmonyPrefix]
        private static void Gamemode_StartFreshGamemode_Prefix()
        {
            _runUsedModdedSave = false;
        }

        [HarmonyPatch(typeof(M_Gamemode), nameof(M_Gamemode.Finish))]
        [HarmonyPrefix]
        private static void Gamemode_Finish_Prefix(M_Gamemode __instance)
        {
            _temporarilyDisabledLeaderboard = false;

            if (__instance == null || !EndlessHelpers.IsEndlessMode(__instance))
            {
                return;
            }

            if (ShouldBlockLeaderboard() && __instance.allowLeaderboardScoring)
            {
                _previousAllowLeaderboardScoring = __instance.allowLeaderboardScoring;
                __instance.allowLeaderboardScoring = false;
                _temporarilyDisabledLeaderboard = true;
                Plugin.Log.LogInfo($"Blocked leaderboard submission for Endless run with save/revive ({__instance.gamemodeName}).");
            }
        }

        [HarmonyPatch(typeof(M_Gamemode), nameof(M_Gamemode.Finish))]
        [HarmonyFinalizer]
        private static void Gamemode_Finish_Finalizer(M_Gamemode __instance)
        {
            if (_temporarilyDisabledLeaderboard && __instance != null)
            {
                __instance.allowLeaderboardScoring = _previousAllowLeaderboardScoring;
                _temporarilyDisabledLeaderboard = false;
            }
        }

        [HarmonyPatch]
        private static class SteamLeaderboardPlaceScorePatch
        {
            private static bool Prepare()
            {
                return TargetMethod() != null;
            }

            private static MethodBase TargetMethod()
            {
                Type apiType = AccessTools.Inner(typeof(SteamManager), "SteamLeaderboardApi");
                return apiType != null ? AccessTools.Method(apiType, "PlaceScore") : null;
            }

            private static bool Prefix(ref Task<(bool, Task)> __result)
            {
                if (!EndlessHelpers.IsCurrentEndlessMode() || !ShouldBlockLeaderboard())
                {
                    return true;
                }

                Plugin.Log.LogInfo("Blocked SteamLeaderboardApi.PlaceScore for Endless run with save/revive.");
                __result = Task.FromResult((false, Task.CompletedTask));
                return false;
            }
        }
    }
}
