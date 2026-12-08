using System.Collections.Generic;
using System.Reflection;
using System.Text;
using HarmonyLib;
using UnityEngine;

namespace EndlessSave.Patches
{
    [HarmonyPatch]
    public static class DiskBackupPatches
    {
        private static readonly FieldInfo FloppyHasBeenPressedField =
            AccessTools.Field(typeof(OS_FloppyReader), "hasBeenPressed");

        private static readonly HashSet<string> LoggedTerminalLayouts = new HashSet<string>();
        private static readonly List<OS_DiskData> RuntimeDesktopAssets = new List<OS_DiskData>();

        private static readonly string[] BlockerNameHints =
        {
            "block", "cover", "lock", "seal", "tape", "plate", "cap",
            "shutter", "barrier", "nosave", "no_save", "disabled", "closed"
        };

        public static void ResetRunCaches()
        {
            LoggedTerminalLayouts.Clear();
            ConsoleVisualsHelper.ResetRunCaches();
            DestroyRuntimeDesktopAssets();
        }

        public static void ResetAllCaches()
        {
            ResetRunCaches();
        }

        private static void DestroyRuntimeDesktopAssets()
        {
            foreach (OS_DiskData disk in RuntimeDesktopAssets)
            {
                if (disk != null)
                {
                    UnityEngine.Object.Destroy(disk);
                }
            }
            RuntimeDesktopAssets.Clear();
        }

        [HarmonyPatch(typeof(OS_Computer_Interface), "Start")]
        [HarmonyPrefix]
        private static void ComputerInterface_Start_Prefix(OS_Computer_Interface __instance)
        {
            if (!EndlessSaveConfig.EnableDiskSavesInEndless.Value || !EndlessHelpers.CanUseEndlessSave())
            {
                return;
            }

            if (!IsEligibleEndlessSaveTerminal(__instance))
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(__instance.computerID))
            {
                __instance.computerID = EndlessHelpers.GetDeterministicComputerId(__instance);
                Plugin.Log.LogInfo($"Assigned deterministic computerID '{__instance.computerID}' to Endless terminal.");
            }

            if (string.IsNullOrWhiteSpace(__instance.facilityID) ||
                CL_AssetManager.GetFacilityAsset(__instance.facilityID) == null)
            {
                Facility fallback = AssetLookupHelper.FindFallbackFacility();
                if (fallback != null)
                {
                    __instance.facilityID = fallback.id;
                }
            }
        }

        [HarmonyPatch(typeof(OS_Computer_Interface), "Start")]
        [HarmonyPostfix]
        private static void ComputerInterface_Start_Postfix(OS_Computer_Interface __instance)
        {
            if (!EndlessSaveConfig.EnableDiskSavesInEndless.Value || !EndlessHelpers.CanUseEndlessSave())
            {
                return;
            }

            if (!IsEligibleEndlessSaveTerminal(__instance))
            {
                return;
            }

            EnsureFloppyReaderUnlocked(__instance);
        }

        private static bool IsEligibleEndlessSaveTerminal(OS_Computer_Interface comp)
        {
            if (comp == null)
            {
                return false;
            }

            if (EndlessHelpers.IsUpgradeConsole(comp))
            {
                return true;
            }

            M_Level parentLevel = comp.GetComponentInParent<M_Level>();
            return parentLevel != null && parentLevel.safeArea;
        }

        public static void EnsureLevelTerminalsUnlocked(M_Level level)
        {
            if (level == null || !EndlessSaveConfig.EnableDiskSavesInEndless.Value || !EndlessHelpers.CanUseEndlessSave())
            {
                return;
            }

            OS_Computer_Interface[] computers = level.GetComponentsInChildren<OS_Computer_Interface>(true);
            foreach (OS_Computer_Interface comp in computers)
            {
                if (comp != null && IsEligibleEndlessSaveTerminal(comp))
                {
                    EnsureFloppyReaderUnlocked(comp);
                }
            }
        }

        private static void EnsureFloppyReaderUnlocked(OS_Computer_Interface comp)
        {
            if (comp == null)
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(comp.computerID))
            {
                comp.computerID = EndlessHelpers.GetDeterministicComputerId(comp);
            }

            M_Level parentLevel = comp.GetComponentInParent<M_Level>();
            Transform computerRoot = EndlessHelpers.FindUpgradeConsoleRoot(comp)
                ?? (comp.transform.parent != null ? comp.transform.parent : comp.transform);
            Transform levelRoot = parentLevel != null ? parentLevel.transform : computerRoot;

            string layoutKey = (parentLevel != null ? parentLevel.levelName : comp.name) + ":" + comp.computerID;
            if (LoggedTerminalLayouts.Add(layoutKey))
            {
                LogTerminalDiagnostics(comp, computerRoot, levelRoot);
            }

            ConsoleVisualsHelper.TryApplyCampaignConsoleVisuals(computerRoot);

            OS_FloppyReader matchedReader = FindNearestFloppyReader(comp, computerRoot, levelRoot);
            if (matchedReader != null)
            {
                ActivateFloppyReaderHierarchy(matchedReader, comp, levelRoot);
                DisableBlockersNearReader(matchedReader, computerRoot, levelRoot);
            }
            else
            {
                OS_FloppyReader cloned = TryCloneCampaignFloppyReader(comp);
                if (cloned != null)
                {
                    DisableBlockersNearReader(cloned, computerRoot, levelRoot);
                }
            }
        }

        private static OS_FloppyReader FindNearestFloppyReader(OS_Computer_Interface comp, Transform computerRoot, Transform levelRoot)
        {
            OS_FloppyReader[] readers = levelRoot.GetComponentsInChildren<OS_FloppyReader>(true);
            OS_FloppyReader best = null;
            float bestDist = float.MaxValue;

            foreach (OS_FloppyReader reader in readers)
            {
                if (reader == null)
                {
                    continue;
                }

                if (reader.computerInterface == comp)
                {
                    return reader;
                }

                if (reader.computerInterface == null)
                {
                    float dist = Vector3.Distance(reader.transform.position, comp.transform.position);
                    if (dist < 4f && dist < bestDist)
                    {
                        bestDist = dist;
                        best = reader;
                    }
                }
            }

            if (best == null && computerRoot != levelRoot)
            {
                OS_FloppyReader[] localReaders = computerRoot.GetComponentsInChildren<OS_FloppyReader>(true);
                if (localReaders.Length > 0)
                {
                    best = localReaders[0];
                }
            }

            return best;
        }

        private static void ActivateFloppyReaderHierarchy(OS_FloppyReader reader, OS_Computer_Interface comp, Transform stopAt)
        {
            bool changed = false;

            Transform current = reader.transform;
            while (current != null && current != stopAt)
            {
                if (!current.gameObject.activeSelf)
                {
                    current.gameObject.SetActive(true);
                    changed = true;
                    Plugin.Log.LogInfo($"Reactivated inactive GameObject '{current.name}' along OS_FloppyReader hierarchy.");
                }
                current = current.parent;
            }

            if (!reader.enabled)
            {
                reader.enabled = true;
                changed = true;
            }

            if (!reader.active)
            {
                reader.active = true;
                changed = true;
            }

            if (reader.computerInterface == null)
            {
                reader.computerInterface = comp;
                changed = true;
            }

            Collider[] colliders = reader.GetComponentsInChildren<Collider>(true);
            foreach (Collider col in colliders)
            {
                if (col != null && !col.enabled)
                {
                    col.enabled = true;
                    changed = true;
                }
            }

            if (changed)
            {
                Plugin.Log.LogInfo($"Unlocked OS_FloppyReader '{reader.name}' for terminal '{comp.computerID}'.");
            }
        }

        private static void DisableBlockersNearReader(OS_FloppyReader reader, Transform computerRoot, Transform levelRoot)
        {
            if (reader == null)
            {
                return;
            }

            Vector3 readerPos = reader.transform.position;
            Transform searchRoot = computerRoot != null ? computerRoot : levelRoot;

            ObjectTagger[] taggers = searchRoot.GetComponentsInChildren<ObjectTagger>(true);
            foreach (ObjectTagger tagger in taggers)
            {
                if (tagger == null || tagger.gameObject == reader.gameObject || tagger.transform.IsChildOf(reader.transform))
                {
                    continue;
                }

                if (!tagger.gameObject.activeSelf)
                {
                    continue;
                }

                if (tagger.HasTag("InteractBlocker"))
                {
                    float dist = Vector3.Distance(tagger.transform.position, readerPos);
                    if (dist < 0.8f)
                    {
                        tagger.gameObject.SetActive(false);
                        Plugin.Log.LogInfo($"Disabled InteractBlocker '{tagger.name}' (dist={dist:F2}m) near floppy reader.");
                    }
                }
            }

            Transform[] children = searchRoot.GetComponentsInChildren<Transform>(true);
            foreach (Transform t in children)
            {
                if (t == null || t == searchRoot || t == reader.transform || t.IsChildOf(reader.transform) || reader.transform.IsChildOf(t))
                {
                    continue;
                }

                if (!t.gameObject.activeSelf)
                {
                    continue;
                }

                string lower = t.name.ToLowerInvariant();
                bool looksLikeBlocker = false;
                foreach (string hint in BlockerNameHints)
                {
                    if (lower.Contains(hint))
                    {
                        looksLikeBlocker = true;
                        break;
                    }
                }

                if (!looksLikeBlocker)
                {
                    continue;
                }

                if (t.GetComponent<OS_Computer_Interface>() != null ||
                    t.GetComponent<OS_Manager>() != null ||
                    t.GetComponent<CL_ToggleButton>() != null ||
                    t.GetComponent<OS_FloppyReader>() != null)
                {
                    continue;
                }

                float dist = Vector3.Distance(t.position, readerPos);
                bool mentionsFloppy = lower.Contains("floppy") || lower.Contains("disk") || lower.Contains("save") || lower.Contains("slot") || lower.Contains("drive");
                bool hasCollider = t.GetComponentInChildren<Collider>(true) != null;

                if (mentionsFloppy || (dist < 0.65f && hasCollider))
                {
                    t.gameObject.SetActive(false);
                    Plugin.Log.LogInfo($"Disabled floppy slot blocker '{t.name}' (dist={dist:F2}m).");
                }
            }
        }

        private static OS_FloppyReader TryCloneCampaignFloppyReader(OS_Computer_Interface targetComp)
        {
            if (!AssetLookupHelper.TryGetCampaignFloppyReaderTemplate(
                out OS_FloppyReader template,
                out Vector3 localPos,
                out Quaternion localRot,
                out Vector3 localScale))
            {
                Plugin.Log.LogWarning($"No OS_FloppyReader found on terminal '{targetComp.computerID}' and no Campaign template located.");
                return null;
            }

            GameObject cloneObj = UnityEngine.Object.Instantiate(template.gameObject, targetComp.transform);
            cloneObj.name = "EndlessSave_FloppyReader";
            cloneObj.transform.localPosition = localPos;
            cloneObj.transform.localRotation = localRot;
            cloneObj.transform.localScale = localScale;
            cloneObj.SetActive(true);

            OS_FloppyReader clonedReader = cloneObj.GetComponent<OS_FloppyReader>();
            if (clonedReader != null)
            {
                clonedReader.computerInterface = targetComp;
                clonedReader.active = true;
                clonedReader.enabled = true;
                foreach (Collider col in cloneObj.GetComponentsInChildren<Collider>(true))
                {
                    if (col != null)
                    {
                        col.enabled = true;
                    }
                }
                Plugin.Log.LogInfo($"Cloned Campaign OS_FloppyReader onto terminal '{targetComp.computerID}' at localPos={localPos}.");
            }

            return clonedReader;
        }

        private static void LogTerminalDiagnostics(OS_Computer_Interface comp, Transform computerRoot, Transform levelRoot)
        {
            OS_FloppyReader[] readers = levelRoot.GetComponentsInChildren<OS_FloppyReader>(true);
            StringBuilder sb = new StringBuilder();
            sb.Append($"Terminal diag [{comp.computerID}]: comp='{comp.name}', parent='{computerRoot.name}', readersInLevel={readers.Length}");
            foreach (OS_FloppyReader r in readers)
            {
                ObjectTagger tagger = r.GetComponent<ObjectTagger>();
                Collider col = r.GetComponentInChildren<Collider>(true);
                sb.Append($" | Reader('{r.name}', activeSelf={r.gameObject.activeSelf}, activeInHierarchy={r.gameObject.activeInHierarchy}, active={r.active}, colEnabled={(col != null ? col.enabled.ToString() : "none")}, linked={(r.computerInterface == comp)}, tags={(tagger != null ? string.Join(",", tagger.tags) : "none")})");
            }

            sb.Append(" | Children: [");
            int count = 0;
            foreach (Transform child in computerRoot)
            {
                if (count++ > 0) sb.Append(", ");
                sb.Append($"{child.name}(act={child.gameObject.activeSelf})");
            }
            sb.Append("]");

            Plugin.Log.LogDebug(sb.ToString());
        }

        private static bool IsFloppyReaderBusy(OS_FloppyReader reader)
        {
            if (reader == null || FloppyHasBeenPressedField == null)
            {
                return false;
            }

            return FloppyHasBeenPressedField.GetValue(reader) is bool pressed && pressed;
        }

        [HarmonyPatch(typeof(OS_FloppyReader), nameof(OS_FloppyReader.SetInteractable))]
        [HarmonyPrefix]
        private static void FloppyReader_SetInteractable_Prefix(OS_FloppyReader __instance, ref bool b)
        {
            if (b || __instance == null)
            {
                return;
            }

            if (!EndlessSaveConfig.EnableDiskSavesInEndless.Value || !EndlessHelpers.CanUseEndlessSave())
            {
                return;
            }

            if (!IsEligibleEndlessSaveTerminal(__instance.computerInterface) || IsFloppyReaderBusy(__instance))
            {
                return;
            }

            b = true;
        }

        [HarmonyPatch(typeof(OS_FloppyReader), nameof(OS_FloppyReader.CanInteract))]
        [HarmonyPrefix]
        private static void FloppyReader_CanInteract_Prefix(OS_FloppyReader __instance)
        {
            if (__instance == null || __instance.active)
            {
                return;
            }

            if (!EndlessSaveConfig.EnableDiskSavesInEndless.Value || !EndlessHelpers.CanUseEndlessSave())
            {
                return;
            }

            if (IsEligibleEndlessSaveTerminal(__instance.computerInterface) && !IsFloppyReaderBusy(__instance))
            {
                __instance.active = true;
            }
        }

        [HarmonyPatch(typeof(OS_Filesystem), nameof(OS_Filesystem.Initialize))]
        [HarmonyPrefix]
        private static void Filesystem_Initialize_Prefix(OS_Manager o)
        {
            if (!EndlessSaveConfig.EnableDiskSavesInEndless.Value || !EndlessHelpers.CanUseEndlessSave())
            {
                return;
            }

            if (o == null || o.worldInterface == null || o.worldInterface.desktopData == null)
            {
                return;
            }

            if (!IsEligibleEndlessSaveTerminal(o.worldInterface))
            {
                return;
            }

            List<OS_Filesystem.FileInfo> originalFiles = o.worldInterface.desktopData.GetFiles();
            if (originalFiles == null || AssetLookupHelper.ContainsSaveApp(originalFiles))
            {
                return;
            }

            OS_Filesystem.FileInfo saveAppTemplate = AssetLookupHelper.FindSaveAppTemplate();
            if (saveAppTemplate == null)
            {
                return;
            }

            OS_DiskData runtimeDesktop = ScriptableObject.CreateInstance<OS_DiskData>();
            runtimeDesktop.name = o.worldInterface.desktopData.name + "_EndlessSave";
            runtimeDesktop.diskName = o.worldInterface.desktopData.diskName;
            runtimeDesktop.id = o.worldInterface.desktopData.id;
            runtimeDesktop.type = OS_DiskData.DiskDataType.standard;
            runtimeDesktop.useRandomSelector = false;
            runtimeDesktop.isComputerDesktop = o.worldInterface.desktopData.isComputerDesktop;
            runtimeDesktop.desktopBackground = o.worldInterface.desktopData.desktopBackground;
            runtimeDesktop.files = new List<OS_Filesystem.FileInfo>();

            foreach (OS_Filesystem.FileInfo existing in originalFiles)
            {
                if (existing != null)
                {
                    runtimeDesktop.files.Add(existing.GetCopy());
                }
            }

            OS_Filesystem.FileInfo saveAppCopy = saveAppTemplate.GetCopy();
            saveAppCopy.position = FindNonOverlappingDesktopPosition(runtimeDesktop.files, saveAppCopy.position);
            saveAppCopy.overrideDataAssetPosition = true;
            runtimeDesktop.files.Add(saveAppCopy);

            RuntimeDesktopAssets.Add(runtimeDesktop);
            o.worldInterface.desktopData = runtimeDesktop;
            Plugin.Log.LogInfo($"Injected Biological Backup ('{saveAppCopy.GetName()}') into terminal '{o.worldInterface.computerID}'.");
        }

        [HarmonyPatch(typeof(App_SavePage), "CheckIronKnuckle")]
        [HarmonyPrefix]
        private static bool App_SavePage_CheckIronKnuckle_Prefix()
        {
            if (EndlessSaveConfig.AllowInIronKnuckle.Value &&
                EndlessSaveConfig.EnableDiskSavesInEndless.Value &&
                EndlessHelpers.IsCurrentEndlessMode())
            {
                return false;
            }

            return true;
        }

        [HarmonyPatch(typeof(App_SavePage), nameof(App_SavePage.GetFacility))]
        [HarmonyPostfix]
        private static void App_SavePage_GetFacility_Postfix(ref Facility __result)
        {
            if (__result != null || !EndlessHelpers.IsCurrentEndlessMode())
            {
                return;
            }

            __result = AssetLookupHelper.FindFallbackFacility();
        }

        [HarmonyPatch(typeof(App_SavePage), nameof(App_SavePage.AddSave))]
        [HarmonyPostfix]
        private static void App_SavePage_AddSave_Postfix()
        {
            if (EndlessSaveConfig.EnableDiskSavesInEndless.Value && EndlessHelpers.CanUseEndlessSave())
            {
                LeaderboardPatches.MarkRunUsedModdedSave();
                SafeZonePatches.RefreshCurrentRoomSafeState();
                Plugin.Log.LogInfo($"Registered disk save. Total disk lives: {CL_SaveManager.GetNumberOfDiskLives()}.");
            }
        }

        [HarmonyPatch(typeof(App_SavePage), nameof(App_SavePage.MigrateFromSaveState))]
        [HarmonyPostfix]
        private static void App_SavePage_Migrate_Postfix()
        {
            if (EndlessSaveConfig.EnableDiskSavesInEndless.Value && EndlessHelpers.CanUseEndlessSave())
            {
                LeaderboardPatches.MarkRunUsedModdedSave();
                SafeZonePatches.RefreshCurrentRoomSafeState();
            }
        }

        [HarmonyPatch(typeof(App_SavePage), nameof(App_SavePage.RecycleSaveState))]
        [HarmonyPostfix]
        private static void App_SavePage_Recycle_Postfix()
        {
            if (EndlessSaveConfig.EnableDiskSavesInEndless.Value && EndlessHelpers.CanUseEndlessSave())
            {
                SafeZonePatches.RefreshCurrentRoomSafeState();
            }
        }

        [HarmonyPatch(typeof(CL_SaveManager), nameof(CL_SaveManager.LoadSave))]
        [HarmonyPrefix]
        private static void SaveManager_LoadSave_Prefix(CL_SaveManager.SaveState save, CL_SaveManager.SessionSave sessionSave)
        {
            if (save == null || !EndlessHelpers.IsCurrentEndlessMode())
            {
                return;
            }

            if (save.type == CL_SaveManager.SaveState.SaveType.disk)
            {
                SafeZonePatches.ResetState();
                SafeZonePatches.JustLoadedSession = true;
                LeaderboardPatches.MarkRunUsedModdedSave();
                Plugin.Log.LogInfo(
                    $"Loading disk save '{save.id}' " +
                    $"(livesBeforeUse={save.amount}, source={(sessionSave != null ? "SessionLoad" : "DeathRevive")})."
                );
            }
        }

        private static Vector2 FindNonOverlappingDesktopPosition(List<OS_Filesystem.FileInfo> existingFiles, Vector2 preferred)
        {
            Vector2 pos = preferred;
            if (pos == Vector2.zero)
            {
                pos = new Vector2(-120f, -60f);
            }

            for (int attempt = 0; attempt < 12; attempt++)
            {
                bool overlaps = false;
                foreach (OS_Filesystem.FileInfo file in existingFiles)
                {
                    if (file == null)
                    {
                        continue;
                    }

                    Vector2 otherPos = (!file.overrideDataAssetPosition && file.fileDataAsset != null && file.fileDataAsset.fileInfo != null)
                        ? file.fileDataAsset.fileInfo.position
                        : file.position;

                    if (Vector2.Distance(pos, otherPos) < 35f)
                    {
                        overlaps = true;
                        break;
                    }
                }

                if (!overlaps)
                {
                    return pos;
                }

                pos.y -= 50f;
                if (pos.y < -180f)
                {
                    pos.y = -30f;
                    pos.x += 70f;
                }
            }

            return pos;
        }
    }
}
