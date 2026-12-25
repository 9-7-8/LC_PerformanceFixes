using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;

namespace PerformanceFixes
{
    /// <summary>Lazy suits. More Suits decodes every suit PNG when the lobby starts and keeps all of them for the whole session
    /// (measured 2026-12-24 on a 379-mod pack: 136 textures, about 740 MB, while the rack shows about a dozen at a time).
    /// While More Suits adds its suits, this skips the decode and remembers which file each texture belongs to. A texture is
    /// decoded (into the same Texture2D object, so every material that points at it sees it) when its suit is shown on the
    /// rack or worn, and shrunk back to a 4x4 placeholder in orbit once nobody has needed it for a while.
    /// A decoded picture keeps no second copy in main memory (it is made non-readable, as More Suits itself does), unless
    /// the "Keep suit pictures readable" setting is on or this Unity turns out not to refill such a texture in place.</summary>
    internal static class LazySuits
    {
        const string MoreSuitsGuid = "x753.More_Suits";
        const float UnloadAfter = 45f;

        const int PlaceholderSize = 4;

        class Entry
        {
            public Texture2D tex; public string path; public long length; public uint hash; public bool loaded; public float lastNeeded;
            public bool stuck;   // loaded and can't be shrunk back: it stays as it is
        }

        static readonly Dictionary<int, Entry> byTexture = new Dictionary<int, Entry>();
        static readonly Queue<Entry> toLoad = new Queue<Entry>();
        static int depth;            // > 0 while More Suits' StartPatch runs
        static bool bypass;          // our own LoadImage calls
        static byte[] placeholder;
        static Dictionary<(long, uint), Queue<string>> files;
        static Harmony harmony;
        static MethodInfo loadImage, apply, startPatch;
        static int loads; static double loadMs;
        static readonly List<int> slots = new List<int>();   // reused by TexturesOf
        // Whether a non-readable picture can be put back to the placeholder in place: not known until the first one is
        // tried, in orbit. If it can't, pictures loaded from then on stay readable, as before 0.3.3.
        static bool refillTried, refillFailed;

        static bool KeepReadable => refillFailed || Plugin.ReadableSuits.Value;

        internal static bool Active => byTexture.Count > 0;

        internal static void Patch(Harmony h, MonoBehaviour host)
        {
            if (!Chainloader.PluginInfos.TryGetValue(MoreSuitsGuid, out var info)) return;
            try
            {
                var inner = AccessTools.Inner(info.Instance.GetType(), "StartOfRoundPatch");
                startPatch = inner?.GetMethod("StartPatch", AccessTools.all);
                loadImage = typeof(ImageConversion).GetMethod("LoadImage", new[] { typeof(Texture2D), typeof(byte[]) });
                apply = typeof(Texture2D).GetMethod("Apply", new[] { typeof(bool), typeof(bool) });
                if (startPatch == null || loadImage == null || apply == null) { Plugin.Log.LogWarning("Lazy suits: More Suits' loading code was not found; suits load as usual."); return; }
                harmony = h;
                var me = typeof(LazySuits);
                h.Patch(startPatch, prefix: new HarmonyMethod(me, nameof(StartPrefix)), finalizer: new HarmonyMethod(me, nameof(StartFinalizer)));
                h.Patch(loadImage, prefix: new HarmonyMethod(me, nameof(LoadImagePrefix)));
                h.Patch(apply, prefix: new HarmonyMethod(me, nameof(ApplyPrefix)));
                host.StartCoroutine(Watch());
                Plugin.Log.LogInfo("Lazy suits: on. Suit pictures load when a suit is on the rack or worn.");
            }
            catch (Exception e) { Plugin.Log.LogWarning("Lazy suits: could not be set up, suits load as usual. " + e.Message); }
        }

        static void StartPrefix() { if (Plugin.LazySuitsSetting.Value) depth++; }

        static Exception StartFinalizer(Exception __exception)
        {
            if (depth > 0) depth--;
            return __exception;
        }

        // Inside More Suits' loop: don't decode, remember the file by its size and a hash of its first bytes.
        static bool LoadImagePrefix(Texture2D tex, byte[] data, ref bool __result)
        {
            if (depth == 0 || bypass || tex == null || data == null) return true;
            try
            {
                byTexture[tex.GetInstanceID()] = new Entry { tex = tex, length = data.LongLength, hash = Hash(data, data.Length) };
                if (placeholder == null) placeholder = MakePlaceholder();
                bypass = true;
                try { __result = ImageConversion.LoadImage(tex, placeholder); } finally { bypass = false; }
                return false;
            }
            catch (Exception e) { Plugin.Log.LogWarning("Lazy suits: " + e.Message); byTexture.Remove(tex.GetInstanceID()); return true; }
        }

        static byte[] MakePlaceholder()
        {
            var t = new Texture2D(PlaceholderSize, PlaceholderSize, TextureFormat.RGBA32, false);
            var px = new Color32[PlaceholderSize * PlaceholderSize];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(40, 40, 40, 255);
            t.SetPixels32(px); t.Apply();
            var png = t.EncodeToPNG();
            UnityEngine.Object.Destroy(t);
            return png;
        }

        // More Suits calls Apply(true, true) on the placeholder; it stays readable so the first picture can be decoded into it.
        static void ApplyPrefix(Texture2D __instance, ref bool makeNoLongerReadable)
        {
            if (depth > 0 && makeNoLongerReadable && byTexture.ContainsKey(__instance.GetInstanceID())) makeNoLongerReadable = false;
        }

        static uint Hash(byte[] d, int n)
        {
            uint h = 2166136261; int head = Math.Min(n, 8192);
            for (int i = 0; i < head; i++) h = (h ^ d[i]) * 16777619;
            for (int i = Math.Max(head, n - 4096); i < n; i++) h = (h ^ d[i]) * 16777619;
            return h;
        }

        // Every PNG under a "moresuits" folder, by size; hashes are worked out only for the sizes we are looking for.
        static void IndexFiles()
        {
            files = new Dictionary<(long, uint), Queue<string>>();
            var wanted = new HashSet<long>();
            foreach (var e in byTexture.Values) wanted.Add(e.length);
            var buf = new byte[8192 + 4096];
            foreach (var dir in Directory.GetDirectories(Paths.PluginPath, "moresuits", SearchOption.AllDirectories))
                foreach (var f in Directory.GetFiles(dir, "*.png", SearchOption.AllDirectories))
                {
                    long len = new FileInfo(f).Length;
                    if (!wanted.Contains(len)) continue;
                    uint h;
                    using (var s = File.OpenRead(f))
                    {
                        int head = (int)Math.Min(len, 8192); int got = s.Read(buf, 0, head);
                        long tailStart = Math.Max(head, len - 4096); int tail = (int)(len - tailStart);
                        if (tail > 0) { s.Seek(tailStart, SeekOrigin.Begin); got += s.Read(buf, head, tail); }
                        h = 2166136261; for (int i = 0; i < got; i++) h = (h ^ buf[i]) * 16777619;
                    }
                    if (!files.TryGetValue((len, h), out var q)) files[(len, h)] = q = new Queue<string>();
                    q.Enqueue(f);
                }
            int missing = 0;
            foreach (var e in byTexture.Values)
            {
                if (files.TryGetValue((e.length, e.hash), out var q) && q.Count > 0) e.path = q.Count > 1 ? q.Dequeue() : q.Peek();
                else missing++;
            }
            Plugin.Log.LogInfo($"Lazy suits: {byTexture.Count} suit pictures held back" + (missing > 0 ? $", {missing} with no file found (those stay blank: please report it)" : "") + ".");
        }

        /// <summary>The material's texture slots, in a list that the next call uses again.</summary>
        static List<int> TexturesOf(Material m)
        {
            m.GetTexturePropertyNameIDs(slots);
            return slots;
        }

        static void Need(Material m, float now)
        {
            if (m == null) return;
            foreach (int id in TexturesOf(m))
            {
                if (!m.HasTexture(id)) continue;
                var t = m.GetTexture(id);
                if (t == null || !byTexture.TryGetValue(t.GetInstanceID(), out var e)) continue;
                e.lastNeeded = now;
                if (!e.loaded && e.path != null) { e.loaded = true; toLoad.Enqueue(e); }
            }
        }

        static IEnumerator Watch()
        {
            var wait = new WaitForSecondsRealtime(0.25f);
            UnlockableSuit[] rack = new UnlockableSuit[0]; float rackAt = -10f;
            while (true)
            {
                yield return toLoad.Count > 0 ? null : wait;
                if (!Active || depth > 0) continue;
                var sor = StartOfRound.Instance;
                if (sor == null || sor.unlockablesList == null) continue;
                try
                {
                    if (files == null) IndexFiles();
                    float now = Time.realtimeSinceStartup;
                    var list = sor.unlockablesList.unlockables;
                    if (now - rackAt > 1f) { rack = UnityEngine.Object.FindObjectsOfType<UnlockableSuit>(); rackAt = now; }
                    foreach (var s in rack)
                    {
                        if (s == null || s.suitRenderer == null || !s.suitRenderer.enabled || !s.gameObject.activeInHierarchy) continue;
                        Need(s.suitRenderer.sharedMaterial, now);
                        if (s.suitID >= 0 && s.suitID < list.Count) Need(list[s.suitID].suitMaterial, now);
                    }
                    foreach (var p in sor.allPlayerScripts)
                    {
                        if (p == null) continue;
                        if (p.currentSuitID >= 0 && p.currentSuitID < list.Count) Need(list[p.currentSuitID].suitMaterial, now);
                        if (p.thisPlayerModel != null) Need(p.thisPlayerModel.sharedMaterial, now);
                    }
                    if (toLoad.Count > 0) Load(toLoad.Dequeue());      // one a frame
                    else if (sor.inShipPhase)                             // bodies and mimics on a moon may still show a suit nobody wears
                        foreach (var e in byTexture.Values)
                            if (e.loaded && !e.stuck && now - e.lastNeeded > UnloadAfter) { Unload(e); break; }
                }
                catch (Exception e) { Plugin.Log.LogWarning("Lazy suits: " + e.Message); }
            }
        }

        static void Load(Entry e)
        {
            if (e.tex == null) { return; }
            var sw = Stopwatch.StartNew();
            bypass = true;
            try
            {
                ImageConversion.LoadImage(e.tex, File.ReadAllBytes(e.path), false);
                if (e.tex.isReadable) e.tex.Apply(true, !KeepReadable);   // true: the copy in main memory is dropped
            }
            catch (Exception x) { Plugin.Log.LogWarning("Lazy suits: could not load " + Path.GetFileName(e.path) + ": " + x.Message); }
            finally { bypass = false; }
            loads++; loadMs += sw.Elapsed.TotalMilliseconds;
            if (loads % 25 == 0) Plugin.Log.LogInfo($"Lazy suits: {loads} pictures loaded so far, {loadMs / loads:F0} ms each on average; {CountLoaded()} in memory of {byTexture.Count}.");
        }

        static void Unload(Entry e)
        {
            if (e.tex == null) return;
            bool readable = e.tex.isReadable;
            if (!readable && refillFailed) { e.stuck = true; return; }
            bool done = false;
            bypass = true;
            try
            {
                done = ImageConversion.LoadImage(e.tex, placeholder, false) && e.tex.width == PlaceholderSize;
                if (done && e.tex.isReadable) e.tex.Apply(true, false);
            }
            catch (Exception x) { Plugin.Log.LogWarning("Lazy suits: " + x.Message); }
            finally { bypass = false; }
            if (done) e.loaded = false;
            if (readable) return;
            // The first non-readable picture to be put back says whether this Unity can do it.
            if (done && !refillTried)
                Plugin.Log.LogInfo("Lazy suits: a picture with no second copy in memory was put back to its placeholder; pictures keep no second copy.");
            refillTried = true;
            if (done) return;
            e.stuck = true;
            refillFailed = true;
            Plugin.Log.LogWarning($"Lazy suits: a picture with no second copy in memory could not be put back to its placeholder. Pictures loaded from now on keep their second copy (as before 0.3.3); the {CountNonReadable()} loaded without one stay loaded until the lobby ends.");
        }

        static int CountLoaded() { int n = 0; foreach (var e in byTexture.Values) if (e.loaded) n++; return n; }
        static int CountNonReadable() { int n = 0; foreach (var e in byTexture.Values) if (e.loaded && e.tex != null && !e.tex.isReadable) n++; return n; }

        /// <summary>For other mods: the suit pictures on this material are decoded now (blocking) if they were held back.</summary>
        internal static void EnsureLoaded(Material m)
        {
            if (m == null || !Active) return;
            if (files == null) IndexFiles();
            foreach (int id in TexturesOf(m))
            {
                if (!m.HasTexture(id)) continue;
                var t = m.GetTexture(id);
                if (t != null && byTexture.TryGetValue(t.GetInstanceID(), out var e) && !e.loaded && e.path != null) { e.loaded = true; e.lastNeeded = Time.realtimeSinceStartup; Load(e); }
            }
        }
    }
}
