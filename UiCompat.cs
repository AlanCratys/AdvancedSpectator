// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Globalization;
using System.Text;

namespace AlanTeam.Watch;

internal readonly struct VoteDisplayInfo
{
    internal readonly int Votes;
    internal readonly int Required;
    private readonly string extraNote;
    internal readonly bool HasParsedRatio;

    internal string ExtraNote => extraNote ?? string.Empty;

    internal VoteDisplayInfo(int votes, int required, string extraNote, bool hasParsedRatio)
    {
        Votes = votes;
        Required = required;
        this.extraNote = extraNote ?? string.Empty;
        HasParsedRatio = hasParsedRatio;
    }
}

internal readonly struct ExternalTargetInfo
{
    private readonly string name;
    private readonly string zoom;
    private readonly string secondary;

    internal string Name => name ?? string.Empty;
    internal string Zoom => zoom ?? string.Empty;
    internal string Secondary => secondary ?? string.Empty;
    internal bool Valid => !string.IsNullOrEmpty(name);

    internal ExternalTargetInfo(string name, string zoom, string secondary)
    {
        this.name = name ?? string.Empty;
        this.zoom = zoom ?? string.Empty;
        this.secondary = secondary ?? string.Empty;
    }
}

/// <summary>
/// Pure, zero-Unity UI compatibility helpers for third-party vote overlays (e.g. AntiCheat, QuickerVote),
/// external spectator target mods (e.g. SpectateEnemies), and top-left clock HUD avoidance (e.g. BetterClock).
/// </summary>
internal static class UiCompat
{
    private const int MaxExtraNoteLength = 96;
    private const int MaxHintLength = 64;

    internal static readonly string[] ConfigKeys =
    {
        "Chinese", "Cards", "Report", "Cameras", "AutoTrackIndoors",
        "DarknessLift", "DarknessLiftStrength", "IndoorCutaway", "LocalReveal", "ForegroundBlur",
        "FollowResponse", "FirstPersonFov", "SteamAvatars",
        "Enable", "Popup",
        "TrackCamera", "FirstPersonCamera", "CinematicCamera", "VanillaCamera",
        "PreviousStyle", "NextStyle", "ToggleCrewCards",
    };

    internal static bool IsChineseCultureName(string name) =>
        !string.IsNullOrWhiteSpace(name) &&
        name.Trim().StartsWith("zh", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Native default language detection: returns true if ALAN_TEAM.LethalChinese is loaded,
    /// Unity reports a Chinese system language, or the OS/UI culture starts with "zh".
    /// </summary>
    internal static bool DetectChineseDefault(
        bool hasLethalChinese,
        string cultureNameOverride = null,
        bool systemLanguageIsChinese = false)
    {
        if (hasLethalChinese) return true;
        if (systemLanguageIsChinese) return true;
        if (!string.IsNullOrWhiteSpace(cultureNameOverride))
            return IsChineseCultureName(cultureNameOverride);
        return IsChineseCultureName(CultureInfo.CurrentUICulture?.Name) ||
               IsChineseCultureName(CultureInfo.CurrentCulture?.Name) ||
               IsChineseCultureName(CultureInfo.InstalledUICulture?.Name);
    }

    internal static string GetConfigDescription(string key, bool zh) => key switch
    {
        "Chinese" => zh
            ? "开启后观战界面与提示使用简体中文，关闭则使用英文（默认自动检测，仅本地，重新进房或重启生效）。"
            : "Use Simplified Chinese for spectator UI and labels; disable for English (auto-detected by default, local only, restart/rejoin).",
        "Cards" => zh
            ? "死亡观战时显示左上目标卡、底部头像条、右上返航投票卡与语音高亮（默认开启，仅本地，即时生效）。"
            : "Show target plate, crew bar, leave-vote card, and voice indicators while spectating (default true, local only, live).",
        "Report" => zh
            ? "返航结算时显示自定义动态报告与印章，关闭后恢复原版结算界面（默认开启，仅本地，即时生效）。"
            : "Use animated end-of-round results and stamps; disable to restore the vanilla summary (default true, local only, live).",
        "Cameras" => zh
            ? "启用跟拍/监视、第一人称、电影多机位等自定义观战镜头，关闭后保持原版视角（默认开启，仅本地，即时生效）。"
            : "Enable tracking, first-person, and cinematic spectator camera modes (F1-F4); disable for vanilla camera (default true, local only, live).",
        "AutoTrackIndoors" => zh
            ? "队友进入设施室内时自动切入 F1 路径跟拍，本次阵亡手动切换视角后停止接管（默认开启，仅本地，即时生效）。"
            : "Switch to F1 tracking when the watched player enters a facility until you manually change mode this life (default true, local only, live).",
        "DarknessLift" => zh
            ? "观战昏暗设施时为本机观战镜头提供温和暗部提亮，不影响场景灯光与存活玩家（默认开启，仅本地，即时生效）。"
            : "Gentle local brightness boost in dark facilities for your spectator camera only; never affects living players (default true, local only, live).",
        "DarknessLiftStrength" => zh
            ? "室内暗部提亮倍率：0 为关闭，1.0 为均衡氛围，2.5 为高亮度（范围 0-2.5，默认 1.0，仅本地，即时生效）。"
            : "Intensity multiplier for spectator darkness lift: 0 off, 1.0 balanced, 2.5 bright (0-2.5, default 1.0, local only, live).",
        "IndoorCutaway" => zh
            ? "急转弯等瞬间被墙遮挡目标时启用透视兜底，关闭后改为严格实体避障（默认开启，仅本地，即时生效）。"
            : "Fallback wall cutaway when sharp turns momentarily block indoor view; disable for strict collision (default true, local only, live).",
        "LocalReveal" => zh
            ? "被墙遮挡时渲染局部透视窗补偿（需开启室内遮挡透视），关闭后改用近裁剪（默认开启，仅本地，即时生效）。"
            : "Use a cropped local reveal window during occlusion cutaway; disable for near-plane clipping (default true, local only, live).",
        "ForegroundBlur" => zh
            ? "兜底透视生效期间柔化目标周围的墙体遮挡边缘（默认开启，仅本地，即时生效）。"
            : "Soften foreground edges around an occluded indoor target while cutaway is active (default true, local only, live).",
        "FollowResponse" => zh
            ? "自定义观战镜头的跟随与转向响应档位：0=慢、1=标准、2=快（范围 0-2，默认 1，仅本地，即时生效）。"
            : "Camera follow and turn responsiveness: 0 slow, 1 normal, 2 fast (0-2, default 1, local only, live).",
        "FirstPersonFov" => zh
            ? "F2 第一人称观战视野角：0 为自动（兼容 FOV Adjust），50-110 为自定义度数（默认 0，仅本地，即时生效）。"
            : "Custom FOV for F2 first-person spectating: 0 auto (inherits FOV Adjust if installed), 50-110 custom degrees (default 0, local only, live).",
        "SteamAvatars" => zh
            ? "在观战卡片与结算面板显示玩家 Steam 头像，关闭后不拉取头像（默认开启，仅本地，重新进房或重启生效）。"
            : "Fetch Steam profile avatars for spectator cards and round reports (default true, local only, restart/rejoin).",
        "Enable" => zh
            ? "启用死亡观战专属文字频道，与 Enhanced-Spectator v5 协议互通（默认开启，仅本地，即时生效）。"
            : "Enable the dead-player spectator chat channel, protocol-compatible with Enhanced-Spectator v5 (default true, local only, live).",
        "Popup" => zh
            ? "收到新观战消息时短暂弹出聊天面板，关闭后仅手动打开聊天查看（默认开启，仅本地，即时生效）。"
            : "Briefly show the spectator chat overlay when a new message arrives (default true, local only, live).",
        "TrackCamera" => zh
            ? "切换跟拍/监视运镜模式的快捷键，设为 None 禁用（默认 F1，仅本地，即时生效）。"
            : "Key to switch to tracking / fixed monitor camera mode; set None to disable (default F1, local only, live).",
        "FirstPersonCamera" => zh
            ? "切换第一人称视角观战的快捷键，设为 None 禁用（默认 F2，仅本地，即时生效）。"
            : "Key to switch to first-person POV spectating; set None to disable (default F2, local only, live).",
        "CinematicCamera" => zh
            ? "切换 12 种风格电影运镜模式的快捷键，设为 None 禁用（默认 F3，仅本地，即时生效）。"
            : "Key to switch to cinematic camera mode with 12 styles; set None to disable (default F3, local only, live).",
        "VanillaCamera" => zh
            ? "恢复游戏原版观战镜头的快捷键，设为 None 禁用（默认 F4，仅本地，即时生效）。"
            : "Key to restore the vanilla spectator camera; set None to disable (default F4, local only, live).",
        "PreviousStyle" => zh
            ? "切换到上一个跟拍/电影运镜风格的快捷键，设为 None 禁用（默认 Z，仅本地，即时生效）。"
            : "Key to cycle to the previous tracking or cinematic style; set None to disable (default Z, local only, live).",
        "NextStyle" => zh
            ? "切换到下一个跟拍/电影运镜风格的快捷键，设为 None 禁用（默认 X，仅本地，即时生效）。"
            : "Key to cycle to the next tracking or cinematic style; set None to disable (default X, local only, live).",
        "ToggleCrewCards" => zh
            ? "短按开关存活船员卡片，长按呼出选人面板点击或按 1-9 切目标，None 禁用（默认 Tab，仅本地，即时生效）。"
            : "Tap to toggle living crew cards; hold to open target picker (click or press 1-9); None disables (default Tab, local only, live).",
        _ => string.Empty,
    };

    /// <summary>
    /// Parses vanilla / modded holdButtonToEndGameEarlyVotesText into vote counts and any extra lines
    /// appended by third-party mods such as AntiCheat's host one-vote prompt.
    /// </summary>
    internal static VoteDisplayInfo ParseVoteInfo(string rawVotesText, int fallbackVotes, int fallbackRequired)
    {
        int safeVotes = Math.Max(0, fallbackVotes);
        int safeRequired = Math.Max(1, fallbackRequired);
        if (string.IsNullOrWhiteSpace(rawVotesText))
            return new VoteDisplayInfo(safeVotes, safeRequired, string.Empty, false);

        int len = rawVotesText.Length;
        int pos = 0;
        bool parsedRatio = false;
        int parsedVotes = safeVotes;
        int parsedRequired = safeRequired;
        bool firstLineProcessed = false;
        StringBuilder extra = null;

        while (pos < len)
        {
            int lineStart = pos;
            while (pos < len && rawVotesText[pos] != '\n' && rawVotesText[pos] != '\r') pos++;
            int lineEnd = pos;
            while (pos < len && (rawVotesText[pos] == '\n' || rawVotesText[pos] == '\r')) pos++;

            TrimRange(rawVotesText, ref lineStart, ref lineEnd);
            if (lineStart >= lineEnd) continue;

            if (!firstLineProcessed)
            {
                firstLineProcessed = true;
                if (TryParseRatio(rawVotesText, lineStart, lineEnd, out int v, out int req))
                {
                    parsedVotes = Math.Max(safeVotes, v);
                    parsedRequired = Math.Max(1, req);
                    parsedRatio = true;
                    continue;
                }
                // First line was not a "(x/y)" vote counter — preserve it as a custom mod note.
            }

            string clean = StripRichTags(rawVotesText, lineStart, lineEnd);
            if (clean.Length == 0) continue;
            extra ??= new StringBuilder(64);
            if (extra.Length > 0) extra.Append(" · ");
            extra.Append(clean);
            if (extra.Length >= MaxExtraNoteLength) break;
        }

        string note = extra == null ? string.Empty : ClampText(extra.ToString(), MaxExtraNoteLength);
        return new VoteDisplayInfo(parsedVotes, parsedRequired, note, parsedRatio);
    }

    /// <summary>
    /// Parses external spectator target labels written into HUDManager.spectatingPlayerText
    /// (for example SpectateEnemies' "(Spectating: Bracken) [1.5x]\n(Targeting: Alice)").
    /// </summary>
    internal static ExternalTargetInfo ParseExternalTarget(string rawSpectatingText)
    {
        if (string.IsNullOrWhiteSpace(rawSpectatingText))
            return default;

        string first = string.Empty;
        string second = string.Empty;
        int len = rawSpectatingText.Length;
        int pos = 0;
        while (pos < len)
        {
            int s = pos;
            while (pos < len && rawSpectatingText[pos] != '\n' && rawSpectatingText[pos] != '\r') pos++;
            int e = pos;
            while (pos < len && (rawSpectatingText[pos] == '\n' || rawSpectatingText[pos] == '\r')) pos++;
            TrimRange(rawSpectatingText, ref s, ref e);
            if (s >= e) continue;
            string clean = StripRichTags(rawSpectatingText, s, e);
            if (clean.Length == 0) continue;
            if (first.Length == 0) first = clean;
            else if (second.Length == 0) second = clean;
            else break;
        }

        if (first.Length == 0) return default;

        // Extract optional trailing zoom token such as "[1.5x]".
        string zoom = string.Empty;
        int openBracket = first.LastIndexOf('[');
        int closeBracket = openBracket >= 0 ? first.IndexOf(']', openBracket + 1) : -1;
        if (openBracket >= 0 && closeBracket == first.Length - 1)
        {
            string inside = first.Substring(openBracket + 1, closeBracket - openBracket - 1).Trim();
            if (inside.Length > 0 && inside.Length <= 10 && (inside[inside.Length - 1] == 'x' || inside[inside.Length - 1] == 'X'))
            {
                zoom = inside;
                first = first.Substring(0, openBracket).Trim();
            }
        }

        first = UnwrapParens(first);
        first = StripPrefix(first, "Spectating:");
        first = StripPrefix(first, "Spectating");
        first = StripPrefix(first, "正在观战：");
        first = StripPrefix(first, "正在观战:");
        first = StripPrefix(first, "观战：");
        first = StripPrefix(first, "观战:");
        first = first.Trim();

        if (first.Length == 0
            || first.Equals("None", StringComparison.OrdinalIgnoreCase)
            || first.Equals("Nobody", StringComparison.OrdinalIgnoreCase))
            return default;

        if (second.Length > 0)
            second = UnwrapParens(second).Trim();

        return new ExternalTargetInfo(ClampText(first, 48), zoom, ClampText(second, 56));
    }

    /// <summary>
    /// Extracts compact control hints appended below vanilla early-leave prompt text
    /// (e.g. SpectateEnemies' "Spectate Players: [E] / Flashlight : [RMB]").
    /// </summary>
    internal static string ExtractExternalControlHint(string rawEarlyText, bool cn)
    {
        if (string.IsNullOrWhiteSpace(rawEarlyText)) return string.Empty;
        int len = rawEarlyText.Length;
        int pos = 0;
        bool sawVanillaLine = false;
        StringBuilder sb = null;
        int count = 0;

        while (pos < len && count < 3)
        {
            int s = pos;
            while (pos < len && rawEarlyText[pos] != '\n' && rawEarlyText[pos] != '\r') pos++;
            int e = pos;
            while (pos < len && (rawEarlyText[pos] == '\n' || rawEarlyText[pos] == '\r')) pos++;
            TrimRange(rawEarlyText, ref s, ref e);
            if (s >= e) continue;

            if (!sawVanillaLine)
            {
                sawVanillaLine = true;
                continue;
            }

            string clean = StripRichTags(rawEarlyText, s, e);
            if (clean.Length == 0) continue;

            // Keep short, high-value hints and localize the common SpectateEnemies lines cleanly.
            string formatted = FormatControlHintLine(clean, cn);
            if (formatted.Length == 0) continue;
            sb ??= new StringBuilder(64);
            if (sb.Length > 0) sb.Append("  ·  ");
            sb.Append(formatted);
            count++;
        }

        return sb == null ? string.Empty : ClampText(sb.ToString(), MaxHintLength);
    }

    /// <summary>
    /// Computes the top-left target plate Y offset (positive downward from top edge of 1080p reference canvas)
    /// so it never overlaps a visible top-left clock HUD such as BetterClock / LCBetterClock / GeneralImprovements.
    /// </summary>
    internal static float ComputeTargetPlateTopY(
        float defaultTopOffset,
        bool clockVisibleInTopLeft,
        float clockBottomFromTop,
        float canvasHeight,
        float plateHeight,
        float gap = 10f)
    {
        if (!clockVisibleInTopLeft || !float.IsFinite(clockBottomFromTop) || clockBottomFromTop <= 0f)
            return defaultTopOffset;

        float safeCanvasH = Math.Max(plateHeight + defaultTopOffset + 120f, canvasHeight);
        float maxTop = Math.Max(defaultTopOffset, safeCanvasH - plateHeight - 160f);
        float desired = Math.Max(defaultTopOffset, clockBottomFromTop + Math.Max(0f, gap));
        return Math.Clamp(desired, defaultTopOffset, maxTop);
    }

    private static string FormatControlHintLine(string line, bool cn)
    {
        int colon = line.IndexOf(':');
        if (colon <= 0 || colon >= line.Length - 1) return line;
        string label = line.Substring(0, colon).Trim();
        string key = line.Substring(colon + 1).Trim();
        if (key.Length == 0) return string.Empty;
        if (!cn) return $"{key} {label}";

        if (label.Equals("Spectate Players", StringComparison.OrdinalIgnoreCase)) return $"{key} 切回队友";
        if (label.Equals("Spectate Enemies", StringComparison.OrdinalIgnoreCase)) return $"{key} 观察怪物";
        if (label.Equals("Flashlight", StringComparison.OrdinalIgnoreCase)) return $"{key} 手电";
        if (label.Equals("Zoom Out", StringComparison.OrdinalIgnoreCase)) return $"{key} 拉远";
        if (label.Equals("Zoom In", StringComparison.OrdinalIgnoreCase)) return $"{key} 拉近";
        if (label.Equals("Config Menu", StringComparison.OrdinalIgnoreCase)) return $"{key} 怪表菜单";
        return $"{key} {label}";
    }

    private static bool TryParseRatio(string s, int start, int end, out int left, out int right)
    {
        left = 0;
        right = 0;
        for (int i = start; i < end; i++)
        {
            if (s[i] != '/') continue;
            int lEnd = i - 1;
            while (lEnd >= start && s[lEnd] == ' ') lEnd--;
            int lStart = lEnd;
            while (lStart >= start && char.IsDigit(s[lStart])) lStart--;
            lStart++;

            int rStart = i + 1;
            while (rStart < end && s[rStart] == ' ') rStart++;
            int rEnd = rStart;
            while (rEnd < end && char.IsDigit(s[rEnd])) rEnd++;

            if (lStart <= lEnd && rStart < rEnd
                && TryParseInt(s, lStart, lEnd + 1, out left)
                && TryParseInt(s, rStart, rEnd, out right)
                && right >= 1)
                return true;
        }
        return false;
    }

    private static bool TryParseInt(string s, int start, int end, out int value)
    {
        value = 0;
        if (start >= end || end - start > 6) return false;
        for (int i = start; i < end; i++)
        {
            char c = s[i];
            if (c < '0' || c > '9') return false;
            value = value * 10 + (c - '0');
        }
        return true;
    }

    private static void TrimRange(string s, ref int start, ref int end)
    {
        while (start < end && char.IsWhiteSpace(s[start])) start++;
        while (end > start && char.IsWhiteSpace(s[end - 1])) end--;
    }

    private static string StripRichTags(string s, int start, int end)
    {
        bool hasTag = false;
        for (int i = start; i < end; i++)
        {
            if (s[i] == '<') { hasTag = true; break; }
        }
        if (!hasTag) return s.Substring(start, end - start).Trim();

        var sb = new StringBuilder(end - start);
        bool inTag = false;
        for (int i = start; i < end; i++)
        {
            char c = s[i];
            if (c == '<') { inTag = true; continue; }
            if (c == '>' && inTag) { inTag = false; continue; }
            if (!inTag) sb.Append(c);
        }
        return sb.ToString().Trim();
    }

    private static string UnwrapParens(string s)
    {
        if (s.Length >= 2 && ((s[0] == '(' && s[s.Length - 1] == ')') || (s[0] == '（' && s[s.Length - 1] == '）')))
            return s.Substring(1, s.Length - 2).Trim();
        return s;
    }

    private static string StripPrefix(string s, string prefix)
    {
        if (s.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return s.Substring(prefix.Length).TrimStart();
        return s;
    }

    private static string ClampText(string s, int maxLen) =>
        s.Length <= maxLen ? s : s.Substring(0, maxLen - 1).TrimEnd() + "…";

    /// <summary>
    /// Vanilla V81 sets PlayerControllerB.disconnectedMidGame = true on mid-round disconnect and never
    /// clears it on orbit slot reuse. A live player currently occupying that slot always has
    /// isPlayerControlled == true; a dead player occupying a reused slot has isPlayerControlled == false
    /// AND stale disconnectedMidGame == true, yet remains present in StartOfRound.ClientPlayerList.
    /// </summary>
    internal static bool IsDisconnectedSlot(
        bool disconnectedMidGame,
        bool isPlayerControlled,
        bool hasClientPlayerList = false,
        bool inClientPlayerList = false)
    {
        if (isPlayerControlled) return false;
        if (hasClientPlayerList) return !inClientPlayerList;
        return disconnectedMidGame;
    }

    /// <summary>
    /// Determines whether a UI failure circuit-breaker latch should keep suppressing the given HUDManager.
    /// Only the exact faulting HUDManager instance stays suppressed; returning to menu or entering a new lobby
    /// clears the latch so a previous disconnect fault can never silence a later lobby's HUD or round report.
    /// </summary>
    internal static bool IsFailureLatchedForHost(bool failed, bool sameHostInstance) =>
        failed && sameHostInstance;

    internal struct HoldToggleState
    {
        internal bool Armed;
        internal bool HoldActive;
        internal float HeldSeconds;
    }

    internal readonly struct HoldToggleOutput
    {
        internal readonly bool ShortTap;
        internal readonly bool HoldActive;

        internal HoldToggleOutput(bool shortTap, bool holdActive)
        {
            ShortTap = shortTap;
            HoldActive = holdActive;
        }
    }

    /// <summary>
    /// Splits a single key (default Tab) into a short tap (toggle roster) and a sustained hold
    /// (open interactive target picker). Interruptions (menu/chat/focus loss) cancel without a false tap.
    /// </summary>
    internal static HoldToggleOutput StepHoldToggle(
        ref HoldToggleState state,
        bool pressedThisFrame,
        bool isHeld,
        bool releasedThisFrame,
        bool canOpenHoldUi,
        float dt,
        float holdThreshold = 0.18f)
    {
        if (state.HoldActive && !canOpenHoldUi)
        {
            state = default;
            return default;
        }

        if (pressedThisFrame)
        {
            state.Armed = true;
            state.HoldActive = false;
            state.HeldSeconds = 0f;
        }

        if (!state.Armed)
            return default;

        if (releasedThisFrame || !isHeld)
        {
            bool tap = !state.HoldActive;
            state = default;
            return new HoldToggleOutput(tap, false);
        }

        float safeDt = float.IsFinite(dt) && dt > 0f ? dt : 0f;
        state.HeldSeconds += safeDt;
        if (!state.HoldActive && canOpenHoldUi && state.HeldSeconds >= holdThreshold)
            state.HoldActive = true;

        return new HoldToggleOutput(false, state.HoldActive);
    }

    /// <summary>
    /// Chooses a balanced column count for the centered Hold-Tab spectate target grid (up to 48 players).
    /// </summary>
    internal static int PickerColumns(int livingCount)
    {
        if (livingCount <= 3) return 1;
        if (livingCount <= 8) return 2;
        if (livingCount <= 21) return 3;
        if (livingCount <= 32) return 4;
        return 5;
    }

    /// <summary>
    /// Decides whether a player slot belongs in the animated end-of-round crew report.
    /// Keeps every living player and every connected dead player (even in reused disconnect slots),
    /// while falling back to vanilla FillEndGameStats visibility only if ClientPlayerList is empty.
    /// </summary>
    internal static bool ShouldIncludeInRoundReport(
        bool isPlayerControlled,
        bool isPlayerDead,
        bool slotDisconnected,
        bool hasClientPlayerList,
        bool vanillaSlotShown)
    {
        if (isPlayerControlled) return true;
        if (isPlayerDead && !slotDisconnected) return true;
        if (!hasClientPlayerList && vanillaSlotShown && (isPlayerDead || isPlayerControlled)) return true;
        return false;
    }

    /// <summary>
    /// Normalizes raw playerNotesText populated by vanilla, Coroner, or LethalChinese:
    /// strips dangling empty "Notes:" / "评语:" / "死因:" headers and joins substantive lines cleanly.
    /// </summary>
    internal static string CleanReportNotes(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
        var sb = new StringBuilder(raw.Length);
        string[] lines = raw.Replace("\r", string.Empty).Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (line.Length == 0) continue;

            // Strip bare section headers that carry no actual note/cause body.
            if (IsBareReportHeader(line)) continue;

            // Strip leading "Notes:" / "评语:" prefix when content follows on the same line.
            line = StripReportHeaderPrefix(line);
            if (line.Length == 0) continue;

            if (line.StartsWith("* ", StringComparison.Ordinal))
                line = line.Substring(2).Trim();
            else if (line.StartsWith("*", StringComparison.Ordinal))
                line = line.Substring(1).Trim();
            if (line.Length == 0) continue;

            if (sb.Length > 0) sb.Append(" · ");
            sb.Append(line);
        }
        return sb.ToString();
    }

    private static bool IsBareReportHeader(string line) =>
        line.Equals("Notes:", StringComparison.OrdinalIgnoreCase)
        || line.Equals("Notes", StringComparison.OrdinalIgnoreCase)
        || line.Equals("评语:", StringComparison.Ordinal)
        || line.Equals("评语：", StringComparison.Ordinal)
        || line.Equals("评语", StringComparison.Ordinal)
        || line.Equals("死因:", StringComparison.Ordinal)
        || line.Equals("死因：", StringComparison.Ordinal)
        || line.Equals("死因", StringComparison.Ordinal)
        || line.Equals("Cause of Death:", StringComparison.OrdinalIgnoreCase)
        || line.Equals("Cause of Death", StringComparison.OrdinalIgnoreCase);

    private static string StripReportHeaderPrefix(string line)
    {
        string s = StripPrefix(line, "Notes:");
        if (ReferenceEquals(s, line)) s = StripPrefix(line, "评语:");
        if (ReferenceEquals(s, line)) s = StripPrefix(line, "评语：");
        return s.Trim();
    }
}
