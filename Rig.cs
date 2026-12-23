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
    private enum Area { Inside, Ship, Vehicle, Outside, Elevator }

    private const float ProbeRadius = 0.27f;
    private const float ClearanceRadius = 0.24f;
    private const float CloseHideDistance = 0.58f;
    private const float EyeBodyHideDistance = 0.60f;
    private const float EyeArmsShowDistance = 0.18f;

    private static readonly float[] DodgeAngles = { 25f, -25f, 48f, -48f };

    private Perspective mode;
    private Area area = Area.Outside;
    private readonly string[] zh = { "环绕", "右侧平移", "左侧平移", "越肩", "迎面", "升降", "俯瞰", "低机位", "推拉", "弧线", "闪灵跟拍", "居中" };
    private readonly string[] en = { "Orbit", "Truck R", "Truck L", "Shoulder", "Lead", "Crane", "Aerial", "Low", "Dolly", "Arc", "Shining", "Center" };

    private int style;
    private bool fixedPoint, placed, hasStation, hideCloseSubject, hasFpPitch, hasLastPose, returningNative, hideBodyNow, showArmsNow;
    private bool autoTrackIndoors = true, darknessLift = true, manualChosenThisLife, hasSmoothFocusY, hasPolarShining, hasSavedFov, wantFillLight;
    private bool indoorCutaway, foregroundBlur, localReveal;
    private float blockedSince = -1f, framingSince = -1f, clipDepth, blurWeight, armVelocity;
    private readonly IndoorDirector director = new IndoorDirector();
    private bool indoorActive;
    private Vector3 anchorVelocity, anchorPosition;
    private ForegroundVeil veil;
    private float darknessStrength = 1f, firstPersonFov = 0f, responseScale = 1f;
    private float zoom = 1f, savedFov = 66f, cabinFov, cabinFovVel;
    private float postureDistScale = 1f, postureDistVel, postureHeightOffset, postureHeightVel, headroomOffset, headroomVel;
    private float smoothFocusY, smoothFocusYVel;
    private float polarYaw, polarYawVel, polarRadius = 2.8f, polarRadiusVel, polarHeight = 1.45f, polarHeightVel;
    private PlayerControllerB subject;
    private Camera borrowed, activeSpectateCam;
    private Light fillLight;
    private float arrivalTime = 2f;
    private Vector3 arrivalOffset;
    private float arrivalTurn, blendTurn;
    private UnityEngine.Rendering.HighDefinition.HDAdditionalLightData fillData;
    private Light mutedVision;
    private MineshaftElevatorController cachedElevator;
    private float nextElevatorProbe;

    private Vector3 original, filtered, station, armDir, trailForward, smoothVel, lastSubjectPos, lastWorldPos, lastFocus, blendFromOffset;
    private Quaternion orientation, aim, lastWorldRot, blendFromRot;
    private RouteLook routeLook;
    private Quaternion viewedRotation;
    private int lastMouseFrame = -2;
    private readonly IndoorSpaceTracker spaceTracker = new IndoorSpaceTracker();
    private float occludedTime, enteredAreaTime = -10f;
    private float clip, time, probe, heading, armDist, fpPitch, blendT = 0.26f, blendDur = 0.26f;

    private readonly Vector3[] trail = new Vector3[48];
    private int head, length;

    private Dungeon cachedDungeon;
    private Tile cachedTile;
    private int cachedTileCount;
    private float nextTileProbe;
    private float stationSince;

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

    public void Configure(bool autoTrack, bool liftDarkness, float liftStrength, int followTier, float fpFov, bool cutaway, bool blur, bool reveal)
    {
        indoorCutaway = cutaway;
        foregroundBlur = blur;
        localReveal = reveal;
        autoTrackIndoors = autoTrack;
        darknessLift = liftDarkness;
        darknessStrength = Mathf.Clamp(liftStrength, 0f, 2.5f);
        responseScale = Shots.ResponseMultiplier(followTier);
        firstPersonFov = fpFov >= 40f ? Mathf.Clamp(fpFov, 40f, 110f) : 0f;
    }

    public void SyncLightTarget(StartOfRound round, PlayerControllerB p, bool canPose)
    {
        activeSpectateCam = canPose && round ? round.spectateCamera : null;
        wantFillLight = canPose && activeSpectateCam && darknessLift && darknessStrength > 0.01f && p && p.isInsideFactory
            && (mode == Perspective.Route || mode == Perspective.Rail);
        if (wantFillLight)
        {
            EnsureFillLight();
            if (fillLight)
            {
                // Keep the visible side lit, including reverse angles on the film rail.
                Vector3 side = Vector3.ProjectOnPlane(lastWorldPos - lastFocus, Vector3.up);
                if (!hasLastPose || side.sqrMagnitude < .01f) side = -p.transform.forward;
                Vector3 bounce = p.transform.position + Vector3.up * 2.65f + side.normalized * 1.85f;
                var lamp = fillLight.transform;
                lamp.position = (lamp.position - bounce).sqrMagnitude > 36f ? bounce :
                    Vector3.Lerp(lamp.position, bounce, 1f - Mathf.Exp(-5f * Time.unscaledDeltaTime));
                fillData.SetIntensity(68f * darknessStrength,
                    UnityEngine.Rendering.HighDefinition.LightUnit.Candela);
                fillLight.range = Mathf.Max(12f, p.nightVision ? p.nightVision.range : 0f);
            }
        }
        else if (fillLight && fillLight.enabled)
        {
            fillLight.enabled = false;
        }
    }

    private void EnsureFillLight()
    {
        if (fillLight) return;
        var go = new GameObject("ALAN SpectatorFill");
        UnityEngine.Object.DontDestroyOnLoad(go);
        fillLight = go.AddComponent<Light>();
        fillLight.type = LightType.Point;
        fillData = go.AddComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalLightData>();
        fillData.shapeRadius = 1.6f;
        fillData.affectSpecular = false;
        fillLight.shadows = LightShadows.None;
        fillLight.color = new Color(0.92f, 0.96f, 1f);
        fillLight.range = 16f;
        fillLight.intensity = .025f;
        fillLight.enabled = false;
    }

    public void Dispose()
    {
        Leave();
        if (veil) UnityEngine.Object.Destroy(veil.gameObject);
    }

    private bool IsInsideMineshaftElevator(PlayerControllerB p, Vector3 focus)
    {
        if (!p || !p.isInsideFactory) return false;
        if (!cachedElevator && Time.unscaledTime >= nextElevatorProbe)
        {
            nextElevatorProbe = Time.unscaledTime + 2.0f;
            cachedElevator = UnityEngine.Object.FindFirstObjectByType<MineshaftElevatorController>();
        }
        if (!cachedElevator) return false;
        if (cachedElevator.elevatorBounds && cachedElevator.elevatorBounds.bounds.Contains(focus))
            return true;
        if (cachedElevator.elevatorInsidePoint)
        {
            Vector3 d = focus - cachedElevator.elevatorInsidePoint.position;
            if (Mathf.Abs(d.y) < 2.2f && d.x * d.x + d.z * d.z < 2.8f)
                return true;
        }
        return false;
    }

    private Area Classify(PlayerControllerB p, Vector3 focus) =>
        p.inVehicleAnimation ? Area.Vehicle :
        IsInsideMineshaftElevator(p, focus) ? Area.Elevator :
        p.isInsideFactory ? Area.Inside :
        p.isInHangarShipRoom ? Area.Ship :
        Area.Outside;

    private static Quaternion UprightAim(Quaternion current, Vector3 lookDelta, float dt, float response, float maxDegPerSec)
    {
        if (lookDelta.sqrMagnitude < 0.0004f) return current;
        Vector3 fwd = current * Vector3.forward;
        float curYaw = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
        float curPitch = -Mathf.Asin(Mathf.Clamp(fwd.y, -1f, 1f)) * Mathf.Rad2Deg;
        Quaternion level = Quaternion.Euler(curPitch, curYaw, 0f);
        float curRoll = Vector3.SignedAngle(level * Vector3.up, current * Vector3.up, fwd);
        var (ny, np, nr) = Shots.UprightLookAngles(curYaw, curPitch, curRoll, lookDelta.x, lookDelta.y, lookDelta.z, dt, response, maxDegPerSec);
        return Quaternion.Euler(np, ny, nr);
    }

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
                    Area.Elevator => cn ? $"{track} 电梯轿厢  {styles}{zoomTag} · {native} 原版" : $"{track} Elevator  {styles}{zoomTag} / {native} Back",
                    Area.Outside or Area.Vehicle => cn ? $"{track} 室外航拍  {styles}{zoomTag} · {native} 原版" : $"{track} Aerial  {styles}{zoomTag} / {native} Back",
                    _ => cn ? $"{track} 定点监视  {styles}{zoomTag} · {native} 原版" : $"{track} Monitor  {styles}{zoomTag} / {native} Back"
                }
                : area switch
                {
                    Area.Elevator => cn ? $"{track} 电梯轿厢  {styles}{zoomTag} · {native} 原版" : $"{track} Elevator  {styles}{zoomTag} / {native} Back",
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
        blendTurn = 0;
        blendFromRot = lastWorldRot;
        if (routeLook.Offset != (0f, 0f)) blendFromRot = viewedRotation;
        routeLook = default;
        blendDur = Mathf.Max(0.05f, duration);
        blendT = 0f;
    }

    private static Vector3 LevelArc(Vector3 from, Vector3 to, float progress, ref float turn)
    {
        float start = Mathf.Atan2(from.x, from.z) * Mathf.Rad2Deg;
        float end = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
        turn += Mathf.DeltaAngle(start + turn, end);
        float radius = Mathf.Lerp(new Vector2(from.x,from.z).magnitude,
            new Vector2(to.x,to.z).magnitude, progress);
        return Quaternion.Euler(0,start + turn * progress,0) *
            new Vector3(0,Mathf.Lerp(from.y,to.y,progress),radius);
    }

    private void Restart(bool keepBlend = false)
    {
        spaceTracker.Reset();
        occludedTime = 0f;
        enteredAreaTime = -10f;
        routeLook = default;
        lastMouseFrame = -2;
        arrivalTime = 2f;
        railEscape = Vector3.zero;
        length = 0;
        placed = false;
        hasStation = false;
        hideCloseSubject = false;
        hasFpPitch = false;
        hasPolarShining = false;
        hasSmoothFocusY = false;
        time = probe = refresh = nextTileProbe = stationSince = 0f;
        blockedSince = framingSince = -1f;
        clipDepth = blurWeight = armVelocity = 0f;
        director.Reset();
        indoorActive = false;
        anchorVelocity = Vector3.zero;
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
        if (veil) veil.Hide();
        subject = null;
        mode = Perspective.Native;
        zoom = 1f;
        hasLastPose = false;
        returningNative = false;
        hideBodyNow = false;
        showArmsNow = false;
        manualChosenThisLife = false;
        wantFillLight = false;
        activeSpectateCam = null;
        // Never carry a lamp registered in a previous dungeon into a new round.
        if (fillLight)
        {
            fillLight.enabled = false;
            UnityEngine.Object.Destroy(fillLight.gameObject);
            fillLight = null;
            fillData = null;
        }
        portals = null;
        cachedElevator = null;
        nextElevatorProbe = 0f;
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
            manualChosenThisLife = true;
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
            // Plugin.Input is skipped during chat, menus and lost focus.
            // Discard the first delta after cursor recapture (warp).
            if (mode == Perspective.Route && !fixedPoint && !Cursor.visible
                && Cursor.lockState == CursorLockMode.Locked)
            {
                if (lastMouseFrame == Time.frameCount - 1 && blendT >= blendDur)
                {
                    Vector2 delta = mouse.delta.ReadValue();
                    routeLook.Turn(delta.x, delta.y);
                }
                lastMouseFrame = Time.frameCount;
            }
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

    // Keep moving along the intended shot instead of switching shoulders at every door frame.
    // Only the borrowed spectator lens clips foreground geometry. Restore() resets it after rendering.
    private void PlaceRail(Vector3 focus, Vector3 desired, float dt, int worldMask)
    {
        // Smooth the anchor separately from orientation to absorb network position steps.
        if (!indoorActive)
        {
            armVelocity = 0f;
            anchorVelocity = Vector3.zero;
            anchorPosition = focus;
            indoorActive = true;
        }
        anchorPosition = Vector3.SmoothDamp(anchorPosition, focus, ref anchorVelocity,
            0.13f / responseScale, 25f, dt);
        Vector3 offset = desired - focus;
        float distance = Mathf.Max(0.1f, offset.magnitude);
        Vector3 direction = offset.sqrMagnitude > 0.001f ? offset.normalized : Vector3.back;
        if (placed)
        {
            float maxTurn = Mathf.Min(1.95f, 6f / Mathf.Max(1f, armDist)) * dt * responseScale;
            direction = Vector3.RotateTowards(armDir, direction, maxTurn, 0f).normalized;
        }
        // Test the next part of the subject's path before the camera gets trapped behind a corner.
        Vector3 travel = Vector3.ClampMagnitude(smoothVel * 0.32f, 1.35f);
        if (travel.sqrMagnitude > 0.04f
            && !Physics.Linecast(focus, focus + travel, worldMask, QueryTriggerInteraction.Ignore)
            && Physics.SphereCast(focus + travel, ProbeRadius, direction, out var ahead, distance,
                worldMask, QueryTriggerInteraction.Ignore))
            distance = Mathf.Min(distance, Mathf.Max(1.55f, ahead.distance + 0.68f));

        if (Physics.SphereCast(focus, ProbeRadius, direction, out var hit, Mathf.Max(distance, armDist),
            worldMask, QueryTriggerInteraction.Ignore))
            distance = Mathf.Min(distance, Mathf.Max(1.25f, hit.distance + 0.55f));
        armDir = direction;
        if (!placed) armDist = distance;
        float settle = distance < armDist ? 0.23f : 0.55f;
        armDist = Mathf.SmoothDamp(armDist, distance, ref armVelocity, settle / responseScale, 9f, dt);
        filtered = anchorPosition + armDir * armDist;
        hideCloseSubject = armDist < CloseHideDistance;
    }

    private static float ForegroundClip(Vector3 position, Quaternion rotation, Vector3 focus, int mask, float original)
    {
        Vector3 offset = position - focus;
        float distance = offset.magnitude;
        if (distance < 0.8f || !Physics.SphereCast(focus, ProbeRadius, offset / distance, out var hit,
                distance, mask, QueryTriggerInteraction.Ignore)) return original;

        // Project onto camera depth, leaving space for the subject even during a pan.
        Vector3 forward = rotation * Vector3.forward;
        float subjectDepth = Vector3.Dot(focus - position, forward);
        float obstacleDepth = Vector3.Dot(hit.point - position, forward);
        return Mathf.Max(original, Mathf.Min(subjectDepth - 0.6f, obstacleDepth + 0.22f));
    }

    private static float ScoreVisibility(PlayerControllerB p, Vector3 camPos, int worldMask, bool structural = false)
    {
        Vector3 basePos = p.transform.position;
        Vector3 right = p.transform.right * 0.24f;
        Vector3 headPos = p.gameplayCamera ? p.gameplayCamera.transform.position : basePos + Vector3.up * 1.55f;
        Vector3 chestPos = basePos + Vector3.up * (p.isCrouching ? 0.78f : 1.15f);

        int visible = 0;
        bool Blocked(Vector3 point) => structural ? IndoorDirector.Blocked(camPos, point, worldMask)
            : Physics.Linecast(camPos, point, worldMask, QueryTriggerInteraction.Ignore);
        if (!Blocked(headPos)) visible++;
        if (!Blocked(chestPos)) visible++;
        if (!Blocked(chestPos + right)) visible++;
        if (!Blocked(chestPos - right)) visible++;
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
                    : Vector3.Slerp(trailForward, dir, 1f - Mathf.Exp(-4.5f * Time.unscaledDeltaTime)).normalized;
            }
        }

        Vector3 pathBack = trailForward.sqrMagnitude > 0.01f ? -trailForward : fallbackBack;

        if (!fixedPoint)
        {
            float baseDist = currentArea switch
            {
                Area.Ship => 1.75f * zoom,
                Area.Vehicle => 4.2f * zoom,
                Area.Outside => 3.6f * zoom,
                _ => 2.45f * zoom
            };
            float targetDist = baseDist * postureDistScale;
            float baseHeight = currentArea switch
            {
                Area.Ship => 0.42f,
                Area.Vehicle => 1.65f,
                Area.Outside => 1.15f,
                _ => 0.68f
            };
            float height = Mathf.Max(0.22f, baseHeight + postureHeightOffset + headroomOffset);

            int maxSteps = currentArea == Area.Outside ? 14 : currentArea == Area.Ship ? 6 : 10;
            int countBack = Math.Min(length - 1, maxSteps);
            Vector3 anchor = trail[head];
            for (int step = 1; step <= countBack; step++)
            {
                Vector3 pt = trail[Shots.Cycle(head, -step, trail.Length)];
                if (!(indoorCutaway && currentArea == Area.Inside ? IndoorDirector.Blocked(focus, pt, worldMask)
                    : Physics.Linecast(focus, pt, worldMask, QueryTriggerInteraction.Ignore)))
                    anchor = pt;
                else if (step >= 3)
                    break;
            }

            Vector3 fromFocus = anchor - focus;
            float dist = fromFocus.magnitude;
            float weight = Shots.TrailBlendWeight(dist, 0.6f, 1.5f);
            Vector3 trailDir = dist > 0.05f ? fromFocus / dist : pathBack;
            Vector3 blendedDir = Vector3.Slerp(pathBack, trailDir, weight).normalized;
            float desiredDist = Mathf.Lerp(targetDist, Mathf.Clamp(dist, targetDist * 0.78f, targetDist * 1.15f), weight);
            if (indoorCutaway && currentArea == Area.Inside)
            {
                // Leave room on the travel side of the subject. The dolly owns translation and braking.
                Vector3 shoulder = Vector3.Cross(blendedDir, Vector3.up).normalized;
                float room = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.85f, 2.65f, dist));
                float reach = Mathf.Lerp(targetDist * 1.19f, desiredDist * 1.19f, weight);
                return focus + blendedDir * reach + shoulder * (.16f + .4f * room) + Vector3.up * (height + 0.12f);
            }
            return focus + blendedDir * desiredDist + Vector3.up * height;
        }

        // Fixed monitor (indoors/ship) or high-angle aerial surveillance (outdoors/vehicle).
        float maxStationDist = (currentArea == Area.Outside || currentArea == Area.Vehicle ? 15f : 8.5f) * Mathf.Max(1f, zoom);
        if (time >= probe || !hasStation)
        {
            bool indoorMonitor = indoorCutaway && currentArea == Area.Inside;
            probe = time + (indoorMonitor ? .24f : .30f);
            bool blocked = hasStation && ScoreVisibility(p, station, worldMask, indoorMonitor) < (indoorMonitor ? .75f : .5f);
            if (!hasStation) framingSince = -1f;
            if (!blocked) blockedSince = -1f;
            else if (blockedSince < 0f) blockedSince = time;
            float separation = Vector3.Distance(station, focus);
            bool hadPriorStation = hasStation;
            // Preserve a clear shot a little longer when the subject runs away.
            float range = indoorMonitor && !blocked ? maxStationDist * 1.2f : maxStationDist;
            bool offFrame = separation > range || (indoorMonitor && separation < 1f);
            if (!offFrame || !hasStation) framingSince = -1f;
            else if (framingSince < 0f) framingSince = time;
            bool needRepick = !hasStation || Shots.NeedsStation(separation, maxStationDist,
                blockedSince < 0 ? 0 : time - blockedSince,
                framingSince < 0 ? 0 : time - framingSince, time - stationSince,
                indoorMonitor, blendT < blendDur || (indoorMonitor && director.MovingStation));

            if (needRepick)
            {
                Tile roomTile = currentArea == Area.Inside ? ResolveIndoorTile(p) : null;
                bool outdoorLike = currentArea == Area.Outside || currentArea == Area.Vehicle;
                Vector3 probeOrigin = outdoorLike
                    ? focus + Vector3.ClampMagnitude(smoothVel * 1.4f, 4.5f)
                    : focus;

                int rays = 8;
                float radius = currentArea switch
                {
                    Area.Ship => 2.2f * zoom,
                    Area.Vehicle => 8.5f * zoom,
                    Area.Outside => 6.8f * zoom,
                    _ => 4.3f * zoom
                };
                float baseHeight = currentArea switch
                {
                    Area.Ship => 0.58f,
                    Area.Vehicle => 3.5f,
                    Area.Outside => 3.1f,
                    _ => 1.75f
                };

                float bestScore = -1f;
                Vector3 future = focus + Vector3.ClampMagnitude(smoothVel * .6f, 2.3f);
                Vector3 bestCandidate = focus + pathBack * (radius * 0.65f) + Vector3.up * baseHeight;
                bool foundGood = false;
                float minDist = currentArea == Area.Ship ? 1.0f : 1.5f;

                for (int tier = 0; tier < 2; tier++)
                {
                    float tierH = baseHeight + (tier == 0 ? 0.35f : -0.25f);
                    for (int i = 0; i < rays; i++)
                    {
                        float angle = (360f / rays) * i + (tier == 0 ? 22.5f : 0f);
                        Vector3 raw = probeOrigin + Quaternion.Euler(0f, angle, 0f) * pathBack * radius + Vector3.up * tierH;
                        if (roomTile) raw = ClampInsideTile(roomTile, raw);
                        raw = ApplyGroundClearance(p, raw, currentArea, worldMask);

                        Vector3 placedPos = ProbeArm(focus, raw, worldMask, out float dist);
                        if (dist < minDist) continue;
                        if (Physics.CheckSphere(placedPos, ClearanceRadius, worldMask, QueryTriggerInteraction.Ignore)) continue;

                        float floorMax = outdoorLike ? 18f : 10f;
                        if (!Physics.Raycast(placedPos, Vector3.down, floorMax, worldMask, QueryTriggerInteraction.Ignore)) continue;

                        float vis = ScoreVisibility(p, placedPos, worldMask, indoorMonitor);
                        if (vis < 0.75f) continue;

                        // Prefer comfortable framing distance with extra wall breathing room.
                        float wallBonus = Physics.CheckSphere(placedPos, ClearanceRadius * 1.55f, worldMask, QueryTriggerInteraction.Ignore) ? 0f : 0.45f;
                        float ideal = radius * 0.78f;
                        float distFit = 1f - Mathf.Clamp01(Mathf.Abs(dist - ideal) / Mathf.Max(1f, radius));
                        float score = vis * 2.0f + distFit + wallBonus + Mathf.Min(dist, radius) * 0.12f;
                        if (indoorMonitor)
                        {
                            // Reject overhead crossings, including the first shot when
                            // there is not enough velocity history to predict the route.
                            Vector3 route = smoothVel.sqrMagnitude > .36f ? smoothVel.normalized : -pathBack;
                            Vector3 relative = placedPos - focus;
                            relative.y = 0;
                            float along = Mathf.Clamp(Vector3.Dot(relative, route), 0, 5);
                            if ((relative - route * along).sqrMagnitude < 2.25f) continue;
                            // A clear endpoint can still cross the subject mid-transition.
                            // Keep the move on the same side of the predicted path.
                            if (hadPriorStation)
                            {
                                Vector3 start = station - focus;
                                start.y = 0;
                                if (Vector3.Dot(relative.normalized, start.normalized) < .57f ||
                                    (placedPos - station).sqrMagnitude > 90.25f) continue;
                            }
                            if (!hadPriorStation) score += Vector3.Dot(relative.normalized, pathBack);
                            // Prefer a station that will still see the next stretch of the route.
                            if (!IndoorDirector.Blocked(placedPos, future, worldMask))
                                score += .6f;
                            if (hadPriorStation)
                                score += 1.25f * Vector3.Dot((station - focus).normalized, (placedPos - focus).normalized);
                        }
                        if (score > bestScore)
                        {
                            bestScore = score;
                            bestCandidate = placedPos;
                            foundGood = true;
                        }
                    }
                }

                if (foundGood)
                {
                    if (!indoorMonitor && hadPriorStation && hasLastPose)
                    {
                        float travel = Vector3.Distance(station, bestCandidate);
                        if (travel > .25f) BeginBlend(Shots.StationSeconds(travel));
                    }
                    // The transition already interpolates. Commit the tested endpoint, not an
                    // untested point 28% of the way there that may sit in the same obstruction.
                    station = bestCandidate;
                    hasStation = true;
                    stationSince = time;
                    blockedSince = framingSince = -1f;
                }
                else if (indoorMonitor && (!hasStation || separation > maxStationDist || blocked))
                {
                    // Tight catwalks may reject the entire tile search. Recover locally
                    // through the normal tripod transition instead of resetting the rig.
                    station = ProbeArm(focus, focus + pathBack * 2.75f + Vector3.up * .55f, worldMask, out _);
                    hasStation = true;
                    stationSince = time;
                    blockedSince = framingSince = -1f;
                }
                else if (!hasStation)
                {
                    stationSince = time;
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
        try { PoseCore(round, p); }
        finally
        {
            // Disable only on exit. Re-registering an HDRP camera every frame
            // discards temporal history and churns render resources.
            if (veil && !veil.PreparedThisFrame) veil.Hide();
        }
    }

    private Vector3 railEscape;
    private float clearRailTime;

    // A wall beside the subject can leave the lens inside the body after the
    // final collision test. Prefer the last clear bearing, then look down the hall.
    private void KeepRailClear(Vector3 focus, int mask, float dt, ref Vector3 position, ref Quaternion rotation)
    {
        Vector3 wanted = position - focus;
        if (Physics.Linecast(focus, position, mask, QueryTriggerInteraction.Ignore))
            position = ProbeArm(focus, position, mask, out _);
        float space = Vector3.ProjectOnPlane(position - focus, Vector3.up).magnitude;
        if (railEscape == Vector3.zero && space >= 1.15f) return;

        Vector3 bearing = railEscape;
        if (bearing == Vector3.zero)
        {
            clearRailTime = 0f;
            bearing = Vector3.ProjectOnPlane(hasLastPose ? lastWorldPos - lastFocus : wanted, Vector3.up).normalized;
            if (bearing.sqrMagnitude < .5f) bearing = Vector3.back;
        }

        Vector3 FindSeat(Vector3 axis) =>
            ProbeArm(focus, focus + axis * 2.65f + Vector3.up * .38f, mask, out _);
        Vector3 seat = FindSeat(bearing);
        float best = Vector3.ProjectOnPlane(seat - focus, Vector3.up).magnitude;
        if (best < 1.25f)
        {
            Vector3 start = bearing;
            for (int i = 1; i <= 7; ++i)
            {
                float angle = ((i + 1) / 2) * (i % 2 == 0 ? -45f : 45f);
                Vector3 candidate = Quaternion.AngleAxis(angle, Vector3.up) * start;
                Vector3 probe = FindSeat(candidate);
                float reach = Vector3.ProjectOnPlane(probe - focus, Vector3.up).magnitude;
                if (reach <= best || Physics.Linecast(focus, probe, mask, QueryTriggerInteraction.Ignore)) continue;
                best = reach;
                bearing = candidate;
                seat = probe;
                if (reach >= 2.2f) break;
            }
        }
        if (best < 1f && space > best) { railEscape = Vector3.zero; return; }
        railEscape = bearing;
        clearRailTime = space >= 1.65f ? clearRailTime + dt : 0f;
        if (clearRailTime > .4f)
        {
            Vector3 goal = Vector3.ProjectOnPlane(position - focus, Vector3.up).normalized;
            Vector3 next = Vector3.RotateTowards(bearing, goal, 1.8f * dt, 0f);
            Vector3 step = FindSeat(next);
            if ((step - focus).sqrMagnitude > 1.45f)
            {
                railEscape = next;
                seat = step;
                if (Vector3.Dot(next, goal) > .999f)
                {
                    if (hasLastPose)
                        seat = Vector3.MoveTowards(focus + lastWorldPos - lastFocus, position, 4f * dt);
                    else seat = position;
                    if ((seat - position).sqrMagnitude < .01f) railEscape = Vector3.zero;
                }
            }
        }
        position = seat;
        hideCloseSubject = (seat - focus).sqrMagnitude < CloseHideDistance * CloseHideDistance;
        if (!hideCloseSubject) rotation = Quaternion.LookRotation(focus - seat);
    }

    private EntranceTeleport[] portals;
    private float portalTurn;

    // The spawn point faces into the playable space. A trailing camera can
    // otherwise end up behind the door mesh, even without a physics hit.
    private bool FrameEntrance(Vector3 feet, Vector3 focus, bool inside, int mask,
        ref Vector3 position, ref Quaternion rotation)
    {
        if (portals == null || (portals.Length > 0 && !portals[0]))
            portals = UnityEngine.Object.FindObjectsByType<EntranceTeleport>(FindObjectsSortMode.None);
        foreach (var door in portals)
        {
            if (!door || door.isEntranceToBuilding == inside || !door.entrancePoint) continue;
            var point = door.entrancePoint;
            float distance = (feet - point.position).magnitude;
            if (distance >= 3.4f) continue;
            Vector3 inward = Vector3.ProjectOnPlane(point.forward, Vector3.up).normalized;
            if (inward.sqrMagnitude < .5f) continue;
            var offset = Quaternion.AngleAxis(28f, Vector3.up) * inward * 2.85f + Vector3.up * .46f;
            float release = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f, 3.4f, distance));
            offset = LevelArc(offset, position - focus, release, ref portalTurn);
            position = ProbeArm(focus, focus + offset, mask, out float room);
            hideCloseSubject = room < CloseHideDistance;
            if (room > .05f)
                rotation = Quaternion.Slerp(Quaternion.LookRotation(focus - position), rotation, release);
            return true;
        }
        portalTurn = 0f;
        return false;
    }

    private bool TryFindIndoorEntrance(Vector3 feet, out Vector3 doorPos, out Vector3 doorInward)
    {
        doorPos = doorInward = Vector3.zero;
        if (portals == null || (portals.Length > 0 && !portals[0]))
            portals = UnityEngine.Object.FindObjectsByType<EntranceTeleport>(FindObjectsSortMode.None);
        float bestSq = 56.25f; // 7.5 m radius
        foreach (var door in portals)
        {
            if (!door || door.isEntranceToBuilding || !door.entrancePoint) continue;
            var pt = door.entrancePoint;
            Vector3 delta = feet - pt.position;
            if (Mathf.Abs(delta.y) > 4f) continue;
            delta.y = 0f;
            float sq = delta.sqrMagnitude;
            if (sq >= bestSq) continue;
            Vector3 inward = Vector3.ProjectOnPlane(pt.forward, Vector3.up).normalized;
            if (inward.sqrMagnitude < 0.5f) continue;
            // Door assets may face either way; when player has stepped clear, verify interior half-space.
            if (sq > 0.16f && Vector3.Dot(delta, inward) < 0f) inward = -inward;
            bestSq = sq;
            doorPos = pt.position;
            doorInward = inward;
        }
        return bestSq < 56.25f;
    }

    private void PoseCore(StartOfRound round, PlayerControllerB p)
    {
        if (!round || !round.spectateCamera || !p || p.isPlayerDead || !p.isPlayerControlled || !p.gameplayCamera) return;

        float dt = Mathf.Min(0.09f, Time.unscaledDeltaTime);
        var eye = p.gameplayCamera.transform;
        Vector3 subjPos = p.transform.position;
        Vector3 rawFocus = Vector3.Lerp(subjPos, eye.position, 0.69f);
        var currentArea = Classify(p, rawFocus);
        // Remote clients can receive the beam-in transform before the ship flags.
        var cabin = round.shipInnerRoomBounds;
        bool inCabin = cabin && cabin.bounds.Contains(rawFocus) && cabin.bounds.Contains(subjPos + Vector3.up * .3f);
        if (inCabin && currentArea == Area.Outside) currentArea = Area.Ship;
        bool jump = subject == p && mode == Perspective.Route &&
            (subjPos - lastSubjectPos).sqrMagnitude > (arrivalTime < .01f ? 2.25f : 25f);
        if (jump && arrivalTime >= .01f)
        {
            Vector3 previous = lastWorldPos - lastFocus;
            if (!hasLastPose || previous.sqrMagnitude < .25f) jump = false;
            else arrivalOffset = previous;
        }

        // Auto-enter F1 tracking when teammate enters a facility, until viewer manually chooses a mode this life.
        if (autoTrackIndoors && !manualChosenThisLife && mode == Perspective.Native && !returningNative && p.isInsideFactory)
        {
            mode = Perspective.Route;
            fixedPoint = false;
            if (hasLastPose) BeginBlend(0.35f);
            Restart(keepBlend: hasLastPose);
        }

        // Smooth vertical focus on stairs/rubble while following fast drops without lag.
        if (!hasSmoothFocusY || Mathf.Abs(rawFocus.y - smoothFocusY) > 1.35f || currentArea == Area.Elevator)
        {
            smoothFocusY = rawFocus.y;
            smoothFocusYVel = 0f;
            hasSmoothFocusY = true;
        }
        else
        {
            smoothFocusY = Shots.SpringDamp(smoothFocusY, rawFocus.y, ref smoothFocusYVel, dt, 0.25f);
        }
        Vector3 focus = new Vector3(rawFocus.x, mode == Perspective.Eyes ? rawFocus.y : smoothFocusY, rawFocus.z);

        if (subject != p)
        {
            subject = p;
            area = currentArea;
            lastSubjectPos = subjPos;
            hasLastPose = false;
            Restart(keepBlend: false);
        }
        else if (area != currentArea)
        {
            bool teleported = (subjPos - lastSubjectPos).sqrMagnitude > 25f;
            area = currentArea;
            if (teleported)
            {
                // Cross-area teleport (e.g. outside -> underground dungeon or ship beam):
                // never carry the old area's arrivalOffset across a 200 m jump.
                jump = false;
                lastSubjectPos = subjPos;
                hasLastPose = false;
                Restart(keepBlend: false);
                enteredAreaTime = 0f;
            }
            else
            {
                enteredAreaTime = time;
                if (hasLastPose && mode != Perspective.Native) BeginBlend(0.32f);
                hasStation = false;
                probe = 0f;
                cachedTile = null;
            }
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

        int worldMask = round.collidersAndRoomMaskAndDefault;
        int groundMask = round.walkableSurfacesMask != 0 ? (round.walkableSurfacesMask & ~round.playersMask) : worldMask;
        // V81 collidersAndRoomMaskAndDefault (0x42000901) omits Layer 28 (Railing) and Layer 24 (MiscLevelGeometry).
        // Keep moveMask strictly on solid worldMask so stairwell handrail boxes never cage the lens underneath
        // metal grating, while putting Railing + MiscLevelGeometry in sightMask so the planner actively routes
        // around handrails and mineshaft chain-link fences (and ForegroundVeil stays structural worldMask only).
        int railBit = LayerMask.GetMask("Railing");
        if (railBit == 0) railBit = 1 << 28;
        int miscBit = LayerMask.GetMask("MiscLevelGeometry");
        if (miscBit == 0) miscBit = 1 << 24;
        int moveMask = worldMask;
        int sightMask = worldMask | railBit | miscBit;

        // Posture-adaptive framing (sprint widens, crouch eases closer/lower) + ceiling headroom probe.
        var (wantDistScale, wantHeightOff) = Shots.PostureFramingScale(p.isSprinting || smoothVel.magnitude > 4.2f, p.isCrouching);
        postureDistScale = Shots.SpringDamp(postureDistScale, wantDistScale, ref postureDistVel, dt, 0.35f);
        postureHeightOffset = Shots.SpringDamp(postureHeightOffset, wantHeightOff, ref postureHeightVel, dt, 0.32f);
        float targetHeadroom = 0f;
        if (currentArea == Area.Inside)
        {
            if (IndoorDirector.Structure(focus, Vector3.up, 3f, 0, worldMask, out var ceilHit))
                targetHeadroom = ceilHit.distance < 1.5f ? Mathf.Clamp(ceilHit.distance - 1.5f, -0.42f, 0f) : (ceilHit.distance > 2.3f ? 0.20f : 0f);
            else
                targetHeadroom = 0.22f;
        }
        headroomOffset = Shots.SpringDamp(headroomOffset, targetHeadroom, ref headroomVel, dt, 0.35f);

        Vector3 position = eye.position;
        bool indoorTracking = currentArea == Area.Inside && mode == Perspective.Route && !fixedPoint;
        bool indoorMonitor = currentArea == Area.Inside && mode == Perspective.Route && fixedPoint;
        bool cutaway = indoorCutaway && currentArea == Area.Inside
            && (mode == Perspective.Route || mode == Perspective.Rail);
        bool directed = indoorMonitor && indoorCutaway;
        bool usedSpaceTracker = false;
        if (!directed) director.Reset();
        if (!indoorTracking) spaceTracker.Reset();
        if (!cutaway || directed || indoorTracking) indoorActive = false;
        Quaternion rotation = eye.rotation;
        time += dt;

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
            if (placed && (jump || (lastFocus - focus).sqrMagnitude > (directed ? 36f : 144f)))
            {
                Restart(keepBlend: false);
                time = dt;
            }

            float bodyYaw = p.transform.eulerAngles.y;
            Vector3 planarVelocity = Vector3.ProjectOnPlane(smoothVel, Vector3.up);
            float yaw = planarVelocity.sqrMagnitude > .36f
                ? Mathf.Atan2(planarVelocity.x, planarVelocity.z) * Mathf.Rad2Deg
                : bodyYaw;
            float headingRate = style == 10 ? 2.5f : (planarVelocity.sqrMagnitude > .36f ? 3.2f : 2.6f);
            heading = placed ? Shots.SmoothAngleDelta(heading, yaw, dt, headingRate * responseScale) : yaw;
            Quaternion facing = Quaternion.Euler(0f, heading, 0f);

            Vector3 entrancePos = Vector3.zero, entranceInward = Vector3.zero;
            bool hasIndoorEntrance = indoorTracking && TryFindIndoorEntrance(subjPos, out entrancePos, out entranceInward);
            bool useSpaceTracker = indoorTracking && placed && hasLastPose && !jump
                && blendT >= blendDur && arrivalTime >= Shots.ArrivalDuration
                && (focus - lastFocus).sqrMagnitude < 4f;

            if (useSpaceTracker)
            {
                usedSpaceTracker = true;
                var camera = round.spectateCamera;
                spaceTracker.Step(lastWorldPos, lastWorldRot, subjPos, p.isCrouching,
                    ResolveIndoorTile(p), moveMask, sightMask, groundMask,
                    hasIndoorEntrance, entrancePos, entranceInward,
                    camera.fieldOfView, camera.aspect,
                    dt, zoom, responseScale, headroomOffset, out filtered, out aim);
                if (!indoorCutaway)
                    filtered = ProbeArm(focus, filtered, worldMask, out _);
                hideCloseSubject = (filtered - rawFocus).sqrMagnitude < CloseHideDistance * CloseHideDistance;
                if (hideCloseSubject && time >= refresh)
                {
                    refresh = time + 0.5f;
                    RefreshHiddenRenderers(p);
                }
                placed = true;
                position = filtered;
                rotation = aim;
            }
            else
            {
                if (indoorTracking) spaceTracker.Reset();

                Vector3 desired;
                if (currentArea == Area.Elevator && cachedElevator && cachedElevator.elevatorInsidePoint)
                {
                    // Cabin-relative upper corner lens for Mineshaft elevator vertical travel.
                    Transform cab = cachedElevator.elevatorInsidePoint;
                    desired = cab.TransformPoint(new Vector3(0.95f, 1.85f, -0.95f));
                }
                else if (indoorTracking && hasIndoorEntrance && (subjPos - entrancePos).sqrMagnitude < 16f)
                {
                    // One-shot interior seed facing the player from inside the room (never behind the door mesh).
                    desired = focus + Quaternion.AngleAxis(24f, Vector3.up) * entranceInward * (2.85f * zoom) + Vector3.up * 0.48f;
                }
                else if (mode == Perspective.Route)
                {
                    desired = Follow(p, focus, facing * Vector3.back, currentArea, worldMask);
                }
                else if (style == 10)
                {
                    // Polar critically-damped "Shining Follow" orbiting smoothly behind the player without cutting through the body.
                    float targetYaw = yaw + 180f;
                    float wantRadius = 2.85f * Shots.ContextScale(currentArea == Area.Inside, currentArea == Area.Ship, currentArea == Area.Vehicle) * zoom * postureDistScale;
                    float wantHeight = 1.45f + postureHeightOffset + headroomOffset;
                    if (!hasPolarShining)
                    {
                        Vector3 off = (hasLastPose ? lastWorldPos : (subjPos + facing * Vector3.back * wantRadius)) - subjPos;
                        off.y = 0f;
                        polarYaw = off.sqrMagnitude > 0.04f ? Mathf.Atan2(off.x, off.z) * Mathf.Rad2Deg : targetYaw;
                        polarRadius = Mathf.Clamp(off.magnitude, 1.3f, wantRadius * 1.4f);
                        polarHeight = wantHeight;
                        polarYawVel = polarRadiusVel = polarHeightVel = 0f;
                        hasPolarShining = true;
                    }
                    float unwrappedTargetYaw = polarYaw + Mathf.DeltaAngle(polarYaw, targetYaw);
                    float springResp = 0.22f / responseScale;
                    polarYaw = Shots.SpringDamp(polarYaw, unwrappedTargetYaw, ref polarYawVel, dt, springResp);
                    polarRadius = Shots.SpringDamp(polarRadius, wantRadius, ref polarRadiusVel, dt, springResp);
                    polarHeight = Shots.SpringDamp(polarHeight, wantHeight, ref polarHeightVel, dt, springResp);
                    desired = subjPos + Quaternion.Euler(0f, polarYaw, 0f) * Vector3.forward * Mathf.Max(1.1f, polarRadius) + Vector3.up * polarHeight;
                }
                else
                {
                    hasPolarShining = false;
                    var rail = Shots.Rail(style, time);
                    float scale = Shots.ContextScale(currentArea == Area.Inside, currentArea == Area.Ship, currentArea == Area.Vehicle) * zoom;
                    desired = subjPos + facing * new Vector3(rail.x * scale, rail.y * Mathf.Min(scale, 1.35f), rail.z * scale);
                }

                if (directed)
                {
                    filtered = director.Place(fixedPoint, desired, focus, smoothVel,
                        fixedPoint ? null : ResolveIndoorTile(p), worldMask, dt, responseScale);
                    hideCloseSubject = (filtered - focus).sqrMagnitude < CloseHideDistance * CloseHideDistance;
                }
                else if (indoorTracking)
                {
                    filtered = ProbeArm(focus, desired, worldMask, out float initDist);
                    armDist = initDist;
                    Vector3 d = filtered - focus;
                    armDir = d.sqrMagnitude > 0.0001f ? d / Mathf.Max(0.01f, initDist) : (facing * Vector3.back);
                    hideCloseSubject = initDist < CloseHideDistance;
                }
                else if (cutaway)
                {
                    PlaceRail(focus, desired, dt, worldMask);
                }
                else if ((mode == Perspective.Route && fixedPoint) || currentArea == Area.Elevator)
                {
                    // World-anchored surveillance / aerial / elevator cabin vantage: hold anchored and pan upright onto the player.
                    Vector3 groundedStation = ApplyGroundClearance(p, desired, currentArea, worldMask);
                    filtered = ProbeArm(focus, groundedStation, worldMask, out float stationDist);
                    armDist = stationDist;
                    Vector3 stDelta = filtered - focus;
                    armDir = stDelta.sqrMagnitude > 0.0001f ? stDelta / Mathf.Max(0.01f, stationDist) : (facing * Vector3.back);
                    hideCloseSubject = stationDist < CloseHideDistance;
                }
                else
                {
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
                        float catchUpBoost = armDist > targetDist * 1.75f ? 1.8f : 1.0f;
                        armDir = Vector3.Slerp(armDir, targetDir, 1f - Mathf.Exp(-dt * 9f * responseScale * catchUpBoost)).normalized;
                        float distAlpha = Shots.AsymmetricAlpha(armDist, targetDist, dt, 30f * responseScale, 3.4f * responseScale * catchUpBoost);
                        armDist = Mathf.Lerp(armDist, targetDist, distAlpha);
                    }

                    Vector3 smoothGoal = ApplyGroundClearance(p, focus + armDir * armDist, currentArea, worldMask);
                    filtered = ProbeArm(focus, smoothGoal, worldMask, out float finalDist);
                    armDist = Mathf.Min(armDist, finalDist);
                    hideCloseSubject = finalDist < CloseHideDistance;
                }

                if (hideCloseSubject && time >= refresh)
                {
                    refresh = time + 0.5f;
                    RefreshHiddenRenderers(p);
                }

                Vector3 lookDelta = focus - filtered;
                if (directed)
                {
                    var camera = round.spectateCamera;
                    Vector3 composition = focus - Vector3.up * (p.isCrouching ? .12f : .28f);
                    aim = director.Compose(filtered, composition, smoothVel, camera.fieldOfView,
                        camera.aspect, dt, responseScale);
                    filtered = director.Frame(filtered, aim, focus, smoothVel, camera.fieldOfView, camera.aspect, dt);
                }
                else if (!placed)
                    aim = lookDelta.sqrMagnitude > 0.0004f ? Quaternion.LookRotation(lookDelta) : eye.rotation;
                else
                    aim = UprightAim(aim, lookDelta, dt, 0.09f / responseScale, (cutaway ? 160f : 280f) * responseScale);
                placed = true;
                position = filtered;
                rotation = aim;
            }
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
            Vector3 targetOffset = position - focus;
            bool exteriorRoute = mode == Perspective.Route && !directed;
            if ((exteriorRoute || mode == Perspective.Rail) && blendT == 0f)
            {
                float angle = Vector3.Angle(blendFromOffset, targetOffset);
                float travel = Vector3.Distance(blendFromOffset, targetOffset);
                blendDur = Mathf.Max(blendDur, Mathf.Min(1.65f, Mathf.Max(angle / 92f, travel / 15f)));
            }
            if (directed && blendT == 0f)
            {
                float arc = Vector3.Angle(blendFromOffset, targetOffset);
                float turn = Quaternion.Angle(blendFromRot, rotation);
                float distance = Mathf.Abs(blendFromOffset.magnitude - targetOffset.magnitude);
                float sweep = arc * Mathf.Deg2Rad * .5f * (blendFromOffset.magnitude + targetOffset.magnitude);
                blendDur = Shots.IndoorBlendSeconds(blendDur, Mathf.Max(arc, turn), Mathf.Sqrt(distance*distance + sweep*sweep));
            }
            blendT += dt;
            if (mode != Perspective.Route && (blendFromOffset - targetOffset).sqrMagnitude > 100f)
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
                float t = directed ? Shots.StationTravel(blendT / blendDur) : Shots.SmootherStep(blendT / blendDur);
                float fromDist = blendFromOffset.magnitude;
                float toDist = targetOffset.magnitude;
                Vector3 arcPos;
                if ((mode == Perspective.Route || mode == Perspective.Rail) && fromDist > .75f && toDist > .75f)
                {
                    arcPos = focus + LevelArc(blendFromOffset, targetOffset, t, ref blendTurn);
                }
                else if (fromDist > 0.08f && toDist > 0.08f)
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
                    position = (cutaway && !indoorTracking) ? arcPos : ProbeArm(focus, arcPos, worldMask, out _);
                }
                else
                {
                    position = arcPos;
                }
                rotation = Quaternion.Slerp(blendFromRot, rotation, t);
                if ((mode == Perspective.Route || mode == Perspective.Rail) && (focus - position).sqrMagnitude > .04f)
                {
                    Quaternion centered = Quaternion.LookRotation(focus - position);
                    rotation = Quaternion.Slerp(rotation, centered, 4f * t * (1f - t));
                }
                blending = blendT < blendDur;
            }
        }

        // A remote teleport can arrive over several frames. Carry the old
        // viewing direction to the destination, then ease into the new rig.
        if (jump)
        {
            arrivalTime = 0f;
            arrivalTurn = 0f;
            blendT = blendDur;
            blending = false;
        }
        if (mode == Perspective.Route && !blending && arrivalTime < Shots.ArrivalDuration)
        {
            float weight = Shots.ArrivalWeight(arrivalTime);
            // Interpolate in the horizontal plane so opposite bearings cannot arc overhead.
            Vector3 offset = LevelArc(arrivalOffset, position - rawFocus, 1f - weight, ref arrivalTurn);
            position = (cutaway && !indoorTracking) ? rawFocus + offset : ProbeArm(rawFocus, rawFocus + offset, worldMask, out _);
            Vector3 look = rawFocus - position;
            if (look.sqrMagnitude > .01f)
                rotation = Quaternion.Slerp(rotation, Quaternion.LookRotation(look), weight);
            if (!jump) arrivalTime += dt;
        }
        else arrivalTime = 2f;

        // Single pose ownership: indoorTracking uses the entrance half-space inside spaceTracker
        // instead of overwriting the integrated pose with LevelArc (prevents entrance spin feedback loop).
        bool atEntrance = !indoorTracking
            && (mode == Perspective.Route || mode == Perspective.Rail)
            && (currentArea == Area.Inside || currentArea == Area.Outside)
            && (time - enteredAreaTime) < 2.2f
            && FrameEntrance(subjPos, rawFocus, currentArea == Area.Inside, worldMask, ref position, ref rotation);
        if (!atEntrance && cutaway && mode == Perspective.Rail && !blending)
            KeepRailClear(rawFocus, worldMask, dt, ref position, ref rotation);
        else railEscape = Vector3.zero;

        // A remote teleport can interpolate across floors before the area flag arrives.
        // Keep the subject inside the central cone while the station catches up.
        // Skip when SoftZoneGimbal owns indoor tracking so LookRotation cannot flip yaw near nadir.
        if ((mode == Perspective.Route || mode == Perspective.Rail) && !usedSpaceTracker)
        {
            Vector3 toSubject = rawFocus - position;
            if (toSubject.sqrMagnitude > .36f && Vector3.Angle(rotation * Vector3.forward, toSubject) > 20f)
                rotation = Quaternion.RotateTowards(Quaternion.LookRotation(toSubject), rotation, 20f);
        }

        if (inCabin && mode == Perspective.Route && !fixedPoint && !blending)
        {
            Bounds inner = cabin.bounds;
            inner.Expand(-.36f);
            Vector3 safe = inner.ClosestPoint(position);
            if ((safe-position).sqrMagnitude > .001f && (rawFocus-safe).sqrMagnitude > .36f)
            {
                position = safe;
                rotation = Quaternion.LookRotation(rawFocus-safe);
            }
        }

        // Distance-staged 1st <-> 3rd person visibility prevents helmet-interior clipping and floating arms.
        // Only show first-person local arms mesh when the spectated subject owns it (remote players' local arms are un-animated).
        float eyeDist = (position - eye.position).magnitude;
        showArmsNow = mode == Perspective.Eyes && p.IsOwner && (!blending || eyeDist <= EyeArmsShowDistance);
        hideBodyNow = (mode == Perspective.Eyes && (!blending || eyeDist <= EyeBodyHideDistance)) || eyeDist <= EyeBodyHideDistance || hideCloseSubject;
        if (hideBodyNow && (hide.Count == 0 || time >= refresh))
        {
            refresh = time + 0.5f;
            RefreshHiddenRenderers(p);
        }

        lastWorldPos = position;
        lastWorldRot = rotation;
        lastFocus = focus;
        hasLastPose = true;

        // Retain the automatic pose above. Offset only the rendered lens.
        if (mode == Perspective.Route && !fixedPoint && !blending && !jump)
        {
            routeLook.Tick(dt);
            var (yawOffset, pitchOffset) = routeLook.Offset;
            if (yawOffset != 0f || pitchOffset != 0f)
            {
                float pitch = Mathf.DeltaAngle(0f, rotation.eulerAngles.x);
                float delta = Mathf.Clamp(pitch + pitchOffset, -84f, 84f) - pitch;
                rotation = Quaternion.AngleAxis(yawOffset, Vector3.up)
                    * rotation * Quaternion.AngleAxis(delta, Vector3.right);
            }
        }
        else routeLook = default;
        viewedRotation = rotation;

        borrowed = round.spectateCamera;
        var lens = borrowed.transform;
        original = lens.localPosition;
        orientation = lens.localRotation;
        clip = borrowed.nearClipPlane;
        mask = borrowed.cullingMask;
        savedFov = borrowed.fieldOfView;
        hasSavedFov = true;
        lens.SetPositionAndRotation(position, rotation);
        if (hideBodyNow)
            borrowed.nearClipPlane = Mathf.Min(clip, 0.04f);
        else if (cutaway)
        {
            // Cutaway / LocalReveal serves strictly as a transient occlusion fallback when
            // structural geometry momentarily blocks the subject (e.g. rounding a corner).
            float structVis = ScoreVisibility(p, position, worldMask, structural: true);
            Vector3 headPt = p.gameplayCamera ? p.gameplayCamera.transform.position : subjPos + Vector3.up * 1.55f;
            Vector3 chestPt = subjPos + Vector3.up * (p.isCrouching ? 0.78f : 1.15f);
            bool coreBlocked = IndoorDirector.Blocked(position, headPt, worldMask)
                && IndoorDirector.Blocked(position, chestPt, worldMask);
            bool rawCovered = structVis <= 0.50f || coreBlocked;
            occludedTime = rawCovered ? occludedTime + dt : 0f;
            bool fallbackCovered = rawCovered && (structVis <= 0.01f || occludedTime >= 0.05f);
            blurWeight = Mathf.MoveTowards(blurWeight, fallbackCovered ? 1f : 0f,
                dt * (fallbackCovered ? 6.5f : 5.0f));

            bool local = localReveal && HUDManager.Instance && HUDManager.Instance.playerScreenTexture
                && HUDManager.Instance.playerScreenTexture.isActiveAndEnabled && HUDManager.Instance.playerScreenTexture.texture;

            if (fallbackCovered || blurWeight > 0.01f)
            {
                float obstruction = ForegroundClip(position, rotation, focus, worldMask, clip);
                float depth = Vector3.Dot(focus - position, rotation * Vector3.forward);
                float limit = Mathf.Max(clip, Mathf.Min(2.15f, depth - 0.49f));
                clipDepth = Mathf.MoveTowards(clipDepth, Mathf.Min(limit, obstruction),
                    dt * (obstruction > clipDepth ? 11f : 6.5f));
                if (!local) borrowed.nearClipPlane = Mathf.Clamp(clipDepth, clip, limit);
                if ((local || foregroundBlur) && blurWeight > 0.01f && HUDManager.Instance && HUDManager.Instance.playerScreenTexture)
                {
                    var screen = HUDManager.Instance.playerScreenTexture;
                    if (veil && veil.transform.parent != screen.rectTransform)
                    {
                        UnityEngine.Object.Destroy(veil.gameObject);
                        veil = null;
                    }
                    if (!veil) veil = ForegroundVeil.Create(screen);
                    veil.Prepare(screen, borrowed, focus, p.transform.position, blurWeight, foregroundBlur, local, obstruction);
                }
            }
            else
            {
                clipDepth = Mathf.MoveTowards(clipDepth, clip, dt * 6.5f);
            }
        }
        else
        {
            occludedTime = 0f;
            blurWeight = 0f;
            clipDepth = clip;
        }

        // Temporary cabin wide-angle lens (Mineshaft elevator) or custom First-Person FOV.
        float targetFov = currentArea == Area.Elevator
            ? Mathf.Max(90f, savedFov)
            : (mode == Perspective.Eyes && firstPersonFov >= 40f ? firstPersonFov : savedFov);
        // Fit a standing crewmate when a nearby wall prevents dollying back (ship cabin or tight indoor tube).
        if (currentArea == Area.Ship && mode == Perspective.Route && !hideBodyNow)
        {
            float shipDepth = Vector3.Dot(focus - position, rotation * Vector3.forward);
            float closeFit = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2.45f, 1.3f, shipDepth));
            targetFov = Mathf.Lerp(savedFov, Mathf.Max(savedFov, 92f), closeFit);
        }
        else if (indoorTracking && !hideBodyNow)
        {
            float closeDepth = Vector3.Dot(focus - position, rotation * Vector3.forward);
            float narrowFit = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2.20f, 1.15f, closeDepth));
            targetFov = Mathf.Lerp(savedFov, Mathf.Max(savedFov, 85f), narrowFit);
        }
        if (cabinFov < 1f) cabinFov = savedFov;
        cabinFov = Mathf.SmoothDamp(cabinFov, targetFov, ref cabinFovVel, 0.35f, 90f, dt);
        if (Mathf.Abs(cabinFov - savedFov) > 0.05f)
            borrowed.fieldOfView = cabinFov;
    }

    public void BeforeCamera(ScriptableRenderContext _, Camera c)
    {
        if (fillLight)
            fillLight.enabled = wantFillLight && activeSpectateCam && (c == activeSpectateCam || (veil && veil.IsDetail(c)));
        // Visibility optimizers may mask dynamic lights when the local body is
        // outside. This dedicated lamp only renders for the spectator lens.
        if (fillLight && fillLight.enabled && fillLight.cullingMask == 0)
            fillLight.cullingMask = ~0;
        if (fillLight && fillLight.enabled && subject && subject.nightVision && subject.nightVision.enabled)
        {
            mutedVision = subject.nightVision;
            mutedVision.enabled = false;
        }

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
        if (fillLight && (c == activeSpectateCam || (veil && veil.IsDetail(c))))
        {
            RestoreVision();
            fillLight.enabled = false;
        }
        if (c == borrowed)
        {
            if (veil) veil.Refresh();
            Restore();
        }
    }

    private void RestoreVision()
    {
        if (mutedVision) mutedVision.enabled = true;
        mutedVision = null;
    }

    public void Restore()
    {
        RestoreVision();
        if (fillLight && fillLight.enabled)
            fillLight.enabled = false;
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
            if (hasSavedFov) borrowed.fieldOfView = savedFov;
        }
        hasSavedFov = false;
        borrowed = null;
    }
}
