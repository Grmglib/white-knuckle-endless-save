using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace EndlessSave.Patches
{
    internal static class ConsoleVisualsHelper
    {
        private static readonly HashSet<int> SwappedConsoleVisuals = new HashSet<int>();

        public static void ResetRunCaches()
        {
            SwappedConsoleVisuals.Clear();
        }

        public static void ResetCaches()
        {
            SwappedConsoleVisuals.Clear();
        }

        public static void TryApplyCampaignConsoleVisuals(Transform computerRoot)
        {
            if (computerRoot == null)
            {
                return;
            }

            int instanceId = computerRoot.gameObject.GetInstanceID();
            if (!SwappedConsoleVisuals.Add(instanceId))
            {
                return;
            }

            if (computerRoot.name.IndexOf("upgradeconsole", StringComparison.OrdinalIgnoreCase) < 0)
            {
                return;
            }

            Transform campaignConsoleRoot = AssetLookupHelper.GetCampaignConsoleTemplate();
            int changes = 0;

            if (campaignConsoleRoot != null)
            {
                Dictionary<string, MeshRenderer> campaignMeshRenderers = CollectByRelativePath<MeshRenderer>(campaignConsoleRoot);
                Dictionary<string, MeshFilter> campaignMeshFilters = CollectByRelativePath<MeshFilter>(campaignConsoleRoot);
                Dictionary<string, SpriteRenderer> campaignSprites = CollectByRelativePath<SpriteRenderer>(campaignConsoleRoot);

                foreach (KeyValuePair<string, MeshRenderer> kv in CollectByRelativePath<MeshRenderer>(computerRoot))
                {
                    string relPath = kv.Key;
                    MeshRenderer endlessMr = kv.Value;
                    if (endlessMr == null)
                    {
                        continue;
                    }

                    if (campaignMeshRenderers.TryGetValue(relPath, out MeshRenderer campMr) && campMr != null)
                    {
                        if (!MaterialsEqual(endlessMr.sharedMaterials, campMr.sharedMaterials))
                        {
                            endlessMr.sharedMaterials = campMr.sharedMaterials;
                            changes++;
                            Plugin.Log.LogDebug($"Updated console materials on '{(relPath == "" ? computerRoot.name : relPath)}' to Campaign visuals.");
                        }

                        if (campaignMeshFilters.TryGetValue(relPath, out MeshFilter campMf) && campMf != null)
                        {
                            MeshFilter endlessMf = endlessMr.GetComponent<MeshFilter>();
                            if (endlessMf != null && endlessMf.sharedMesh != campMf.sharedMesh && campMf.sharedMesh != null)
                            {
                                endlessMf.sharedMesh = campMf.sharedMesh;
                                changes++;
                                Plugin.Log.LogDebug($"Updated console mesh on '{(relPath == "" ? computerRoot.name : relPath)}' to '{campMf.sharedMesh.name}'.");
                            }
                        }
                    }
                    else if (LooksLikeNoSaveOverlay(endlessMr.name, endlessMr.sharedMaterials))
                    {
                        endlessMr.enabled = false;
                        changes++;
                        Plugin.Log.LogDebug($"Hid no-save MeshRenderer overlay '{relPath}'.");
                    }
                }

                foreach (KeyValuePair<string, SpriteRenderer> kv in CollectByRelativePath<SpriteRenderer>(computerRoot))
                {
                    string relPath = kv.Key;
                    SpriteRenderer endlessSr = kv.Value;
                    if (endlessSr == null)
                    {
                        continue;
                    }

                    if (campaignSprites.TryGetValue(relPath, out SpriteRenderer campSr) && campSr != null)
                    {
                        if (endlessSr.sprite != campSr.sprite || endlessSr.color != campSr.color)
                        {
                            endlessSr.sprite = campSr.sprite;
                            endlessSr.color = campSr.color;
                            changes++;
                            Plugin.Log.LogDebug($"Updated SpriteRenderer '{relPath}' to Campaign sprite.");
                        }
                    }
                    else if (LooksLikeNoSaveOverlay(endlessSr.name, null, endlessSr.sprite))
                    {
                        endlessSr.enabled = false;
                        changes++;
                        Plugin.Log.LogDebug($"Hid no-save SpriteRenderer overlay '{relPath}'.");
                    }
                }
            }

            if (changes == 0)
            {
                StringBuilder diag = new StringBuilder();
                diag.Append($"Console visual diag [{computerRoot.name}]:");
                foreach (MeshRenderer mr in computerRoot.GetComponentsInChildren<MeshRenderer>(true))
                {
                    string matNames = mr.sharedMaterials != null
                        ? string.Join(",", Array.ConvertAll(mr.sharedMaterials, m => m != null ? m.name : "null"))
                        : "none";
                    MeshFilter mf = mr.GetComponent<MeshFilter>();
                    diag.Append($" MR('{GetRelativePath(computerRoot, mr.transform)}', mesh='{(mf != null && mf.sharedMesh != null ? mf.sharedMesh.name : "none")}', mats=[{matNames}])");
                }
                foreach (SpriteRenderer sr in computerRoot.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    diag.Append($" SR('{GetRelativePath(computerRoot, sr.transform)}', sprite='{(sr.sprite != null ? sr.sprite.name : "none")}')");
                }
                Plugin.Log.LogDebug(diag.ToString());
            }
        }

        private static Dictionary<string, T> CollectByRelativePath<T>(Transform root) where T : Component
        {
            Dictionary<string, T> result = new Dictionary<string, T>();
            foreach (T component in root.GetComponentsInChildren<T>(true))
            {
                if (component == null)
                {
                    continue;
                }

                string relPath = GetRelativePath(root, component.transform);
                if (!result.ContainsKey(relPath))
                {
                    result[relPath] = component;
                }
            }
            return result;
        }

        private static string GetRelativePath(Transform root, Transform target)
        {
            if (target == root)
            {
                return "";
            }

            List<string> parts = new List<string>();
            Transform cur = target;
            while (cur != null && cur != root)
            {
                parts.Add(cur.name);
                cur = cur.parent;
            }
            parts.Reverse();
            return string.Join("/", parts);
        }

        private static bool MaterialsEqual(Material[] a, Material[] b)
        {
            if (a == b) return true;
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i]) return false;
            }
            return true;
        }

        private static bool LooksLikeNoSaveOverlay(string objName, Material[] mats, Sprite sprite = null)
        {
            string combined = (objName ?? "").ToLowerInvariant();
            if (sprite != null)
            {
                combined += " " + sprite.name.ToLowerInvariant();
            }
            if (mats != null)
            {
                foreach (Material m in mats)
                {
                    if (m != null)
                    {
                        combined += " " + m.name.ToLowerInvariant();
                    }
                }
            }

            return combined.Contains("nosave") ||
                   combined.Contains("no_save") ||
                   combined.Contains("cross") ||
                   combined.Contains("redx") ||
                   combined.Contains("cancel") ||
                   combined.Contains("disabled") ||
                   combined.Contains("blocked");
        }
    }
}
