using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.SceneManagement;

namespace PerformanceFixes
{
    /// <summary>Texture cap.
    /// Half and Quarter set Unity's global mipmap limit: every mipmapped texture is uploaded without its largest one or two
    /// mip levels (measured 2026-12-24 on a 379-mod pack: Half, 10,887 to 8,148 MB in the ship).
    /// Max1024 leaves that limit alone and replaces only the textures larger than 1024 px: for each one it makes a smaller
    /// texture from the original's own lower mip levels (copied on the graphics card, so unreadable and compressed textures
    /// work), points every material and terrain layer at the copy, and lets the original go at the next unused-assets
    /// clean-up. A texture something else still holds simply stays as it was. (Unity's per-texture switch,
    /// ignoreMipmapLimit, can't be used: it refuses textures that aren't readable, which is nearly all of them.)</summary>
    static class TextureCap
    {
        const int Keep = 1024;
        static bool touched;
        static readonly HashSet<int> seen = new HashSet<int>();              // textures looked at (originals and our copies)
        static readonly Dictionary<int, Texture2D> small = new Dictionary<int, Texture2D>();   // original id -> its copy
        static readonly HashSet<int> doneMaterials = new HashSet<int>();
        static int[] ids = new int[64];
        static long savedBytes; static int replaced, skipped, vanilla;
        static bool cleanupWanted;

        internal static void Init(MonoBehaviour host)
        {
            Plugin.TextureCapSetting.SettingChanged += (_, __) => Apply("setting changed");
            SceneManager.sceneLoaded += (s, m) => Apply("scene " + s.name);
            Apply("start");
            host.StartCoroutine(Watch());
        }

        static bool Selective => Plugin.TextureCapSetting.Value == TextureCapLevel.Max1024;

        static void Apply(string why)
        {
            int want = Plugin.TextureCapSetting.Value switch { TextureCapLevel.Half => 1, TextureCapLevel.Quarter => 2, _ => 0 };
            if (Selective) { try { Shrink(why); } catch (Exception e) { Plugin.Log.LogWarning("Texture cap Max1024: " + e.Message); } }
            if (want == 0 && !touched) return;   // never set by us: leave the game's value alone
            if (QualitySettings.globalTextureMipmapLimit == want) return;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            QualitySettings.globalTextureMipmapLimit = want;
            touched = want != 0;
            Plugin.Log.LogInfo($"Texture cap {Plugin.TextureCapSetting.Value}: applied in {sw.Elapsed.TotalSeconds:0.00} s ({why}).");
        }

        static double BitsPerPixel(GraphicsFormat f)
        {
            string n = f.ToString();
            if (n.Contains("DXT1") || n.Contains("BC4")) return 4;
            if (n.Contains("DXT") || n.Contains("BC")) return 8;
            return GraphicsFormatUtility.GetBlockSize(f) * 8.0;
        }

        /// <summary>Makes the smaller copy of one texture, or null when it can't be done safely.</summary>
        static Texture2D MakeSmall(Texture2D t)
        {
            int skip = 0; while ((Mathf.Max(t.width, t.height) >> skip) > Keep) skip++;
            if (skip == 0 || t.mipmapCount <= skip) return null;
            // crunch-compressed textures can't be copied on the graphics card (Unity logs an error and the copy is garbage)
            var f = t.format;
            if (f == TextureFormat.DXT1Crunched || f == TextureFormat.DXT5Crunched || f == TextureFormat.ETC_RGB4Crunched || f == TextureFormat.ETC2_RGBA8Crunched) return null;
            int w = t.width >> skip, h = t.height >> skip;
            if (w < 4 || h < 4 || (w & 3) != 0 || (h & 3) != 0) return null;
            if (!SystemInfo.IsFormatSupported(t.graphicsFormat, FormatUsage.Sample)) return null;
            var c = new Texture2D(w, h, t.graphicsFormat, t.mipmapCount - skip, TextureCreationFlags.MipChain)
            {
                name = t.name, filterMode = t.filterMode, anisoLevel = t.anisoLevel, mipMapBias = t.mipMapBias,
                wrapModeU = t.wrapModeU, wrapModeV = t.wrapModeV, wrapModeW = t.wrapModeW, hideFlags = HideFlags.HideAndDontSave,
            };
            c.Apply(false, true);                                     // no copy in main memory
            for (int m = 0; m < c.mipmapCount; m++) Graphics.CopyTexture(t, 0, m + skip, c, 0, m);
            savedBytes += (long)(((double)t.width * t.height - (double)w * h) * BitsPerPixel(t.graphicsFormat) / 8 * 4 / 3);
            return c;
        }

        static void Shrink(string why)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            int made = 0;
            foreach (var t in Resources.FindObjectsOfTypeAll<Texture2D>())
            {
                if (t == null || !seen.Add(t.GetInstanceID())) continue;
                if (t.width <= Keep && t.height <= Keep) continue;
                if (Plugin.LeaveVanilla.Value && VanillaTextures.Is(t)) { vanilla++; continue; }      // the game's own: left alone
                if (t.mipmapCount <= 1 || t.GetInstanceID() < 0) { skipped++; continue; }   // no smaller levels to use; or made at run time (its maker may write to it)
                Texture2D c = null;
                try { c = MakeSmall(t); } catch (Exception e) { Plugin.Log.LogDebug($"Texture cap: {t.name}: {e.Message}"); }
                if (c == null) { skipped++; continue; }
                seen.Add(c.GetInstanceID());
                small[t.GetInstanceID()] = c; made++; replaced++;
            }
            if (small.Count == 0) return;
            // point materials and terrain layers at the copies (new materials too, when nothing new was made)
            int swaps = 0;
            foreach (var m in Resources.FindObjectsOfTypeAll<Material>())
            {
                if (m == null || (made == 0 && !doneMaterials.Add(m.GetInstanceID()))) continue;
                doneMaterials.Add(m.GetInstanceID());
                // Unity's own internal materials (shader names under "Hidden/") log an error when some of their listed textures are asked for
                if (m.shader == null || m.shader.name.StartsWith("Hidden/", StringComparison.Ordinal)) continue;
                int n; try { n = m.shader != null ? m.shader.GetPropertyCount() : 0; } catch { continue; }
                for (int i = 0; i < n; i++)
                {
                    if (m.shader.GetPropertyType(i) != UnityEngine.Rendering.ShaderPropertyType.Texture) continue;
                    int id = m.shader.GetPropertyNameId(i);
                    if (!m.HasTexture(id)) continue;      // a few built-in materials list a property they don't have; asking logs an error
                    var cur = m.GetTexture(id);
                    if (cur != null && small.TryGetValue(cur.GetInstanceID(), out var c) && c != null) { m.SetTexture(id, c); swaps++; }
                }
            }
            foreach (var l in Resources.FindObjectsOfTypeAll<TerrainLayer>())
            {
                if (l == null) continue;
                if (l.diffuseTexture != null && small.TryGetValue(l.diffuseTexture.GetInstanceID(), out var a) && a != null) { l.diffuseTexture = a; swaps++; }
                if (l.normalMapTexture != null && small.TryGetValue(l.normalMapTexture.GetInstanceID(), out var b) && b != null) { l.normalMapTexture = b; swaps++; }
                if (l.maskMapTexture != null && small.TryGetValue(l.maskMapTexture.GetInstanceID(), out var d) && d != null) { l.maskMapTexture = d; swaps++; }
            }
            if (made > 0)
            {
                cleanupWanted = true;
                Plugin.Log.LogInfo($"Texture cap Max1024: {made:N0} textures over {Keep} px replaced by smaller copies in {sw.Elapsed.TotalSeconds:0.00} s ({why}); " +
                    $"{replaced:N0} so far, about {savedBytes / 1048576:N0} MB to give back, {skipped:N0} left alone, {vanilla:N0} of the game's own not touched; {swaps:N0} material slots changed.");
            }
        }

        // Textures keep arriving (bundles finishing in the background, moons, monsters): look again every few seconds,
        // and let the replaced originals go once nothing holds them.
        static IEnumerator Watch()
        {
            var wait = new WaitForSecondsRealtime(4f);
            while (true)
            {
                yield return wait;
                if (!Selective) continue;
                Apply("new textures");
                if (cleanupWanted) { cleanupWanted = false; yield return Resources.UnloadUnusedAssets(); }
            }
        }
    }

    public enum TextureCapLevel { Off, Max1024, Half, Quarter }
}
