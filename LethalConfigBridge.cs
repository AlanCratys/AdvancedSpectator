// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AlanTeam.Watch;

internal static class LethalConfigBridge
{
    internal const string LethalConfigGuid = "ainavt.lc.lethalconfig";

    private const string SectionViewZh = "01 观战视图";
    private const string SectionChatZh = "02 观战聊天";
    private const string SectionKeysZh = "03 按键绑定";

    private const string SectionViewEn = "01 Spectator View";
    private const string SectionChatEn = "02 Spectator Chat";
    private const string SectionKeysEn = "03 Keybinds";

    private static readonly HashSet<string> DefaultCollapsedSections = new(StringComparer.Ordinal)
    {
        SectionKeysZh,
        SectionKeysEn,
    };

    private static bool registered;
    private static bool foldHookInstalled;

    internal static bool TryPeekOrphan(ConfigFile config, string section, string key, out string rawValue)
    {
        rawValue = string.Empty;
        if (config == null) return false;
        try
        {
            PropertyInfo prop = FindProperty(typeof(ConfigFile), "OrphanedEntries");
            if (prop?.GetValue(config) is IDictionary<ConfigDefinition, string> orphans
                && orphans.TryGetValue(new ConfigDefinition(section, key), out string val)
                && val != null)
            {
                rawValue = val;
                return true;
            }
        }
        catch
        {
        }
        return false;
    }

    internal static void TryRegister(
        Harmony harmony,
        bool zh,
        ConfigEntry<bool> china,
        ConfigEntry<bool> hudOn,
        ConfigEntry<bool> reportOn,
        ConfigEntry<bool> cameras,
        ConfigEntry<bool> autoTrackIndoors,
        ConfigEntry<bool> darknessLift,
        ConfigEntry<float> darknessStrength,
        ConfigEntry<bool> indoorCutaway,
        ConfigEntry<bool> localReveal,
        ConfigEntry<bool> foregroundBlur,
        ConfigEntry<int> followResponse,
        ConfigEntry<float> firstPersonFov,
        ConfigEntry<bool> pictures,
        ConfigEntry<bool> chatOn,
        ConfigEntry<bool> chatPopup,
        ConfigEntry<Key> keyTrack,
        ConfigEntry<Key> keyPov,
        ConfigEntry<Key> keyFilm,
        ConfigEntry<Key> keyNative,
        ConfigEntry<Key> keyPrev,
        ConfigEntry<Key> keyNext,
        ConfigEntry<Key> keyCards,
        ManualLogSource logger = null)
    {
        if (registered) return;
        if (!Chainloader.PluginInfos.TryGetValue(LethalConfigGuid, out var info) || info?.Instance == null)
            return;

        try
        {
            Assembly lcAsm = info.Instance.GetType().Assembly;
            Type managerType = GetType(lcAsm, "LethalConfig.LethalConfigManager");
            Type baseItemType = GetType(lcAsm, "LethalConfig.ConfigItems.BaseConfigItem");
            if (managerType == null || baseItemType == null) return;

            MethodInfo addConfigItem = managerType.GetMethod(
                "AddConfigItem",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static,
                null,
                new[] { baseItemType, typeof(Assembly) },
                null);
            if (addConfigItem == null) return;

            Assembly pluginAssembly = typeof(Plugin).Assembly;
            string secView = zh ? SectionViewZh : SectionViewEn;
            string secChat = zh ? SectionChatZh : SectionChatEn;
            string secKeys = zh ? SectionKeysZh : SectionKeysEn;

            // 01 Spectator View / 01 观战视图
            AddBool(lcAsm, addConfigItem, pluginAssembly, china, secView, zh ? "中文界面" : "Chinese UI", UiCompat.GetConfigDescription("Chinese", zh), requiresRestart: true);
            AddBool(lcAsm, addConfigItem, pluginAssembly, hudOn, secView, zh ? "观战卡片面板" : "Spectator Cards", UiCompat.GetConfigDescription("Cards", zh), requiresRestart: false);
            AddBool(lcAsm, addConfigItem, pluginAssembly, reportOn, secView, zh ? "动态结算报告" : "Animated Round Report", UiCompat.GetConfigDescription("Report", zh), requiresRestart: false);
            AddBool(lcAsm, addConfigItem, pluginAssembly, cameras, secView, zh ? "自定义观战镜头" : "Custom Cameras", UiCompat.GetConfigDescription("Cameras", zh), requiresRestart: false);
            AddBool(lcAsm, addConfigItem, pluginAssembly, autoTrackIndoors, secView, zh ? "室内自动切跟拍" : "Auto Indoor Tracking", UiCompat.GetConfigDescription("AutoTrackIndoors", zh), requiresRestart: false);
            AddBool(lcAsm, addConfigItem, pluginAssembly, darknessLift, secView, zh ? "室内暗部提亮" : "Indoor Darkness Lift", UiCompat.GetConfigDescription("DarknessLift", zh), requiresRestart: false);
            AddFloatSlider(lcAsm, addConfigItem, pluginAssembly, darknessStrength, 0f, 2.5f, secView, zh ? "暗部提亮强度" : "Darkness Lift Strength", UiCompat.GetConfigDescription("DarknessLiftStrength", zh), requiresRestart: false);
            AddBool(lcAsm, addConfigItem, pluginAssembly, indoorCutaway, secView, zh ? "室内遮挡透视兜底" : "Indoor Occlusion Cutaway", UiCompat.GetConfigDescription("IndoorCutaway", zh), requiresRestart: false);
            AddBool(lcAsm, addConfigItem, pluginAssembly, localReveal, secView, zh ? "局部透视窗" : "Local Reveal Window", UiCompat.GetConfigDescription("LocalReveal", zh), requiresRestart: false);
            AddBool(lcAsm, addConfigItem, pluginAssembly, foregroundBlur, secView, zh ? "遮挡边缘柔化" : "Foreground Rim Blur", UiCompat.GetConfigDescription("ForegroundBlur", zh), requiresRestart: false);
            AddIntSlider(lcAsm, addConfigItem, pluginAssembly, followResponse, 0, 2, secView, zh ? "镜头跟随响应" : "Camera Follow Response", UiCompat.GetConfigDescription("FollowResponse", zh), requiresRestart: false);
            AddFloatSlider(lcAsm, addConfigItem, pluginAssembly, firstPersonFov, 0f, 110f, secView, zh ? "第一人称视野角 (FOV)" : "First-Person FOV", UiCompat.GetConfigDescription("FirstPersonFov", zh), requiresRestart: false);
            AddBool(lcAsm, addConfigItem, pluginAssembly, pictures, secView, zh ? "加载 Steam 头像" : "Steam Avatars", UiCompat.GetConfigDescription("SteamAvatars", zh), requiresRestart: true);

            // 02 Spectator Chat / 02 观战聊天
            AddBool(lcAsm, addConfigItem, pluginAssembly, chatOn, secChat, zh ? "启用观战聊天" : "Enable Spectator Chat", UiCompat.GetConfigDescription("Enable", zh), requiresRestart: false);
            AddBool(lcAsm, addConfigItem, pluginAssembly, chatPopup, secChat, zh ? "新消息自动弹出" : "Popup On New Message", UiCompat.GetConfigDescription("Popup", zh), requiresRestart: false);

            // 03 Keybinds / 03 按键绑定 (default collapsed)
            AddEnum(lcAsm, addConfigItem, pluginAssembly, keyTrack, secKeys, zh ? "跟拍/监视模式键" : "Track Camera Key", UiCompat.GetConfigDescription("TrackCamera", zh), requiresRestart: false);
            AddEnum(lcAsm, addConfigItem, pluginAssembly, keyPov, secKeys, zh ? "第一人称视角键" : "First-Person Camera Key", UiCompat.GetConfigDescription("FirstPersonCamera", zh), requiresRestart: false);
            AddEnum(lcAsm, addConfigItem, pluginAssembly, keyFilm, secKeys, zh ? "电影运镜模式键" : "Cinematic Camera Key", UiCompat.GetConfigDescription("CinematicCamera", zh), requiresRestart: false);
            AddEnum(lcAsm, addConfigItem, pluginAssembly, keyNative, secKeys, zh ? "原版观战视角键" : "Vanilla Camera Key", UiCompat.GetConfigDescription("VanillaCamera", zh), requiresRestart: false);
            AddEnum(lcAsm, addConfigItem, pluginAssembly, keyPrev, secKeys, zh ? "上一个运镜风格键" : "Previous Style Key", UiCompat.GetConfigDescription("PreviousStyle", zh), requiresRestart: false);
            AddEnum(lcAsm, addConfigItem, pluginAssembly, keyNext, secKeys, zh ? "下一个运镜风格键" : "Next Style Key", UiCompat.GetConfigDescription("NextStyle", zh), requiresRestart: false);
            AddEnum(lcAsm, addConfigItem, pluginAssembly, keyCards, secKeys, zh ? "船员列表/选人键" : "Crew Cards / Picker Key", UiCompat.GetConfigDescription("ToggleCrewCards", zh), requiresRestart: false);

            ConfigureModMetadataAndSkipAutoGen(lcAsm, managerType, zh);
            InstallCollapseHook(lcAsm, harmony);
            registered = true;
            logger?.LogInfo("[Config] Registered AdvancedSpectator settings with LethalConfig.");
        }
        catch (Exception ex)
        {
            logger?.LogWarning($"[Config] LethalConfig integration skipped: {ex.Message}");
        }
    }

    private static void ConfigureModMetadataAndSkipAutoGen(Assembly lcAsm, Type managerType, bool zh)
    {
        PropertyInfo modsProp = managerType.GetProperty("Mods", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        if (modsProp?.GetValue(null) is not IDictionary mods || !mods.Contains(Plugin.Id))
            return;

        object mod = mods[Plugin.Id];
        if (mod == null) return;

        object modInfo = FindField(mod.GetType(), "ModInfo")?.GetValue(mod);
        if (modInfo != null)
        {
            FindProperty(modInfo.GetType(), "Description")?.SetValue(
                modInfo,
                zh
                    ? "Advanced Spectator — 自定义多机位观战镜头、观战卡片与选人面板、动态返航结算报告及观战聊天频道。"
                    : "Advanced Spectator — Custom multi-mode spectator cameras, crew cards & target picker, animated round reports, and spectator chat.");
        }

        if (FindField(mod.GetType(), "EntriesToSkipAutoGen")?.GetValue(mod) is IList skipList)
        {
            Type pathType = GetType(lcAsm, "LethalConfig.AutoConfig.ConfigEntryPath");
            ConstructorInfo pathCtor = pathType?.GetConstructor(
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
                null,
                new[] { typeof(string), typeof(string) },
                null);
            if (pathCtor != null)
                skipList.Add(pathCtor.Invoke(new object[] { "*", "*" }));
        }
    }

    private static void InstallCollapseHook(Assembly lcAsm, Harmony harmony)
    {
        if (foldHookInstalled || harmony == null) return;
        Type listType = GetType(lcAsm, "LethalConfig.MonoBehaviours.ConfigList");
        MethodInfo loadMethod = listType?.GetMethod("LoadConfigsForMod", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (loadMethod == null) return;

        harmony.Patch(
            loadMethod,
            postfix: new HarmonyMethod(typeof(LethalConfigBridge), nameof(LoadConfigsForModPostfix)));
        foldHookInstalled = true;
    }

    private static void LoadConfigsForModPostfix(object __instance, object __0)
    {
        if (__instance == null || __0 == null) return;
        try
        {
            object modInfo = FindField(__0.GetType(), "ModInfo")?.GetValue(__0);
            string guid = modInfo != null ? FindProperty(modInfo.GetType(), "Guid")?.GetValue(modInfo) as string : null;
            if (!string.Equals(guid, Plugin.Id, StringComparison.OrdinalIgnoreCase))
                return;

            Type listType = __instance.GetType();
            if (FindField(listType, "searchInputField")?.GetValue(__instance) is TMP_InputField searchField
                && !string.IsNullOrWhiteSpace(searchField.text))
                return;

            if (!IsSectionButtonsEnabled(listType.Assembly))
                return;

            if (listType.GetField("sectionButtons", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null) is not IList sectionButtons)
                return;

            IList disabledSections = listType.GetField("disabledSections", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null) as IList;

            for (int i = 0; i < sectionButtons.Count; i++)
            {
                object sb = sectionButtons[i];
                if (sb == null) continue;
                Type sbType = sb.GetType();
                string secName = FindField(sbType, "sectionName")?.GetValue(sb) as string;
                if (string.IsNullOrEmpty(secName) || !DefaultCollapsedSections.Contains(secName))
                    continue;

                if (FindField(sbType, "transformsInSection")?.GetValue(sb) is IList transforms)
                {
                    for (int t = 0; t < transforms.Count; t++)
                    {
                        if (transforms[t] is Transform tr && tr != null)
                            tr.gameObject.SetActive(false);
                    }
                }

                if (disabledSections != null && !disabledSections.Contains(secName))
                    disabledSections.Add(secName);

                if (FindField(sbType, "buttonText")?.GetValue(sb) is TMP_Text btnText && btnText != null)
                    btnText.text = MapCollapsedButtonLabel(btnText.text);
            }
        }
        catch
        {
        }
    }

    internal static string MapCollapsedButtonLabel(string currentLabel)
    {
        string trimmed = currentLabel?.Trim() ?? string.Empty;
        return trimmed switch
        {
            "隐藏" => "显示",
            "隱藏" => "顯示",
            "收起" => "展开",
            "显示" or "顯示" or "展开" or "展開" or "Show" => trimmed,
            _ => "Show",
        };
    }

    private static bool IsSectionButtonsEnabled(Assembly lcAsm)
    {
        try
        {
            Type cfgType = GetType(lcAsm, "LethalConfig.Configs");
            object entry = cfgType?.GetProperty("AddSectionButtons", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null);
            if (entry == null) return true;
            object val = FindProperty(entry.GetType(), "Value")?.GetValue(entry);
            return val is not bool b || b;
        }
        catch
        {
            return true;
        }
    }

    private static void AddBool(Assembly lcAsm, MethodInfo addConfigItem, Assembly pluginAssembly, ConfigEntry<bool> entry, string section, string name, string description, bool requiresRestart)
    {
        if (entry == null) return;
        object opts = CreateOptions(lcAsm, "LethalConfig.ConfigItems.Options.BoolCheckBoxOptions", section, name, description, requiresRestart);
        if (opts != null)
            AddWithOptions(lcAsm, addConfigItem, pluginAssembly, "LethalConfig.ConfigItems.BoolCheckBoxConfigItem", typeof(ConfigEntry<bool>), entry, opts);
    }

    private static void AddFloatSlider(Assembly lcAsm, MethodInfo addConfigItem, Assembly pluginAssembly, ConfigEntry<float> entry, float min, float max, string section, string name, string description, bool requiresRestart)
    {
        if (entry == null) return;
        object opts = CreateOptions(lcAsm, "LethalConfig.ConfigItems.Options.FloatSliderOptions", section, name, description, requiresRestart);
        if (opts == null) return;
        FindProperty(opts.GetType(), "Min")?.SetValue(opts, min);
        FindProperty(opts.GetType(), "Max")?.SetValue(opts, max);
        AddWithOptions(lcAsm, addConfigItem, pluginAssembly, "LethalConfig.ConfigItems.FloatSliderConfigItem", typeof(ConfigEntry<float>), entry, opts);
    }

    private static void AddIntSlider(Assembly lcAsm, MethodInfo addConfigItem, Assembly pluginAssembly, ConfigEntry<int> entry, int min, int max, string section, string name, string description, bool requiresRestart)
    {
        if (entry == null) return;
        object opts = CreateOptions(lcAsm, "LethalConfig.ConfigItems.Options.IntSliderOptions", section, name, description, requiresRestart);
        if (opts == null) return;
        FindProperty(opts.GetType(), "Min")?.SetValue(opts, min);
        FindProperty(opts.GetType(), "Max")?.SetValue(opts, max);
        AddWithOptions(lcAsm, addConfigItem, pluginAssembly, "LethalConfig.ConfigItems.IntSliderConfigItem", typeof(ConfigEntry<int>), entry, opts);
    }

    private static void AddEnum<TEnum>(Assembly lcAsm, MethodInfo addConfigItem, Assembly pluginAssembly, ConfigEntry<TEnum> entry, string section, string name, string description, bool requiresRestart)
        where TEnum : Enum
    {
        if (entry == null) return;
        Type genericType = GetType(lcAsm, "LethalConfig.ConfigItems.EnumDropDownConfigItem`1");
        object opts = CreateOptions(lcAsm, "LethalConfig.ConfigItems.Options.EnumDropDownOptions", section, name, description, requiresRestart);
        if (genericType == null || opts == null) return;

        Type itemType = genericType.MakeGenericType(typeof(TEnum));
        ConstructorInfo ctor = itemType.GetConstructor(new[] { typeof(ConfigEntry<TEnum>), opts.GetType() });
        if (ctor != null)
            addConfigItem.Invoke(null, new[] { ctor.Invoke(new object[] { entry, opts }), pluginAssembly });
    }

    private static object CreateOptions(Assembly lcAsm, string optsTypeName, string section, string name, string description, bool requiresRestart)
    {
        Type optsType = GetType(lcAsm, optsTypeName);
        if (optsType == null) return null;
        object opts = Activator.CreateInstance(optsType);
        if (opts == null) return null;
        FindProperty(optsType, "Section")?.SetValue(opts, section);
        if (!string.IsNullOrEmpty(name))
            FindProperty(optsType, "Name")?.SetValue(opts, name);
        if (!string.IsNullOrEmpty(description))
            FindProperty(optsType, "Description")?.SetValue(opts, description);
        FindProperty(optsType, "RequiresRestart")?.SetValue(opts, requiresRestart);
        return opts;
    }

    private static void AddWithOptions(Assembly lcAsm, MethodInfo addConfigItem, Assembly pluginAssembly, string itemTypeName, Type entryType, object entry, object opts)
    {
        Type itemType = GetType(lcAsm, itemTypeName);
        ConstructorInfo ctor = itemType?.GetConstructor(new[] { entryType, opts.GetType() });
        if (ctor != null)
            addConfigItem.Invoke(null, new[] { ctor.Invoke(new object[] { entry, opts }), pluginAssembly });
    }

    private static PropertyInfo FindProperty(Type type, string name)
    {
        for (Type current = type; current != null; current = current.BaseType)
        {
            PropertyInfo prop = current.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            if (prop != null) return prop;
        }
        return null;
    }

    private static FieldInfo FindField(Type type, string name)
    {
        for (Type current = type; current != null; current = current.BaseType)
        {
            FieldInfo field = current.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            if (field != null) return field;
        }
        return null;
    }

    private static Type GetType(Assembly lcAsm, string fullName) =>
        lcAsm?.GetType(fullName, throwOnError: false);
}
