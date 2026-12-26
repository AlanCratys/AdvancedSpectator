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
/// - CullFactory off-screen reveal camera opt-out (CameraCullingOptions.SkipCulling)
/// - FOV Adjust live first-person FOV inheritance when FirstPersonFov == 0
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

    private static bool cullFactoryChecked;
    private static bool hasCullFactory;
    private static Type cfCameraOptionsType;
    private static PropertyInfo cfSkipCullingProp;

    private static bool fovAdjustChecked;
    private static bool hasFovAdjust;
    private static FieldInfo fovAdjustLiveField;
    private static FieldInfo fovAdjustConfigField;

    internal static bool HasSpectateEnemies
    {
        get
        {
            EnsureSpectateEnemies();
            return hasSpectateEnemies;
        }
    }

    internal static bool HasCullFactory
    {
        get
        {
            EnsureCullFactory();
            return hasCullFactory;
        }
    }

    internal static void MarkCullFactorySkipCulling(Camera cam)
    {
        if (!cam) return;
        EnsureCullFactory();
        if (!hasCullFactory || cfCameraOptionsType == null || cfSkipCullingProp == null) return;
        try
        {
            var comp = cam.gameObject.GetComponent(cfCameraOptionsType)
                ?? cam.gameObject.AddComponent(cfCameraOptionsType);
            if (comp != null)
                cfSkipCullingProp.SetValue(comp, true);
        }
        catch
        {
            // Never fail rendering if CullFactory internal API changes.
        }
    }

    internal static bool TryGetFovAdjustFov(out float fov)
    {
        fov = 0f;
        EnsureFovAdjust();
        if (!hasFovAdjust) return false;
        try
        {
            if (fovAdjustLiveField != null)
            {
                float live = (float)fovAdjustLiveField.GetValue(null);
                if (float.IsFinite(live) && live >= 45f && live <= 130f)
                {
                    fov = Mathf.Clamp(live, 45f, 115f);
                    return true;
                }
            }
            if (fovAdjustConfigField != null
                && fovAdjustConfigField.GetValue(null) is ConfigEntry<float> cfg
                && float.IsFinite(cfg.Value) && cfg.Value >= 45f && cfg.Value <= 130f)
            {
                fov = Mathf.Clamp(cfg.Value, 45f, 115f);
                return true;
            }
        }
        catch
        {
            // Ignore reflection errors from unknown FOV Adjust forks.
        }
        return false;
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

    private static void EnsureCullFactory()
    {
        if (cullFactoryChecked) return;
        cullFactoryChecked = true;
        try
        {
            if (!Chainloader.PluginInfos.TryGetValue("com.fumiko.CullFactory", out var info) || info?.Instance == null)
                return;

            var asm = info.Instance.GetType().Assembly;
            cfCameraOptionsType = asm.GetType("CullFactory.Behaviours.API.CameraCullingOptions");
            cfSkipCullingProp = cfCameraOptionsType?.GetProperty("SkipCulling", BindingFlags.Public | BindingFlags.Instance)
                ?? cfCameraOptionsType?.GetProperty("skipCulling", BindingFlags.Public | BindingFlags.Instance);
            hasCullFactory = true;
        }
        catch
        {
            hasCullFactory = false;
        }
    }

    private static void EnsureFovAdjust()
    {
        if (fovAdjustChecked) return;
        fovAdjustChecked = true;
        try
        {
            if (!Chainloader.PluginInfos.TryGetValue("Rozebud.FovAdjust", out var info) || info?.Instance == null)
                return;

            var asm = info.Instance.GetType().Assembly;
            const BindingFlags pubStat = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
            var patchesType = asm.GetType("FovAdjust.PlayerControllerBPatches");
            fovAdjustLiveField = patchesType?.GetField("newTargetFovBase", pubStat);
            var baseType = asm.GetType("FovAdjust.FovAdjustBase");
            fovAdjustConfigField = baseType?.GetField("configFov", pubStat);
            hasFovAdjust = fovAdjustLiveField != null || fovAdjustConfigField != null;
        }
        catch
        {
            hasFovAdjust = false;
        }
    }
}
