using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace PerformanceFixes
{
    /// <summary>The landing "loading" banner (and what other mods write into it, such as LoadingInfo's list of players who
    /// have loaded) moves to a strip at the top of the screen, stops darkening the screen, and hides while another menu is
    /// up (Esc menu, terminal, Ship Arcade's screen), so the ship stays usable while a moon loads. Nothing about when the
    /// game shows or hides the banner is changed: this only repositions the object after the game's animator has run.</summary>
    class LoadingBanner : MonoBehaviour
    {
        const float Margin = 14f;          // canvas units from the top edge
        const float Scale = 0.6f;
        const float PlacedWithin = 0.5f;   // canvas units: closer than this to the wanted place is left alone
        const float ArcadeCheckSeconds = 0.25f;
        const string ArcadeOverlayName = "ShipArcadeOverlay";   // Ship Arcade's screen; active only while someone plays
        static readonly int IsLoading = Animator.StringToHash("IsLoading");

        RectTransform root, bg; CanvasGroup group; Graphic darken; RectTransform canvas;
        Vector3 homeScale; Vector2 homePos; bool placed, wasOn;
        GameObject arcade; float arcadeAt = -10f;
        readonly Vector3[] corners = new Vector3[4];

        internal static void Init()
        {
            var go = new GameObject("PerformanceFixes.LoadingBanner") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(go);
            go.AddComponent<LoadingBanner>();
        }

        bool Find()
        {
            var hud = HUDManager.Instance;
            if (hud == null || hud.LoadingScreen == null) return false;
            if (root != null) return true;
            root = hud.LoadingScreen.transform as RectTransform;
            if (root == null) return false;
            canvas = root.GetComponentInParent<Canvas>()?.rootCanvas.transform as RectTransform;
            var t = root.Find("TextBG"); bg = t as RectTransform;
            var d = root.Find("DarkenScreen"); darken = d != null ? d.GetComponent<Graphic>() : null;
            group = root.GetComponent<CanvasGroup>(); if (group == null) group = root.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false; group.interactable = false;
            homeScale = root.localScale; homePos = root.anchoredPosition; placed = false;
            return canvas != null;
        }

        bool OtherMenuUp()
        {
            var p = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
            if (p != null && (p.inTerminalMenu || p.inSpecialMenu || (p.quickMenuManager != null && p.quickMenuManager.isMenuOpen))) return true;
            float now = Time.realtimeSinceStartup;
            if (now - arcadeAt > ArcadeCheckSeconds) { arcadeAt = now; arcade = GameObject.Find(ArcadeOverlayName); }
            return arcade != null && arcade.activeInHierarchy;
        }

        // After the animator: it moves and scales the banner every frame while it plays.
        void LateUpdate()
        {
            try
            {
                if (!Find()) return;
                // only while the game says it is loading: when it isn't, the banner is the game's to put away
                bool loading = false; try { loading = HUDManager.Instance.LoadingScreen.GetBool(IsLoading); } catch { }   // an animator that can't answer counts as not loading
                bool on = Plugin.BannerSetting.Value && loading;
                if (!on)
                {
                    if (wasOn) { root.localScale = homeScale; root.anchoredPosition = homePos; group.alpha = 1f; if (darken != null) darken.enabled = true; wasOn = false; placed = false; }
                    return;
                }
                wasOn = true;
                if (darken != null && darken.enabled) darken.enabled = false;
                group.alpha = OtherMenuUp() ? 0f : 1f;
                root.localScale = homeScale * Scale;
                // put the top of the banner's background just under the top of the screen
                var box = bg != null ? bg : root;
                box.GetWorldCorners(corners);
                float top = Mathf.Max(canvas.InverseTransformPoint(corners[1]).y, canvas.InverseTransformPoint(corners[2]).y);
                float want = canvas.rect.yMax - Margin;
                float delta = want - top;
                if (Mathf.Abs(delta) > PlacedWithin)
                {
                    var world = canvas.TransformVector(new Vector3(0, delta, 0));
                    root.position += world;
                    if (!placed) { placed = true; Plugin.Log.LogInfo("Loading banner: moved to the top of the screen."); }
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Loading banner: " + e.Message); enabled = false; }
        }
    }
}
