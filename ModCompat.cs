// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Reflection;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using UnityEngine;

namespace AlanTeam.Watch;

/// <summary>
/// Cached, zero-hot-path-reflection adapters for optional third-party mods:
/// - AntiCheat host one-vote early departure detection (via public BepInEx ConfigEntry lookup)
/// - SpectateEnemies mode / config menu state detection (one-time reflection cache, no-op when absent)
/// </summary>
internal static class ModCompat
{
    private static bool antiCheatChecked;
    private static ConfigEntry<bool> antiCheatOnlyOneVote;

    private static bool spectateEnemiesChecked;
    private static bool hasSpectateEnemies;
    private static FieldInfo seInstanceField;
    private static FieldInfo seActiveField;
    private static MethodInfo seIsMenuOpenMethod;

    internal static bool HasSpectateEnemies
    {
        get
        {
            EnsureSpectateEnemies();
            return hasSpectateEnemies;
        }
    }

    internal static bool IsAntiCheatHostOneVote(StartOfRound round)
    {
        if (!round || !round.IsHost) return false;
        if (!antiCheatChecked)
        {
            antiCheatChecked = true;
            try
            {
                foreach (var info in Chainloader.PluginInfos.Values)
                {
                    var cfg = info?.Instance?.Config;
                    if (cfg != null && cfg.TryGetEntry("ShipSetting", "OnlyOneVote", out ConfigEntry<bool> entry))
                    {
                        antiCheatOnlyOneVote = entry;
                        break;
                    }
                }
            }
            catch
            {
                antiCheatOnlyOneVote = null;
            }
        }
        return antiCheatOnlyOneVote != null && antiCheatOnlyOneVote.Value;
    }

    internal static bool TryGetSpectateEnemiesState(out bool spectatingEnemies, out bool menuOpen)
    {
        spectatingEnemies = false;
        menuOpen = false;
        EnsureSpectateEnemies();
        if (!hasSpectateEnemies) return false;

        try
        {
            object inst = seInstanceField?.GetValue(null);
            if (inst == null) return false;
            if (inst is UnityEngine.Object uo && !uo) return false;
            if (seActiveField != null) spectatingEnemies = (bool)seActiveField.GetValue(inst);
            if (seIsMenuOpenMethod != null) menuOpen = (bool)seIsMenuOpenMethod.Invoke(inst, null);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static void EnsureSpectateEnemies()
    {
        if (spectateEnemiesChecked) return;
        spectateEnemiesChecked = true;
        try
        {
            if (!Chainloader.PluginInfos.TryGetValue("SpectateEnemy", out var info) || info?.Instance == null)
                return;

            var asm = info.Instance.GetType().Assembly;
            var type = asm.GetType("SpectateEnemy.SpectateEnemies");
            if (type == null) return;

            const BindingFlags any = BindingFlags.Public | BindingFlags.NonPublic;
            seInstanceField = type.GetField("Instance", any | BindingFlags.Static);
            seActiveField = type.GetField("SpectatingEnemies", any | BindingFlags.Instance);
            seIsMenuOpenMethod = type.GetMethod("IsMenuOpen", any | BindingFlags.Instance, null, Type.EmptyTypes, null);
            hasSpectateEnemies = seInstanceField != null && seActiveField != null;
        }
        catch
        {
            hasSpectateEnemies = false;
        }
    }
}
