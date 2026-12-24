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
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "nine78.performancefixes";
        public const string Version = "0.1.0";
        internal static ManualLogSource Log;
        internal static ConfigEntry<RadarDetail> RadarTerrainDetail;
        internal static ConfigEntry<TextureCapLevel> TextureCapSetting;

        void Awake()
        {
            Log = Logger;
            RadarTerrainDetail = Config.Bind("Universal Radar", "Terrain detail", RadarDetail.Medium,
                "How finely Universal Radar rebuilds a moon's terrain for its contour map (moons like Vow). " +
                "Full is the mod's own behaviour: about a million points, a freeze of 10 seconds or more and about 1.9 GB that is never given back. " +
                "Medium uses about 1 point in 16.");
            TextureCapSetting = Config.Bind("Textures", "Texture cap", TextureCapLevel.Off,
                "Loads textures at a smaller size to save memory. Half saved about 1.9 GB on a 379-mod pack. " +
                "Fonts and most menus are not affected. Off leaves the game as it is. Can be changed while playing.");
            TextureCap.Init();
            var harmony = new Harmony(Guid);
            if (Chainloader.PluginInfos.ContainsKey("voxx.TerraMesh") && Chainloader.PluginInfos.ContainsKey("ScienceBird.UniversalRadar"))
                RadarTerrain.Patch(harmony);
        }
    }

    public enum RadarDetail { Full, High, Medium, Low }
}
