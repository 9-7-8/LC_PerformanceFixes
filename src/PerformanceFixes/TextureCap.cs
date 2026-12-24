using UnityEngine;
using UnityEngine.SceneManagement;

namespace PerformanceFixes
{
    /// <summary>Loads every mipmapped texture at half (or quarter) size. Measured 2026-12-24 on a 379-mod pack: Half
    /// lowered the game's commit by 2.7 GB in the ship (10,887 to 8,148 MB); it reverses when turned off. Textures without mipmaps
    /// (fonts, most UI) and textures mods make at run time are not affected by Unity's limit.</summary>
    static class TextureCap
    {
        static bool touched;

        internal static void Init()
        {
            Plugin.TextureCapSetting.SettingChanged += (_, __) => Apply("setting changed");
            SceneManager.sceneLoaded += (s, m) => Apply("scene " + s.name);
            Apply("start");
        }

        static void Apply(string why)
        {
            int want = Plugin.TextureCapSetting.Value switch { TextureCapLevel.Half => 1, TextureCapLevel.Quarter => 2, _ => 0 };
            if (want == 0 && !touched) return;   // Off and never set by us: leave the game's value alone
            if (QualitySettings.globalTextureMipmapLimit == want) return;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            QualitySettings.globalTextureMipmapLimit = want;
            touched = want != 0;
            Plugin.Log.LogInfo($"Texture cap {Plugin.TextureCapSetting.Value}: applied in {sw.Elapsed.TotalSeconds:0.00} s ({why}).");
        }
    }

    public enum TextureCapLevel { Off, Half, Quarter }
}
