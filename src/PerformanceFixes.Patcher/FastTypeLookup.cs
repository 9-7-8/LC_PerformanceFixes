using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Mono.Cecil;

namespace PerformanceFixes.Patcher
{
    /// <summary>A preloader patcher, so it is in place before any plugin's Awake. It changes no game assembly.
    /// Fast type lookups: Harmony's AccessTools.TypeByName walks every type of every loaded assembly on each call (and
    /// twice when the type isn't there). Mods call it for soft dependencies, often for types that don't exist. This keeps one
    /// answer per name and asks each assembly for the name directly. Results are the same: the first type whose full name
    /// matches, else the first whose short name matches, else null.</summary>
    public static class Entry
    {
        // The main plugin's settings file: the patcher's one setting lives in it with the others.
        const string ConfigFileName = "nine78.performancefixes.cfg";
        const string HarmonyId = "nine78.performancefixes.patcher";

        /// <summary>What BepInEx asks every preloader patcher for: the assemblies to change. None.</summary>
        public static IEnumerable<string> TargetDLLs { get; } = new string[0];
        /// <summary>Required by BepInEx; never called, as no assembly is asked for.</summary>
        public static void Patch(AssemblyDefinition _) { }

        /// <summary>For the main plugin's one log line: searches answered.</summary>
        public static int Calls;
        /// <summary>For the main plugin's one log line: seconds spent answering.</summary>
        public static double Seconds;
        /// <summary>For the main plugin's one log line: how often the full type list was needed.</summary>
        public static int Walks;

        static readonly ManualLogSource Log = Logger.CreateLogSource("978's Performance Fixes (patcher)");
        static readonly object gate = new object();
        static bool on;
        // Answers already given.
        static readonly Dictionary<string, Type> found = new Dictionary<string, Type>(StringComparer.Ordinal);
        // Names that weren't found, kept only until the next assembly loads: the type can arrive with it.
        static readonly HashSet<string> missed = new HashSet<string>(StringComparer.Ordinal);
        static int assemblyLoads, missedAt;
        // The full type list by short name, built only when a short-name search needs it.
        static readonly Dictionary<string, Type> byShort = new Dictionary<string, Type>(StringComparer.Ordinal);
        static readonly HashSet<Assembly> indexed = new HashSet<Assembly>();
        static readonly Queue<Assembly> pending = new Queue<Assembly>();
        static readonly Stopwatch watch = new Stopwatch();

        /// <summary>BepInEx calls this once, after patching, before the game starts and long before the chainloader.</summary>
        public static void Finish()
        {
            try
            {
                var cfg = new ConfigFile(Path.Combine(Paths.ConfigPath, ConfigFileName), true);
                on = cfg.Bind("Start-up", "Fast type lookups", true,
                    "Speeds up Harmony's type-by-name search, which many mods use while loading. Off: Harmony's own search. Needs a restart.").Value;
                if (!on) return;
                AppDomain.CurrentDomain.AssemblyLoad += (_, e) => { lock (gate) { pending.Enqueue(e.LoadedAssembly); assemblyLoads++; } };
                var target = typeof(AccessTools).GetMethod("TypeByName", new[] { typeof(string) });
                new Harmony(HarmonyId).Patch(target, prefix: new HarmonyMethod(typeof(Entry), nameof(TypeByNamePrefix)));
                Log.LogInfo("Fast type lookups: on.");
            }
            catch (Exception e) { Log.LogWarning("Fast type lookups could not be set up; Harmony's own search is used. " + e.Message); on = false; }
        }

        static void Add(Assembly a)
        {
            if (a == null || !indexed.Add(a)) return;
            Type[] types;
            try { types = a.GetTypes(); }
            catch (ReflectionTypeLoadException e) { types = e.Types; }
            catch { return; }   // an assembly that can't list its types has none to offer
            if (types == null) return;
            foreach (var t in types)
            {
                if (t == null) continue;
                string name = t.Name;
                if (name != null && !byShort.ContainsKey(name)) byShort[name] = t;      // first one wins, as in Harmony's search
            }
        }

        // AccessTools.TypeByName: Harmony's search walks every type of every assembly on each call; this answers first.
        static bool TypeByNamePrefix(string name, ref Type __result)
        {
            if (!on || string.IsNullOrEmpty(name)) return true;
            try
            {
                lock (gate)
                {
                    watch.Restart(); Calls++;
                    try { __result = Find(name); } finally { Seconds += watch.Elapsed.TotalSeconds; }
                }
                return false;     // not found is null, as with Harmony (which would also log a warning)
            }
            catch { return true; }    // anything odd: let Harmony do it
        }

        static Type Find(string name)
        {
            if (found.TryGetValue(name, out var hit)) return hit;
            if (missedAt != assemblyLoads) { missed.Clear(); missedAt = assemblyLoads; }
            else if (missed.Contains(name)) return null;
            // Harmony tries Type.GetType first: assembly-qualified names and core types resolve there.
            var t = Type.GetType(name, false);
            // Then the first type whose full name matches, in assembly load order. Asking each assembly for the name is a
            // table lookup; it does not make the runtime load every type of every mod, which is what made the search slow.
            if (t == null)
                foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
                {
                    try { t = a.GetType(name, false); } catch { t = null; }   // an assembly that can't answer doesn't have it
                    if (t != null) break;
                }
            // Last, Harmony matches the short name (no namespace) of any type. Only a name without a dot can match that
            // way, and only then is the full list of types needed. It is built once and each new assembly added once.
            if (t == null && name.IndexOf('.') < 0)
            {
                if (Walks++ == 0) foreach (var a in AppDomain.CurrentDomain.GetAssemblies()) Add(a);
                while (pending.Count > 0) Add(pending.Dequeue());
                byShort.TryGetValue(name, out t);
            }
            if (t != null) found[name] = t; else missed.Add(name);
            return t;
        }
    }
}
