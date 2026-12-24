using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PerformanceFixes
{
    /// <summary>Texture cap. Half and Quarter set Unity's global mipmap limit: every mipmapped texture is uploaded without
    /// its largest one or two mip levels (measured 2026-12-24 on a 379-mod pack: Half, 10,887 to 8,148 MB in the ship).
    /// Max1024 uses the same limit of one level but marks every texture of 1024 px or less to ignore it, so only textures
    /// larger than 1024 px are halved (2048 becomes 1024, 4096 becomes 2048). Textures without mipmaps (fonts, most UI) and
    /// textures mods make at run time are not affected by Unity's limit.</summary>
    static class TextureCap
    {
        const int Keep = 1024;
        static bool touched;
        static readonly HashSet<int> seen = new HashSet<int>();
        static readonly List<Texture2D> exempted = new List<Texture2D>();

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
            int want = Plugin.TextureCapSetting.Value switch { TextureCapLevel.Half => 1, TextureCapLevel.Max1024 => 1, TextureCapLevel.Quarter => 2, _ => 0 };
            if (want == 0 && !touched) return;   // Off and never set by us: leave the game's value alone
            var sw = System.Diagnostics.Stopwatch.StartNew();
            int n = 0;
            if (Selective) n = Exempt();          // before the limit goes on, so small textures are never reloaded smaller
            else if (exempted.Count > 0) Unexempt();
            if (QualitySettings.globalTextureMipmapLimit != want)
            {
                QualitySettings.globalTextureMipmapLimit = want;
                touched = want != 0;
                Plugin.Log.LogInfo($"Texture cap {Plugin.TextureCapSetting.Value}: applied in {sw.Elapsed.TotalSeconds:0.00} s ({why})" + (Selective ? $"; {exempted.Count:N0} textures of {Keep} px or less keep their size." : "."));
            }
            else if (n > 0 && sw.Elapsed.TotalSeconds > 0.05)
                Plugin.Log.LogInfo($"Texture cap {Plugin.TextureCapSetting.Value}: {n:N0} new small textures keep their size, {sw.Elapsed.TotalSeconds:0.00} s ({why}).");
        }

        /// <summary>Marks every new mipmapped texture of 1024 px or less to ignore the limit. Returns how many.</summary>
        static int Exempt()
        {
            int n = 0;
            foreach (var t in Resources.FindObjectsOfTypeAll<Texture2D>())
            {
                if (t == null || !seen.Add(t.GetInstanceID())) continue;
                if (t.mipmapCount <= 1 || t.width > Keep || t.height > Keep || t.ignoreMipmapLimit) continue;
                try { t.ignoreMipmapLimit = true; exempted.Add(t); n++; } catch { }
            }
            return n;
        }

        static void Unexempt()
        {
            foreach (var t in exempted) if (t != null) try { t.ignoreMipmapLimit = false; } catch { }
            exempted.Clear(); seen.Clear();
        }

        // Textures keep arriving (bundles finishing in the background, moons, monsters): look again every few seconds.
        static IEnumerator Watch()
        {
            var wait = new WaitForSecondsRealtime(4f);
            while (true)
            {
                yield return wait;
                if (Selective && touched) Apply("new textures");
            }
        }
    }

    public enum TextureCapLevel { Off, Max1024, Half, Quarter }
}
