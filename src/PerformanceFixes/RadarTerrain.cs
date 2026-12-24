using System;
using System.Diagnostics;
using HarmonyLib;
using TerraMesh;
using TerraMesh.Utils;
using UnityEngine;

namespace PerformanceFixes
{
    /// <summary>Universal Radar asks TerraMesh for a mesh of the whole terrain at full heightmap resolution
    /// (Vow: 1025 x 1025 = 1,050,625 points) only to draw contour lines on the radar. Measured 2026-12-24: 11.5 s of
    /// triangulation and +1.9 GB of commit that is never returned (the managed heap grows and stays).
    /// This lowers the point count TerraMesh is asked for, only while Universal Radar is the caller.</summary>
    static class RadarTerrain
    {
        static int depth;   // > 0 while Universal Radar's MeshifyTerrains is running

        internal static void Patch(Harmony harmony)
        {
            try
            {
                var urType = BepInEx.Bootstrap.Chainloader.PluginInfos["ScienceBird.UniversalRadar"].Instance.GetType().Assembly
                    .GetType("UniversalRadar.Patches.RadarContourPatches");
                var meshifyTerrains = urType == null ? null : AccessTools.Method(urType, "MeshifyTerrains");
                var meshify = AccessTools.Method(typeof(TerraMeshExtensions), "Meshify", new[] { typeof(Terrain), typeof(TerraMeshConfig) });
                if (meshifyTerrains == null || meshify == null)
                {
                    Plugin.Log.LogWarning("Universal Radar terrain detail: methods not found (the mods changed?). Left as it was.");
                    return;
                }
                harmony.Patch(meshifyTerrains, prefix: new HarmonyMethod(typeof(RadarTerrain), nameof(Enter)), finalizer: new HarmonyMethod(typeof(RadarTerrain), nameof(Exit)));
                harmony.Patch(meshify, prefix: new HarmonyMethod(typeof(RadarTerrain), nameof(MeshifyPrefix)), postfix: new HarmonyMethod(typeof(RadarTerrain), nameof(MeshifyPostfix)));
                Plugin.Log.LogInfo($"Universal Radar terrain detail: patched ({Plugin.RadarTerrainDetail.Value}).");
            }
            catch (Exception e) { Plugin.Log.LogWarning($"Universal Radar terrain detail: not patched ({e.Message}). Left as it was."); }
        }

        static void Enter() => depth++;
        static Exception Exit(Exception __exception) { if (depth > 0) depth--; return __exception; }

        static void MeshifyPrefix(ref TerraMeshConfig config, out Stopwatch __state)
        {
            __state = Stopwatch.StartNew();
            if (depth <= 0) return;
            int target = Plugin.RadarTerrainDetail.Value switch
            {
                RadarDetail.High => 262144,
                RadarDetail.Medium => 65536,
                RadarDetail.Low => 16384,
                _ => -1,
            };
            if (Plugin.RadarEnabled.Value && target > 0 && !config.useBounds && config.targetVertexCount <= 0) config.targetVertexCount = target;
        }

        static void MeshifyPostfix(Terrain terrain, GameObject __result, Stopwatch __state)
        {
            if (depth <= 0) return;
            int verts = 0;
            try { verts = __result != null ? __result.GetComponent<MeshFilter>()?.sharedMesh?.vertexCount ?? 0 : 0; } catch { }
            Plugin.Log.LogInfo($"Universal Radar terrain detail {Plugin.RadarTerrainDetail.Value}: {(terrain != null ? terrain.name : "?")} rebuilt in {__state.Elapsed.TotalSeconds:0.00} s, {verts:N0} points.");
        }
    }
}
