// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using DunGen;
using GameNetcodeStuff;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using Key = UnityEngine.InputSystem.Key;

namespace AlanTeam.Watch;

internal readonly struct KeyMap
{
    internal readonly Key Track, FirstPerson, Film, Native, PrevStyle, NextStyle, ToggleCards;

    internal KeyMap(Key track, Key firstPerson, Key film, Key native, Key prevStyle, Key nextStyle, Key toggleCards)
    {
        Track = track;
        FirstPerson = firstPerson;
        Film = film;
        Native = native;
        PrevStyle = prevStyle;
        NextStyle = nextStyle;
        ToggleCards = toggleCards;
    }
}

internal sealed class Rig
{
    private enum Perspective { Native, Route, Eyes, Rail }
    private enum Area { Inside, Ship, Vehicle, Outside }

    private const float ProbeRadius = 0.27f;
    private const float ClearanceRadius = 0.24f;
    private const float CloseHideDistance = 0.58f;
    private const float EyeBodyHideDistance = 0.60f;
    private const float EyeArmsShowDistance = 0.18f;

    private static readonly float[] DodgeAngles = { 25f, -25f, 48f, -48f };

    private Perspective mode;
    private Area area = Area.Outside;
    private readonly string[] zh = { "环绕", "右侧平移", "左侧平移", "越肩", "迎面", "升降", "俯瞰", "低机位", "推拉", "弧线", "长距跟拍", "居中" };
    private readonly string[] en = { "Orbit", "Truck R", "Truck L", "Shoulder", "Lead", "Crane", "Aerial", "Low", "Dolly", "Arc", "Long", "Center" };

    private int style;
    private bool fixedPoint, placed, hasStation, hideCloseSubject, hasFpPitch, hasLastPose, returningNative, hideBodyNow, showArmsNow;
    private float zoom = 1f;
    private PlayerControllerB subject;
    private Camera borrowed;

    private Vector3 original, filtered, station, armDir, trailForward, smoothVel, lastSubjectPos, lastWorldPos, lastFocus, blendFromOffset;
    private Quaternion orientation, aim, lastWorldRot, blendFromRot;
    private float clip, time, probe, heading, armDist, fpPitch, blendT = 0.26f, blendDur = 0.26f;

    private readonly Vector3[] trail = new Vector3[48];
    private int head, length;

    private Dungeon cachedDungeon;
    private Tile cachedTile;
    private int cachedTileCount;
    private float nextTileProbe;

    private readonly List<Renderer> hide = new();
    private readonly List<(Renderer part, bool prior)> saved = new();
    private float refresh;
    private SkinnedMeshRenderer arms;
    private bool enabled, off;
    private ShadowCastingMode shadow;
    private int mask;

    private static string Label(Key key) => Shots.FormatKeyName(key.ToString());

    internal static bool Pressed(Keyboard keys, Key key)
    {
        if (keys == null || key == Key.None) return false;
        try { return keys[key]?.wasPressedThisFrame == true; }
        catch (ArgumentOutOfRangeException) { return false; }
    }

    private static Area Classify(PlayerControllerB p) =>
        p.inVehicleAnimation ? Area.Vehicle :
        p.isInsideFactory ? Area.Inside :
        p.isInHangarShipRoom ? Area.Ship :
        Area.Outside;

    public string Caption(bool cn, KeyMap map)
    {
        string track = Label(map.Track);
        string pov = Label(map.FirstPerson);
        string film = Label(map.Film);
        string native = Label(map.Native);
        string styles = $"{Label(map.PrevStyle)}/{Label(map.NextStyle)}";
        string cards = map.ToggleCards != Key.None ? (cn ? $"  {Label(map.ToggleCards)} 卡片" : $"  {Label(map.ToggleCards)} Cards") : "";
        string zoomTag = Mathf.Abs(zoom - 1f) > 0.04f ? $" · {zoom:0.0}x" : "";

        return mode switch
        {
            Perspective.Eyes => cn ? $"{pov} 第一人称 · {native} 原版" : $"{pov} First person / {native} Back",
            Perspective.Route => fixedPoint
                ? area switch
                {
                    Area.Outside or Area.Vehicle => cn ? $"{track} 室外航拍  {styles}{zoomTag} · {native} 原版" : $"{track} Aerial  {styles}{zoomTag} / {native} Back",
                    _ => cn ? $"{track} 定点监视  {styles}{zoomTag} · {native} 原版" : $"{track} Monitor  {styles}{zoomTag} / {native} Back"
                }
                : area switch
                {
                    Area.Vehicle => cn ? $"{track} 载具追拍  {styles}{zoomTag} · {native} 原版" : $"{track} Chase  {styles}{zoomTag} / {native} Back",
                    Area.Outside => cn ? $"{track} 室外跟拍  {styles}{zoomTag} · {native} 原版" : $"{track} Outdoor Track  {styles}{zoomTag} / {native} Back",
                    _ => cn ? $"{track} 路径跟随  {styles}{zoomTag} · {native} 原版" : $"{track} Travelling  {styles}{zoomTag} / {native} Back"
                },
            Perspective.Rail => cn
                ? $"{film} {zh[style]}  {styles}{zoomTag} · {native} 原版"
                : $"{film} {en[style]}  {styles}{zoomTag} / {native} Back",
            _ => (cn ? $"{track} 运镜  {pov} 第一人称  {film} 电影  {native} 原版" : $"{track} Track  {pov} POV  {film} Film  {native} Back") + cards
        };
    }

    private void BeginBlend(float duration)
    {
        if (!hasLastPose) return;
        blendFromOffset = lastWorldPos - lastFocus;
        blendFromRot = lastWorldRot;
        blendDur = Mathf.Max(0.05f, duration);
        blendT = 0f;
    }

    private void Restart(bool keepBlend = false)
    {
        length = 0;
        placed = false;
        hasStation = false;
        hideCloseSubject = false;
        hasFpPitch = false;
        time = probe = refresh = nextTileProbe = 0f;
        smoothVel = Vector3.zero;
        trailForward = Vector3.zero;
        cachedTile = null;
        hide.Clear();
        if (!keepBlend)
        {
            blendT = blendDur;
            returningNative = false;
            hideBodyNow = false;
            showArmsNow = false;
        }
    }

    public void Leave()
    {
        Restore();
        subject = null;
        mode = Perspective.Native;
        zoom = 1f;
        hasLastPose = false;
        returningNative = false;
        hideBodyNow = false;
        showArmsNow = false;
        cachedDungeon = null;
        cachedTile = null;
        cachedTileCount = 0;
        Restart();
    }

    public bool Input(Keyboard keys, Mouse mouse, KeyMap map)
    {
        if (keys == null || !Application.isFocused) return false;
        bool changed = false;
        var before = mode;
        if (Pressed(keys, map.Native)) mode = Perspective.Native;
        else if (Pressed(keys, map.FirstPerson)) mode = Perspective.Eyes;
        else if (Pressed(keys, map.Film)) mode = Perspective.Rail;
        else if (Pressed(keys, map.Track)) mode = Perspective.Route;

        if (before != mode)
        {
            if (mode == Perspective.Native)
            {
                if (hasLastPose)
                {
                    BeginBlend(0.25f);
                    returningNative = true;
                    Restart(keepBlend: true);
                }
                else
                {
                    returningNative = false;
                    Restart(keepBlend: false);
                }
            }
            else
            {
                returningNative = false;
                float duration = (before == Perspective.Eyes || mode == Perspective.Eyes)
                    ? 0.28f
                    : before == Perspective.Native ? 0.26f : 0.28f;
                bool canBlend = hasLastPose;
                if (canBlend) BeginBlend(duration);
                Restart(keepBlend: canBlend);
            }
            changed = true;
        }

        int dir = (Pressed(keys, map.NextStyle) ? 1 : 0) - (Pressed(keys, map.PrevStyle) ? 1 : 0);
        if (dir != 0)
        {
            if (mode == Perspective.Rail)
            {
                BeginBlend(0.32f);
                style = Shots.Cycle(style, dir, 12);
                time = 0f;
                changed = true;
            }
            else if (mode == Perspective.Route)
            {
                BeginBlend(0.32f);
                fixedPoint = !fixedPoint;
                hasStation = false;
                probe = 0f;
                changed = true;
            }
        }

        if (mouse != null && (mode == Perspective.Route || mode == Perspective.Rail))
        {
            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f)
            {
                float updated = Shots.ClampZoom(zoom, scroll);
                if (Mathf.Abs(updated - zoom) > 0.001f)
                {
                    zoom = updated;
                    changed = true;
                }
            }
        }

        return changed;
    }

    private static Vector3 ProbeArm(Vector3 focus, Vector3 desired, int worldMask, out float clearDist)
    {
        Vector3 delta = desired - focus;
        float dist = delta.magnitude;
        if (dist < 0.02f)
        {
            clearDist = dist;
            return desired;
        }

        Vector3 dir = delta / dist;
        Vector3 result = desired;
        float resolved = dist;
        Vector3 hitNormal = -dir;
        bool hitWall = Physics.SphereCast(focus, ProbeRadius, dir, out var hit, dist, worldMask, QueryTriggerInteraction.Ignore);
        if (hitWall)
        {
            resolved = Mathf.Max(0.18f, hit.distance - 0.06f);
            result = focus + dir * resolved;
            hitNormal = hit.normal;
        }

        if (Physics.CheckSphere(result, ClearanceRadius, worldMask, QueryTriggerInteraction.Ignore))
        {
            Vector3 nudged = result + hitNormal * 0.14f;
            if (!Physics.CheckSphere(nudged, ClearanceRadius, worldMask, QueryTriggerInteraction.Ignore)
                && !Physics.Linecast(focus, nudged, worldMask, QueryTriggerInteraction.Ignore))
            {
                result = nudged;
                resolved = (result - focus).magnitude;
            }
            else
            {
                resolved = Mathf.Max(0.18f, resolved - 0.16f);
                result = focus + dir * resolved;
            }
        }

        clearDist = resolved;
        return result;
    }

    private static float ScoreVisibility(PlayerControllerB p, Vector3 camPos, int worldMask)
    {
        Vector3 basePos = p.transform.position;
        Vector3 right = p.transform.right * 0.24f;
        Vector3 headPos = p.gameplayCamera ? p.gameplayCamera.transform.position : basePos + Vector3.up * 1.55f;
        Vector3 chestPos = basePos + Vector3.up * (p.isCrouching ? 0.78f : 1.15f);

        int visible = 0;
        if (!Physics.Linecast(camPos, headPos, worldMask, QueryTriggerInteraction.Ignore)) visible++;
        if (!Physics.Linecast(camPos, chestPos, worldMask, QueryTriggerInteraction.Ignore)) visible++;
        if (!Physics.Linecast(camPos, chestPos + right, worldMask, QueryTriggerInteraction.Ignore)) visible++;
        if (!Physics.Linecast(camPos, chestPos - right, worldMask, QueryTriggerInteraction.Ignore)) visible++;
        return visible * 0.25f;
    }

    private static Vector3 ApplyGroundClearance(PlayerControllerB p, Vector3 candidate, Area currentArea, int worldMask)
    {
        if (currentArea != Area.Outside && currentArea != Area.Vehicle) return candidate;
        int groundMask = StartOfRound.Instance && StartOfRound.Instance.walkableSurfacesMask != 0
            ? StartOfRound.Instance.walkableSurfacesMask
            : worldMask;
        if (!Physics.Raycast(candidate + Vector3.up * 1.0f, Vector3.down, out var ground, 3.0f, groundMask, QueryTriggerInteraction.Ignore))
            return candidate;

        float minY = ground.point.y + 0.65f;
        if (candidate.y >= minY) return candidate;

        float rise = minY - candidate.y;
        if (Physics.Raycast(candidate, Vector3.up, out var ceiling, rise + 0.35f, worldMask, QueryTriggerInteraction.Ignore))
            rise = Mathf.Max(0f, ceiling.distance - 0.35f);

        candidate.y += rise;
        return candidate;
    }

    private static Vector3 ResolveDodgedTarget(PlayerControllerB p, Vector3 focus, Vector3 desired, Area currentArea, int worldMask)
    {
        Vector3 groundedPrimary = ApplyGroundClearance(p, desired, currentArea, worldMask);
        Vector3 primaryPos = ProbeArm(focus, groundedPrimary, worldMask, out float primaryDist);
        float desiredDist = (groundedPrimary - focus).magnitude;
        if (desiredDist < 0.05f || primaryDist >= Mathf.Min(desiredDist * 0.62f, 1.15f))
            return primaryPos;

        Vector3 baseOffset = desired - focus;
        float bestScore = primaryDist * (0.4f + 0.6f * ScoreVisibility(p, primaryPos, worldMask));
        Vector3 bestPos = primaryPos;

        for (int i = 0; i < DodgeAngles.Length; i++)
        {
            float angle = DodgeAngles[i];
            Vector3 rotated = focus + Quaternion.Euler(0f, angle, 0f) * baseOffset;
            Vector3 grounded = ApplyGroundClearance(p, rotated, currentArea, worldMask);
            Vector3 probed = ProbeArm(focus, grounded, worldMask, out float dist);
            float vis = ScoreVisibility(p, probed, worldMask);
            float weight = Mathf.Abs(angle) < 35f ? 0.94f : 0.86f;
            float score = dist * (0.4f + 0.6f * vis) * weight;
            if (score > bestScore)
            {
                bestScore = score;
                bestPos = probed;
            }
        }

        // Also test a slightly elevated dodge over low railings/crates/barriers.
        Vector3 highCand = ApplyGroundClearance(p, desired + Vector3.up * 0.38f, currentArea, worldMask);
        Vector3 highProbed = ProbeArm(focus, highCand, worldMask, out float highDist);
        float highVis = ScoreVisibility(p, highProbed, worldMask);
        float highScore = highDist * (0.4f + 0.6f * highVis) * 0.92f;
        if (highScore > bestScore) bestPos = highProbed;

        return bestPos;
    }

    private Tile ResolveIndoorTile(PlayerControllerB p)
    {
        var runtime = RoundManager.Instance ? RoundManager.Instance.dungeonGenerator : null;
        var dungeon = runtime != null ? runtime.Generator.CurrentDungeon : null;
        if (dungeon == null || dungeon.AllTiles == null || dungeon.AllTiles.Count == 0)
        {
            cachedDungeon = null;
            cachedTile = null;
            cachedTileCount = 0;
            return null;
        }

        if (dungeon != cachedDungeon || cachedTileCount != dungeon.AllTiles.Count)
        {
            cachedDungeon = dungeon;
            cachedTileCount = dungeon.AllTiles.Count;
            cachedTile = null;
            nextTileProbe = 0f;
        }

        if (Time.unscaledTime < nextTileProbe && cachedTile && cachedTile.HasValidBounds && cachedTile.gameObject.activeInHierarchy)
            return cachedTile;

        nextTileProbe = Time.unscaledTime + 0.25f;
        Vector3 feet = p.transform.position;
        int floorMask = StartOfRound.Instance && StartOfRound.Instance.walkableSurfacesMask != 0
            ? StartOfRound.Instance.walkableSurfacesMask
            : StartOfRound.Instance.collidersAndRoomMaskAndDefault;

        if (Physics.Raycast(feet + Vector3.up * 0.4f, Vector3.down, out var floor, 3.5f, floorMask, QueryTriggerInteraction.Ignore))
        {
            var hitTile = floor.collider.GetComponentInParent<Tile>();
            if (IsTileValidFor(hitTile, dungeon, feet))
            {
                cachedTile = hitTile;
                return cachedTile;
            }
        }

        if (IsTileValidFor(cachedTile, dungeon, feet)) return cachedTile;

        Tile smallest = null;
        float bestVolume = float.PositiveInfinity;
        for (int i = 0; i < dungeon.AllTiles.Count; i++)
        {
            var t = dungeon.AllTiles[i];
            if (!IsTileValidFor(t, dungeon, feet)) continue;
            Vector3 s = t.Placement.LocalBounds.size;
            float vol = s.x * s.y * s.z;
            if (vol < bestVolume)
            {
                bestVolume = vol;
                smallest = t;
            }
        }

        cachedTile = smallest;
        return cachedTile;
    }

    private static bool IsTileValidFor(Tile tile, Dungeon dungeon, Vector3 worldPos)
    {
        if (!tile || tile.Dungeon != dungeon || !tile.HasValidBounds || !tile.gameObject.activeInHierarchy) return false;
        Vector3 local = tile.transform.InverseTransformPoint(worldPos);
        Bounds b = tile.Placement.LocalBounds;
        b.Expand(new Vector3(0.4f, 0.8f, 0.4f));
        return b.Contains(local);
    }

    private static Vector3 ClampInsideTile(Tile tile, Vector3 worldCandidate)
    {
        if (!tile || !tile.HasValidBounds) return worldCandidate;
        Vector3 local = tile.transform.InverseTransformPoint(worldCandidate);
        Bounds b = tile.Placement.LocalBounds;
        Vector3 min = b.min + new Vector3(0.35f, 0.35f, 0.35f);
        Vector3 max = b.max - new Vector3(0.35f, 0.35f, 0.35f);
        if (min.x <= max.x) local.x = Mathf.Clamp(local.x, min.x, max.x);
        if (min.y <= max.y) local.y = Mathf.Clamp(local.y, min.y, max.y);
        if (min.z <= max.z) local.z = Mathf.Clamp(local.z, min.z, max.z);
        return tile.transform.TransformPoint(local);
    }

    private Vector3 Follow(PlayerControllerB p, Vector3 focus, Vector3 fallbackBack, Area currentArea, int worldMask)
    {
        if (length == 0 || (trail[head] - focus).sqrMagnitude > 0.0625f)
        {
            head = (head + 1) % trail.Length;
            trail[head] = focus;
            length = Math.Min(length + 1, trail.Length);
        }

        if (length >= 3)
        {
            Vector3 old = trail[Shots.Cycle(head, -Math.Min(length - 1, 6), trail.Length)];
            Vector3 move = focus - old;
            move.y = 0f;
            if (move.sqrMagnitude > 0.09f)
            {
                Vector3 dir = move.normalized;
                trailForward = trailForward.sqrMagnitude < 0.01f
                    ? dir
                    : Vector3.Slerp(trailForward, dir, 0.14f).normalized;
            }
        }

        Vector3 pathBack = trailForward.sqrMagnitude > 0.01f ? -trailForward : fallbackBack;

        if (!fixedPoint)
        {
            float targetDist = currentArea switch
            {
                Area.Ship => 1.75f * zoom,
                Area.Vehicle => 4.2f * zoom,
                Area.Outside => 3.6f * zoom,
                _ => 2.4f * zoom
            };
            float height = currentArea switch
            {
                Area.Ship => 0.42f,
                Area.Vehicle => 1.65f,
                Area.Outside => 1.15f,
                _ => 0.68f
            };

            int stepsBack = currentArea == Area.Outside ? 14 : currentArea == Area.Ship ? 6 : 10;
            Vector3 anchor = trail[Shots.Cycle(head, -Math.Min(length - 1, stepsBack), trail.Length)];
            Vector3 fromFocus = anchor - focus;
            if (fromFocus.sqrMagnitude < 1.2f)
                anchor = focus + pathBack * targetDist;
            else
                anchor = focus + fromFocus.normalized * Mathf.Clamp(fromFocus.magnitude, targetDist * 0.75f, targetDist * 1.15f);

            return anchor + Vector3.up * height;
        }

        // Fixed monitor (indoors/ship) or high-angle aerial surveillance (outdoors/vehicle).
        float maxStationDist = (currentArea == Area.Outside || currentArea == Area.Vehicle ? 14f : 7.5f) * Mathf.Max(1f, zoom);
        if (time >= probe || !hasStation)
        {
            probe = time + 0.30f;
            bool needRepick = !hasStation
                || (station - focus).sqrMagnitude > maxStationDist * maxStationDist
                || ScoreVisibility(p, station, worldMask) < 0.5f;

            if (needRepick)
            {
                Tile roomTile = currentArea == Area.Inside ? ResolveIndoorTile(p) : null;
                bool outdoorLike = currentArea == Area.Outside || currentArea == Area.Vehicle;
                Vector3 probeOrigin = outdoorLike
                    ? focus + Vector3.ClampMagnitude(smoothVel * 1.4f, 4.5f)
                    : focus;

                int rays = outdoorLike ? 8 : 6;
                float radius = currentArea switch
                {
                    Area.Ship => 2.2f * zoom,
                    Area.Vehicle => 8.5f * zoom,
                    Area.Outside => 6.8f * zoom,
                    _ => 4.1f * zoom
                };
                float baseHeight = currentArea switch
                {
                    Area.Ship => 0.55f,
                    Area.Vehicle => 3.4f,
                    Area.Outside => 2.9f,
                    _ => 1.65f
                };

                float bestScore = -1f;
                Vector3 bestCandidate = focus + pathBack * (radius * 0.6f) + Vector3.up * baseHeight;
                bool foundGood = false;

                for (int i = 0; i < rays; i++)
                {
                    float angle = (360f / rays) * i + 22.5f;
                    float h = baseHeight + (i % 2 == 0 ? 0.35f : -0.2f);
                    Vector3 raw = probeOrigin + Quaternion.Euler(0f, angle, 0f) * pathBack * radius + Vector3.up * h;
                    if (roomTile) raw = ClampInsideTile(roomTile, raw);
                    raw = ApplyGroundClearance(p, raw, currentArea, worldMask);

                    Vector3 placedPos = ProbeArm(focus, raw, worldMask, out float dist);
                    if (dist < 0.9f) continue;
                    if (Physics.CheckSphere(placedPos, ClearanceRadius, worldMask, QueryTriggerInteraction.Ignore)) continue;

                    float floorMax = outdoorLike ? 18f : 10f;
                    if (!Physics.Raycast(placedPos, Vector3.down, floorMax, worldMask, QueryTriggerInteraction.Ignore)) continue;

                    float vis = ScoreVisibility(p, placedPos, worldMask);
                    if (vis < 0.75f) continue;

                    // Prefer comfortable framing distance with travel headroom.
                    float ideal = radius * 0.75f;
                    float distFit = 1f - Mathf.Clamp01(Mathf.Abs(dist - ideal) / Mathf.Max(1f, radius));
                    float score = vis * 2.0f + distFit + Mathf.Min(dist, radius) * 0.12f;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestCandidate = placedPos;
                        foundGood = true;
                    }
                }

                if (foundGood)
                {
                    station = bestCandidate;
                    hasStation = true;
                }
                else if (!hasStation)
                {
                    station = ResolveDodgedTarget(p, focus, bestCandidate, currentArea, worldMask);
                    hasStation = true;
                }
            }
        }

        return station;
    }

    private void RefreshHiddenRenderers(PlayerControllerB p)
    {
        hide.Clear();
        AddHidden(p.thisPlayerModel);
        AddHidden(p.thisPlayerModelLOD1);
        AddHidden(p.thisPlayerModelLOD2);

        if (p.headCostumeContainer)
            foreach (var r in p.headCostumeContainer.GetComponentsInChildren<Renderer>(true))
                AddHidden(r);
        if (p.lowerTorsoCostumeContainer)
            foreach (var r in p.lowerTorsoCostumeContainer.GetComponentsInChildren<Renderer>(true))
                AddHidden(r);

        // Hide third-party cosmetics (e.g. MoreCompany hats/backpacks) attached to player bones,
        // while keeping held items, arms, and world-space UI intact.
        var all = p.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < all.Length; i++)
        {
            var r = all[i];
            if (!r || r == p.thisPlayerModelArms) continue;
            if (r is not MeshRenderer && r is not SkinnedMeshRenderer) continue;
            Transform t = r.transform;
            if (IsDescendantOf(t, p.localItemHolder)
                || IsDescendantOf(t, p.serverItemHolder)
                || IsDescendantOf(t, p.serverItemHolderNonTorsoRelative))
                continue;
            if (r.GetComponentInParent<GrabbableObject>() != null) continue;
            if (r.GetComponentInParent<Canvas>() != null) continue;
            AddHidden(r);
        }
    }

    private void AddHidden(Renderer r)
    {
        if (r && !hide.Contains(r)) hide.Add(r);
    }

    private static bool IsDescendantOf(Transform child, Transform ancestor)
    {
        if (!child || !ancestor) return false;
        Transform cur = child;
        while (cur != null)
        {
            if (cur == ancestor) return true;
            cur = cur.parent;
        }
        return false;
    }

    public void Pose(StartOfRound round, PlayerControllerB p)
    {
        if (!round || !round.spectateCamera || !p || p.isPlayerDead || !p.isPlayerControlled || !p.gameplayCamera) return;

        var currentArea = Classify(p);
        float dt = Mathf.Min(0.09f, Time.unscaledDeltaTime);
        var eye = p.gameplayCamera.transform;
        Vector3 subjPos = p.transform.position;
        Vector3 focus = Vector3.Lerp(subjPos, eye.position, 0.69f);

        if (subject != p || area != currentArea)
        {
            subject = p;
            area = currentArea;
            lastSubjectPos = subjPos;
            hasLastPose = false;
            Restart(keepBlend: false);
        }

        if (mode == Perspective.Native && !returningNative)
        {
            var nativeLens = round.spectateCamera.transform;
            lastWorldPos = nativeLens.position;
            lastWorldRot = nativeLens.rotation;
            lastFocus = focus;
            hasLastPose = true;
            hideBodyNow = false;
            showArmsNow = false;
            lastSubjectPos = subjPos;
            return;
        }

        if (dt > 0.0001f)
        {
            Vector3 instVel = (subjPos - lastSubjectPos) / dt;
            instVel.y = 0f;
            if (instVel.sqrMagnitude > 400f) instVel = Vector3.zero;
            smoothVel = Vector3.Lerp(smoothVel, instVel, 1f - Mathf.Exp(-dt * 5f));
        }
        lastSubjectPos = subjPos;

        Vector3 position = eye.position;
        Quaternion rotation = eye.rotation;
        time += dt;
        int worldMask = round.collidersAndRoomMaskAndDefault;

        if (mode == Perspective.Native)
        {
            // Smoothly arc back into the live vanilla spectateCamera pose before handing off control.
            var nativeLens = round.spectateCamera.transform;
            position = nativeLens.position;
            rotation = nativeLens.rotation;
            hideCloseSubject = false;
        }
        else if (mode != Perspective.Eyes)
        {
            if (placed && (filtered - focus).sqrMagnitude > 144f)
            {
                Restart(keepBlend: false);
                time = dt;
            }

            float yaw = p.transform.eulerAngles.y;
            heading = placed ? Shots.SmoothAngleDelta(heading, yaw, dt, style == 10 ? 2f : 5f) : yaw;
            Quaternion facing = Quaternion.Euler(0f, heading, 0f);

            Vector3 desired;
            if (mode == Perspective.Route)
            {
                desired = Follow(p, focus, facing * Vector3.back, currentArea, worldMask);
            }
            else
            {
                var rail = Shots.Rail(style, time);
                float scale = Shots.ContextScale(currentArea == Area.Inside, currentArea == Area.Ship, currentArea == Area.Vehicle) * zoom;
                desired = subjPos + facing * new Vector3(rail.x * scale, rail.y * Mathf.Min(scale, 1.35f), rail.z * scale);
            }

            Vector3 dodged = ResolveDodgedTarget(p, focus, desired, currentArea, worldMask);
            Vector3 targetDelta = dodged - focus;
            float targetDist = Mathf.Max(0.22f, targetDelta.magnitude);
            Vector3 targetDir = targetDelta.sqrMagnitude > 0.0001f ? targetDelta / targetDist : (facing * Vector3.back);

            if (!placed)
            {
                armDir = targetDir;
                armDist = targetDist;
            }
            else
            {
                armDir = Vector3.Slerp(armDir, targetDir, 1f - Mathf.Exp(-dt * 9f)).normalized;
                float distAlpha = Shots.AsymmetricAlpha(armDist, targetDist, dt, 30f, 3.4f);
                armDist = Mathf.Lerp(armDist, targetDist, distAlpha);
            }

            Vector3 smoothGoal = ApplyGroundClearance(p, focus + armDir * armDist, currentArea, worldMask);
            filtered = ProbeArm(focus, smoothGoal, worldMask, out float finalDist);
            armDist = Mathf.Min(armDist, finalDist);

            hideCloseSubject = finalDist < CloseHideDistance;
            if (hideCloseSubject && time >= refresh)
            {
                refresh = time + 0.5f;
                RefreshHiddenRenderers(p);
            }

            Vector3 lookDelta = focus - filtered;
            Quaternion look = lookDelta.sqrMagnitude > 0.0004f ? Quaternion.LookRotation(lookDelta) : eye.rotation;
            aim = placed ? Quaternion.Slerp(aim, look, 1f - Mathf.Exp(-dt * 12f)) : look;
            placed = true;
            position = filtered;
            rotation = aim;
        }
        else
        {
            hideCloseSubject = false;
            if (time >= refresh)
            {
                refresh = time + 0.5f;
                RefreshHiddenRenderers(p);
            }

            // Smooth sudden single-frame remote pitch jumps (e.g. shovel/interaction glitches).
            if (!p.IsOwner && !p.inVehicleAnimation && !p.isClimbingLadder && !p.jetpackControls)
            {
                Vector3 localEuler = eye.localEulerAngles;
                if (!hasFpPitch)
                {
                    fpPitch = localEuler.x;
                    hasFpPitch = true;
                }
                else
                {
                    float filteredPitch = Shots.ClampPitchJump(fpPitch, localEuler.x, 28f);
                    fpPitch = Shots.SmoothAngleDelta(fpPitch, filteredPitch, dt, 18f);
                }
                localEuler.x = fpPitch;
                rotation = (eye.parent != null ? eye.parent.rotation : Quaternion.identity) * Quaternion.Euler(localEuler);
            }
            else
            {
                hasFpPitch = false;
            }
            placed = true;
        }

        // Focus-relative spherical arc blend with per-frame anti-clip protection.
        bool blending = blendT < blendDur;
        if (blending)
        {
            blendT += dt;
            Vector3 targetOffset = position - focus;
            if ((blendFromOffset - targetOffset).sqrMagnitude > 100f)
            {
                blendT = blendDur;
                returningNative = false;
                blending = false;
            }
            else if (blendT >= blendDur && returningNative)
            {
                returningNative = false;
                lastWorldPos = position;
                lastWorldRot = rotation;
                lastFocus = focus;
                hasLastPose = true;
                hideBodyNow = false;
                showArmsNow = false;
                return;
            }
            else
            {
                float t = Shots.SmootherStep(blendT / blendDur);
                float fromDist = blendFromOffset.magnitude;
                float toDist = targetOffset.magnitude;
                Vector3 arcPos;
                if (fromDist > 0.08f && toDist > 0.08f)
                {
                    Vector3 fromDir = blendFromOffset / fromDist;
                    Vector3 toDir = targetOffset / toDist;
                    if (Vector3.Dot(fromDir, toDir) < -0.98f)
                    {
                        Vector3 side = Vector3.Cross(Vector3.up, fromDir);
                        if (side.sqrMagnitude < 0.01f) side = Vector3.right;
                        side.Normalize();
                        Vector3 midDir = t < 0.5f
                            ? Vector3.Slerp(fromDir, side, t * 2f)
                            : Vector3.Slerp(side, toDir, (t - 0.5f) * 2f);
                        arcPos = focus + midDir.normalized * Mathf.Lerp(fromDist, toDist, t);
                    }
                    else
                    {
                        arcPos = focus + Vector3.Slerp(fromDir, toDir, t).normalized * Mathf.Lerp(fromDist, toDist, t);
                    }
                }
                else
                {
                    arcPos = focus + Vector3.Lerp(blendFromOffset, targetOffset, t);
                }

                if ((arcPos - focus).magnitude > 0.25f)
                {
                    arcPos = ApplyGroundClearance(p, arcPos, currentArea, worldMask);
                    position = ProbeArm(focus, arcPos, worldMask, out _);
                }
                else
                {
                    position = arcPos;
                }
                rotation = Quaternion.Slerp(blendFromRot, rotation, t);
                blending = blendT < blendDur;
            }
        }

        // Distance-staged 1st <-> 3rd person visibility prevents helmet-interior clipping and floating arms.
        float eyeDist = (position - eye.position).magnitude;
        showArmsNow = mode == Perspective.Eyes && (!blending || eyeDist <= EyeArmsShowDistance);
        hideBodyNow = showArmsNow || eyeDist <= EyeBodyHideDistance || hideCloseSubject;
        if (hideBodyNow && (hide.Count == 0 || time >= refresh))
        {
            refresh = time + 0.5f;
            RefreshHiddenRenderers(p);
        }

        lastWorldPos = position;
        lastWorldRot = rotation;
        lastFocus = focus;
        hasLastPose = true;

        borrowed = round.spectateCamera;
        var lens = borrowed.transform;
        original = lens.localPosition;
        orientation = lens.localRotation;
        clip = borrowed.nearClipPlane;
        mask = borrowed.cullingMask;
        lens.SetPositionAndRotation(position, rotation);
        if (hideBodyNow)
            borrowed.nearClipPlane = Mathf.Min(clip, 0.04f);
    }

    public void BeforeCamera(ScriptableRenderContext _, Camera c)
    {
        if (!borrowed || borrowed != c || !subject || saved.Count > 0) return;
        if (!hideBodyNow) return;

        foreach (var part in hide)
        {
            if (part)
            {
                saved.Add((part, part.forceRenderingOff));
                part.forceRenderingOff = true;
            }
        }

        if (!showArmsNow) return;

        arms = subject.thisPlayerModelArms;
        if (!arms) return;
        enabled = arms.enabled;
        off = arms.forceRenderingOff;
        shadow = arms.shadowCastingMode;
        arms.enabled = true;
        arms.forceRenderingOff = false;
        arms.shadowCastingMode = ShadowCastingMode.Off;
        c.cullingMask |= 1 << arms.gameObject.layer;
    }

    public void AfterCamera(ScriptableRenderContext _, Camera c)
    {
        if (c == borrowed) Restore();
    }

    public void Restore()
    {
        if (ReferenceEquals(borrowed, null)) return;
        if (arms)
        {
            arms.enabled = enabled;
            arms.forceRenderingOff = off;
            arms.shadowCastingMode = shadow;
        }
        arms = null;
        foreach (var pair in saved)
            if (pair.part) pair.part.forceRenderingOff = pair.prior;
        saved.Clear();
        if (borrowed)
        {
            borrowed.transform.SetLocalPositionAndRotation(original, orientation);
            borrowed.nearClipPlane = clip;
            borrowed.cullingMask = mask;
        }
        borrowed = null;
    }
}
