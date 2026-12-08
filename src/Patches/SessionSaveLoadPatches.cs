using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace EndlessSave.Patches
{
    [HarmonyPatch]
    public static class SessionSaveLoadPatches
    {
        private static readonly FieldInfo LastSessionSaveField =
            AccessTools.Field(typeof(CL_SaveManager), "lastSessionSave");

        private static readonly FieldInfo LevelInfoIdField =
            AccessTools.Field(typeof(WorldLoader.LevelInfo), "levelID");

        private static readonly FieldInfo PlayerAscentField =
            AccessTools.Field(typeof(CL_GameManager), "playerAscent");

        private static readonly FieldInfo HeightTargetField =
            AccessTools.Field(typeof(WorldLoader), "heightTarget");

        private static readonly FieldInfo DeathFloorHasStartedField =
            AccessTools.Field(typeof(DEN_DeathFloor), "hasStarted");

        private static readonly MethodInfo DeleteSessionSaveMethod =
            AccessTools.Method(typeof(CL_SaveManager), "DeleteSessionSave", new[] { typeof(string), typeof(bool) });

        // Vanilla SaveState.Save matches by the first occurrence of levelName, which duplicates
        // earlier rooms when levels repeat across Endless loops. Match by the exact LevelInfo instead.
        [HarmonyPatch(typeof(CL_SaveManager.SaveState), nameof(CL_SaveManager.SaveState.Save))]
        [HarmonyPostfix]
        private static void SaveState_Save_Postfix(CL_SaveManager.SaveState __instance)
        {
            if (!EndlessHelpers.IsCurrentEndlessMode() || !WorldLoader.initialized || WorldLoader.instance == null)
            {
                return;
            }

            WorldLoader.BranchInfo branch = WorldLoader.instance.currentBranch;
            if (branch == null)
            {
                return;
            }

            WorldLoader.LevelInfo currentInfo = WorldLoader.GetCurrentLevelFromBounds() ?? WorldLoader.instance.GetCurrentLevel();
            if (currentInfo == null || currentInfo.GetLevel() == null)
            {
                return;
            }

            M_Level currentLevel = currentInfo.GetLevel();
            WorldLoader.BranchInfo.LevelId currentLevelId = LevelInfoIdField?.GetValue(currentInfo) as WorldLoader.BranchInfo.LevelId;

            string regionName = currentLevel.region != null
                ? currentLevel.region.name
                : (currentLevelId != null ? currentLevelId.region : "");

            string subregionName = currentLevel.subRegion != null
                ? currentLevel.subRegion.name
                : (currentLevelId != null ? currentLevelId.subRegion : "");

            if (__instance.levelData != null && __instance.levelData.Count > 0)
            {
                if (string.IsNullOrEmpty(__instance.levelData[0].regionName))
                {
                    __instance.levelData[0].regionName = regionName;
                }
                if (string.IsNullOrEmpty(__instance.levelData[0].subregionName))
                {
                    __instance.levelData[0].subregionName = subregionName;
                }
            }

            List<WorldLoader.BranchInfo.LevelId> rebuiltList = new List<WorldLoader.BranchInfo.LevelId>
            {
                new WorldLoader.BranchInfo.LevelId
                {
                    id = currentLevelId != null ? currentLevelId.id : 0,
                    level = currentLevel.levelName,
                    region = regionName,
                    subRegion = subregionName
                }
            };

            List<WorldLoader.BranchInfo.LevelId> afterLevels = branch.GetLevelIdsAfterLevel(currentLevel);
            if (afterLevels != null && afterLevels.Count > 0)
            {
                rebuiltList.AddRange(afterLevels);
            }

            __instance.levelGenerationList = rebuiltList;
            Plugin.Log.LogInfo($"Captured Endless SaveState: room='{currentLevel.levelName}', region='{regionName}', queue={rebuiltList.Count}.");
        }

        [HarmonyPatch(typeof(CL_SaveManager), nameof(CL_SaveManager.SaveSessionToFile))]
        [HarmonyPrefix]
        private static void SaveSessionToFile_Prefix(CL_SaveManager.SessionSave data, string fileName)
        {
            if (data == null || !EndlessHelpers.IsCurrentEndlessMode())
            {
                return;
            }

            M_Level currentLevel = EndlessHelpers.GetCurrentLevelSafe();
            data.saveName = EndlessHelpers.BuildEndlessSaveAreaName(currentLevel, data.saveName, data.travelDistance);

            if (CL_GameManager.gMan != null && CL_GameManager.GetBaseGamemode() != null)
            {
                data.gamemode = CL_GameManager.GetGamemodeName(includeOptions: false, mainMode: true);
            }

            LeaderboardPatches.MarkRunUsedModdedSave();
            Plugin.Log.LogInfo($"Saving Endless session '{fileName}-save.session' -> '{data.saveName}' (seed={data.worldSeed}).");
        }

        [HarmonyPatch(typeof(CL_SaveManager), nameof(CL_SaveManager.LoadSession))]
        [HarmonyPrefix]
        private static bool LoadSession_Prefix()
        {
            if (!EndlessHelpers.IsCurrentEndlessMode())
            {
                return true;
            }

            string fileKey = EndlessHelpers.GetCurrentSessionFileKey();
            CL_SaveManager.SessionSave preview = CL_SaveManager.LoadSessionFromFile(fileKey);
            if (preview == null)
            {
                Plugin.Log.LogWarning($"Endless session file '{fileKey}-save.session' not found. Aborting LoadSession.");
                CL_SaveManager.isSessionSave = false;
                CL_SaveManager.isSavedRun = false;
                SafeZonePatches.JustLoadedSession = false;
                return false;
            }

            if (WorldLoader.instance != null && preview.worldSeed != 0)
            {
                WorldLoader.instance.seed = preview.worldSeed;
            }

            SafeZonePatches.JustLoadedSession = true;
            LeaderboardPatches.MarkRunUsedModdedSave();
            Plugin.Log.LogInfo($"Loading Endless session '{fileKey}' (area='{preview.saveName}', dist={preview.checkpointBestTravelDistance:F1}m, seed={preview.worldSeed}).");
            return true;
        }

        [HarmonyPatch(typeof(CL_SaveManager), nameof(CL_SaveManager.LoadSession))]
        [HarmonyPostfix]
        private static void LoadSession_Postfix(CL_SaveManager __instance, bool __runOriginal)
        {
            if (!__runOriginal || !EndlessHelpers.IsCurrentEndlessMode())
            {
                return;
            }

            CL_SaveManager.SessionSave loaded = LastSessionSaveField?.GetValue(__instance) as CL_SaveManager.SessionSave;
            if (loaded == null)
            {
                return;
            }

            if (CL_GameManager.gMan != null)
            {
                if (loaded.checkpointBestTravelDistance > 0f)
                {
                    CL_GameManager.gMan.SetPlayerBestTravelDistance(loaded.checkpointBestTravelDistance);
                }
                else if (loaded.travelDistance > 0f)
                {
                    CL_GameManager.gMan.SetPlayerBestTravelDistance(loaded.travelDistance);
                }

                if (PlayerAscentField != null && loaded.playerAscent > 0f)
                {
                    PlayerAscentField.SetValue(CL_GameManager.gMan, loaded.playerAscent);
                }
            }

            if (WorldLoader.instance != null && HeightTargetField != null)
            {
                float bestDist = Mathf.Max(loaded.checkpointBestTravelDistance, loaded.travelDistance);
                if (bestDist > 0f)
                {
                    float nextMilestone = Mathf.Floor(bestDist / 50f) * 50f + 50f;
                    HeightTargetField.SetValue(WorldLoader.instance, nextMilestone);
                }
            }

            if (EndlessSaveConfig.DeleteSessionOnLoad.Value)
            {
                DeleteSessionSaveMethod?.Invoke(null, new object[]
                {
                    CL_GameManager.GetGamemodeName(includeOptions: false, mainMode: true),
                    CL_GameManager.IsHardmode()
                });
                Plugin.Log.LogInfo("Deleted .session file on load (DeleteSessionOnLoad=true).");
            }
        }

        // Vanilla ResetPlayerDistanceCheckPosition accepts bestTravelDistance without assigning it.
        [HarmonyPatch(typeof(CL_GameManager), nameof(CL_GameManager.ResetPlayerDistanceCheckPosition))]
        [HarmonyPostfix]
        private static void ResetPlayerDistanceCheckPosition_Postfix(CL_GameManager __instance, float bestTravelDistance)
        {
            if (!EndlessHelpers.IsCurrentEndlessMode() || __instance == null)
            {
                return;
            }

            if (bestTravelDistance > 0f)
            {
                float restored = Mathf.Max(__instance.GetPlayerBestTravelDistance(), bestTravelDistance);
                __instance.SetPlayerBestTravelDistance(restored);
            }
        }

        // Prevents the Mass startup roar from firing again when resuming an active Mass state.
        [HarmonyPatch(typeof(DEN_DeathFloor), nameof(DEN_DeathFloor.LoadDataFromSave))]
        [HarmonyPostfix]
        private static void DeathFloor_LoadDataFromSave_Postfix(DEN_DeathFloor __instance, DEN_DeathFloor.SaveData gooData)
        {
            if (!EndlessHelpers.IsCurrentEndlessMode() || __instance == null || gooData == null)
            {
                return;
            }

            if (gooData.active && DeathFloorHasStartedField != null &&
                CL_GameManager.GetPlayerTravelDistance() > __instance.playerStartHeight)
            {
                DeathFloorHasStartedField.SetValue(__instance, true);
            }
        }
    }
}
