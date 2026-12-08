using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace EndlessSave.Patches
{
    internal static class AssetLookupHelper
    {
        private static readonly FieldInfo AssetDatabasesField =
            AccessTools.Field(typeof(CL_AssetManager), "databases");

        private static OS_Filesystem.FileInfo _cachedSaveAppTemplate;
        private static bool _hasLoggedTemplateMiss;

        private static OS_FloppyReader _cachedCampaignFloppyReader;
        private static Vector3 _cachedReaderLocalPos;
        private static Quaternion _cachedReaderLocalRot = Quaternion.identity;
        private static Vector3 _cachedReaderLocalScale = Vector3.one;
        private static bool _searchedCampaignFloppyReader;
        private static bool _hadCampaignFloppyReader;

        private static Transform _cachedCampaignConsoleRoot;
        private static bool _searchedCampaignConsoleRoot;
        private static bool _hadCampaignConsoleRoot;

        public static void ResetCaches()
        {
            _cachedSaveAppTemplate = null;
            _hasLoggedTemplateMiss = false;

            _cachedCampaignFloppyReader = null;
            _cachedReaderLocalPos = Vector3.zero;
            _cachedReaderLocalRot = Quaternion.identity;
            _cachedReaderLocalScale = Vector3.one;
            _searchedCampaignFloppyReader = false;
            _hadCampaignFloppyReader = false;

            _cachedCampaignConsoleRoot = null;
            _searchedCampaignConsoleRoot = false;
            _hadCampaignConsoleRoot = false;
        }

        public static List<CL_AssetManager.WKDatabaseHolder> GetAssetDatabases()
        {
            return AssetDatabasesField?.GetValue(null) as List<CL_AssetManager.WKDatabaseHolder>;
        }

        public static bool TryGetCampaignFloppyReaderTemplate(
            out OS_FloppyReader reader,
            out Vector3 localPos,
            out Quaternion localRot,
            out Vector3 localScale)
        {
            if (!_searchedCampaignFloppyReader || (_hadCampaignFloppyReader && _cachedCampaignFloppyReader == null))
            {
                _searchedCampaignFloppyReader = true;
                LocateCampaignFloppyReaderTemplate();
            }

            reader = _cachedCampaignFloppyReader;
            localPos = _cachedReaderLocalPos;
            localRot = _cachedReaderLocalRot;
            localScale = _cachedReaderLocalScale;
            return reader != null;
        }

        public static Transform GetCampaignConsoleTemplate()
        {
            if (!_searchedCampaignConsoleRoot || (_hadCampaignConsoleRoot && _cachedCampaignConsoleRoot == null))
            {
                _searchedCampaignConsoleRoot = true;
                LocateCampaignConsoleTemplate();
            }

            return _cachedCampaignConsoleRoot;
        }

        public static bool ContainsSaveApp(List<OS_Filesystem.FileInfo> files)
        {
            foreach (OS_Filesystem.FileInfo file in files)
            {
                if (IsSaveApp(file))
                {
                    return true;
                }
            }
            return false;
        }

        public static bool IsSaveApp(OS_Filesystem.FileInfo file)
        {
            if (file == null)
            {
                return false;
            }

            OS_Window win = ResolveWindowAsset(file);
            return win != null && win.GetComponentInChildren<App_SavePage>(true) != null;
        }

        private static OS_Window ResolveWindowAsset(OS_Filesystem.FileInfo file)
        {
            if (file == null)
            {
                return null;
            }

            if (file.windowAsset != null)
            {
                return file.windowAsset;
            }

            if (file.fileDataAsset != null && file.fileDataAsset.fileInfo != null)
            {
                return file.fileDataAsset.fileInfo.windowAsset;
            }

            return null;
        }

        public static OS_Filesystem.FileInfo FindSaveAppTemplate()
        {
            if (_cachedSaveAppTemplate != null && ResolveWindowAsset(_cachedSaveAppTemplate) != null)
            {
                return _cachedSaveAppTemplate;
            }

            _cachedSaveAppTemplate = null;

            OS_FileDataAsset[] fileAssets = Resources.FindObjectsOfTypeAll<OS_FileDataAsset>();
            if (fileAssets != null)
            {
                foreach (OS_FileDataAsset asset in fileAssets)
                {
                    if (asset != null && IsSaveApp(asset.fileInfo))
                    {
                        _cachedSaveAppTemplate = new OS_Filesystem.FileInfo
                        {
                            fileDataAsset = asset,
                            name = asset.fileInfo.name,
                            type = asset.fileInfo.type,
                            data = asset.fileInfo.data,
                            useCustomFiletype = asset.fileInfo.useCustomFiletype,
                            icon = asset.fileInfo.icon,
                            openIcon = asset.fileInfo.openIcon,
                            windowAsset = asset.fileInfo.windowAsset,
                            position = asset.fileInfo.position,
                            canMove = true
                        };
                        Plugin.Log.LogInfo($"Found App_SavePage via OS_FileDataAsset '{asset.name}'.");
                        return _cachedSaveAppTemplate;
                    }
                }
            }

            OS_DiskData[] loadedDisks = Resources.FindObjectsOfTypeAll<OS_DiskData>();
            if (loadedDisks != null)
            {
                foreach (OS_DiskData disk in loadedDisks)
                {
                    OS_Filesystem.FileInfo found = FindSaveAppInDiskData(disk);
                    if (found != null)
                    {
                        _cachedSaveAppTemplate = found;
                        Plugin.Log.LogInfo($"Found App_SavePage via OS_DiskData '{disk.name}'.");
                        return _cachedSaveAppTemplate;
                    }
                }
            }

            List<CL_AssetManager.WKDatabaseHolder> databases = GetAssetDatabases();
            if (databases != null)
            {
                foreach (CL_AssetManager.WKDatabaseHolder holder in databases)
                {
                    if (holder?.database == null)
                    {
                        continue;
                    }

                    if (holder.database.diskData != null)
                    {
                        foreach (OS_DiskData disk in holder.database.diskData)
                        {
                            OS_Filesystem.FileInfo found = FindSaveAppInDiskData(disk);
                            if (found != null)
                            {
                                _cachedSaveAppTemplate = found;
                                Plugin.Log.LogInfo($"Found App_SavePage via AssetDatabase.diskData '{disk.name}'.");
                                return _cachedSaveAppTemplate;
                            }
                        }
                    }

                    if (holder.database.levelAssets != null)
                    {
                        foreach (M_Level.LevelAssetHolder levelHolder in holder.database.levelAssets)
                        {
                            if (levelHolder == null || levelHolder.level == null)
                            {
                                continue;
                            }

                            OS_Computer_Interface[] computers = levelHolder.level.GetComponentsInChildren<OS_Computer_Interface>(true);
                            foreach (OS_Computer_Interface comp in computers)
                            {
                                if (comp == null || comp.desktopData == null)
                                {
                                    continue;
                                }

                                OS_Filesystem.FileInfo found = FindSaveAppInDiskData(comp.desktopData);
                                if (found != null)
                                {
                                    _cachedSaveAppTemplate = found;
                                    Plugin.Log.LogInfo($"Found App_SavePage via level prefab '{levelHolder.id}'.");
                                    return _cachedSaveAppTemplate;
                                }
                            }
                        }
                    }
                }
            }

            App_SavePage[] savePages = Resources.FindObjectsOfTypeAll<App_SavePage>();
            if (savePages != null)
            {
                foreach (App_SavePage page in savePages)
                {
                    if (page == null)
                    {
                        continue;
                    }

                    OS_Window win = page.GetComponent<OS_Window>() ?? page.GetComponentInParent<OS_Window>();
                    if (win != null)
                    {
                        _cachedSaveAppTemplate = new OS_Filesystem.FileInfo
                        {
                            name = "Biological Backup",
                            type = OS_Filesystem.FileInfo.fileType.program,
                            useCustomFiletype = true,
                            windowAsset = win,
                            position = new Vector2(-120f, -60f),
                            canMove = true
                        };
                        Plugin.Log.LogInfo($"Found App_SavePage via Resources '{win.name}'.");
                        return _cachedSaveAppTemplate;
                    }
                }
            }

            if (!_hasLoggedTemplateMiss)
            {
                _hasLoggedTemplateMiss = true;
                Plugin.Log.LogWarning("Could not locate App_SavePage template in loaded assets.");
            }

            return null;
        }

        public static OS_Filesystem.FileInfo FindSaveAppInDiskData(OS_DiskData disk)
        {
            if (disk == null)
            {
                return null;
            }

            if (disk.files != null)
            {
                foreach (OS_Filesystem.FileInfo file in disk.files)
                {
                    if (IsSaveApp(file))
                    {
                        return file;
                    }
                }
            }

            if (disk.diskDataSelectors != null)
            {
                foreach (OS_DiskData.DiskDataSelector selector in disk.diskDataSelectors)
                {
                    if (selector?.files == null)
                    {
                        continue;
                    }

                    foreach (OS_Filesystem.FileInfo file in selector.files)
                    {
                        if (IsSaveApp(file))
                        {
                            return file;
                        }
                    }
                }
            }

            return null;
        }

        public static Facility FindFallbackFacility()
        {
            Facility global = CL_AssetManager.GetFacilityAsset("GLOBAL");
            if (global != null)
            {
                return global;
            }

            List<CL_AssetManager.WKDatabaseHolder> databases = GetAssetDatabases();
            if (databases != null)
            {
                foreach (CL_AssetManager.WKDatabaseHolder holder in databases)
                {
                    if (holder?.database?.facilityAssets == null)
                    {
                        continue;
                    }

                    foreach (Facility facility in holder.database.facilityAssets)
                    {
                        if (facility != null)
                        {
                            return facility;
                        }
                    }
                }
            }

            return null;
        }

        private static void LocateCampaignFloppyReaderTemplate()
        {
            List<CL_AssetManager.WKDatabaseHolder> databases = GetAssetDatabases();
            if (databases == null)
            {
                return;
            }

            foreach (CL_AssetManager.WKDatabaseHolder holder in databases)
            {
                if (holder?.database?.levelAssets == null)
                {
                    continue;
                }

                foreach (M_Level.LevelAssetHolder levelHolder in holder.database.levelAssets)
                {
                    if (levelHolder == null || levelHolder.level == null)
                    {
                        continue;
                    }

                    OS_FloppyReader[] readers = levelHolder.level.GetComponentsInChildren<OS_FloppyReader>(true);
                    foreach (OS_FloppyReader reader in readers)
                    {
                        if (reader == null || reader.computerInterface == null)
                        {
                            continue;
                        }

                        if (!reader.gameObject.activeSelf || !reader.active)
                        {
                            continue;
                        }

                        Transform compTr = reader.computerInterface.transform;
                        _cachedCampaignFloppyReader = reader;
                        _cachedReaderLocalPos = compTr.InverseTransformPoint(reader.transform.position);
                        _cachedReaderLocalRot = Quaternion.Inverse(compTr.rotation) * reader.transform.rotation;
                        _cachedReaderLocalScale = ComputeRelativeScale(reader.transform.lossyScale, compTr.lossyScale);
                        _hadCampaignFloppyReader = true;

                        Plugin.Log.LogInfo($"Found Campaign OS_FloppyReader template in level '{levelHolder.id}' (reader='{reader.name}').");
                        return;
                    }
                }
            }
        }

        private static void LocateCampaignConsoleTemplate()
        {
            List<CL_AssetManager.WKDatabaseHolder> databases = GetAssetDatabases();
            if (databases == null)
            {
                return;
            }

            foreach (CL_AssetManager.WKDatabaseHolder holder in databases)
            {
                if (holder?.database?.levelAssets == null)
                {
                    continue;
                }

                foreach (M_Level.LevelAssetHolder levelHolder in holder.database.levelAssets)
                {
                    if (levelHolder == null || levelHolder.level == null)
                    {
                        continue;
                    }

                    OS_Computer_Interface[] computers = levelHolder.level.GetComponentsInChildren<OS_Computer_Interface>(true);
                    foreach (OS_Computer_Interface comp in computers)
                    {
                        if (comp == null || comp.desktopData == null)
                        {
                            continue;
                        }

                        Transform consoleRoot = EndlessHelpers.FindUpgradeConsoleRoot(comp);
                        if (consoleRoot == null)
                        {
                            continue;
                        }

                        string rootName = consoleRoot.name;
                        if (rootName.IndexOf("endless", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            rootName.IndexOf("perkonly", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            continue;
                        }

                        if (FindSaveAppInDiskData(comp.desktopData) == null)
                        {
                            continue;
                        }

                        _cachedCampaignConsoleRoot = consoleRoot;
                        _hadCampaignConsoleRoot = true;
                        Plugin.Log.LogInfo($"Found Campaign console template '{rootName}' in level '{levelHolder.id}'.");
                        return;
                    }
                }
            }

            Plugin.Log.LogWarning("Could not locate Campaign Prop_UpgradeConsole_Main template.");
        }

        private static Vector3 ComputeRelativeScale(Vector3 childLossy, Vector3 parentLossy)
        {
            float sx = Mathf.Abs(parentLossy.x) > 0.0001f ? childLossy.x / parentLossy.x : childLossy.x;
            float sy = Mathf.Abs(parentLossy.y) > 0.0001f ? childLossy.y / parentLossy.y : childLossy.y;
            float sz = Mathf.Abs(parentLossy.z) > 0.0001f ? childLossy.z / parentLossy.z : childLossy.z;
            return new Vector3(sx, sy, sz);
        }
    }
}
