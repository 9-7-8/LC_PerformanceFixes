using System;
using System.Collections;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace PerformanceFixes
{
    /// <summary>978's Performance Fixes: memory and freeze fixes the other performance mods don't cover.
    /// Each fix has its own setting; a fix whose mod isn't installed does nothing.</summary>
    [BepInPlugin(Guid, "978's Performance Fixes", Version)]
    [BepInDependency(RadarTerrain.TerraMeshGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(RadarTerrain.UniversalRadarGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(LethalConfigSupport.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(LazySuits.MoreSuitsGuid, BepInDependency.DependencyFlags.SoftDependency)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "nine78.performancefixes";
        public const string Version = "0.3.4";
        // The patcher's public counters, read by name because the patcher is a separate DLL that may not be installed.
        const string PatcherEntryType = "PerformanceFixes.Patcher.Entry, PerformanceFixes.Patcher";
        const float ShipCheckSeconds = 2f;

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> RadarEnabled;
        internal static ConfigEntry<RadarDetail> RadarTerrainDetail;
        internal static ConfigEntry<TextureCapLevel> TextureCapSetting;
        internal static ConfigEntry<bool> LazySuitsSetting;
        internal static ConfigEntry<bool> ReadableSuits;
        internal static ConfigEntry<bool> BannerSetting;
        internal static ConfigEntry<bool> LeaveVanilla;

        void Awake()
        {
            Log = Logger;
            RadarEnabled = Config.Bind("Universal Radar", "Enabled", true,
                "The Universal Radar terrain fix. Off: Universal Radar rebuilds terrain as it always did. Can be changed while playing; counts from the next landing.");
            RadarTerrainDetail = Config.Bind("Universal Radar", "Terrain detail", RadarDetail.Medium,
                "How finely Universal Radar rebuilds a moon's terrain for its contour map (moons like Vow). " +
                "Full is the mod's own behaviour: about a million points, a freeze of 10 seconds or more and about 1.9 GB that is never given back. " +
                "Medium uses about 1 point in 16.");
            TextureCapSetting = Config.Bind("Textures", "Texture cap", TextureCapLevel.Max1024,
                "Loads textures at a smaller size to save memory. Max1024: only textures larger than 1024 pixels are halved. " +
                "Half: every texture is halved (saved about 2.7 GB on a 379-mod pack). Quarter: every texture is quartered; only for machines very short on memory, it looks noticeably worse (about 0.4 GB more than Half). " +
                "Fonts and most menus are not affected. Off leaves the game as it is. Can be changed while playing.");
            LeaveVanilla = Config.Bind("Textures", "Leave vanilla textures alone", true,
                "With Texture cap at Max1024, the game's own textures are never made smaller; only mods' textures are. " +
                "Half and Quarter always shrink everything. Takes effect after a restart.");
            LazySuitsSetting = Config.Bind("Suits", "Lazy suit pictures", true,
                "More Suits loads every suit's picture when the lobby starts and keeps them all (about 740 MB for 136 suits). Off: as More Suits does it. " +
                "On: a suit's picture loads when the suit is on the rack page you can see or somebody wears it. Takes effect at the next lobby.");
            ReadableSuits = Config.Bind("Suits", "Keep suit pictures readable", false,
                "With Lazy suit pictures. Off: a loaded suit picture keeps no second copy in main memory, as with More Suits alone (about 5 MB less per loaded suit, 65 to 110 MB with 12 to 20 loaded). " +
                "On: loaded pictures stay readable, as before 0.3.3; only needed for a mod that reads a suit picture's pixels. Can be changed while playing; counts for pictures loaded afterwards.");
            BannerSetting = Config.Bind("Loading banner", "Banner at the top", true,
                "The landing 'loading' banner (with the players-loaded list other mods add) sits in a strip at the top, doesn't darken the screen, " +
                "and hides while the Esc menu, the terminal or the Ship Arcade screen is open. Off: the game's own banner. Can be changed while playing.");
            TextureCap.Init(this);
            LoadingBanner.Init();
            StartCoroutine(ReportTypeLookups());
            var harmony = new Harmony(Guid);
            if (Chainloader.PluginInfos.ContainsKey(RadarTerrain.TerraMeshGuid) && Chainloader.PluginInfos.ContainsKey(RadarTerrain.UniversalRadarGuid))
                RadarTerrain.Patch(harmony);
            if (LazySuitsSetting.Value) LazySuits.Patch(harmony, this);
            LethalConfigSupport.TryRegister(Config, "Memory and freeze fixes the other performance mods don't cover. Each fix has its own switch.", Logger,
                "Universal Radar/Enabled", "Universal Radar/Terrain detail", "Textures/Texture cap", "Loading banner/Banner at the top", "Suits/Keep suit pictures readable");
        }

        // One line once the ship is reached: what the start-up part (the patcher) did.
        IEnumerator ReportTypeLookups()
        {
            while (StartOfRound.Instance == null || StartOfRound.Instance.localPlayerController == null) yield return new WaitForSecondsRealtime(ShipCheckSeconds);
            try
            {
                var t = Type.GetType(PatcherEntryType, false);
                if (t == null) yield break;
                int calls = (int)t.GetField("Calls").GetValue(null); double sec = (double)t.GetField("Seconds").GetValue(null); int walks = (int)t.GetField("Walks").GetValue(null);
                if (calls > 0) Logger.LogInfo($"Fast type lookups: {calls} searches answered in {sec:0.00} s so far ({(walks > 0 ? "the full type list was needed" : "the full type list was never needed")}).");
            }
            catch { }   // only a log line is lost: an older patcher without these counters
        }
    }

    /// <summary>How many points Universal Radar's terrain rebuild is allowed. Full is Universal Radar's own behaviour.</summary>
    public enum RadarDetail { Full, High, Medium, Low }

    /// <summary>For other mods.</summary>
    public static class Api
    {
        /// <summary>True while lazy suit pictures are in use (the setting is on and More Suits is installed).</summary>
        public static bool LazySuitsActive => LazySuits.Active;
        /// <summary>Decodes, now, any held-back suit picture on this material. Call it before copying a suit texture or
        /// drawing it somewhere this mod can't see. Does nothing for materials this mod doesn't know. Since 0.3.3 the
        /// decoded picture is not readable (as with More Suits alone) unless the "Keep suit pictures readable" setting is
        /// on: read its pixels through the graphics card (Graphics.Blit and ReadPixels), not GetPixels.</summary>
        public static void EnsureSuitLoaded(Material suitMaterial) => LazySuits.EnsureLoaded(suitMaterial);
        /// <summary>True if this texture is a smaller copy made by the Max1024 texture cap (it has the original's name).
        /// The copy belongs to the materials that use it and is freed with them. (0.3.3)</summary>
        public static bool IsTextureCapCopy(Texture texture) => TextureCap.IsCopy(texture);
    }
}
