// SPDX-License-Identifier: GPL-3.0-only
using System;

namespace AlanTeam.Watch;

/// <summary>
/// Wire-compatible spectator social/chat protocol constants and text sanitizers.
/// Interoperates bidirectionally with Enhanced-Spectator v0.4.6+ ("EnhancedSpectator.Social.V1", v5).
/// </summary>
public static class ChatProtocol
{
    public const string MessageName = "EnhancedSpectator.Social.V1";
    public const string LobbyChatKey = "AdvancedSpectator.Chat.V1";
    public const int Version = 5;
    public const int ChatMaxLength = 200;
    public const float ChatMinSeconds = 0.3f;
    public const int HelloRetryFrames = 300;
    public const int PacketCapacity = 16384;
    public const int MaxEmoteIndex = 7;
    public const float EmoteMinSeconds = 1.9f;

    public enum Kind : byte
    {
        Hello = 0,
        Welcome = 1,
        EmoteRequest = 2,
        Emote = 3,
        BetRequest = 4,
        BetState = 5,
        RateRequest = 6,
        RateSummary = 7,
        Settings = 8,
        ChatRequest = 9,
        Chat = 10,
    }

    public static string SanitizeLine(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;
        string trimmed = text.Trim();
        return trimmed.Length > ChatMaxLength ? trimmed.Substring(0, ChatMaxLength) : trimmed;
    }

    public static string EncodeLobbyChat(int sequence, string text)
    {
        string clean = SanitizeLine(text);
        if (sequence <= 0 || clean.Length == 0) return string.Empty;
        return sequence.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":" + clean;
    }

    public static bool TryDecodeLobbyChat(string raw, out int sequence, out string cleanText)
    {
        sequence = 0;
        cleanText = string.Empty;
        if (string.IsNullOrEmpty(raw)) return false;
        int colon = raw.IndexOf(':');
        if (colon <= 0 || colon >= raw.Length - 1) return false;
        if (!int.TryParse(raw.Substring(0, colon), System.Globalization.NumberStyles.Integer,
                System.Globalization.CultureInfo.InvariantCulture, out int seq) || seq <= 0)
            return false;
        string clean = SanitizeLine(raw.Substring(colon + 1));
        if (clean.Length == 0) return false;
        sequence = seq;
        cleanText = clean;
        return true;
    }

    public static string NoMarkup(string text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        return "<noparse>" + text.Replace("</noparse>", "</ noparse>") + "</noparse>";
    }

    public static string FormatSender(string playerName, bool chinese)
    {
        string prefix = chinese ? "[观战] " : "[Spectators] ";
        return "<color=#A6A6A6>" + prefix + NoMarkup(playerName ?? string.Empty) + "</color>";
    }

    public static bool IsSlashCommand(string text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        string trimmed = text.TrimStart();
        return trimmed.Length > 0 && trimmed[0] == '/';
    }
}
