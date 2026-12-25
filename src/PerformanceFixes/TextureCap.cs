using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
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
    /// ignoreMipmapLimit, can't be used: it refuses textures that aren't readable, which is nearly all of them.)
    /// The copies belong to whatever uses them: this class remembers them by instance id only, so a copy whose materials
    /// are gone (a moon that was unloaded) is freed by the same clean-up, and what it remembers about textures that no
    /// longer exist is dropped at the next pass.</summary>
    static class TextureCap
    {
        const int Keep = 1024;            // pixels on the longer side a texture may keep under Max1024
        const string InternalShaders = "Hidden/";
        const long BytesPerMB = 1048576;
        const float CheckEvery = 4f;      // seconds between looks at Unity's texture counter
        const float PassAtLeastEvery = 60f;   // a pass this often even if the counter didn't move
        static bool touched;              // the global mipmap limit was set by us and is not back at 0
        static readonly HashSet<int> seen = new HashSet<int>();              // textures looked at (originals and our copies)
        static readonly Dictionary<int, int> small = new Dictionary<int, int>();   // original id -> its copy's id
        static readonly HashSet<int> copies = new HashSet<int>();            // our copies' ids
        static readonly HashSet<int> doneMaterials = new HashSet<int>();
        // Only filled during a pass, so that nothing here keeps a texture alive between passes.
        static readonly HashSet<int> alive = new HashSet<int>();
        static readonly Dictionary<int, Texture2D> copyById = new Dictionary<int, Texture2D>();
        static readonly HashSet<int> used = new HashSet<int>();
        static readonly List<int> gone = new List<int>();
        static readonly List<(int original, Texture2D copy, long saves)> fresh = new List<(int, Texture2D, long)>();
        static readonly Predicate<int> notAlive = id => !alive.Contains(id);
        static long savedBytes; static int replaced, skipped, vanilla;
        static bool cleanupWanted;

        internal static void Init(MonoBehaviour host)
        {
            Plugin.TextureCapSetting.SettingChanged += (_, __) => Apply("setting changed");
            SceneManager.sceneLoaded += (s, m) => Apply("scene " + s.name);
            Apply("start");
            host.StartCoroutine(Watch());
        }

        /// <summary>True if this texture is one of the Max1024 cap's smaller copies.</summary>
        internal static bool IsCopy(Texture t) => t != null && copies.Contains(t.GetInstanceID());

        static bool Selective => Plugin.TextureCapSetting.Value == TextureCapLevel.Max1024;

        static void Apply(string why)
        {
            int want = Plugin.TextureCapSetting.Value switch { TextureCapLevel.Half => 1, TextureCapLevel.Quarter => 2, _ => 0 };
            if (Selective) { try { Shrink(why); } catch (Exception e) { Plugin.Log.LogWarning("Texture cap Max1024: " + e.Message); } }
            if (want == 0 && !touched) return;   // never set by us: leave the game's value alone
            if (QualitySettings.globalTextureMipmapLimit == want) return;
            var sw = Stopwatch.StartNew();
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
        static Texture2D MakeSmall(Texture2D t, out long saves)
        {
            saves = 0;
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
                name = t.name,
                filterMode = t.filterMode,
                anisoLevel = t.anisoLevel,
                mipMapBias = t.mipMapBias,
                wrapModeU = t.wrapModeU,
                wrapModeV = t.wrapModeV,
                wrapModeW = t.wrapModeW,
            };
            c.Apply(false, true);                                     // no copy in main memory
            for (int m = 0; m < c.mipmapCount; m++) Graphics.CopyTexture(t, 0, m + skip, c, 0, m);
            saves = (long)(((double)t.width * t.height - (double)w * h) * BitsPerPixel(t.graphicsFormat) / 8 * 4 / 3);
            return c;
        }

        static void Shrink(string why)
        {
            var sw = Stopwatch.StartNew();
            var textures = Resources.FindObjectsOfTypeAll<Texture2D>();
            try
            {
                int released = Forget(textures);
                foreach (var t in textures)
                {
                    if (t == null || !seen.Add(t.GetInstanceID())) continue;
                    if (t.width <= Keep && t.height <= Keep) continue;
                    if (Plugin.LeaveVanilla.Value && VanillaTextures.Is(t)) { vanilla++; continue; }      // the game's own: left alone
                    if (t.mipmapCount <= 1 || t.GetInstanceID() < 0) { skipped++; continue; }   // no smaller levels to use; or made at run time (its maker may write to it)
                    Texture2D c = null; long saves = 0;
                    try { c = MakeSmall(t, out saves); } catch (Exception e) { Plugin.Log.LogDebug($"Texture cap: {t.name}: {e.Message}"); }
                    if (c == null) { skipped++; continue; }
                    int id = c.GetInstanceID();
                    seen.Add(id); copies.Add(id); copyById[id] = c;
                    small[t.GetInstanceID()] = id;
                    fresh.Add((t.GetInstanceID(), c, saves));
                }
                if (small.Count == 0) return;
                int swaps = Repoint(fresh.Count > 0);
                // A copy nothing took (its texture is only held by a script or a menu picture) would be thrown away by
                // the clean-up anyway: destroy it now and leave that texture alone from here on.
                int made = 0;
                foreach (var (original, copy, saves) in fresh)
                {
                    int id = copy.GetInstanceID();
                    if (used.Contains(id)) { made++; savedBytes += saves; continue; }
                    small.Remove(original); copies.Remove(id);
                    UnityEngine.Object.Destroy(copy);
                    skipped++;
                }
                replaced += made;
                if (made > 0) cleanupWanted = true;
                if (made > 0 || released > 0)
                    Plugin.Log.LogInfo($"Texture cap Max1024: {made:N0} textures over {Keep} px replaced by smaller copies in {sw.Elapsed.TotalSeconds:0.00} s ({why}); " +
                        $"{replaced:N0} so far, about {savedBytes / BytesPerMB:N0} MB to give back, {skipped:N0} left alone, {vanilla:N0} of the game's own not touched; {swaps:N0} material slots changed" +
                        (released > 0 ? $"; {released:N0} earlier copies were freed with the things that used them." : "."));
            }
            finally { alive.Clear(); copyById.Clear(); used.Clear(); gone.Clear(); fresh.Clear(); }
        }

        /// <summary>Drops what is remembered about textures that no longer exist, and finds the copies that do
        /// (<see cref="copyById"/>). Returns how many copies had been freed since the last pass.</summary>
        static int Forget(Texture2D[] textures)
        {
            foreach (var t in textures)
            {
                if (t == null) continue;
                int id = t.GetInstanceID();
                alive.Add(id);
                if (copies.Contains(id)) copyById[id] = t;
            }
            seen.RemoveWhere(notAlive);
            int released = copies.RemoveWhere(notAlive);
            foreach (var pair in small)
                if (!alive.Contains(pair.Key) || !alive.Contains(pair.Value)) gone.Add(pair.Key);
            foreach (int original in gone)
            {
                small.Remove(original);
                seen.Remove(original);   // still loaded but its copy was freed: this pass looks at it again
            }
            return released;
        }

        /// <summary>Points materials and terrain layers at the copies: all of them when there are new copies, otherwise
        /// only materials not seen before. Notes in <see cref="used"/> which copies were taken.</summary>
        static int Repoint(bool all)
        {
            int swaps = 0;
            alive.Clear();   // now for materials
            foreach (var m in Resources.FindObjectsOfTypeAll<Material>())
            {
                if (m == null) continue;
                alive.Add(m.GetInstanceID());
                if (!doneMaterials.Add(m.GetInstanceID()) && !all) continue;
                // Unity's own internal materials (shader names under "Hidden/") log an error when some of their listed textures are asked for
                if (m.shader == null || m.shader.name.StartsWith(InternalShaders, StringComparison.Ordinal)) continue;
                int n; try { n = m.shader.GetPropertyCount(); } catch { continue; }   // a shader that can't list its properties has nothing to swap
                for (int i = 0; i < n; i++)
                {
                    if (m.shader.GetPropertyType(i) != ShaderPropertyType.Texture) continue;
                    int id = m.shader.GetPropertyNameId(i);
                    if (!m.HasTexture(id)) continue;      // a few built-in materials list a property they don't have; asking logs an error
                    var c = CopyOf(m.GetTexture(id));
                    if (c != null) { m.SetTexture(id, c); swaps++; }
                }
            }
            doneMaterials.RemoveWhere(notAlive);
            foreach (var l in Resources.FindObjectsOfTypeAll<TerrainLayer>())
            {
                if (l == null) continue;
                var a = CopyOf(l.diffuseTexture); if (a != null) { l.diffuseTexture = a; swaps++; }
                var b = CopyOf(l.normalMapTexture); if (b != null) { l.normalMapTexture = b; swaps++; }
                var d = CopyOf(l.maskMapTexture); if (d != null) { l.maskMapTexture = d; swaps++; }
            }
            return swaps;
        }

        /// <summary>The copy that stands in for this texture, or null. Marks the copy as used.</summary>
        static Texture2D CopyOf(Texture t)
        {
            if (t == null || !small.TryGetValue(t.GetInstanceID(), out int id) || !copyById.TryGetValue(id, out var c) || c == null) return null;
            used.Add(id);
            return c;
        }

        // Textures keep arriving (bundles finishing in the background, moons, monsters). Walking every texture is the
        // costly part, so it is done when Unity's own count of textures has moved since the last look, and once a minute
        // regardless; a scene load starts a pass itself. Replaced originals go once nothing holds them.
        static IEnumerator Watch()
        {
            var wait = new WaitForSecondsRealtime(CheckEvery);
            ulong count = 0; float passAt = 0f;
            while (true)
            {
                yield return wait;
                if (!Selective) continue;
                float now = Time.realtimeSinceStartup;
                if (TextureCount() != count || now - passAt >= PassAtLeastEvery) { Apply("new textures"); passAt = now; }
                if (cleanupWanted) { cleanupWanted = false; yield return Resources.UnloadUnusedAssets(); }
                count = TextureCount();
            }
        }

        static ulong TextureCount() => Texture.nonStreamingTextureCount + Texture.streamingTextureCount;
    }

    /// <summary>Off changes nothing. Max1024 replaces only textures over 1024 px by smaller copies. Half and Quarter set
    /// Unity's global mipmap limit to 1 and 2.</summary>
    public enum TextureCapLevel { Off, Max1024, Half, Quarter }
}
