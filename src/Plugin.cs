using BepInEx;
using BepInEx.Logging;
using HarmonyLib;

namespace EndlessSave
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInProcess("White Knuckle.exe")]
    public class Plugin : BaseUnityPlugin
    {
        public static Plugin Instance { get; private set; }
        public static ManualLogSource Log { get; private set; }

        private Harmony _harmony;

        private void Awake()
        {
            Instance = this;
            Log = Logger;

            EndlessSaveConfig.Bind(Config);

            _harmony = new Harmony(MyPluginInfo.PLUGIN_GUID);
            _harmony.PatchAll();

            Log.LogInfo($"{MyPluginInfo.PLUGIN_NAME} v{MyPluginInfo.PLUGIN_VERSION} loaded.");
        }

        private void OnDestroy()
        {
            _harmony?.UnpatchSelf();
            Patches.SafeZonePatches.ResetState(clearLoadedFlag: true);
            Patches.LeaderboardPatches.ResetState();
            Patches.DiskBackupPatches.ResetAllCaches();
            Patches.AssetLookupHelper.ResetCaches();
            Patches.ConsoleVisualsHelper.ResetCaches();
        }
    }
}
