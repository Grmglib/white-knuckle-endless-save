using HarmonyLib;

namespace EndlessSave.Patches
{
    [HarmonyPatch]
    public static class SafeZonePatches
    {
        private static WorldLoader.LevelInfo _lastEvaluatedLevel;
        internal static bool JustLoadedSession;

        public static void ResetState(bool clearLoadedFlag = false)
        {
            _lastEvaluatedLevel = null;
            if (clearLoadedFlag)
            {
                JustLoadedSession = false;
            }
        }

        public static void RefreshCurrentRoomSafeState()
        {
            if (!EndlessHelpers.CanUseEndlessSave())
            {
                return;
            }

            bool shouldBeSafe = EndlessHelpers.ShouldCurrentLocationBeSafe();
            if (CL_GameManager.IsSafe() != shouldBeSafe)
            {
                CL_GameManager.SetSafe(shouldBeSafe);
            }
        }

        [HarmonyPatch(typeof(M_Gamemode), nameof(M_Gamemode.StartFreshGamemode))]
        [HarmonyPrefix]
        private static void Gamemode_StartFreshGamemode_Prefix()
        {
            ResetState(clearLoadedFlag: true);
        }

        [HarmonyPatch(typeof(WorldLoader), nameof(WorldLoader.Initialize))]
        [HarmonyPrefix]
        private static void WorldLoader_Initialize_Prefix()
        {
            ResetState();
            DiskBackupPatches.ResetRunCaches();
        }

        [HarmonyPatch(typeof(WorldLoader), "LoadUnload")]
        [HarmonyPostfix]
        private static void WorldLoader_LoadUnload_Postfix(WorldLoader __instance)
        {
            if (__instance == null || !WorldLoader.isLoaded || __instance.currentBranch == null)
            {
                return;
            }

            if (!EndlessHelpers.CanUseEndlessSave())
            {
                return;
            }

            WorldLoader.LevelInfo currentLevelInfo = __instance.currentBranch.currentLevel;
            if (currentLevelInfo == null)
            {
                return;
            }

            M_Level level = currentLevelInfo.GetLevel();
            if (level == null)
            {
                return;
            }

            bool levelChanged = currentLevelInfo != _lastEvaluatedLevel;
            if (levelChanged)
            {
                _lastEvaluatedLevel = currentLevelInfo;
                EvaluateSafeState(level, isNewEntry: true);
            }
            else if (EndlessSaveConfig.AllowSaveAnywhere.Value && !CL_GameManager.IsSafe())
            {
                CL_GameManager.SetSafe(true);
            }
        }

        [HarmonyPatch(typeof(UI_SafeToggle), "OnEnable")]
        [HarmonyPrefix]
        private static void UI_SafeToggle_OnEnable_Prefix(UI_SafeToggle __instance)
        {
            if (!EndlessHelpers.CanUseEndlessSave())
            {
                return;
            }

            if (__instance.type == UI_SafeToggle.SafeToggleType.onSafe)
            {
                bool shouldBeSafe = EndlessHelpers.ShouldCurrentLocationBeSafe();
                if (CL_GameManager.IsSafe() != shouldBeSafe)
                {
                    CL_GameManager.SetSafe(shouldBeSafe);
                }
            }
        }

        private static void EvaluateSafeState(M_Level level, bool isNewEntry)
        {
            bool isBreakRoom = EndlessHelpers.IsBreakRoomOrSafeArea(level);
            if (isBreakRoom)
            {
                DiskBackupPatches.EnsureLevelTerminalsUnlocked(level);
            }

            bool shouldBeSafe = EndlessHelpers.ShouldLocationBeSafe(level);

            if (shouldBeSafe && !CL_GameManager.IsSafe())
            {
                CL_GameManager.SetSafe(true);
                Plugin.Log.LogInfo($"Safe zone enabled in Endless: {level.levelName} (safeArea={level.safeArea}).");
            }
            else if (!shouldBeSafe && CL_GameManager.IsSafe())
            {
                CL_GameManager.SetSafe(false);
            }

            if (isNewEntry && isBreakRoom && EndlessSaveConfig.AutoSaveOnEnterBreakRoom.Value)
            {
                if (JustLoadedSession)
                {
                    JustLoadedSession = false;
                }
                else if (CL_SaveManager.instance != null)
                {
                    CL_SaveManager.instance.SaveSession(eraseStats: false, saveToFile: true);
                    Plugin.Log.LogInfo($"Break Room auto-save completed in {level.levelName}.");
                }
            }
            else if (isNewEntry && JustLoadedSession)
            {
                JustLoadedSession = false;
            }
        }
    }
}
