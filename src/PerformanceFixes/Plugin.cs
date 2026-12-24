using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace PerformanceFixes
{
    /// <summary>978's Performance Fixes: memory and freeze fixes the other performance mods don't cover.
    /// Each fix has its own setting; a fix whose mod isn't installed does nothing.</summary>
    [BepInPlugin(Guid, "978's Performance Fixes", Version)]
    [BepInDependency("voxx.TerraMesh", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("ScienceBird.UniversalRadar", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(LethalConfigSupport.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("x753.More_Suits", BepInDependency.DependencyFlags.SoftDependency)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "nine78.performancefixes";
        public const string Version = "0.2.0";
        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> RadarEnabled;
        internal static ConfigEntry<RadarDetail> RadarTerrainDetail;
        internal static ConfigEntry<TextureCapLevel> TextureCapSetting;
        internal static ConfigEntry<bool> LazySuitsSetting;

        void Awake()
        {
            Log = Logger;
            RadarEnabled = Config.Bind("Universal Radar", "Enabled", true,
                "The Universal Radar terrain fix. Off: Universal Radar rebuilds terrain as it always did. Can be changed while playing; counts from the next landing.");
            RadarTerrainDetail = Config.Bind("Universal Radar", "Terrain detail", RadarDetail.Medium,
                "How finely Universal Radar rebuilds a moon's terrain for its contour map (moons like Vow). " +
                "Full is the mod's own behaviour: about a million points, a freeze of 10 seconds or more and about 1.9 GB that is never given back. " +
                "Medium uses about 1 point in 16.");
            TextureCapSetting = Config.Bind("Textures", "Texture cap", TextureCapLevel.Off,
                "Loads textures at a smaller size to save memory. Max1024: only textures larger than 1024 pixels are halved. " +
                "Half: every texture is halved (saved about 2.7 GB on a 379-mod pack). Quarter: every texture is quartered. " +
                "Fonts and most menus are not affected. Off leaves the game as it is. Can be changed while playing.");
            LazySuitsSetting = Config.Bind("Suits", "Lazy suit pictures", true,
                "More Suits loads every suit's picture when the lobby starts and keeps them all (about 740 MB for 136 suits). Off: as More Suits does it. " +
                "On: a suit's picture loads when the suit is on the rack page you can see or somebody wears it. Takes effect at the next lobby.");
            TextureCap.Init(this);
            var harmony = new Harmony(Guid);
            if (Chainloader.PluginInfos.ContainsKey("voxx.TerraMesh") && Chainloader.PluginInfos.ContainsKey("ScienceBird.UniversalRadar"))
                RadarTerrain.Patch(harmony);
            if (LazySuitsSetting.Value) LazySuits.Patch(harmony, this);
            LethalConfigSupport.TryRegister(Config, "Memory and freeze fixes the other performance mods don't cover. Each fix has its own switch.", Logger,
                "Universal Radar/Enabled", "Universal Radar/Terrain detail", "Textures/Texture cap");
        }
    }

    public enum RadarDetail { Full, High, Medium, Low }

    /// <summary>For other mods.</summary>
    public static class Api
    {
        /// <summary>True while lazy suit pictures are in use (the setting is on and More Suits is installed).</summary>
        public static bool LazySuitsActive => LazySuits.Active;
        /// <summary>Decodes, now, any held-back suit picture on this material. Call it before reading a suit texture's pixels
        /// or copying it. Does nothing for materials this mod doesn't know.</summary>
        public static void EnsureSuitLoaded(UnityEngine.Material suitMaterial) => LazySuits.EnsureLoaded(suitMaterial);
    }
}
