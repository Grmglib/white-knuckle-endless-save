using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace EndlessSave.Patches
{
    [HarmonyPatch]
    public static class WorldLoaderPatches
    {
        // Vanilla saveLoad calls GetGenerationList without a start/last region in a 1000-iteration loop,
        // which fails on multi-region Endless loops and boots back to the main menu.
        // Rebuild the saved level queue directly and switch to GenerationType.replace instead.
        [HarmonyPatch(typeof(WorldLoader), nameof(WorldLoader.RestartGenerationFromLevelList))]
        [HarmonyPrefix]
        private static void RestartGenerationFromLevelList_Prefix(WorldLoader __instance, WorldLoader.GenerationParameters generationParameters)
        {
            if (__instance == null || generationParameters == null || !EndlessHelpers.IsCurrentEndlessMode())
            {
                return;
            }

            bool isSaveLoad = generationParameters.generationType == WorldLoader.GenerationParameters.GenerationType.saveLoad ||
                              generationParameters.generationType == WorldLoader.GenerationParameters.GenerationType.generateUntilFound;

            if (!isSaveLoad)
            {
                return;
            }

            M_Gamemode gamemode = CL_GameManager.gamemode ?? CL_GameManager.GetBaseGamemode();
            if (gamemode == null)
            {
                return;
            }

            List<M_Level.LevelAssetHolder> rebuiltLevels = new List<M_Level.LevelAssetHolder>();
            M_Region lastRegion = generationParameters.startRegion ?? generationParameters.lastRegion;

            if (generationParameters.saveLevels != null && generationParameters.saveLevels.Count > 0)
            {
                foreach (WorldLoader.BranchInfo.LevelId savedId in generationParameters.saveLevels)
                {
                    if (savedId == null || string.IsNullOrEmpty(savedId.level))
                    {
                        continue;
                    }

                    M_Level.LevelAssetHolder sourceHolder = CL_AssetManager.GetLevelAsset(savedId.level);
                    if (sourceHolder == null)
                    {
                        Plugin.Log.LogWarning($"Level '{savedId.level}' not found in AssetManager; skipping.");
                        continue;
                    }

                    M_Region reg = !string.IsNullOrEmpty(savedId.region)
                        ? CL_AssetManager.GetRegionAsset(savedId.region)
                        : lastRegion;

                    M_Subregion sub = !string.IsNullOrEmpty(savedId.subRegion)
                        ? CL_AssetManager.GetSubregionAsset(savedId.subRegion)
                        : null;

                    if (reg != null)
                    {
                        lastRegion = reg;
                    }

                    rebuiltLevels.Add(CloneHolder(sourceHolder, reg, sub));
                }
            }
            else if (generationParameters.preloadLevels != null && generationParameters.preloadLevels.Count > 0)
            {
                M_Subregion fallbackSub = null;
                if (generationParameters.levelData != null && generationParameters.levelData.Count > 0 &&
                    !string.IsNullOrEmpty(generationParameters.levelData[0].subregionName))
                {
                    fallbackSub = CL_AssetManager.GetSubregionAsset(generationParameters.levelData[0].subregionName);
                }

                foreach (M_Level.LevelAssetHolder holder in generationParameters.preloadLevels)
                {
                    if (holder != null)
                    {
                        M_Region reg = holder.region != null ? holder.region : lastRegion;
                        M_Subregion sub = holder.subregion != null ? holder.subregion : fallbackSub;
                        if (reg != null)
                        {
                            lastRegion = reg;
                        }
                        rebuiltLevels.Add(CloneHolder(holder, reg, sub));
                    }
                }
            }

            if (rebuiltLevels.Count == 0)
            {
                Plugin.Log.LogWarning("No valid levels found in save; falling back to vanilla WorldLoader flow.");
                return;
            }

            int minAhead = Mathf.Max(4, gamemode.levelsToGenerate);
            if (rebuiltLevels.Count < minAhead)
            {
                uint seedU = unchecked((uint)__instance.seed);
                PcgRandom rng = new PcgRandom
                {
                    state = ((ulong)seedU << 32) ^ 0x853C49E6748FEA9BUL,
                    inc = ((ulong)seedU << 1) | 1UL
                };
                rng.Next();

                WorldGenerator generator = generationParameters.generator ?? gamemode;
                for (int attempt = 0; attempt < 4 && rebuiltLevels.Count < minAhead; attempt++)
                {
                    List<M_Level.LevelAssetHolder> continuation = generator.GetGenerationList(ref rng, lastRegion, null);
                    if (continuation == null || continuation.Count == 0)
                    {
                        Plugin.Log.LogWarning($"Endless continuation returned empty at attempt {attempt + 1} (lastRegion='{(lastRegion != null ? lastRegion.name : "null")}').");
                        break;
                    }

                    foreach (M_Level.LevelAssetHolder nextHolder in continuation)
                    {
                        if (nextHolder != null)
                        {
                            if (nextHolder.region != null)
                            {
                                lastRegion = nextHolder.region;
                            }
                            rebuiltLevels.Add(CloneHolder(nextHolder, nextHolder.region, nextHolder.subregion));
                        }
                    }
                }
            }

            generationParameters.preloadLevels = rebuiltLevels;
            generationParameters.generationType = WorldLoader.GenerationParameters.GenerationType.replace;

            Plugin.Log.LogInfo(
                $"Rebuilt Endless level queue with {rebuiltLevels.Count} rooms " +
                $"(start='{rebuiltLevels[0].id}', lastRegion='{(lastRegion != null ? lastRegion.name : "null")}')."
            );
        }

        private static M_Level.LevelAssetHolder CloneHolder(M_Level.LevelAssetHolder src, M_Region targetRegion, M_Subregion targetSubregion)
        {
            return new M_Level.LevelAssetHolder
            {
                id = src.id,
                length = src.length,
                setCustomRegionInfo = src.setCustomRegionInfo,
                region = targetRegion != null ? targetRegion : src.region,
                subregion = targetSubregion != null ? targetSubregion : src.subregion,
                levelAssetReference = src.levelAssetReference,
                level = src.level,
                spawnSettings = src.spawnSettings,
                tags = src.tags,
                isPausingGeneration = false,
                pauseGeneration = src.pauseGeneration
            };
        }
    }
}
