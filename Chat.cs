// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using BepInEx.Bootstrap;
using GameNetcodeStuff;
using HarmonyLib;
using Steamworks;
using Steamworks.Data;
using TMPro;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using Color = UnityEngine.Color;
using Image = UnityEngine.UI.Image;
using Object = UnityEngine.Object;

namespace AlanTeam.Watch;

/// <summary>
/// Spectator chat channel + Harmony hooks + bottom-left spectator chat overlay.
/// Fully wire-compatible with Enhanced-Spectator's "EnhancedSpectator.Social.V1" (v5) channel so
/// hosts and clients running either AdvancedSpectator or Enhanced-Spectator can chat seamlessly.
/// </summary>
internal sealed class SpectatorChat : IDisposable
{
    private const float FadeSeconds = 0.2f;
    private const float PopupSeconds = 5f;
    private const float LineSeconds = 0.18f;
    private const int MaxVisibleLines = 20;

    private static readonly MethodInfo AddChatMessageMethod =
        AccessTools.DeclaredMethod(typeof(HUDManager), "AddChatMessage");

    private static readonly FieldInfo RpcExecStageField =
        AccessTools.Field(typeof(NetworkBehaviour), "__rpc_exec_stage");

    private static readonly int RpcExecStageExecuteValue = ResolveExecuteStageValue();

    private static SpectatorChat current;

    // Network state ("EnhancedSpectator.Social.V1" v5)
    private NetworkManager netManager;
    private CustomMessagingManager messaging;
    private bool registered;
    private bool welcomed;
    private int nextHelloFrame;
    private readonly HashSet<ulong> peers = new();
    private readonly Dictionary<ulong, float> lastChatTime = new();
    private readonly Dictionary<ulong, float> lastEmoteTime = new();

    // Steam lobby fallback channel when the lobby host does not run AdvancedSpectator / Enhanced-Spectator
    private const float LobbyPollInterval = 0.25f;
    private readonly Dictionary<ulong, int> lobbySeenSeq = new();
    private readonly Dictionary<ulong, float> lobbyLastChatTime = new();
    private ulong boundLobbyId;
    private int lobbySeq;
    private float nextLobbyPoll;
    private float lastLocalLobbySend;
    private float unavailableNoticeUntil;

    // Runtime chat state
    private bool enabled;
    private bool chinese;
    private bool panelOwnsLine;
    private bool vanillaHidden;
    private HUDManager hiddenHud;
    private HUDManager lastHistoryHud;
    private float savedChatAlpha = 1f;
    private bool savedChatAlphaValid;

    // History mirror & IME composition state
    private readonly List<string> historyCopy = new();
    private int historyCount = -1;
    private string historyLast;
    private int historyVersion;
    private int overlaySeenVersion = -1;
    private Keyboard imeKeyboard;
    private string imeComposing = string.Empty;
    private int reopenAfterFrame = -1;
    private TMP_InputField reopenField;
    private int lastDeadSubmitFrame = -1;
    private bool fontUpdateChecked;

    // Spectator overlay UI
    private ChatOverlay overlay;

    internal SpectatorChat()
    {
        current = this;
    }

    internal void EnsureFontUpdateCompat(Harmony harmony)
    {
        if (fontUpdateChecked || harmony == null) return;
        fontUpdateChecked = true;
        try
        {
            if (!Chainloader.PluginInfos.TryGetValue("rectorado.FontUpdate", out var info) || info?.Instance == null)
                return;
            var asm = info.Instance.GetType().Assembly;
            var patchType = asm.GetType("HUDManagerPatch") ?? asm.GetType("FontUpdate.HUDManagerPatch");
            var onSubmit = patchType != null
                ? AccessTools.DeclaredMethod(patchType, "OnSubmitChat", new[] { typeof(string) })
                : null;
            if (onSubmit != null)
            {
                harmony.Patch(onSubmit, prefix: new HarmonyMethod(typeof(SpectatorChat), nameof(HandleFontUpdateSubmitPrefix)));
            }
        }
        catch
        {
            // Never disrupt chat if a third-party FontUpdate fork changes internal signatures.
        }
    }

    internal bool Enabled => enabled;
    internal bool IsHost => netManager != null && netManager.IsHost;
    internal bool HostChannelReady => enabled && registered && (IsHost || welcomed);
    internal bool LobbyChannelReady => enabled && !HostChannelReady && TryGetSteamLobby(out _);
    internal bool Available => HostChannelReady || LobbyChannelReady;
    internal ulong LocalClientId => netManager != null ? netManager.LocalClientId : 0UL;

    private static int ResolveExecuteStageValue()
    {
        if (RpcExecStageField != null && RpcExecStageField.FieldType.IsEnum)
        {
            try
            {
                return Convert.ToInt32(Enum.Parse(RpcExecStageField.FieldType, "Execute"));
            }
            catch
            {
                // Fall back to Netcode standard Execute = 2
            }
        }
        return 2;
    }

    internal void Tick(
        HUDManager hud,
        StartOfRound round,
        PlayerControllerB me,
        bool showSpectatorPanel,
        bool useChinese,
        bool chatEnabled,
        bool popupOnMessage)
    {
        enabled = chatEnabled;
        chinese = useChinese;

        if (!chatEnabled || hud == null || round == null || me == null)
        {
            CancelLineReopen();
            RestoreVanillaChat();
            overlay?.Hide();
            if (!chatEnabled)
            {
                UnregisterNetwork();
            }
            return;
        }

        TickNetwork();
        PollLobbyChat();
        KeepLineOpen(hud, me);

        bool dead = me.isPlayerDead;
        bool typing = me.isTypingChat;
        if (dead && typing)
        {
            DropTabs(hud);
        }

        bool showPanel = dead && showSpectatorPanel;
        panelOwnsLine = showPanel;

        if (showPanel)
        {
            HideVanillaChat(hud);
        }
        else
        {
            RestoreVanillaChat();
        }

        if (!showPanel && overlay == null)
        {
            return;
        }

        overlaySeenVersion = ReadHistory(hud, historyCopy, overlaySeenVersion);
        if (showPanel && overlay == null && hud.spectatingPlayerText && hud.spectatingPlayerText.font)
        {
            overlay = new ChatOverlay(hud.spectatingPlayerText.font, hud.spectatingPlayerText.fontSharedMaterial);
        }

        if (overlay == null)
        {
            return;
        }

        overlay.MatchGameText(hud.chatText, hud.chatTextField != null ? hud.chatTextField.textComponent : null);
        string inputText = typing && hud.chatTextField != null ? hud.chatTextField.text : string.Empty;
        int caret = typing && hud.chatTextField != null
            ? Mathf.Clamp(hud.chatTextField.stringPosition, 0, inputText.Length)
            : -1;
        string composing = typing ? ReadImeComposing() : string.Empty;

        overlay.Tick(
            showPanel,
            typing,
            inputText,
            historyCopy,
            overlaySeenVersion,
            popupOnMessage,
            useChinese,
            Time.unscaledDeltaTime,
            caret,
            composing,
            LobbyChannelReady,
            Mathf.Max(0f, unavailableNoticeUntil - Time.realtimeSinceStartup));
    }

    private void TickNetwork()
    {
        NetworkManager manager = NetworkManager.Singleton;
        if (manager == null || !manager.IsListening || manager.ShutdownInProgress ||
            (!manager.IsClient && !manager.IsHost) || manager.CustomMessagingManager == null)
        {
            UnregisterNetwork();
            return;
        }

        if (!registered || !ReferenceEquals(manager, netManager) || !ReferenceEquals(manager.CustomMessagingManager, messaging))
        {
            UnregisterNetwork();
            netManager = manager;
            messaging = manager.CustomMessagingManager;
            messaging.RegisterNamedMessageHandler(ChatProtocol.MessageName, HandlePacket);
            manager.OnClientDisconnectCallback += OnClientDisconnected;
            registered = true;
            welcomed = false;
            nextHelloFrame = 0;
        }

        if (!IsHost && !welcomed && Time.frameCount >= nextHelloFrame)
        {
            nextHelloFrame = Time.frameCount + ChatProtocol.HelloRetryFrames;
            SendPacket(NetworkManager.ServerClientId, ChatProtocol.Kind.Hello, null);
        }
    }

    private void UnregisterNetwork()
    {
        if (!registered)
        {
            return;
        }

        try
        {
            if (netManager != null)
            {
                netManager.OnClientDisconnectCallback -= OnClientDisconnected;
            }
            messaging?.UnregisterNamedMessageHandler(ChatProtocol.MessageName);
        }
        catch
        {
            // Ignore shutdown cleanup exceptions
        }

        registered = false;
        welcomed = false;
        netManager = null;
        messaging = null;
        peers.Clear();
        lastChatTime.Clear();
        lastEmoteTime.Clear();
        ResetLobbyChatState();
    }

    private static bool TryGetSteamLobby(out Lobby lobby)
    {
        lobby = default;
        var gnm = GameNetworkManager.Instance;
        if (gnm == null || gnm.disableSteam || !SteamClient.IsValid || !gnm.currentLobby.HasValue)
            return false;
        lobby = gnm.currentLobby.Value;
        return lobby.Id.IsValid;
    }

    private void ResetLobbyChatState()
    {
        boundLobbyId = 0UL;
        lobbySeq = 0;
        nextLobbyPoll = 0f;
        lastLocalLobbySend = 0f;
        lobbySeenSeq.Clear();
        lobbyLastChatTime.Clear();
    }

    private void PollLobbyChat()
    {
        if (!LobbyChannelReady || !TryGetSteamLobby(out Lobby lobby))
        {
            if (boundLobbyId != 0UL && !TryGetSteamLobby(out _))
                ResetLobbyChatState();
            return;
        }

        ulong lid = lobby.Id.Value;
        if (lid != boundLobbyId)
        {
            ResetLobbyChatState();
            boundLobbyId = lid;
        }

        float now = Time.realtimeSinceStartup;
        if (now < nextLobbyPoll) return;
        nextLobbyPoll = now + LobbyPollInterval;

        ulong mySteam = SteamClient.SteamId.Value;
        try
        {
            foreach (var member in lobby.Members)
            {
                ulong sid = member.Id.Value;
                if (sid == 0UL || sid == mySteam) continue;

                string raw = lobby.GetMemberData(member, ChatProtocol.LobbyChatKey);
                bool valid = ChatProtocol.TryDecodeLobbyChat(raw, out int seq, out string clean);
                if (!lobbySeenSeq.TryGetValue(sid, out int prevSeq))
                {
                    // Record baseline on first sight so joining a lobby never replays historical chat lines.
                    lobbySeenSeq[sid] = valid ? seq : 0;
                    continue;
                }

                if (!valid)
                {
                    // Member cleared data (e.g., left and rejoined the same Steam lobby); reset baseline to 0.
                    lobbySeenSeq[sid] = 0;
                    continue;
                }

                if (seq == prevSeq) continue;
                lobbySeenSeq[sid] = seq;

                if (lobbyLastChatTime.TryGetValue(sid, out float prevTime) && now - prevTime < ChatProtocol.ChatMinSeconds)
                    continue;
                lobbyLastChatTime[sid] = now;

                string displayName = ResolveSteamPlayerName(sid, member.Name);
                ShowGroupMessageByName(displayName, clean);
            }
        }
        catch
        {
            // Ignore transient Steam lobby query exceptions.
        }
    }

    private void NotifyUnavailable()
    {
        unavailableNoticeUntil = Time.realtimeSinceStartup + 3.5f;
    }

    private void OnClientDisconnected(ulong clientId)
    {
        peers.Remove(clientId);
        lastChatTime.Remove(clientId);
        lastEmoteTime.Remove(clientId);
    }

    private void HandlePacket(ulong sender, FastBufferReader reader)
    {
        if (!enabled)
        {
            return;
        }

        try
        {
            reader.ReadValueSafe(out int version);
            if (version != ChatProtocol.Version)
            {
                return;
            }

            reader.ReadValueSafe(out byte rawKind);
            var kind = (ChatProtocol.Kind)rawKind;

            switch (kind)
            {
                case ChatProtocol.Kind.Hello when IsHost:
                    peers.Add(sender);
                    // Tell Enhanced-Spectator clients audience bets are disabled on AdvancedSpectator host.
                    SendPacket(sender, ChatProtocol.Kind.Welcome, w => w.WriteValueSafe(false));
                    break;

                case ChatProtocol.Kind.Welcome when !IsHost && sender == NetworkManager.ServerClientId:
                case ChatProtocol.Kind.Settings when !IsHost && sender == NetworkManager.ServerClientId:
                    reader.ReadValueSafe(out bool _);
                    welcomed = true;
                    break;

                case ChatProtocol.Kind.ChatRequest when IsHost && peers.Contains(sender):
                    reader.ReadValueSafe(out string line);
                    AcceptChatOnHost(sender, line);
                    break;

                case ChatProtocol.Kind.Chat when !IsHost && sender == NetworkManager.ServerClientId:
                    reader.ReadValueSafe(out ulong speaker);
                    reader.ReadValueSafe(out string said);
                    if (speaker != LocalClientId)
                    {
                        string clean = ChatProtocol.SanitizeLine(said);
                        if (clean.Length > 0)
                        {
                            ShowGroupMessage(speaker, clean);
                        }
                    }
                    break;

                // Relay Enhanced-Spectator emotes transparently when AdvancedSpectator is hosting.
                case ChatProtocol.Kind.EmoteRequest when IsHost && peers.Contains(sender):
                    reader.ReadValueSafe(out int emoteIndex);
                    RelayEmoteOnHost(sender, emoteIndex);
                    break;
            }
        }
        catch
        {
            // Drop malformed/incompatible packets safely without disrupting gameplay
        }
    }

    private void SendPacket(ulong targetClientId, ChatProtocol.Kind kind, Action<FastBufferWriter> writePayload)
    {
        if (messaging == null)
        {
            return;
        }

        var writer = new FastBufferWriter(64, Allocator.Temp, ChatProtocol.PacketCapacity);
        try
        {
            writer.WriteValueSafe(ChatProtocol.Version);
            writer.WriteValueSafe((byte)kind);
            writePayload?.Invoke(writer);
            messaging.SendNamedMessage(ChatProtocol.MessageName, targetClientId, writer, NetworkDelivery.ReliableSequenced);
        }
        catch
        {
            // Ignore transient transport send errors
        }
        finally
        {
            writer.Dispose();
        }
    }

    private bool SendChat(string text)
    {
        string clean = ChatProtocol.SanitizeLine(text);
        if (!Available || clean.Length == 0)
        {
            return false;
        }

        if (HostChannelReady)
        {
            if (IsHost)
            {
                AcceptChatOnHost(LocalClientId, clean);
            }
            else
            {
                ShowGroupMessage(LocalClientId, clean);
                SendPacket(NetworkManager.ServerClientId, ChatProtocol.Kind.ChatRequest, w => w.WriteValueSafe(clean));
            }
            return true;
        }

        if (LobbyChannelReady && TryGetSteamLobby(out Lobby lobby))
        {
            float now = Time.realtimeSinceStartup;
            if (now - lastLocalLobbySend < ChatProtocol.ChatMinSeconds)
            {
                return false;
            }
            lastLocalLobbySend = now;

            ulong lid = lobby.Id.Value;
            if (lid != boundLobbyId)
            {
                ResetLobbyChatState();
                boundLobbyId = lid;
            }

            string payload = ChatProtocol.EncodeLobbyChat(++lobbySeq, clean);
            if (payload.Length == 0) return false;
            try
            {
                lobby.SetMemberData(ChatProtocol.LobbyChatKey, payload);
            }
            catch
            {
                return false;
            }

            string localName = ResolveLocalPlayerName();
            ShowGroupMessageByName(localName, clean);
            return true;
        }

        return false;
    }

    private void AcceptChatOnHost(ulong originClientId, string rawText)
    {
        float now = Time.realtimeSinceStartup;
        string clean = ChatProtocol.SanitizeLine(rawText);
        if (clean.Length == 0)
        {
            return;
        }

        if (lastChatTime.TryGetValue(originClientId, out float prev) && now - prev < ChatProtocol.ChatMinSeconds)
        {
            return;
        }

        lastChatTime[originClientId] = now;
        ShowGroupMessage(originClientId, clean);

        foreach (ulong peer in peers)
        {
            if (peer != originClientId)
            {
                SendPacket(peer, ChatProtocol.Kind.Chat, w =>
                {
                    w.WriteValueSafe(originClientId);
                    w.WriteValueSafe(clean);
                });
            }
        }
    }

    private void RelayEmoteOnHost(ulong originClientId, int emoteIndex)
    {
        if (emoteIndex < 0 || emoteIndex > ChatProtocol.MaxEmoteIndex || !IsPlayerDead(originClientId))
        {
            return;
        }

        float now = Time.realtimeSinceStartup;
        if (lastEmoteTime.TryGetValue(originClientId, out float prev) && now - prev < ChatProtocol.EmoteMinSeconds)
        {
            return;
        }

        lastEmoteTime[originClientId] = now;
        foreach (ulong peer in peers)
        {
            if (peer != originClientId)
            {
                SendPacket(peer, ChatProtocol.Kind.Emote, w =>
                {
                    w.WriteValueSafe(originClientId);
                    w.WriteValueSafe(emoteIndex);
                });
            }
        }
    }

    private static bool IsPlayerDead(ulong clientId)
    {
        var round = StartOfRound.Instance;
        if (round == null || round.allPlayerScripts == null)
        {
            return false;
        }

        foreach (var p in round.allPlayerScripts)
        {
            if (p != null && p.actualClientId == clientId)
            {
                return p.isPlayerDead;
            }
        }

        return false;
    }

    private static string ResolvePlayerName(ulong clientId)
    {
        var round = StartOfRound.Instance;
        if (round != null && round.allPlayerScripts != null)
        {
            foreach (var p in round.allPlayerScripts)
            {
                if (p != null && p.actualClientId == clientId && !string.IsNullOrWhiteSpace(p.playerUsername))
                {
                    return p.playerUsername;
                }
            }
        }

        return $"Player #{clientId}";
    }

    private static string ResolveLocalPlayerName()
    {
        var round = StartOfRound.Instance;
        var local = round != null ? round.localPlayerController : null;
        if (local != null && !string.IsNullOrWhiteSpace(local.playerUsername))
            return local.playerUsername;
        if (SteamClient.IsValid && !string.IsNullOrWhiteSpace(SteamClient.Name))
            return SteamClient.Name;
        return "Player";
    }

    private static string ResolveSteamPlayerName(ulong steamId, string fallbackSteamName)
    {
        var round = StartOfRound.Instance;
        if (round != null && round.allPlayerScripts != null)
        {
            foreach (var p in round.allPlayerScripts)
            {
                if (p != null && p.playerSteamId == steamId && !string.IsNullOrWhiteSpace(p.playerUsername))
                {
                    return p.playerUsername;
                }
            }
        }
        return !string.IsNullOrWhiteSpace(fallbackSteamName) ? fallbackSteamName : $"Player #{steamId % 10000UL}";
    }

    private void ShowGroupMessage(ulong senderClientId, string text)
    {
        ShowGroupMessageByName(ResolvePlayerName(senderClientId), text);
    }

    private void ShowGroupMessageByName(string senderName, string text)
    {
        var hud = HUDManager.Instance;
        if (hud == null || AddChatMessageMethod == null)
        {
            return;
        }

        string senderLabel = ChatProtocol.FormatSender(senderName, chinese);
        AddChatMessageMethod.Invoke(hud, new object[] { ChatProtocol.NoMarkup(text), senderLabel, -1, false });
    }

    private int ReadHistory(HUDManager hud, List<string> copy, int hadVersion)
    {
        if (!ReferenceEquals(hud, lastHistoryHud))
        {
            lastHistoryHud = hud;
            historyCount = -1;
            historyLast = null;
        }
        var history = hud.ChatMessageHistory;
        if (history == null)
        {
            return hadVersion;
        }

        string last = history.Count > 0 ? history[history.Count - 1] : null;
        if (history.Count != historyCount || !ReferenceEquals(last, historyLast))
        {
            historyCount = history.Count;
            historyLast = last;
            historyVersion++;
        }

        if (hadVersion != historyVersion)
        {
            copy.Clear();
            copy.AddRange(history);
        }

        return historyVersion;
    }

    private string ReadImeComposing()
    {
        var kb = Keyboard.current;
        if (kb != imeKeyboard)
        {
            if (imeKeyboard != null)
            {
                imeKeyboard.onIMECompositionChange -= OnImeComposition;
            }

            imeKeyboard = kb;
            imeComposing = string.Empty;
            if (kb != null)
            {
                kb.onIMECompositionChange += OnImeComposition;
            }
        }

        return imeComposing;
    }

    private void OnImeComposition(IMECompositionString composition)
    {
        imeComposing = composition.ToString();
    }

    private static bool MenuBlocksChat(PlayerControllerB player)
    {
        return (player.quickMenuManager != null && player.quickMenuManager.isMenuOpen) || player.inTerminalMenu;
    }

    private static bool CanUseLine(PlayerControllerB player, TMP_InputField field)
    {
        var events = EventSystem.current;
        return player != null && !MenuBlocksChat(player) && events != null &&
               (events.currentSelectedGameObject == null || events.currentSelectedGameObject == field.gameObject);
    }

    private void QueueLineReopen(TMP_InputField field)
    {
        reopenField = field;
        reopenAfterFrame = Time.frameCount;
    }

    private void CancelLineReopen()
    {
        reopenField = null;
        reopenAfterFrame = -1;
    }

    private void KeepLineOpen(HUDManager hud, PlayerControllerB player)
    {
        if (reopenAfterFrame < 0 || Time.frameCount <= reopenAfterFrame)
        {
            return;
        }

        TMP_InputField field = reopenField;
        CancelLineReopen();
        if (field == null || field != hud.chatTextField || !player.isTypingChat || !CanUseLine(player, field))
        {
            return;
        }

        if (!field.isFocused)
        {
            field.Select();
            field.ActivateInputField();
        }
    }

    private void CloseInput(HUDManager hud, PlayerControllerB player)
    {
        CancelLineReopen();
        player.isTypingChat = false;
        if (hud.chatTextField != null)
        {
            hud.chatTextField.text = string.Empty;
        }

        imeComposing = string.Empty;
        EventSystem.current?.SetSelectedGameObject(null);
        if (hud.Chat != null)
        {
            hud.PingHUDElement(hud.Chat);
        }

        if (hud.typingIndicator != null)
        {
            hud.typingIndicator.enabled = false;
        }
    }

    private static void DropTabs(HUDManager hud)
    {
        var field = hud.chatTextField;
        if (field != null && field.text != null && field.text.IndexOf('\t') >= 0)
        {
            field.text = field.text.Replace("\t", string.Empty);
        }
    }

    private void HideVanillaChat(HUDManager hud)
    {
        if (hud == null)
        {
            return;
        }

        if (hiddenHud != null && !ReferenceEquals(hiddenHud, hud))
        {
            RestoreVanillaChat();
        }

        hiddenHud = hud;
        if (hud.Chat != null && hud.Chat.canvasGroup != null)
        {
            if (!vanillaHidden)
            {
                savedChatAlpha = hud.Chat.canvasGroup.alpha;
                savedChatAlphaValid = true;
            }

            hud.Chat.canvasGroup.alpha = 0f;
        }

        if (hud.typingIndicator != null && hud.typingIndicator.enabled)
        {
            hud.typingIndicator.enabled = false;
        }

        vanillaHidden = true;
    }

    private void RestoreVanillaChat()
    {
        if (!vanillaHidden)
        {
            return;
        }

        if (hiddenHud != null && hiddenHud.Chat != null && hiddenHud.Chat.canvasGroup != null && savedChatAlphaValid)
        {
            hiddenHud.Chat.canvasGroup.alpha = savedChatAlpha;
        }

        vanillaHidden = false;
        hiddenHud = null;
        savedChatAlphaValid = false;
    }

    // ---- Harmony patch handlers ----

    private void FinishDeadSubmit(HUDManager hud, PlayerControllerB player, string text)
    {
        bool nonEmpty = text.Trim().Length > 0;
        if (nonEmpty)
        {
            SendChat(text);
        }

        if (nonEmpty && panelOwnsLine && hud.chatTextField != null)
        {
            hud.chatTextField.text = string.Empty;
            imeComposing = string.Empty;
            QueueLineReopen(hud.chatTextField);
        }
        else
        {
            CloseInput(hud, player);
        }
    }

    internal static bool HandleFontUpdateSubmitPrefix(string __0)
    {
        if (current == null || !current.Enabled)
        {
            return true;
        }

        var player = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
        var hud = HUDManager.Instance;
        if (player == null || hud == null || !player.isPlayerDead)
        {
            return true;
        }

        string text = __0 ?? string.Empty;
        if (ChatProtocol.IsSlashCommand(text))
        {
            return true;
        }

        if (current.lastDeadSubmitFrame == Time.frameCount)
        {
            return false;
        }

        current.lastDeadSubmitFrame = Time.frameCount;
        if (!current.Available)
        {
            current.CloseInput(hud, player);
            current.NotifyUnavailable();
            return false;
        }

        current.FinishDeadSubmit(hud, player, text);
        return false;
    }

    internal static bool HandleSubmitPrefix(HUDManager hud, InputAction.CallbackContext context, bool runOriginal, out bool hadLine)
    {
        hadLine = context.performed && hud != null && hud.chatTextField != null &&
                  hud.chatTextField.text != null && hud.chatTextField.text.Trim().Length > 0;

        if (!runOriginal || !context.performed || current == null || !current.Available || hud == null || hud.chatTextField == null)
        {
            return runOriginal;
        }

        var player = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
        string text = hud.chatTextField.text ?? string.Empty;
        if (player == null || !player.isTypingChat || !player.isPlayerDead || ChatProtocol.IsSlashCommand(text))
        {
            return true;
        }

        if (current.lastDeadSubmitFrame == Time.frameCount)
        {
            return false;
        }

        current.lastDeadSubmitFrame = Time.frameCount;
        current.FinishDeadSubmit(hud, player, text);
        return false;
    }

    internal static void HandleSubmitPostfix(HUDManager hud, InputAction.CallbackContext context, bool runOriginal, bool hadLine)
    {
        if (!runOriginal || !context.performed || current == null || !current.Enabled || hud == null)
        {
            return;
        }

        var player = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
        if (player == null)
        {
            return;
        }

        if (player.isPlayerDead && player.isTypingChat)
        {
            current.CloseInput(hud, player);
        }
        else if (hadLine && current.panelOwnsLine && !player.isTypingChat && hud.chatTextField != null)
        {
            player.isTypingChat = true;
            current.QueueLineReopen(hud.chatTextField);
        }
    }

    internal static void HandleEnableChatPostfix(InputAction.CallbackContext context, bool runOriginal)
    {
        if (!runOriginal || !context.performed || current == null || !current.Enabled)
        {
            return;
        }

        var player = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
        var hud = HUDManager.Instance;
        if (player == null || hud == null || hud.chatTextField == null || !player.isPlayerDead || player.isTypingChat || MenuBlocksChat(player))
        {
            return;
        }

        if (!current.Available)
        {
            current.NotifyUnavailable();
            return;
        }

        player.isTypingChat = true;
        hud.chatTextField.Select();
        hud.chatTextField.ActivateInputField();
        if (!current.vanillaHidden)
        {
            if (hud.Chat != null)
            {
                hud.PingHUDElement(hud.Chat, 0.1f, 1f, 1f);
            }

            if (hud.typingIndicator != null)
            {
                hud.typingIndicator.enabled = true;
            }
        }
    }

    internal struct HeardState
    {
        internal bool Watch;
        internal int Count;
        internal string Last;
    }

    internal static HeardState HandleHearPrefix(HUDManager hud, int playerId)
    {
        if (current == null || !current.Enabled || hud == null || RpcExecStageField == null)
        {
            return default;
        }

        int stage = Convert.ToInt32(RpcExecStageField.GetValue(hud));
        if (stage != RpcExecStageExecuteValue)
        {
            return default;
        }

        var round = StartOfRound.Instance;
        var local = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
        if (round == null || round.allPlayerScripts == null || local == null || !local.isPlayerDead)
        {
            return default;
        }

        if (playerId < 0 || playerId >= round.allPlayerScripts.Length || round.allPlayerScripts[playerId] == null ||
            round.allPlayerScripts[playerId].isPlayerDead)
        {
            return default;
        }

        var history = hud.ChatMessageHistory;
        if (history == null)
        {
            return default;
        }

        return new HeardState
        {
            Watch = true,
            Count = history.Count,
            Last = history.Count > 0 ? history[history.Count - 1] : null
        };
    }

    internal static void HandleHearPostfix(HUDManager hud, string chatMessage, int playerId, bool runOriginal, HeardState state)
    {
        if (!runOriginal || !state.Watch || hud == null || AddChatMessageMethod == null)
        {
            return;
        }

        var history = hud.ChatMessageHistory;
        if (history == null)
        {
            return;
        }

        string latest = history.Count > 0 ? history[history.Count - 1] : null;
        if (history.Count != state.Count || !ReferenceEquals(latest, state.Last))
        {
            return;
        }

        var round = StartOfRound.Instance;
        if (round == null || round.allPlayerScripts == null || playerId < 0 || playerId >= round.allPlayerScripts.Length)
        {
            return;
        }

        string senderName = round.allPlayerScripts[playerId].playerUsername;
        AddChatMessageMethod.Invoke(hud, new object[] { chatMessage, senderName, playerId, false });
    }

    public void Dispose()
    {
        if (ReferenceEquals(current, this))
        {
            current = null;
        }

        if (imeKeyboard != null)
        {
            imeKeyboard.onIMECompositionChange -= OnImeComposition;
            imeKeyboard = null;
        }

        CancelLineReopen();
        RestoreVanillaChat();
        UnregisterNetwork();
        overlay?.Dispose();
        overlay = null;
    }

    // ---- Harmony patch registrations ----

    [HarmonyPatch(typeof(HUDManager), "SubmitChat_performed")]
    internal static class SubmitPatch
    {
        [HarmonyPrefix, HarmonyPriority(Priority.Low)]
        private static bool Prefix(HUDManager __instance, InputAction.CallbackContext context, bool __runOriginal, out bool __state)
            => HandleSubmitPrefix(__instance, context, __runOriginal, out __state);

        [HarmonyPostfix]
        private static void Postfix(HUDManager __instance, InputAction.CallbackContext context, bool __runOriginal, bool __state)
            => HandleSubmitPostfix(__instance, context, __runOriginal, __state);
    }

    [HarmonyPatch(typeof(HUDManager), "EnableChat_performed")]
    internal static class OpenPatch
    {
        [HarmonyPostfix, HarmonyBefore("Aueser.LCChineseProject", "ALAN_TEAM.LethalChinese")]
        private static void Postfix(InputAction.CallbackContext context, bool __runOriginal)
            => HandleEnableChatPostfix(context, __runOriginal);
    }

    [HarmonyPatch(typeof(HUDManager), "AddPlayerChatMessageClientRpc")]
    internal static class HearPatch
    {
        [HarmonyPrefix]
        private static void Prefix(HUDManager __instance, int playerId, out HeardState __state)
            => __state = HandleHearPrefix(__instance, playerId);

        [HarmonyPostfix]
        private static void Postfix(HUDManager __instance, string chatMessage, int playerId, bool __runOriginal, HeardState __state)
            => HandleHearPostfix(__instance, chatMessage, playerId, __runOriginal, __state);
    }

    // ---- Spectator chat overlay panel (AdvancedSpectator obsidian + amber palette) ----

    private sealed class ChatOverlay : IDisposable
    {
        private static readonly Color Back = new(0.025f, 0.028f, 0.034f, 0.88f);
        private static readonly Color ActiveEdge = new(0.96f, 0.55f, 0.20f, 0.65f);
        private static readonly Color QuietEdge = new(0.22f, 0.23f, 0.25f, 1f);
        private static readonly Color Muted = new(0.64f, 0.66f, 0.68f, 1f);
        private static readonly Color InputFill = new(1f, 0.48f, 0.14f, 0.14f);

        private readonly Canvas canvas;
        private readonly RectTransform root;
        private readonly RectTransform logArea;
        private readonly RectTransform inputBar;
        private readonly CanvasGroup group;
        private readonly TextMeshProUGUI title;
        private readonly TextMeshProUGUI log;
        private readonly TextMeshProUGUI input;
        private readonly Image[] edges;
        private readonly StringBuilder sb = new();

        private List<string> history;
        private bool typing;
        private bool useChinese = true;
        private bool viaLobby;
        private bool logDirty = true;
        private string inputText = string.Empty;
        private string composingText = string.Empty;
        private int version = -1;
        private int caretIndex = -1;
        private float popupRemaining;
        private float noticeRemaining;
        private float caretTimer;
        private float lineOpen;
        private float lastLogWidth = -1f;

        internal ChatOverlay(TMP_FontAsset font, Material fontMaterial)
        {
            var go = new GameObject("ALAN WatchChat", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            Object.DontDestroyOnLoad(go);
            canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 110;

            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var panelGo = new GameObject("ChatPanel", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            panelGo.transform.SetParent(canvas.transform, false);
            var bg = panelGo.GetComponent<Image>();
            bg.raycastTarget = false;
            bg.color = Back;
            root = bg.rectTransform;
            root.anchorMin = root.anchorMax = root.pivot = Vector2.zero;
            group = panelGo.GetComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;

            edges = CreateBorder(root, QuietEdge, 1f);

            title = CreateText("ChatTitle", root, font, fontMaterial);
            title.color = Muted;
            title.alignment = TextAlignmentOptions.MidlineLeft;
            title.enableWordWrapping = false;

            var logAreaGo = new GameObject("ChatMessages", typeof(RectTransform), typeof(RectMask2D));
            logAreaGo.transform.SetParent(root, false);
            logArea = logAreaGo.GetComponent<RectTransform>();
            logArea.anchorMin = logArea.anchorMax = logArea.pivot = Vector2.zero;

            log = CreateText("ChatLog", logArea, font, fontMaterial);
            log.richText = true;
            log.enableWordWrapping = true;
            log.alignment = TextAlignmentOptions.BottomLeft;
            log.color = new Color(0.92f, 0.92f, 0.92f, 1f);

            var barGo = new GameObject("ChatInput", typeof(RectTransform), typeof(Image));
            barGo.transform.SetParent(root, false);
            var barImg = barGo.GetComponent<Image>();
            barImg.raycastTarget = false;
            barImg.color = InputFill;
            inputBar = barImg.rectTransform;
            inputBar.anchorMin = inputBar.anchorMax = inputBar.pivot = Vector2.zero;

            input = CreateText("ChatInputText", inputBar, font, fontMaterial);
            input.richText = true;
            input.enableWordWrapping = true;
            input.alignment = TextAlignmentOptions.MidlineLeft;
            input.color = Color.white;

            root.gameObject.SetActive(false);
            canvas.gameObject.SetActive(false);
        }

        internal void MatchGameText(TMP_Text messages, TMP_Text line)
        {
            if (messages != null && (log.spriteAsset != messages.spriteAsset || log.textPreprocessor != messages.textPreprocessor))
            {
                log.spriteAsset = messages.spriteAsset;
                log.textPreprocessor = messages.textPreprocessor;
                logDirty = true;
            }

            if (line != null && (input.spriteAsset != line.spriteAsset || input.textPreprocessor != line.textPreprocessor))
            {
                input.spriteAsset = line.spriteAsset;
                input.textPreprocessor = line.textPreprocessor;
            }
        }

        internal void Tick(
            bool shown,
            bool isTyping,
            string currentInput,
            List<string> messageHistory,
            int historyVer,
            bool allowPopup,
            bool cn,
            float dt,
            int caret,
            string composing,
            bool usingLobbyFallback,
            float unavailableNoticeSeconds)
        {
            if (historyVer != version)
            {
                if (version >= 0 && allowPopup && shown)
                {
                    popupRemaining = PopupSeconds;
                }

                version = historyVer;
                logDirty = true;
            }

            if (!allowPopup || (typing && !isTyping))
            {
                popupRemaining = 0f;
            }

            if (isTyping != typing || cn != useChinese || usingLobbyFallback != viaLobby)
            {
                logDirty = true;
            }

            if (isTyping)
            {
                inputText = currentInput ?? string.Empty;
                caretIndex = caret;
                composingText = composing ?? string.Empty;
            }

            typing = isTyping && shown;
            history = messageHistory;
            useChinese = cn;
            viaLobby = usingLobbyFallback;
            noticeRemaining = unavailableNoticeSeconds;

            if (!shown)
            {
                Hide();
                return;
            }

            if (!canvas.gameObject.activeSelf)
            {
                canvas.gameObject.SetActive(true);
            }

            popupRemaining = Mathf.Max(0f, popupRemaining - dt);
            bool wanted = typing || popupRemaining > 0f || noticeRemaining > 0f;

            if (group.alpha <= 0f)
            {
                lineOpen = typing ? 1f : 0f;
            }
            else if (wanted)
            {
                lineOpen = Mathf.MoveTowards(lineOpen, typing ? 1f : 0f, dt / LineSeconds);
            }

            group.alpha = Mathf.MoveTowards(group.alpha, wanted ? 1f : 0f, dt / FadeSeconds);

            bool visible = group.alpha > 0.001f;
            if (root.gameObject.activeSelf != visible)
            {
                root.gameObject.SetActive(visible);
            }

            if (!visible)
            {
                return;
            }

            Layout(dt);
        }

        private void Layout(float dt)
        {
            const float margin = 20f;
            const float width = 520f;
            const float height = 310f;
            const float pad = 12f;
            const float titleH = 22f;
            const float fontPx = 16f;
            const float barMaxH = 34f;

            float easedAlpha = EaseOut(group.alpha);
            float easedLine = EaseOut(lineOpen);
            float barH = barMaxH * easedLine;
            float inner = width - pad * 2f;

            root.sizeDelta = new Vector2(width, height);
            root.anchoredPosition = new Vector2(margin, margin - (1f - easedAlpha) * 8f);

            var titleRt = title.rectTransform;
            titleRt.sizeDelta = new Vector2(inner, titleH);
            titleRt.anchoredPosition = new Vector2(pad, height - pad - titleH);

            inputBar.gameObject.SetActive(lineOpen > 0.001f);
            inputBar.sizeDelta = new Vector2(width - pad, barH);
            inputBar.anchoredPosition = new Vector2(pad * 0.5f, pad * 0.5f);

            float logBottom = pad + barH;
            float logHeight = Mathf.Max(0f, height - pad * 2f - titleH - (barH + pad * 0.5f) * easedLine - pad * 0.5f);
            logArea.sizeDelta = new Vector2(inner, logHeight);
            logArea.anchoredPosition = new Vector2(pad, logBottom);

            Color edgeColor = Color.Lerp(QuietEdge, ActiveEdge, easedLine);
            for (int i = 0; i < edges.Length; i++)
            {
                edges[i].color = edgeColor;
            }

            string heading = noticeRemaining > 0f && !typing
                ? (useChinese ? "观战聊天不可用 · 局域网房主未装观战模组" : "Spectator Chat unavailable · LAN host lacks mod")
                : easedLine > 0.5f
                    ? (viaLobby
                        ? (useChinese ? "观战聊天 (大厅互通) · 回车发送 · ESC 取消" : "Spectator Chat (Lobby) · Enter sends · Esc cancels")
                        : (useChinese ? "观战聊天 · 回车发送 · ESC 取消" : "Spectator Chat · Enter sends · Esc cancels"))
                    : (viaLobby
                        ? (useChinese ? "观战聊天 (大厅互通)" : "Spectator Chat (Lobby)")
                        : (useChinese ? "观战聊天" : "Spectator Chat"));
            title.color = noticeRemaining > 0f && !typing ? new Color(1f, 0.64f, 0.26f, 1f) : Muted;
            if (title.text != heading)
            {
                title.text = heading;
            }

            if (logDirty || !Mathf.Approximately(lastLogWidth, inner))
            {
                logDirty = false;
                lastLogWidth = inner;
                title.fontSize = 13f;

                sb.Clear();
                if (history != null)
                {
                    int start = Mathf.Max(0, history.Count - MaxVisibleLines);
                    for (int i = start; i < history.Count; i++)
                    {
                        if (sb.Length > 0)
                        {
                            sb.Append('\n');
                        }

                        sb.Append(history[i]);
                    }
                }

                log.fontSize = fontPx;
                log.text = sb.ToString();
                float preferredH = Mathf.Ceil(log.GetPreferredValues(log.text, inner, 0f).y);
                var logRt = log.rectTransform;
                logRt.sizeDelta = new Vector2(inner, preferredH);
                logRt.anchoredPosition = Vector2.zero;
            }

            if (easedLine <= 0.001f)
            {
                return;
            }

            input.alpha = easedLine;
            caretTimer = (caretTimer + dt) % 1f;
            string caretGlyph = typing && caretTimer < 0.5f
                ? "<color=#FF7A1F>|</color>"
                : "<color=#00000000>|</color>";

            input.fontSize = fontPx;
            if (inputText.Length == 0 && composingText.Length == 0)
            {
                input.text = caretGlyph + "<color=#8E9194>" + (useChinese ? "输入消息…" : "Type a message…") + "</color>";
            }
            else
            {
                int at = caretIndex < 0 || caretIndex > inputText.Length ? inputText.Length : caretIndex;
                string comp = composingText.Length == 0
                    ? string.Empty
                    : "<u><color=#FFD08A>" + ChatProtocol.NoMarkup(composingText) + "</color></u>";
                input.text = ChatProtocol.NoMarkup(inputText.Substring(0, at)) + comp + caretGlyph + ChatProtocol.NoMarkup(inputText.Substring(at));
            }

            var inRt = input.rectTransform;
            inRt.sizeDelta = new Vector2(width - pad * 2f, barMaxH);
            inRt.anchoredPosition = new Vector2(pad * 0.5f, (barH - barMaxH) * 0.5f);
        }

        internal void Hide()
        {
            typing = false;
            popupRemaining = 0f;
            lineOpen = 0f;
            group.alpha = 0f;
            if (root != null && root.gameObject.activeSelf)
            {
                root.gameObject.SetActive(false);
            }

            if (canvas != null && canvas.gameObject.activeSelf)
            {
                canvas.gameObject.SetActive(false);
            }
        }

        private static float EaseOut(float t)
        {
            float inv = 1f - Mathf.Clamp01(t);
            return 1f - inv * inv * inv;
        }

        private static TextMeshProUGUI CreateText(string name, Transform parent, TMP_FontAsset font, Material material)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<TextMeshProUGUI>();
            t.font = font;
            if (material != null)
            {
                t.fontSharedMaterial = material;
            }

            t.raycastTarget = false;
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.zero;
            return t;
        }

        private static Image[] CreateBorder(RectTransform parent, Color color, float thickness)
        {
            return new[]
            {
                CreateEdge(parent, "Top", 0, 1, 1, 1, 0, -thickness, 0, 0, color),
                CreateEdge(parent, "Bottom", 0, 0, 1, 0, 0, 0, 0, thickness, color),
                CreateEdge(parent, "Left", 0, 0, 0, 1, 0, 0, thickness, 0, color),
                CreateEdge(parent, "Right", 1, 0, 1, 1, -thickness, 0, 0, 0, color),
            };
        }

        private static Image CreateEdge(RectTransform parent, string name, float x0, float y0, float x1, float y1, float l, float b, float r, float top, Color c)
        {
            var img = new GameObject("Edge_" + name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            img.transform.SetParent(parent, false);
            img.raycastTarget = false;
            img.color = c;
            var rt = img.rectTransform;
            rt.anchorMin = new Vector2(x0, y0);
            rt.anchorMax = new Vector2(x1, y1);
            rt.offsetMin = new Vector2(l, b);
            rt.offsetMax = new Vector2(r, top);
            return img;
        }

        public void Dispose()
        {
            if (canvas != null)
            {
                Object.Destroy(canvas.gameObject);
            }
        }
    }
}
