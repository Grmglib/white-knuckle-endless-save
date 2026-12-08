using System;
using System.Text.RegularExpressions;
using UnityEngine;

namespace EndlessSave
{
    public static class EndlessHelpers
    {
        private static readonly Regex DistanceSuffixRegex =
            new Regex(@"\s*\(\d+m\)$", RegexOptions.Compiled);

        public static bool IsEndlessMode(M_Gamemode mode)
        {
            if (mode == null)
            {
                return false;
            }

            if (mode.isEndless || mode.HasTag("endless"))
            {
                return true;
            }

            return !string.IsNullOrEmpty(mode.gamemodeName) &&
                   mode.gamemodeName.IndexOf("endless", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static bool IsCurrentEndlessMode()
        {
            if (CL_GameManager.gMan == null)
            {
                return false;
            }

            return IsEndlessMode(CL_GameManager.GetBaseGamemode()) ||
                   IsEndlessMode(CL_GameManager.GetCurrentGamemode());
        }

        public static bool CanUseEndlessSave()
        {
            if (!IsCurrentEndlessMode())
            {
                return false;
            }

            if (CL_GameManager.gMan == null || CL_GameManager.runHasEnded ||
                (ENT_Player.playerObject != null && ENT_Player.playerObject.dead))
            {
                return false;
            }

            M_Gamemode baseMode = CL_GameManager.GetBaseGamemode();
            M_Gamemode currentMode = CL_GameManager.GetCurrentGamemode();

            if ((baseMode != null && baseMode.IsCompetitive()) ||
                (currentMode != null && currentMode.IsCompetitive()))
            {
                return false;
            }

            if (!EndlessSaveConfig.AllowInIronKnuckle.Value && CL_GameManager.IsIronKnuckle())
            {
                return false;
            }

            return true;
        }

        public static bool IsBreakRoomOrSafeArea(M_Level level)
        {
            if (level == null)
            {
                return false;
            }

            if (level.safeArea)
            {
                return true;
            }

            if (!string.IsNullOrEmpty(level.levelName) &&
                level.levelName.IndexOf("intro", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return false;
            }

            OS_Computer_Interface[] computers = level.GetComponentsInChildren<OS_Computer_Interface>(true);
            foreach (OS_Computer_Interface comp in computers)
            {
                if (comp != null && IsUpgradeConsole(comp))
                {
                    return true;
                }
            }

            return false;
        }

        public static bool IsUpgradeConsole(OS_Computer_Interface comp)
        {
            return FindUpgradeConsoleRoot(comp) != null;
        }

        public static Transform FindUpgradeConsoleRoot(OS_Computer_Interface comp)
        {
            if (comp == null)
            {
                return null;
            }

            Transform cur = comp.transform;
            for (int depth = 0; depth < 3 && cur != null; depth++)
            {
                if (cur.name.IndexOf("upgradeconsole", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return cur;
                }
                cur = cur.parent;
            }

            return null;
        }

        public static M_Level GetCurrentLevelSafe()
        {
            if (!WorldLoader.initialized || WorldLoader.instance == null)
            {
                return null;
            }

            WorldLoader.LevelInfo info = null;
            if (ENT_Player.playerObject != null)
            {
                info = WorldLoader.GetCurrentLevelFromBounds();
            }

            if (info == null)
            {
                info = WorldLoader.instance.GetCurrentLevel();
            }

            return info != null ? info.GetLevel() : null;
        }

        public static string GetDeterministicComputerId(OS_Computer_Interface computer)
        {
            if (computer == null)
            {
                return "ENDLESS";
            }

            if (!string.IsNullOrWhiteSpace(computer.computerID))
            {
                return computer.computerID;
            }

            M_Level parentLevel = computer.GetComponentInParent<M_Level>();
            if (parentLevel != null)
            {
                if (!string.IsNullOrWhiteSpace(parentLevel.saveName))
                {
                    return parentLevel.saveName.Trim().ToUpperInvariant();
                }

                string regionPart = parentLevel.region != null && !string.IsNullOrWhiteSpace(parentLevel.region.regionName)
                    ? parentLevel.region.regionName.Trim().ToUpperInvariant()
                    : null;

                string levelPart = !string.IsNullOrWhiteSpace(parentLevel.levelName)
                    ? parentLevel.levelName.Trim()
                    : null;

                if (regionPart != null && levelPart != null)
                {
                    return $"{regionPart}:{levelPart}";
                }

                if (regionPart != null)
                {
                    return regionPart;
                }

                if (levelPart != null)
                {
                    return levelPart;
                }
            }

            return "ENDLESS-TERMINAL";
        }

        public static bool HasDiskSaveAtLevel(M_Level level)
        {
            if (level == null)
            {
                return false;
            }

            OS_Computer_Interface[] computers = level.GetComponentsInChildren<OS_Computer_Interface>(true);
            if (computers == null || computers.Length == 0)
            {
                return false;
            }

            foreach (OS_Computer_Interface comp in computers)
            {
                if (comp == null)
                {
                    continue;
                }

                string compId = GetDeterministicComputerId(comp);
                CL_SaveManager.SaveState state = CL_SaveManager.GetSaveStateByID(compId, CL_SaveManager.SaveState.SaveType.disk);
                if (state != null && state.type == CL_SaveManager.SaveState.SaveType.disk && state.amount > 0)
                {
                    return true;
                }
            }

            return false;
        }

        public static bool ShouldCurrentLocationBeSafe()
        {
            return ShouldLocationBeSafe(GetCurrentLevelSafe());
        }

        public static bool ShouldLocationBeSafe(M_Level level)
        {
            if (!CanUseEndlessSave())
            {
                return false;
            }

            if (EndlessSaveConfig.AllowSaveAnywhere.Value)
            {
                return true;
            }

            if (!IsBreakRoomOrSafeArea(level))
            {
                return false;
            }

            if (EndlessSaveConfig.RequireDiskToSecureZone.Value)
            {
                return EndlessSaveConfig.EnableDiskSavesInEndless.Value && HasDiskSaveAtLevel(level);
            }

            return EndlessSaveConfig.AutoSecureBreakRooms.Value;
        }

        public static string BuildEndlessSaveAreaName(M_Level level, string existingSaveName, float travelDistance)
        {
            string baseName = existingSaveName;

            if (string.IsNullOrWhiteSpace(baseName) || baseName == "Unknown" || baseName == "Null")
            {
                if (level != null)
                {
                    if (!string.IsNullOrWhiteSpace(level.saveName))
                    {
                        baseName = level.saveName;
                    }
                    else if (level.region != null && !string.IsNullOrWhiteSpace(level.region.regionName))
                    {
                        baseName = level.region.regionName;
                    }
                    else if (level.subRegion != null && !string.IsNullOrWhiteSpace(level.subRegion.subregionName))
                    {
                        baseName = level.subRegion.subregionName;
                    }
                    else if (!string.IsNullOrWhiteSpace(level.levelName))
                    {
                        baseName = level.levelName;
                    }
                }
            }

            if (string.IsNullOrWhiteSpace(baseName))
            {
                baseName = "Endless";
            }

            baseName = DistanceSuffixRegex.Replace(baseName.Trim(), "");
            if (string.IsNullOrWhiteSpace(baseName))
            {
                baseName = "Endless";
            }

            int meters = Mathf.RoundToInt(Mathf.Max(0f, travelDistance));
            return $"{baseName} ({meters}m)";
        }

        public static string GetCurrentSessionFileKey()
        {
            string suffix = CL_GameManager.IsHardmode() ? "-hardmode" : "";
            string modeName = CL_GameManager.GetGamemodeName(includeOptions: false, mainMode: true) ?? "";
            return modeName.ToLowerInvariant() + suffix;
        }
    }
}
