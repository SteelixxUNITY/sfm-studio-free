// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System;
using System.Collections.Generic;
using UnityEngine;

namespace SfmStudio
{
    /// <summary>
    /// One SFM Studio tab that lives outside the Free window: the Eyes / VRChat DLLs and the Pro package register these (PARTICLES, EYES,
    /// SCENE FX, ANIMATION, VRCHAT, MAPS) with <see cref="SfmStudioPages.Register"/>. Without Pro those tabs show
    /// the "Pro feature" panel instead. The helpers below are the window's own layout tools.
    /// </summary>
    internal abstract class SfmStudioPage
    {
        internal SfmStudioWindow Window;

        /// <summary>The tab name this page fills, exactly as in the window's tab strip (e.g. "EYES").</summary>
        public abstract string Tab { get; }

        /// <summary>True when the page draws its own scroll area (the window won't wrap it in one).</summary>
        public virtual bool OwnScroll { get { return false; } }

        /// <summary>True for a tab that needs no Pro key (EYES, and VRCHAT's avatar converter, since 1.0.31).</summary>
        public virtual bool IsFree { get { return false; } }

        public virtual void Enable() { }
        public virtual void Disable() { }

        /// <summary>Called every editor frame; return true to repaint. <paramref name="active"/> = this tab is showing.</summary>
        public virtual bool Tick(bool active) { return false; }

        public abstract void OnGUI();

        /// <summary>The SFM game folder changed (Settings > Auto Detect / Browse).</summary>
        public virtual void OnGameDirChanged() { }

        /// <summary>Extra rows in Settings > SOURCE FILMMAKER LINK.</summary>
        public virtual void DrawLinkSettings() { }

        /// <summary>Extra rows in Settings > IMPORT.</summary>
        public virtual void DrawImportSettings() { }

        // ------------------------------------------------------------------ window helpers

        protected Rect position { get { return Window.position; } }
        protected string statusMessage { get { return Window.statusMessage; } set { Window.statusMessage = value; } }
        protected void Repaint() { Window.Repaint(); }
        protected void Columns(Action left, Action right) { Window.Columns(left, right); }
        protected void Actions(params SfmStudioWindow.Act[] acts) { Window.Actions(acts); }
        protected static SfmStudioWindow.Act A(string label, string tip, Action action, bool primary = false, bool enabled = true)
        {
            return SfmStudioWindow.A(label, tip, action, primary, enabled);
        }
        protected void Defer(string label, Action action) { Window.Defer(label, action); }
        protected static void Hint(string text) { SfmStudioWindow.Hint(text); }
        protected void Run(string menuPath) { Window.Run(menuPath); }
        protected void DrawConnectSection() { Window.DrawConnectSection(); }
        protected static T[] FindObjectsOfType<T>() where T : UnityEngine.Object { return UnityEngine.Object.FindObjectsOfType<T>(); }
        protected static T[] FindObjectsOfType<T>(bool includeInactive) where T : UnityEngine.Object { return UnityEngine.Object.FindObjectsOfType<T>(includeInactive); }
    }

    /// <summary>The registry the Pro package adds its tabs to when it loads.</summary>
    internal static class SfmStudioPages
    {
        private static readonly List<Func<SfmStudioPage>> factories = new List<Func<SfmStudioPage>>();

        public static int Count { get { return factories.Count; } }

        public static void Register(Func<SfmStudioPage> factory)
        {
            if (factory != null) factories.Add(factory);
        }

        internal static List<SfmStudioPage> Create()
        {
            List<SfmStudioPage> list = new List<SfmStudioPage>();
            foreach (Func<SfmStudioPage> f in factories)
            {
                try { SfmStudioPage page = f(); if (page != null) list.Add(page); }
                catch (Exception e) { Debug.LogException(e); }
            }
            return list;
        }
    }
}
