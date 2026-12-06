// SeneaL API (weiche Abhaengigkeit "seneaL.valheim.api"), wie beim PoV Recycler: alles, was SeneaL-Typen beruehrt, steht
// in SeneaLApi und wird nur aufgerufen, wenn das Plugin geladen ist; so laedt der Brunnen auch ohne SeneaL.
// Theme: Themes.Sprite(ThemePart), Themes.Font(ThemeFont), Themes.TryColor(ThemeColor), Themes.PixelsPerUnit, Themes.Changed.
using System;
using BepInEx.Bootstrap;
using SeneaL.API;
using TMPro;
using UnityEngine;

namespace Senfdeckel.PoVMirrorWell
{
    static class Bridge
    {
        public const string ApiGuid = "seneaL.valheim.api";
        static int has = -1;

        public static bool HasApi
        {
            get
            {
                if (has < 0) has = Chainloader.PluginInfos.ContainsKey(ApiGuid) ? 1 : 0;
                return has == 1;
            }
        }

        public static bool HasTheme
        {
            get
            {
                if (!HasApi) return false;
                try { return SeneaLApi.HasTheme(); }
                catch (Exception e) { PoVMirrorWellPlugin.WarnOnce("theme", "SeneaL-Theme nicht lesbar: " + e.Message); return false; }
            }
        }

        public static Sprite Part(string name)
        {
            if (!HasApi) return null;
            try { return SeneaLApi.Part(name); } catch { return null; }
        }

        public static TMP_FontAsset Font(string name)
        {
            if (!HasApi) return null;
            try { return SeneaLApi.Font(name); } catch { return null; }
        }

        // Phosphor-Symbol aus SeneaLs Theme (z. B. "x" fuer Schliessen).
        public static Sprite Icon(string name)
        {
            if (!HasApi) return null;
            try { return SeneaLApi.Icon(name); } catch { return null; }
        }

        public static bool Color(string name, out Color c)
        {
            c = UnityEngine.Color.white;
            if (!HasApi) return false;
            try { return SeneaLApi.TryColor(name, out c); } catch { return false; }
        }

        public static float PixelsPerUnit
        {
            get
            {
                if (!HasApi) return 100f;
                try { return SeneaLApi.Ppu(); } catch { return 100f; }
            }
        }

        public static void OnThemeChanged(Action a)
        {
            if (!HasApi) return;
            try { SeneaLApi.OnChanged(a); } catch { }
        }
    }

    static class SeneaLApi
    {
        public static bool HasTheme() { return Api.Has("theme") && Themes.HasProvider; }

        public static Sprite Part(string name) { return Themes.Sprite((ThemePart)Enum.Parse(typeof(ThemePart), name)); }

        public static TMP_FontAsset Font(string name) { return Themes.Font((ThemeFont)Enum.Parse(typeof(ThemeFont), name)); }

        public static Sprite Icon(string name) { return Themes.Icon(name); }

        public static bool TryColor(string name, out Color c) { return Themes.TryColor((ThemeColor)Enum.Parse(typeof(ThemeColor), name), out c); }

        public static float Ppu() { return Themes.PixelsPerUnit; }

        public static void OnChanged(Action a) { Themes.Changed += a; }
    }
}
