using BepInEx.Configuration;

namespace EndlessSave
{
    public static class EndlessSaveConfig
    {
        public static ConfigEntry<bool> AutoSecureBreakRooms { get; private set; }
        public static ConfigEntry<bool> RequireDiskToSecureZone { get; private set; }
        public static ConfigEntry<bool> AllowSaveAnywhere { get; private set; }
        public static ConfigEntry<bool> AutoSaveOnEnterBreakRoom { get; private set; }
        public static ConfigEntry<bool> AllowInIronKnuckle { get; private set; }
        public static ConfigEntry<bool> DeleteSessionOnLoad { get; private set; }
        public static ConfigEntry<bool> EnableDiskSavesInEndless { get; private set; }

        public static void Bind(ConfigFile config)
        {
            AutoSecureBreakRooms = config.Bind(
                "General",
                "AutoSecureBreakRooms",
                true,
                "Automatically marks Endless Break Rooms / Safe Areas as 'Zone Secured', enabling the native Save & Quit button in the pause menu without requiring a save disk."
            );

            RequireDiskToSecureZone = config.Bind(
                "CampaignParity",
                "RequireDiskToSecureZone",
                false,
                "Matches Campaign behavior strictly: Endless Break Rooms only become 'Zone Secured' after formatting or migrating a Floppy Disk backup at that terminal. Requires EnableDiskSavesInEndless=true."
            );

            EnableDiskSavesInEndless = config.Bind(
                "CampaignParity",
                "EnableDiskSavesInEndless",
                true,
                "Enables Floppy Disk saves (Biological Backup) on Endless Upgrade Consoles, including reviving at your latest disk save on death, save migration/recycling, and Unsafe Exit."
            );

            AllowSaveAnywhere = config.Bind(
                "General",
                "AllowSaveAnywhere",
                false,
                "Allows using Save & Quit from the pause menu in any Endless room, not only Break Rooms / Safe Areas."
            );

            AutoSaveOnEnterBreakRoom = config.Bind(
                "General",
                "AutoSaveOnEnterBreakRoom",
                false,
                "Automatically writes a .session file when entering an Endless Break Room for crash protection."
            );

            AllowInIronKnuckle = config.Bind(
                "Rules",
                "AllowInIronKnuckle",
                false,
                "Allows saving Endless runs even when the Iron Knuckle modifier is enabled."
            );

            DeleteSessionOnLoad = config.Bind(
                "Rules",
                "DeleteSessionOnLoad",
                false,
                "Deletes the .session file immediately upon loading (strict anti-save-scum). When false (default, matching Campaign), the save is deleted on permadeath, restart, or starting a new run."
            );
        }
    }
}
