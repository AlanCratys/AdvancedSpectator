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
    private const float EyeBlendHideDistance = 1.05f;
    private const float EyeArmsShowDistance = 0.18f;

    private static readonly float[] DodgeAngles = { 25f, -25f, 52f, -52f, 78f, -78f, 108f, -108f };
    private static readonly RaycastHit[] armHits = new RaycastHit[16];
    private static readonly Collider[] armOverlaps = new Collider[12];

    private Perspective mode;
    private Area area = Area.Outside;
    private readonly string[] zh = { "环绕", "右侧平移", "左侧平移", "越肩", "迎面", "升降", "俯瞰", "低机位", "推拉", "弧线", "闪灵跟拍", "居中" };
    private readonly string[] en = { "Orbit", "Truck R", "Truck L", "Shoulder", "Lead", "Crane", "Aerial", "Low", "Dolly", "Arc", "Shining", "Center" };

    private int style;
    private bool fixedPoint, placed, hasStation, hideCloseSubject, hasFpPitch, hasFpYaw, hasLastPose, returningNative, hideBodyNow, showArmsNow;
    private bool blendFromEyes, blendElevator, blendHasYaw, arrivalHasYaw;
    private float blendYaw, blendPrevT, arrivalYaw, arrivalPrevT, fpYaw;
    private int elevatorCorner = -1;
    private bool autoTrackIndoors = true, darknessLift = true, manualChosenThisLife, hasSmoothFocusY, hasPolarShining, hasSavedFov, wantFillLight;
    private bool indoorCutaway, foregroundBlur, localReveal, pendingStationCut;
    private float blockedSince = -1f, framingSince = -1f, tooCloseSince = -1f, clipDepth, blurWeight, armVelocity;
    private readonly IndoorDirector director = new IndoorDirector();
    private bool indoorActive;
    private Vector3 anchorVelocity, anchorPosition;
    private ForegroundVeil veil;
    private float darknessStrength = 1f, firstPersonFov = 0f, responseScale = 1f;
    private float zoom = 1f, savedFov = 66f, cabinFov, cabinFovVel;
    private float postureDistScale = 1f, postureDistVel, postureHeightOffset, postureHeightVel, headroomOffset, headroomVel;
    private float smoothFocusY, smoothFocusYVel;
    private bool hasRawFocusY;
    private float lastRawFocusY, rawVerticalSpeed;
    private VehicleController cachedVehicle;
    private float nextVehicleProbe;
    private float polarYaw, polarYawVel, polarRadius = 2.8f, polarRadiusVel, polarHeight = 1.45f, polarHeightVel;
    private PlayerControllerB subject;
    private Camera borrowed, activeSpectateCam;
    private Light fillLight;
    private float arrivalTime = 2f;
    private Vector3 arrivalOffset;
    private UnityEngine.Rendering.HighDefinition.HDAdditionalLightData fillData;
    private Light mutedVision;
    private MineshaftElevatorController cachedElevator;
    private float nextElevatorProbe;

    private Vector3 original, filtered, station, armDir, trailForward, smoothVel, lastSubjectPos, lastWorldPos, lastFocus, blendFromOffset;
    private Quaternion orientation, aim, lastWorldRot, blendFromRot;
    private RouteLook routeLook;
    private Quaternion viewedRotation;
    private int lastMouseFrame = -2;
    private float pendingMouseDx, pendingMouseDy;
    private readonly IndoorSpaceTracker spaceTracker = new IndoorSpaceTracker();
    private float occludedTime, enteredAreaTime = -10f;
    private float clip, time, probe, heading, armDist, fpPitch, blendT = 0.26f, blendDur = 0.26f;

    private readonly Vector3[] trail = new Vector3[48];
    private int head, length;

    private Dungeon cachedDungeon, boundsDungeon;
    private Tile cachedTile;
    private int cachedTileCount, boundsTileCount;
    private Bounds cachedDungeonBounds;
    private bool hasDungeonBounds;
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

    internal static bool Held(Keyboard keys, Key key)
    {
        if (keys == null || key == Key.None) return false;
        try { return keys[key]?.isPressed == true; }
        catch (ArgumentOutOfRangeException) { return false; }
    }

    internal static bool Released(Keyboard keys, Key key)
    {
        if (keys == null || key == Key.None) return false;
        try { return keys[key]?.wasReleasedThisFrame == true; }
        catch (ArgumentOutOfRangeException) { return false; }
    }

    internal void ResetMouseLookFrame()
    {
        lastMouseFrame = -2;
        pendingMouseDx = pendingMouseDy = 0f;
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
        bool insideFacility = IsPlayerInsideFacility(p);
        bool allowFillMode = mode == Perspective.Route || mode == Perspective.Rail || mode == Perspective.Eyes
            || (mode == Perspective.Native && p && !p.isInsideFactory);
        wantFillLight = canPose && activeSpectateCam && darknessLift && darknessStrength > 0.01f && p && insideFacility
            && allowFillMode;
        if (wantFillLight)
        {
            EnsureFillLight();
            if (fillLight)
            {
                bool eyeLevel = mode == Perspective.Eyes || mode == Perspective.Native;
                Vector3 bounce;
                if (eyeLevel)
                {
                    bounce = p.transform.position + Vector3.up * 1.65f + p.transform.forward * 0.45f;
                }
                else
                {
                    // Keep the visible side lit, including reverse angles on the film rail.
                    Vector3 side = Vector3.ProjectOnPlane(lastWorldPos - lastFocus, Vector3.up);
                    if (!hasLastPose || side.sqrMagnitude < .01f) side = -p.transform.forward;
                    bounce = p.transform.position + Vector3.up * 2.65f + side.normalized * 1.85f;
                }
                var lamp = fillLight.transform;
                lamp.position = (lamp.position - bounce).sqrMagnitude > 36f ? bounce :
                    Vector3.Lerp(lamp.position, bounce, 1f - Mathf.Exp(-5f * Time.unscaledDeltaTime));
                float candela = (eyeLevel ? 52f : 68f) * darknessStrength;
                fillData.SetIntensity(candela,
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
        fillLight.cullingMask = ~0;
        fillLight.color = new Color(0.92f, 0.96f, 1f);
        fillLight.range = 16f;
        fillLight.intensity = .025f;
        fillLight.enabled = false;
    }

    internal bool IsPlayerInsideFacility(PlayerControllerB p)
    {
        if (!p || p.isInHangarShipRoom) return false;
        if (p.isInsideFactory) return true;

        Vector3 pos = p.transform.position;
        var runtime = RoundManager.Instance ? RoundManager.Instance.dungeonGenerator : null;
        var dungeon = runtime != null ? runtime.Generator.CurrentDungeon : null;
        bool hasDungeon = dungeon != null && dungeon.AllTiles != null && dungeon.AllTiles.Count > 0;
        bool inTile = false;

        if (hasDungeon)
        {
            if (dungeon != boundsDungeon || boundsTileCount != dungeon.AllTiles.Count)
            {
                boundsDungeon = dungeon;
                boundsTileCount = dungeon.AllTiles.Count;
                hasDungeonBounds = false;
                var tiles = dungeon.AllTiles;
                for (int i = 0; i < tiles.Count; i++)
                {
                    var t = tiles[i];
                    if (!t || !t.HasValidBounds || !t.gameObject.activeInHierarchy) continue;
                    Bounds wb = TransformBounds(t.transform, t.Placement.LocalBounds);
                    if (!hasDungeonBounds) { cachedDungeonBounds = wb; hasDungeonBounds = true; }
                    else cachedDungeonBounds.Encapsulate(wb);
                }
                if (hasDungeonBounds) cachedDungeonBounds.Expand(new Vector3(2.5f, 3.0f, 2.5f));
            }

            if (hasDungeonBounds && cachedDungeonBounds.Contains(pos))
            {
                if (IsTileValidFor(cachedTile, dungeon, pos))
                {
                    inTile = true;
                }
                else
                {
                    var tiles = dungeon.AllTiles;
                    for (int i = 0; i < tiles.Count; i++)
                    {
                        if (IsTileValidFor(tiles[i], dungeon, pos))
                        {
                            inTile = true;
                            break;
                        }
                    }
                }
            }
        }
        else if (boundsDungeon != null || hasDungeonBounds)
        {
            boundsDungeon = null;
            boundsTileCount = 0;
            hasDungeonBounds = false;
        }

        return Shots.IsEffectivelyInsideFacility(p.isInsideFactory, p.isInHangarShipRoom, inTile, pos.y, hasDungeon);
    }

    private static Bounds TransformBounds(Transform tr, Bounds localBounds)
    {
        Vector3 c = tr.TransformPoint(localBounds.center);
        Vector3 e = localBounds.extents;
        Vector3 ax = tr.TransformVector(e.x, 0f, 0f);
        Vector3 ay = tr.TransformVector(0f, e.y, 0f);
        Vector3 az = tr.TransformVector(0f, 0f, e.z);
        Vector3 we = new Vector3(
            Mathf.Abs(ax.x) + Mathf.Abs(ay.x) + Mathf.Abs(az.x),
            Mathf.Abs(ax.y) + Mathf.Abs(ay.y) + Mathf.Abs(az.y),
            Mathf.Abs(ax.z) + Mathf.Abs(ay.z) + Mathf.Abs(az.z));
        return new Bounds(c, we * 2f);
    }

    public void Dispose()
    {
        Leave();
        if (veil) UnityEngine.Object.Destroy(veil.gameObject);
    }

    private bool IsInsideMineshaftElevator(PlayerControllerB p, Vector3 focus)
    {
        if (!IsPlayerInsideFacility(p)) return false;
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

    private VehicleController ResolveActiveVehicle(PlayerControllerB p, StartOfRound round)
    {
        if (!p || IsPlayerInsideFacility(p) || p.isInHangarShipRoom)
        {
            cachedVehicle = null;
            return null;
        }
        bool IsNear(VehicleController vc) => vc && (vc.transform.position - p.transform.position).sqrMagnitude < 64f;
        bool Matches(VehicleController vc) => IsNear(vc) && (
            vc.currentDriver == p || vc.currentPassenger == p
            || p.inVehicleAnimation
            || (p.physicsParent && IsDescendantOf(p.physicsParent, vc.transform)));

        var direct = p.GetComponentInParent<VehicleController>();
        if (IsNear(direct)) { cachedVehicle = direct; return direct; }
        if (p.physicsParent)
        {
            var physVc = p.physicsParent.GetComponentInParent<VehicleController>();
            if (IsNear(physVc)) { cachedVehicle = physVc; return physVc; }
        }
        if (round && round.attachedVehicle && Matches(round.attachedVehicle))
        {
            cachedVehicle = round.attachedVehicle;
            return round.attachedVehicle;
        }
        if (cachedVehicle)
        {
            if (Matches(cachedVehicle)) return cachedVehicle;
            cachedVehicle = null;
        }
        // V81 SetPlayerInControlOfVehicleClientRpc sets vc.currentDriver on remote clients without
        // setting p.inVehicleAnimation; probe periodically outdoors so freshly spawned Cruisers bind immediately.
        if (Time.unscaledTime >= nextVehicleProbe)
        {
            nextVehicleProbe = Time.unscaledTime + (p.inVehicleAnimation ? 0.25f : 0.65f);
            var found = UnityEngine.Object.FindFirstObjectByType<VehicleController>();
            if (Matches(found))
            {
                cachedVehicle = found;
                return found;
            }
        }
        return null;
    }

    private Area Classify(PlayerControllerB p, Vector3 focus, VehicleController vehicle)
    {
        if (IsInsideMineshaftElevator(p, focus)) return Area.Elevator;
        if (IsPlayerInsideFacility(p)) return Area.Inside;
        if (p.isInHangarShipRoom) return Area.Ship;
        bool seated = vehicle != null && (vehicle.currentDriver == p || vehicle.currentPassenger == p);
        float velSq = vehicle != null && vehicle.mainRigidbody ? vehicle.mainRigidbody.velocity.sqrMagnitude : 0f;
        if (Shots.ShouldClassifyAsVehicle(false, false, p.inVehicleAnimation, vehicle != null, seated, velSq))
            return Area.Vehicle;
        return Area.Outside;
    }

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
            Perspective.Rail => area == Area.Elevator
                ? (cn ? $"{film} 电梯轿厢  {styles}{zoomTag} · {native} 原版" : $"{film} Elevator  {styles}{zoomTag} / {native} Back")
                : (cn
                    ? $"{film} {zh[style]}  {styles}{zoomTag} · {native} 原版"
                    : $"{film} {en[style]}  {styles}{zoomTag} / {native} Back"),
            _ => (cn ? $"{track} 运镜  {pov} 第一人称  {film} 电影  {native} 原版" : $"{track} Track  {pov} POV  {film} Film  {native} Back") + cards
        };
    }

    private void BeginBlend(float duration, bool involvesEyes = false, bool involvesElevator = false)
    {
        if (!hasLastPose) return;
        blendFromOffset = lastWorldPos - lastFocus;
        blendHasYaw = false;
        blendYaw = 0f;
        blendPrevT = 0f;
        blendFromEyes = involvesEyes;
        blendElevator = involvesElevator;
        blendFromRot = lastWorldRot;
        if (routeLook.IsActive) blendFromRot = viewedRotation;
        routeLook.Reset();
        pendingMouseDx = pendingMouseDy = 0f;
        blendDur = Mathf.Max(0.05f, duration);
        blendT = 0f;
    }

    private static Vector3 AdvanceLevelArc(Vector3 from, Vector3 to, float progress, float dt,
        ref float curYaw, ref bool hasYaw, ref float prevProgress, float maxDegPerSec = 260f)
    {
        float start = Mathf.Atan2(from.x, from.z) * Mathf.Rad2Deg;
        float end = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
        float fromR = new Vector2(from.x, from.z).magnitude;
        float toR = new Vector2(to.x, to.z).magnitude;
        float yaw = Shots.AdvanceArcYaw(ref curYaw, ref hasYaw, ref prevProgress,
            start, end, toR, progress, dt, maxDegPerSec);
        float radius = Mathf.Lerp(fromR, toR, progress);
        return Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, Mathf.Lerp(from.y, to.y, progress), radius);
    }

    private static Vector3 BoundedLevelArc(Vector3 from, Vector3 to, float progress)
    {
        float start = Mathf.Atan2(from.x, from.z) * Mathf.Rad2Deg;
        float end = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
        float delta = Shots.BoundedArcDelta(start, end);
        float radius = Mathf.Lerp(new Vector2(from.x, from.z).magnitude,
            new Vector2(to.x, to.z).magnitude, progress);
        return Quaternion.Euler(0f, start + delta * progress, 0f)
            * new Vector3(0f, Mathf.Lerp(from.y, to.y, progress), radius);
    }

    private static Vector3 ClampToShipCabin(Collider cabin, Vector3 pos)
    {
        if (!cabin) return pos;
        Bounds b = cabin.bounds;
        Vector3 min = b.min + new Vector3(0.36f, 0.36f, 0.36f);
        Vector3 max = b.max - new Vector3(0.36f, 0.36f, 0.36f);
        Vector3 c = b.center;
        return new Vector3(
            min.x <= max.x ? Mathf.Clamp(pos.x, min.x, max.x) : c.x,
            min.y <= max.y ? Mathf.Clamp(pos.y, min.y, max.y) : c.y,
            min.z <= max.z ? Mathf.Clamp(pos.z, min.z, max.z) : c.z);
    }

    private void Restart(bool keepBlend = false)
    {
        spaceTracker.Reset();
        occludedTime = 0f;
        enteredAreaTime = -10f;
        routeLook.Reset();
        pendingMouseDx = pendingMouseDy = 0f;
        lastMouseFrame = -2;
        arrivalTime = 2f;
        railEscape = Vector3.zero;
        length = 0;
        placed = false;
        hasStation = false;
        hideCloseSubject = false;
        hasFpPitch = false;
        hasFpYaw = false;
        hasPolarShining = false;
        hasSmoothFocusY = false;
        hasRawFocusY = false;
        rawVerticalSpeed = 0f;
        elevatorCorner = -1;
        arrivalHasYaw = false;
        arrivalPrevT = 0f;
        time = probe = refresh = nextTileProbe = stationSince = 0f;
        blockedSince = framingSince = tooCloseSince = -1f;
        pendingStationCut = false;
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
            blendFromEyes = false;
            blendElevator = false;
            blendHasYaw = false;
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
        cachedVehicle = null;
        nextVehicleProbe = 0f;
        cachedDungeon = null;
        boundsDungeon = null;
        cachedTile = null;
        cachedTileCount = 0;
        boundsTileCount = 0;
        hasDungeonBounds = false;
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
                    BeginBlend(0.25f, involvesEyes: before == Perspective.Eyes, involvesElevator: area == Area.Elevator);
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
                bool involvesEyes = before == Perspective.Eyes || mode == Perspective.Eyes;
                float duration = involvesEyes
                    ? 0.28f
                    : before == Perspective.Native ? 0.26f : 0.28f;
                bool canBlend = hasLastPose;
                if (canBlend) BeginBlend(duration, involvesEyes: involvesEyes, involvesElevator: area == Area.Elevator);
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
                    pendingMouseDx += delta.x;
                    pendingMouseDy += delta.y;
                }
                lastMouseFrame = Time.frameCount;
            }
            else
            {
                pendingMouseDx = pendingMouseDy = 0f;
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

    private static bool IsSlenderCollider(Collider col)
    {
        if (!col) return false;
        Vector3 size = col is BoxCollider box
            ? Vector3.Scale(box.size, box.transform.lossyScale)
            : col.bounds.size;
        return Shots.Slender(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
    }

    private static bool IsIgnoredArmCollider(Collider col, Transform ignoreRoot, bool ignoreSlender)
    {
        if (!col) return true;
        if (ignoreRoot && IsDescendantOf(col.transform, ignoreRoot)) return true;
        if (ignoreSlender && IsSlenderCollider(col)) return true;
        return false;
    }

    private static bool CheckArmSphereBlocked(Vector3 point, float radius, int worldMask, Transform ignoreRoot, bool ignoreSlender)
    {
        if (ignoreRoot == null && !ignoreSlender)
            return Physics.CheckSphere(point, radius, worldMask, QueryTriggerInteraction.Ignore);
        int n = Physics.OverlapSphereNonAlloc(point, radius, armOverlaps, worldMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
            if (!IsIgnoredArmCollider(armOverlaps[i], ignoreRoot, ignoreSlender)) return true;
        return false;
    }

    private static bool LinecastArmBlocked(Vector3 from, Vector3 to, int worldMask, Transform ignoreRoot, bool ignoreSlender)
    {
        if (ignoreRoot == null && !ignoreSlender)
            return Physics.Linecast(from, to, worldMask, QueryTriggerInteraction.Ignore);
        Vector3 delta = to - from;
        float dist = delta.magnitude;
        if (dist < 0.001f) return false;
        int n = Physics.RaycastNonAlloc(from, delta / dist, armHits, dist, worldMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
            if (!IsIgnoredArmCollider(armHits[i].collider, ignoreRoot, ignoreSlender)) return true;
        return false;
    }

    private static bool SphereCastArmClosest(Vector3 origin, float radius, Vector3 dir, float maxDist, int worldMask,
        Transform ignoreRoot, bool ignoreSlender, out float hitDist, out Vector3 hitNormal)
    {
        hitDist = float.PositiveInfinity;
        hitNormal = -dir;
        if (ignoreRoot == null && !ignoreSlender)
        {
            if (Physics.SphereCast(origin, radius, dir, out var hit, maxDist, worldMask, QueryTriggerInteraction.Ignore))
            {
                hitDist = hit.distance;
                hitNormal = hit.normal;
                return true;
            }
            return false;
        }
        int n = Physics.SphereCastNonAlloc(origin, radius, dir, armHits, maxDist, worldMask, QueryTriggerInteraction.Ignore);
        bool found = false;
        for (int i = 0; i < n; i++)
        {
            var h = armHits[i];
            if (h.distance >= hitDist || IsIgnoredArmCollider(h.collider, ignoreRoot, ignoreSlender)) continue;
            hitDist = h.distance;
            hitNormal = h.normal;
            found = true;
        }
        return found;
    }

    private static Vector3 ProbeArm(Vector3 focus, Vector3 desired, int worldMask, out float clearDist,
        Transform ignoreRoot = null, bool ignoreSlender = true)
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
        bool hitWall = SphereCastArmClosest(focus, ProbeRadius, dir, dist, worldMask, ignoreRoot, ignoreSlender,
            out float bestHitDist, out Vector3 hitNormal);

        if (hitWall)
        {
            resolved = Mathf.Max(0.18f, bestHitDist - 0.06f);
            result = focus + dir * resolved;
        }

        if (CheckArmSphereBlocked(result, ClearanceRadius, worldMask, ignoreRoot, ignoreSlender))
        {
            Vector3 nudged = result + hitNormal * 0.14f;
            if (!CheckArmSphereBlocked(nudged, ClearanceRadius, worldMask, ignoreRoot, ignoreSlender)
                && !LinecastArmBlocked(focus, nudged, worldMask, ignoreRoot, ignoreSlender))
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
    private void PlaceRail(Vector3 focus, Vector3 desired, float dt, int worldMask, Transform ignoreRoot = null, float closeHideDist = CloseHideDistance)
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
        // Never add positive penetration past solid hits (stops F3 clipping into floor gratings and desks).
        Vector3 travel = Vector3.ClampMagnitude(smoothVel * 0.32f, 1.35f);
        if (travel.sqrMagnitude > 0.04f
            && !LinecastArmBlocked(focus, focus + travel, worldMask, ignoreRoot, ignoreSlender: true)
            && SphereCastArmClosest(focus + travel, ProbeRadius, direction, distance, worldMask, ignoreRoot, ignoreSlender: true,
                out float aheadDist, out _))
            distance = Mathf.Min(distance, Mathf.Max(0.55f, aheadDist - 0.12f));

        if (SphereCastArmClosest(focus, ProbeRadius, direction, Mathf.Max(distance, armDist), worldMask, ignoreRoot, ignoreSlender: true,
            out float hitDist, out _))
            distance = Mathf.Min(distance, Mathf.Max(0.45f, hitDist - 0.14f));
        armDir = direction;
        if (!placed) armDist = distance;
        float settle = distance < armDist ? 0.18f : 0.48f;
        armDist = Mathf.SmoothDamp(armDist, distance, ref armVelocity, settle / responseScale, 11f, dt);
        filtered = ProbeArm(focus, anchorPosition + armDir * armDist, worldMask, out float safeDist, ignoreRoot, ignoreSlender: true);
        armDist = Mathf.Min(armDist, safeDist);
        hideCloseSubject = safeDist < closeHideDist;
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

    private static void SubjectBodyGeometry(PlayerControllerB p, out Vector3 feet, out Vector3 chest, out Vector3 head, out float bodyHeight)
    {
        Vector3 pos = p.transform.position;
        Vector3 eyePos = p.gameplayCamera ? p.gameplayCamera.transform.position : pos + Vector3.up * 1.55f;
        if (p.thisController != null)
        {
            Bounds b = p.thisController.bounds;
            if (b.size.y > 0.18f && b.size.y < 6f)
            {
                feet = b.center - Vector3.up * b.extents.y;
                bodyHeight = Mathf.Clamp(b.size.y, 0.35f, 4.2f);
                chest = feet + Vector3.up * (bodyHeight * (p.isCrouching ? 0.62f : 0.68f));
                head = eyePos;
                return;
            }
        }
        feet = pos;
        bodyHeight = Mathf.Clamp((eyePos.y - pos.y) / 0.88f, 0.35f, 4.2f);
        chest = Vector3.Lerp(feet, eyePos, 0.69f);
        head = eyePos;
    }

    private static float ScoreVisibility(PlayerControllerB p, Vector3 camPos, int worldMask,
        bool structural = false, Transform ignoreRoot = null)
    {
        SubjectBodyGeometry(p, out _, out Vector3 chestPos, out Vector3 headPos, out float bodyH);
        Vector3 right = p.transform.right * Mathf.Clamp(bodyH * 0.14f, 0.12f, 0.30f);

        int visible = 0;
        bool Blocked(Vector3 point) => ignoreRoot != null
            ? LinecastArmBlocked(camPos, point, worldMask, ignoreRoot, structural)
            : (structural ? IndoorDirector.Blocked(camPos, point, worldMask)
                : Physics.Linecast(camPos, point, worldMask, QueryTriggerInteraction.Ignore));
        if (!Blocked(headPos)) visible++;
        if (!Blocked(chestPos)) visible++;
        if (!Blocked(chestPos + right)) visible++;
        if (!Blocked(chestPos - right)) visible++;
        return visible * 0.25f;
    }

    private static Vector3 ApplyGroundClearance(PlayerControllerB p, Vector3 candidate, Area currentArea, int worldMask,
        Transform ignoreRoot = null, bool fastFalling = false)
    {
        if (currentArea != Area.Outside && currentArea != Area.Vehicle) return candidate;
        if (fastFalling && currentArea == Area.Outside) return candidate;
        int groundMask = StartOfRound.Instance && StartOfRound.Instance.walkableSurfacesMask != 0
            ? StartOfRound.Instance.walkableSurfacesMask
            : worldMask;
        bool hasGround = false;
        float groundY = float.NegativeInfinity;
        if (ignoreRoot == null)
        {
            if (Physics.Raycast(candidate + Vector3.up * 1.0f, Vector3.down, out var ground, 3.0f, groundMask, QueryTriggerInteraction.Ignore))
            {
                hasGround = true;
                groundY = ground.point.y;
            }
        }
        else
        {
            int n = Physics.RaycastNonAlloc(candidate + Vector3.up * 1.0f, Vector3.down, armHits, 3.0f, groundMask, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < n; i++)
            {
                var h = armHits[i];
                if (h.distance >= nearest || IsIgnoredArmCollider(h.collider, ignoreRoot, true)) continue;
                nearest = h.distance;
                groundY = h.point.y;
                hasGround = true;
            }
        }
        if (!hasGround) return candidate;

        float minY = groundY + (currentArea == Area.Vehicle ? 0.55f : 0.60f);
        if (candidate.y >= minY) return candidate;

        float rise = minY - candidate.y;
        if (Physics.Raycast(candidate, Vector3.up, out var ceiling, rise + 0.35f, worldMask, QueryTriggerInteraction.Ignore)
            && !IsIgnoredArmCollider(ceiling.collider, ignoreRoot, true))
            rise = Mathf.Max(0f, ceiling.distance - 0.35f);

        candidate.y += rise;
        return candidate;
    }

    private Vector3 ResolveDodgedTarget(PlayerControllerB p, Vector3 focus, Vector3 desired, Area currentArea, int worldMask,
        Transform ignoreRoot = null, bool fastFalling = false)
    {
        Vector3 groundedPrimary = ApplyGroundClearance(p, desired, currentArea, worldMask, ignoreRoot, fastFalling);
        Vector3 primaryPos = ProbeArm(focus, groundedPrimary, worldMask, out float primaryDist, ignoreRoot, ignoreSlender: true);
        float desiredDist = (groundedPrimary - focus).magnitude;
        float keepThreshold = currentArea == Area.Vehicle
            ? Mathf.Min(desiredDist * 0.48f, 1.35f)
            : Mathf.Min(desiredDist * 0.62f, 1.15f);
        if (desiredDist < 0.05f || primaryDist >= keepThreshold)
            return primaryPos;

        Vector3 baseOffset = desired - focus;
        Vector3 primaryDelta = primaryPos - focus;
        float primaryZenith = Shots.ZenithPenaltyFactor(new Vector2(primaryDelta.x, primaryDelta.z).magnitude, primaryDelta.y);
        float primaryScore = primaryDist * (0.4f + 0.6f * ScoreVisibility(p, primaryPos, worldMask, structural: true, ignoreRoot: ignoreRoot)) * primaryZenith;
        float bestScore = primaryScore + 0.35f; // Hysteresis prevents frame-to-frame left/right ping-pong
        Vector3 bestPos = primaryPos;
        Vector3 prevDir = placed && armDir.sqrMagnitude > 0.25f ? armDir : (baseOffset.sqrMagnitude > 0.01f ? baseOffset.normalized : Vector3.back);

        for (int i = 0; i < DodgeAngles.Length; i++)
        {
            float angle = DodgeAngles[i];
            Vector3 rotated = focus + Quaternion.Euler(0f, angle, 0f) * baseOffset;
            Vector3 grounded = ApplyGroundClearance(p, rotated, currentArea, worldMask, ignoreRoot, fastFalling);
            Vector3 probed = ProbeArm(focus, grounded, worldMask, out float dist, ignoreRoot, ignoreSlender: true);
            float vis = ScoreVisibility(p, probed, worldMask, structural: true, ignoreRoot: ignoreRoot);
            float absA = Mathf.Abs(angle);
            float weight = absA < 35f ? 0.94f : absA < 85f ? 0.86f : 0.78f;
            Vector3 candDelta = probed - focus;
            float zenith = Shots.ZenithPenaltyFactor(new Vector2(candDelta.x, candDelta.z).magnitude, candDelta.y);
            Vector3 candDir = dist > 0.05f ? candDelta / dist : prevDir;
            float continuity = 0.35f * Mathf.Max(0f, Vector3.Dot(candDir, prevDir));
            float score = dist * (0.4f + 0.6f * vis) * weight * zenith + continuity;
            if (score > bestScore)
            {
                bestScore = score;
                bestPos = probed;
            }
        }

        // Also test elevated dodges over low railings/crates/barriers/outdoor stairs while enforcing
        // horizontal clearance away from the overhead zenith singularity.
        Vector3 horizBase = new Vector3(baseOffset.x, 0f, baseOffset.z);
        float horizBaseLen = horizBase.magnitude;
        Vector3 horizDir = horizBaseLen > 0.05f ? horizBase / horizBaseLen : Vector3.back;
        for (int e = 0; e < 2; e++)
        {
            float lift = e == 0 ? 0.42f : 0.92f;
            float minHoriz = Mathf.Max(horizBaseLen, (Mathf.Max(0f, baseOffset.y) + lift) * 0.85f);
            Vector3 highRaw = focus + horizDir * minHoriz + Vector3.up * (baseOffset.y + lift);
            Vector3 highCand = ApplyGroundClearance(p, highRaw, currentArea, worldMask, ignoreRoot, fastFalling);
            Vector3 highProbed = ProbeArm(focus, highCand, worldMask, out float highDist, ignoreRoot, ignoreSlender: true);
            Vector3 highDelta = highProbed - focus;
            float highZenith = Shots.ZenithPenaltyFactor(new Vector2(highDelta.x, highDelta.z).magnitude, highDelta.y);
            float highVis = ScoreVisibility(p, highProbed, worldMask, structural: true, ignoreRoot: ignoreRoot);
            float highWeight = e == 0 ? 0.93f : 0.87f;
            Vector3 candDir = highDist > 0.05f ? highDelta / highDist : prevDir;
            float continuity = 0.35f * Mathf.Max(0f, Vector3.Dot(candDir, prevDir));
            float highScore = highDist * (0.4f + 0.6f * highVis) * highWeight * highZenith + continuity;
            if (highScore > bestScore)
            {
                bestScore = highScore;
                bestPos = highProbed;
            }
        }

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

    private static Vector3 ClampInsideTile(Tile tile, Vector3 worldCandidate, float inset = 0.35f)
    {
        if (!tile || !tile.HasValidBounds) return worldCandidate;
        Vector3 local = tile.transform.InverseTransformPoint(worldCandidate);
        Bounds b = tile.Placement.LocalBounds;
        Vector3 pad = new Vector3(inset, inset, inset);
        Vector3 min = b.min + pad;
        Vector3 max = b.max - pad;
        if (min.x <= max.x) local.x = Mathf.Clamp(local.x, min.x, max.x);
        if (min.y <= max.y) local.y = Mathf.Clamp(local.y, min.y, max.y);
        if (min.z <= max.z) local.z = Mathf.Clamp(local.z, min.z, max.z);
        return tile.transform.TransformPoint(local);
    }

    // CullFactory portal culling queries DungeonCullingInfo.GetTileContents(camera.position).
    // If an indoor camera slips even a few centimetres outside every dungeon tile's bounds,
    // CullFactory can treat the lens as outside the dungeon and hide the interior room.
    // Never pull a valid cross-room doorway camera; only nudge positions that fell outside ALL tiles.
    private Vector3 EnsureInsideDungeonForCullFactory(PlayerControllerB p, Vector3 pos)
    {
        if (!ModCompat.HasCullFactory) return pos;
        Tile subjTile = ResolveIndoorTile(p);
        var dungeon = cachedDungeon;
        if (dungeon == null || dungeon.AllTiles == null || dungeon.AllTiles.Count == 0)
            return pos;

        Tile nearest = subjTile;
        float nearestSq = float.PositiveInfinity;
        var tiles = dungeon.AllTiles;
        for (int i = 0; i < tiles.Count; i++)
        {
            var t = tiles[i];
            if (!t || !t.HasValidBounds || !t.gameObject.activeInHierarchy) continue;
            Vector3 local = t.transform.InverseTransformPoint(pos);
            Bounds b = t.Placement.LocalBounds;
            if (b.Contains(local)) return pos;
            Vector3 closest = b.ClosestPoint(local);
            float sq = (local - closest).sqrMagnitude;
            if (sq < nearestSq)
            {
                nearestSq = sq;
                nearest = t;
            }
        }
        return nearest ? ClampInsideTile(nearest, pos, 0.08f) : pos;
    }

    private Vector3 Follow(PlayerControllerB p, Vector3 focus, Vector3 fallbackBack, Area currentArea,
        int worldMask, int sightMask, VehicleController activeVehicle, Transform ignoreRoot, float heightScale = 1f, Collider shipCabin = null)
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
            // Dedicated Cruiser chase anchor: track chassis heading and true velocity cleanly outside the cab
            // instead of chasing footprint trails that clip through the truck roof and cargo bed.
            if (currentArea == Area.Vehicle)
            {
                Vector3 carFwd = activeVehicle
                    ? Vector3.ProjectOnPlane(activeVehicle.transform.forward, Vector3.up)
                    : Vector3.ProjectOnPlane(p.transform.forward, Vector3.up);
                if (carFwd.sqrMagnitude < 0.01f) carFwd = -fallbackBack;
                else carFwd.Normalize();

                Vector3 carVel = activeVehicle && activeVehicle.mainRigidbody
                    ? Vector3.ProjectOnPlane(activeVehicle.mainRigidbody.velocity, Vector3.up)
                    : Vector3.ProjectOnPlane(smoothVel, Vector3.up);
                float carSpeed = carVel.magnitude;
                Vector3 chaseFwd = carSpeed > 2.2f && Vector3.Dot(carVel / carSpeed, carFwd) > 0.20f
                    ? Vector3.Slerp(carFwd, carVel / carSpeed, 0.55f).normalized
                    : carFwd;
                trailForward = trailForward.sqrMagnitude < 0.01f
                    ? chaseFwd
                    : Vector3.Slerp(trailForward, chaseFwd, 1f - Mathf.Exp(-4.2f * Time.unscaledDeltaTime * responseScale)).normalized;
                float vehDist = 5.0f * zoom * Mathf.Lerp(1.0f, 1.16f, Shots.Unit((carSpeed - 6f) / 14f));
                return focus - trailForward * vehDist + Vector3.up * 1.95f;
            }

            float baseDist = currentArea switch
            {
                Area.Ship => Shots.ScaleFollowDistance(1.75f, heightScale) * zoom,
                Area.Outside => Shots.ScaleFollowDistance(3.6f, heightScale) * zoom,
                _ => Shots.ScaleFollowDistance(2.45f, heightScale) * zoom
            };
            float targetDist = baseDist * postureDistScale;
            float baseHeight = currentArea switch
            {
                Area.Ship => Shots.ScaleFollowHeight(0.42f, heightScale),
                Area.Outside => Shots.ScaleFollowHeight(1.15f, heightScale),
                _ => Shots.ScaleFollowHeight(0.68f, heightScale)
            };
            float height = Mathf.Max(0.18f, baseHeight + postureHeightOffset + headroomOffset);

            int maxSteps = currentArea == Area.Outside ? 14 : currentArea == Area.Ship ? 6 : 10;
            int countBack = Math.Min(length - 1, maxSteps);
            Vector3 anchor = trail[head];
            for (int step = 1; step <= countBack; step++)
            {
                Vector3 pt = trail[Shots.Cycle(head, -step, trail.Length)];
                if (!(indoorCutaway && currentArea == Area.Inside ? IndoorDirector.Blocked(focus, pt, worldMask)
                    : LinecastArmBlocked(focus, pt, worldMask, ignoreRoot, ignoreSlender: true)))
                    anchor = pt;
                else if (step >= 3)
                    break;
            }

            Vector3 fromFocus = anchor - focus;
            // On steep exterior drops/climbs (e.g. Titan stairs/ledges), keep vertical trail offset bounded
            // so the camera drops smoothly alongside the player instead of hanging overhead on the cliff.
            if (currentArea == Area.Outside)
                fromFocus.y = Mathf.Clamp(fromFocus.y, -0.85f, 0.95f);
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

        // Predictive fixed monitor (indoors/ship) or predictive aerial surveillance (outdoors/vehicle).
        float maxStationDist = (currentArea == Area.Outside || currentArea == Area.Vehicle
            ? 20f : currentArea == Area.Ship ? 6.5f : 16.5f) * Mathf.Max(1f, zoom);
        if (time >= probe || !hasStation)
        {
            bool indoorMonitor = currentArea == Area.Inside;
            bool directedMonitor = indoorCutaway && indoorMonitor;
            probe = time + (indoorMonitor ? .22f : .28f);
            // Fixed monitor looks down from elevated corners over waist-high open catwalk railings;
            // evaluate real structural occlusion on worldMask rather than railing boxes.
            bool blocked = hasStation && (indoorMonitor
                ? (ScoreVisibility(p, station, worldMask, false) < .45f
                    || ScoreVisibility(p, station, worldMask, true) < .25f)
                : ScoreVisibility(p, station, worldMask, false) < .50f);
            if (directedMonitor) director.RecordClearFocus(focus, hasStation && !blocked);
            if (!hasStation) framingSince = tooCloseSince = -1f;
            if (!blocked) blockedSince = -1f;
            else if (blockedSince < 0f) blockedSince = time;
            float separation = Vector3.Distance(station, focus);
            // Positive when receding from station, negative when approaching a predictive forward mount.
            float radialSpeed = hasStation && separation > 0.05f
                ? Vector3.Dot(smoothVel, (focus - station) / separation)
                : 0f;
            bool hadPriorStation = hasStation;
            float closeLimit = currentArea == Area.Ship ? 0.90f : 1.18f;
            bool tooClose = hasStation && separation < closeLimit && radialSpeed < 1.25f;
            if (!tooClose) tooCloseSince = -1f;
            else if (tooCloseSince < 0f) tooCloseSince = time;
            bool offFrame = separation > maxStationDist || separation < closeLimit;
            if (!offFrame || !hasStation) framingSince = -1f;
            else if (framingSince < 0f) framingSince = time;

            Vector3 planarVel = Vector3.ProjectOnPlane(smoothVel, Vector3.up);
            float moveSpeed = planarVel.magnitude;
            Vector3 bodyFace = Vector3.ProjectOnPlane(p.transform.forward, Vector3.up);
            var (tx, tz) = Shots.PredictHeadingBlend(planarVel.x, planarVel.z, moveSpeed, bodyFace.x, bodyFace.z);
            Vector3 travelDir = new Vector3(tx, 0f, tz);
            if (travelDir.sqrMagnitude < 0.01f) travelDir = trailForward.sqrMagnitude > 0.01f ? trailForward : -pathBack;
            if (travelDir.sqrMagnitude < 0.01f) travelDir = Vector3.forward;
            travelDir.Normalize();

            bool predBlocked = false, predOutOfRange = false;
            bool isTransitioning = blendT < blendDur || (directedMonitor && director.MovingStation);
            if (hasStation && !blocked && !isTransitioning && moveSpeed >= 1.05f)
            {
                if (indoorMonitor)
                {
                    director.CheckStationHorizon(spaceTracker.World, station, focus, travelDir, moveSpeed,
                        maxStationDist, worldMask, out predBlocked, out predOutOfRange);
                }
                else if (currentArea == Area.Outside || currentArea == Area.Vehicle)
                {
                    Vector3 pred = focus + travelDir * Mathf.Clamp(moveSpeed * 0.95f, 2.8f, 7.5f);
                    pred = ApplyGroundClearance(p, pred, currentArea, worldMask, ignoreRoot);
                    predOutOfRange = Vector3.Distance(station, pred) > maxStationDist * 0.94f;
                    predBlocked = LinecastArmBlocked(station, pred, worldMask, ignoreRoot, ignoreSlender: true);
                }
            }

            float blockedFor = blockedSince < 0f ? 0f : time - blockedSince;
            float framingFor = framingSince < 0f ? 0f : time - framingSince;
            float tooCloseFor = tooCloseSince < 0f ? 0f : time - tooCloseSince;
            float age = time - stationSince;
            bool needRepick = !hasStation || Shots.NeedsStation(separation, maxStationDist,
                blockedFor, framingFor, age, indoorMonitor, isTransitioning,
                radialSpeed, tooCloseFor, predBlocked, predOutOfRange, moveSpeed);

            if (needRepick)
            {
                bool emergency = !hasStation || blocked || tooCloseFor >= 0.25f
                    || separation > maxStationDist * 1.10f || separation < 0.70f;
                Vector3 bestCandidate = focus + pathBack * 3.0f + Vector3.up * 1.35f;
                bool foundGood = false;
                float bestScore = float.NegativeInfinity;
                float currentScore = float.NegativeInfinity;

                if (indoorMonitor)
                {
                    bool hasEnt = TryFindIndoorEntrance(p.transform.position, out Vector3 entPos, out Vector3 entInward);
                    foundGood = director.FindPredictiveStation(
                        spaceTracker.World, focus, p.transform.position, travelDir, moveSpeed,
                        worldMask, sightMask, zoom, hasEnt, entPos, entInward,
                        cand => ScoreVisibility(p, cand, worldMask, false),
                        cand => ScoreVisibility(p, cand, sightMask, false),
                        hadPriorStation, station,
                        out bestCandidate, out bestScore, out currentScore);
                }
                else
                {
                    bool outdoorLike = currentArea == Area.Outside || currentArea == Area.Vehicle;
                    Vector3 sideAxis = Vector3.Cross(Vector3.up, travelDir).normalized;
                    float forwardLead = outdoorLike && moveSpeed > 0.70f
                        ? Mathf.Clamp(moveSpeed * 2.15f, 3.5f, 10.0f)
                        : 0f;
                    Vector3 probeOrigin = focus + travelDir * forwardLead;

                    int rays = 10;
                    float radius = currentArea switch
                    {
                        Area.Ship => 2.5f * zoom,
                        Area.Vehicle => 9.0f * zoom,
                        _ => 7.4f * zoom
                    };
                    float baseHeight = currentArea switch
                    {
                        Area.Ship => 0.85f,
                        Area.Vehicle => 3.9f,
                        _ => 3.5f
                    };
                    float minDist = currentArea == Area.Ship ? 1.25f : 2.8f;
                    float idealDist = currentArea == Area.Ship ? 2.6f * zoom : 10.5f * zoom;

                    Vector3 SampleFutureOutdoor(float stepM)
                    {
                        Vector3 pt = focus + travelDir * stepM;
                        if (outdoorLike && Physics.Raycast(pt + Vector3.up * 4.0f, Vector3.down, out var gh, 14.0f, worldMask, QueryTriggerInteraction.Ignore)
                            && !IsIgnoredArmCollider(gh.collider, ignoreRoot, true))
                            pt.y = gh.point.y + 1.15f;
                        return pt;
                    }
                    Vector3[] fut =
                    {
                        SampleFutureOutdoor(outdoorLike ? 3.4f : 1.1f),
                        SampleFutureOutdoor(outdoorLike ? 7.0f : 2.1f),
                        SampleFutureOutdoor(outdoorLike ? 10.8f : 3.0f),
                        SampleFutureOutdoor(outdoorLike ? 14.4f : 3.6f)
                    };

                    float EvalOutdoorPoint(Vector3 placedPos, bool isCorner)
                    {
                        float dist = (placedPos - focus).magnitude;
                        if (dist < minDist || dist > maxStationDist) return float.NegativeInfinity;
                        float vis = ScoreVisibility(p, placedPos, worldMask, false, ignoreRoot);
                        if (vis < 0.72f) return float.NegativeInfinity;
                        float sightClr = ScoreVisibility(p, placedPos, sightMask, false, ignoreRoot);

                        float futureRunway = 0f;
                        int misses = 0;
                        for (int k = 0; k < fut.Length; k++)
                        {
                            float df = (placedPos - fut[k]).magnitude;
                            if (df >= minDist && df <= maxStationDist + 2f
                                && !LinecastArmBlocked(placedPos, fut[k], worldMask, ignoreRoot, ignoreSlender: true))
                            {
                                misses = 0;
                                futureRunway += k == 1 || k == 2 ? 1.45f : 1.10f;
                            }
                            else if (++misses >= 2) break;
                        }

                        // Compute minimum horizontal clearance from predicted path polyline.
                        float minClear = new Vector2(placedPos.x - focus.x, placedPos.z - focus.z).magnitude;
                        Vector3 pa = focus;
                        for (int k = 0; k < fut.Length; k++)
                        {
                            Vector3 pb = fut[k];
                            float abx = pb.x - pa.x, abz = pb.z - pa.z;
                            float abSq = abx * abx + abz * abz;
                            float tt = abSq > 1e-4f ? Mathf.Clamp01(((placedPos.x - pa.x) * abx + (placedPos.z - pa.z) * abz) / abSq) : 0f;
                            float d = Mathf.Sqrt(Mathf.Pow(placedPos.x - (pa.x + abx * tt), 2f) + Mathf.Pow(placedPos.z - (pa.z + abz * tt), 2f));
                            if (d < minClear) minClear = d;
                            pa = pb;
                        }

                        Vector3 rel = placedPos - focus;
                        float along = rel.x * travelDir.x + rel.z * travelDir.z;
                        float lateral = Mathf.Abs(rel.x * sideAxis.x + rel.z * sideAxis.z);
                        bool wallRoom = !CheckArmSphereBlocked(placedPos, ClearanceRadius * 1.6f, worldMask, ignoreRoot, ignoreSlender: true);
                        bool ceilRoom = !LinecastArmBlocked(placedPos, placedPos + Vector3.up * 0.5f, worldMask, ignoreRoot, ignoreSlender: true);

                        return Shots.ScorePredictiveStation(
                            dist, minDist, maxStationDist, idealDist,
                            along, lateral, placedPos.y - focus.y,
                            moveSpeed, vis, futureRunway,
                            wallRoom, ceilRoom, isCorner, false,
                            outdoorAerial: outdoorLike,
                            sightClarity: sightClr,
                            apertureClear: 1f,
                            minPathClearance: minClear);
                    }

                    if (hadPriorStation)
                    {
                        float curSc = EvalOutdoorPoint(station, false);
                        if (!float.IsNegativeInfinity(curSc)) currentScore = curSc;
                    }

                    // Ship cabin corner pool: guaranteed elevated corners prevent 0.2m face-hugger stations.
                    if (currentArea == Area.Ship && shipCabin)
                    {
                        Bounds cb = shipCabin.bounds;
                        float x0 = cb.min.x + 0.44f, x1 = cb.max.x - 0.44f;
                        float z0 = cb.min.z + 0.44f, z1 = cb.max.z - 0.44f;
                        float yTop = Mathf.Clamp(cb.max.y - 0.46f, focus.y + 0.45f, cb.max.y - 0.35f);
                        Vector3[] corners =
                        {
                            new Vector3(x0, yTop, z0), new Vector3(x1, yTop, z0),
                            new Vector3(x1, yTop, z1), new Vector3(x0, yTop, z1),
                            new Vector3((x0 + x1) * 0.5f, yTop, z0), new Vector3((x0 + x1) * 0.5f, yTop, z1)
                        };
                        for (int ci = 0; ci < corners.Length; ci++)
                        {
                            Vector3 placedPos = ProbeArm(focus, corners[ci], worldMask, out float dist, ignoreRoot, ignoreSlender: true);
                            if (dist < minDist || CheckArmSphereBlocked(placedPos, ClearanceRadius, worldMask, ignoreRoot, ignoreSlender: true)) continue;
                            float sc = EvalOutdoorPoint(placedPos, true);
                            if (sc > bestScore) { bestScore = sc; bestCandidate = placedPos; foundGood = true; }
                        }
                    }

                    for (int tier = 0; tier < 2; tier++)
                    {
                        float tierH = baseHeight + (tier == 0 ? 0.55f : -0.45f);
                        for (int i = 0; i < rays; i++)
                        {
                            float angle = (360f / rays) * i + (tier == 0 ? 18f : 0f);
                            Vector3 raw = probeOrigin + Quaternion.Euler(0f, angle, 0f) * travelDir * radius + Vector3.up * tierH;
                            if (currentArea == Area.Ship && shipCabin) raw = ClampToShipCabin(shipCabin, raw);
                            raw = ApplyGroundClearance(p, raw, currentArea, worldMask, ignoreRoot);

                            Vector3 placedPos = ProbeArm(focus, raw, worldMask, out float dist, ignoreRoot, ignoreSlender: true);
                            if (dist < minDist || dist > maxStationDist) continue;
                            if (CheckArmSphereBlocked(placedPos, ClearanceRadius, worldMask, ignoreRoot, ignoreSlender: true)) continue;

                            float floorMax = outdoorLike ? 22f : 8f;
                            if (!Physics.Raycast(placedPos, Vector3.down, floorMax, worldMask, QueryTriggerInteraction.Ignore)) continue;

                            float score = EvalOutdoorPoint(placedPos, false);
                            if (score > bestScore)
                            {
                                bestScore = score;
                                bestCandidate = placedPos;
                                foundGood = true;
                            }
                        }
                    }
                }

                bool acceptSwitch = foundGood && (!hadPriorStation || Shots.ShouldCommitProactiveStation(
                    emergency, Vector3.Distance(station, bestCandidate), bestScore, currentScore, predBlocked));

                if (acceptSwitch)
                {
                    float travel = hadPriorStation ? Vector3.Distance(station, bestCandidate) : 0f;
                    bool directClear = !hadPriorStation || (indoorMonitor
                        ? director.EstimateTransitionDirect(station, bestCandidate, spaceTracker.World, worldMask)
                        : !LinecastArmBlocked(station, bestCandidate, worldMask, ignoreRoot, ignoreSlender: true));
                    bool cutNow = hadPriorStation && Shots.ShouldCutMonitorTransition(
                        travel, directClear, blocked || tooCloseFor >= 0.25f, moveSpeed, directClear ? 2 : 4, indoorMonitor);

                    if (directedMonitor)
                    {
                        pendingStationCut = cutNow;
                    }
                    else if (hadPriorStation && hasLastPose)
                    {
                        if (cutNow)
                        {
                            blendT = blendDur;
                            Vector3 lk = focus - bestCandidate;
                            if (lk.sqrMagnitude > 0.01f) aim = Quaternion.LookRotation(lk);
                        }
                        else if (travel > .25f)
                        {
                            BeginBlend(Shots.StationSeconds(travel));
                        }
                    }
                    station = bestCandidate;
                    hasStation = true;
                    stationSince = time;
                    blockedSince = framingSince = tooCloseSince = -1f;
                }
                else if (indoorMonitor && (!hasStation || separation > maxStationDist * 1.45f || blocked || tooCloseFor >= 0.25f))
                {
                    Vector3 fb = ProbeArm(focus, focus + pathBack * 2.95f + Vector3.up * 1.05f, worldMask, out _);
                    if (directedMonitor && hadPriorStation && Vector3.Distance(station, fb) > 10.5f)
                        pendingStationCut = true;
                    station = fb;
                    hasStation = true;
                    stationSince = time;
                    blockedSince = framingSince = tooCloseSince = -1f;
                }
                else if (!hasStation)
                {
                    stationSince = time;
                    Vector3 fb = ResolveDodgedTarget(p, focus, bestCandidate, currentArea, worldMask, ignoreRoot);
                    if (currentArea == Area.Ship && shipCabin) fb = ClampToShipCabin(shipCabin, fb);
                    station = fb;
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
    private void KeepRailClear(Vector3 focus, int mask, float dt, Transform ignoreRoot, float respScale, float closeHideDist, ref Vector3 position, ref Quaternion rotation)
    {
        Vector3 wanted = position - focus;
        if (LinecastArmBlocked(focus, position, mask, ignoreRoot, ignoreSlender: true))
            position = ProbeArm(focus, position, mask, out _, ignoreRoot, ignoreSlender: true);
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
            ProbeArm(focus, focus + axis * 2.65f + Vector3.up * .38f, mask, out _, ignoreRoot, ignoreSlender: true);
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
                if (reach <= best || LinecastArmBlocked(focus, probe, mask, ignoreRoot, ignoreSlender: true)) continue;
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
        hideCloseSubject = (seat - focus).sqrMagnitude < closeHideDist * closeHideDist;
        if (!hideCloseSubject)
            rotation = UprightAim(rotation, focus - seat, dt, 0.065f / respScale, 260f * respScale);
    }

    private EntranceTeleport[] portals;

    // The spawn point faces into the playable space. A trailing camera can
    // otherwise end up behind the door mesh, even without a physics hit.
    private bool FrameEntrance(Vector3 feet, Vector3 focus, bool inside, int mask, float closeHideDist,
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
            offset = BoundedLevelArc(offset, position - focus, release);
            position = ProbeArm(focus, focus + offset, mask, out float room);
            hideCloseSubject = room < closeHideDist;
            if (room > .05f)
                rotation = Quaternion.Slerp(Quaternion.LookRotation(focus - position), rotation, release);
            return true;
        }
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
        SubjectBodyGeometry(p, out Vector3 subjFeet, out Vector3 rawFocus, out Vector3 headPtNow, out float bodyHeight);
        Vector3 subjScale = p.transform.lossyScale;
        float heightScale = Shots.SubjectHeightScale(subjScale.y);
        float widthScale = Shots.SubjectWidthScale(subjScale.x, subjScale.z);
        float bodyScale = Mathf.Max(widthScale, heightScale);
        float closeHideDist = Shots.ScaleHideRadius(CloseHideDistance, widthScale, heightScale);
        float eyeBodyHideDist = Shots.ScaleHideRadius(EyeBodyHideDistance, widthScale, heightScale);
        float eyeBlendHideDist = Shots.ScaleHideRadius(EyeBlendHideDistance, widthScale, heightScale);
        Vector3 subjPos = subjFeet;
        VehicleController activeVehicle = ResolveActiveVehicle(p, round);
        Transform ignoreArmRoot = activeVehicle ? activeVehicle.transform : null;
        var currentArea = Classify(p, rawFocus, activeVehicle);
        // Remote clients can receive the beam-in transform before the ship flags.
        var cabin = round.shipInnerRoomBounds;
        bool inCabin = cabin && cabin.bounds.Contains(rawFocus) && cabin.bounds.Contains(subjPos + Vector3.up * .3f);
        if (inCabin && currentArea == Area.Outside) currentArea = Area.Ship;
        bool highSpeedRig = currentArea == Area.Vehicle || p.jetpackControls;
        float jumpSqLimit = arrivalTime < .01f ? 2.25f : (highSpeedRig ? 225f : 25f);
        bool jump = subject == p && mode == Perspective.Route &&
            (subjPos - lastSubjectPos).sqrMagnitude > jumpSqLimit;
        if (jump && arrivalTime >= .01f)
        {
            Vector3 previous = lastWorldPos - lastFocus;
            if (!hasLastPose || previous.sqrMagnitude < .25f) jump = false;
            else arrivalOffset = previous;
        }

        // Auto-enter F1 tracking when teammate enters a facility, until viewer manually chooses a mode this life.
        if (autoTrackIndoors && !manualChosenThisLife && mode == Perspective.Native && !returningNative && IsPlayerInsideFacility(p))
        {
            mode = Perspective.Route;
            fixedPoint = false;
            if (hasLastPose) BeginBlend(0.35f);
            Restart(keepBlend: hasLastPose);
        }

        // Continuous speed-adaptive critically-damped vertical focus (zero hard-snap sawtooth on Titan drops,
        // flying/driving Cruisers, elevators, or jetpacks).
        if (subject != p || !hasRawFocusY)
        {
            lastRawFocusY = rawFocus.y;
            rawVerticalSpeed = 0f;
            hasRawFocusY = true;
        }
        else if (dt > 0.0001f)
        {
            float instVy = Mathf.Clamp((rawFocus.y - lastRawFocusY) / dt, -60f, 60f);
            rawVerticalSpeed = Mathf.Lerp(rawVerticalSpeed, instVy, 1f - Mathf.Exp(-dt * 14f));
            lastRawFocusY = rawFocus.y;
        }
        bool fastVerticalMode = currentArea == Area.Elevator || highSpeedRig;
        if (!hasSmoothFocusY || subject != p)
        {
            smoothFocusY = rawFocus.y;
            smoothFocusYVel = 0f;
            hasSmoothFocusY = true;
        }
        else
        {
            smoothFocusY = Shots.SmoothFocusY(smoothFocusY, rawFocus.y, ref smoothFocusYVel, rawVerticalSpeed, dt, fastVerticalMode);
        }
        Vector3 focus = new Vector3(rawFocus.x, mode == Perspective.Eyes ? rawFocus.y : smoothFocusY, rawFocus.z);

        if (subject != p)
        {
            subject = p;
            area = currentArea;
            lastSubjectPos = subjPos;
            hasLastPose = false;
            cachedTile = null;
            nextTileProbe = 0f;
            Restart(keepBlend: false);
        }
        else if (area != currentArea)
        {
            float areaTpSq = (area == Area.Vehicle || currentArea == Area.Vehicle || p.jetpackControls) ? 225f : 25f;
            bool teleported = (subjPos - lastSubjectPos).sqrMagnitude > areaTpSq;
            bool involvesElev = area == Area.Elevator || currentArea == Area.Elevator;
            area = currentArea;
            if (currentArea != Area.Elevator) elevatorCorner = -1;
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
                if (hasLastPose && mode != Perspective.Native)
                    BeginBlend(involvesElev ? 0.34f : 0.32f, involvesEyes: mode == Perspective.Eyes, involvesElevator: involvesElev);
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
            float maxVelSq = highSpeedRig ? 4900f : 900f;
            if (instVel.sqrMagnitude > maxVelSq) instVel = Vector3.zero;
            smoothVel = Vector3.Lerp(smoothVel, instVel, 1f - Mathf.Exp(-dt * (highSpeedRig ? 8f : 5f)));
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
                && (focus - lastFocus).sqrMagnitude < 25f;

            if (useSpaceTracker)
            {
                usedSpaceTracker = true;
                var camera = round.spectateCamera;
                bool grounded = p.thisController != null && p.thisController.isGrounded;
                float scaledIndoorZoom = zoom * Shots.ScaleFollowDistance(1f, heightScale);
                spaceTracker.Step(lastWorldPos, lastWorldRot, subjFeet, rawFocus,
                    p.transform.forward, p.isCrouching, grounded,
                    moveMask, sightMask, groundMask,
                    hasIndoorEntrance, entrancePos, entranceInward,
                    camera.fieldOfView, camera.aspect,
                    dt, scaledIndoorZoom, responseScale, out filtered, out aim);
                if (!indoorCutaway)
                    filtered = ProbeArm(focus, filtered, worldMask, out _);
                hideCloseSubject = (filtered - rawFocus).sqrMagnitude < closeHideDist * closeHideDist;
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
                    // Pick the farthest clear upper cabin corner (with hysteresis) so the player never
                    // backs into a single hardcoded corner and triggers close-hide.
                    Transform cab = cachedElevator.elevatorInsidePoint;
                    Vector3 localSubj = cab.InverseTransformPoint(focus);
                    int pickedCorner = Shots.SelectElevatorCorner(elevatorCorner, localSubj.x, localSubj.z);
                    var (cx, cy, cz) = Shots.ElevatorCornerOffset(pickedCorner);
                    desired = cab.TransformPoint(new Vector3(cx, cy, cz));
                    ProbeArm(focus, desired, worldMask, out float bestCornerDist, ignoreArmRoot, ignoreSlender: true);
                    if (bestCornerDist < 1.0f)
                    {
                        for (int ci = 0; ci < 4; ci++)
                        {
                            if (ci == pickedCorner) continue;
                            var (ax, ay, az) = Shots.ElevatorCornerOffset(ci);
                            Vector3 alt = cab.TransformPoint(new Vector3(ax, ay, az));
                            ProbeArm(focus, alt, worldMask, out float altDist, ignoreArmRoot, ignoreSlender: true);
                            if (altDist > bestCornerDist + 0.25f)
                            {
                                bestCornerDist = altDist;
                                pickedCorner = ci;
                                desired = alt;
                            }
                        }
                    }
                    if (elevatorCorner >= 0 && elevatorCorner != pickedCorner && hasLastPose && blendT >= blendDur)
                        BeginBlend(0.30f, involvesElevator: true);
                    elevatorCorner = pickedCorner;
                }
                else if (indoorTracking)
                {
                    // Pick an unobstructed same-room seed behind/beside the player instead of placing the lens
                    // right in front of an incoming runner at a doorway.
                    if (!spaceTracker.TrySeedStation(focus, p.transform.forward, moveMask, sightMask,
                        hasIndoorEntrance, entrancePos, entranceInward, out desired))
                    {
                        desired = hasIndoorEntrance && (subjPos - entrancePos).sqrMagnitude < 16f
                            ? focus + Quaternion.AngleAxis(24f, Vector3.up) * entranceInward * (Shots.ScaleFollowDistance(3.2f, heightScale) * zoom) + Vector3.up * Shots.ScaleFollowHeight(0.52f, heightScale)
                            : Follow(p, focus, facing * Vector3.back, currentArea, worldMask, sightMask, activeVehicle, ignoreArmRoot, heightScale);
                    }
                }
                else if (mode == Perspective.Route)
                {
                    desired = Follow(p, focus, facing * Vector3.back, currentArea, worldMask, sightMask, activeVehicle, ignoreArmRoot, heightScale, cabin);
                }
                else if (style == 10)
                {
                    // Polar critically-damped "Shining Follow" orbiting smoothly behind the player without cutting through the body.
                    float targetYaw = yaw + 180f;
                    float distScale = currentArea == Area.Vehicle ? 1f : Shots.ScaleFollowDistance(1f, heightScale);
                    float wantRadius = 2.85f * distScale * Shots.ContextScale(currentArea == Area.Inside, currentArea == Area.Ship, currentArea == Area.Vehicle) * zoom * postureDistScale;
                    float wantHeight = Mathf.Clamp(bodyHeight * 0.80f, 0.35f, 2.40f) + postureHeightOffset + headroomOffset;
                    if (!hasPolarShining)
                    {
                        Vector3 off = (hasLastPose ? lastWorldPos : (subjPos + facing * Vector3.back * wantRadius)) - subjPos;
                        off.y = 0f;
                        polarYaw = off.sqrMagnitude > 0.04f ? Mathf.Atan2(off.x, off.z) * Mathf.Rad2Deg : targetYaw;
                        polarRadius = Mathf.Clamp(off.magnitude, 0.85f, wantRadius * 1.4f);
                        polarHeight = wantHeight;
                        polarYawVel = polarRadiusVel = polarHeightVel = 0f;
                        hasPolarShining = true;
                    }
                    float unwrappedTargetYaw = polarYaw + Mathf.DeltaAngle(polarYaw, targetYaw);
                    float springResp = 0.22f / responseScale;
                    polarYaw = Shots.SpringDamp(polarYaw, unwrappedTargetYaw, ref polarYawVel, dt, springResp);
                    polarRadius = Shots.SpringDamp(polarRadius, wantRadius, ref polarRadiusVel, dt, springResp);
                    polarHeight = Shots.SpringDamp(polarHeight, wantHeight, ref polarHeightVel, dt, springResp);
                    desired = subjPos + Quaternion.Euler(0f, polarYaw, 0f) * Vector3.forward * Mathf.Max(0.75f, polarRadius) + Vector3.up * polarHeight;
                }
                else
                {
                    hasPolarShining = false;
                    var rail = Shots.Rail(style, time);
                    float distScale = currentArea == Area.Vehicle ? 1f : Shots.ScaleFollowDistance(1f, heightScale);
                    float scale = Shots.ContextScale(currentArea == Area.Inside, currentArea == Area.Ship, currentArea == Area.Vehicle) * distScale * zoom;
                    float railH = currentArea == Area.Vehicle ? Mathf.Min(scale, 1.35f) : Mathf.Min(Shots.ScaleFollowHeight(1f, heightScale) * zoom, 1.45f);
                    desired = subjPos + facing * new Vector3(rail.x * scale, rail.y * railH, rail.z * scale);
                }

                if (directed && !director.IsActive && hasLastPose && !jump && (lastFocus - focus).sqrMagnitude < 36f)
                {
                    // Seed the corridor-aware tripod from the prior in-dungeon pose so switching into
                    // fixed monitor glides cleanly through hallways instead of sweeping LevelArc through walls.
                    director.SeedMonitor(lastWorldPos, lastWorldRot);
                    blendT = blendDur;
                }

                if (directed)
                {
                    if (pendingStationCut)
                    {
                        pendingStationCut = false;
                        director.SnapMonitor(desired, focus);
                        filtered = desired;
                    }
                    else
                    {
                        filtered = director.PlaceMonitor(desired, focus, spaceTracker.World, worldMask, dt);
                    }
                    hideCloseSubject = (filtered - focus).sqrMagnitude < closeHideDist * closeHideDist;
                }
                else if (indoorTracking)
                {
                    filtered = ProbeArm(focus, desired, worldMask, out float initDist);
                    armDist = initDist;
                    Vector3 d = filtered - focus;
                    armDir = d.sqrMagnitude > 0.0001f ? d / Mathf.Max(0.01f, initDist) : (facing * Vector3.back);
                    hideCloseSubject = initDist < closeHideDist;
                }
                else if (cutaway)
                {
                    PlaceRail(focus, desired, dt, worldMask, ignoreArmRoot, closeHideDist);
                }
                else if ((mode == Perspective.Route && fixedPoint) || currentArea == Area.Elevator)
                {
                    // World-anchored surveillance / aerial / elevator cabin vantage: hold anchored and pan upright onto the player.
                    Vector3 groundedStation = ApplyGroundClearance(p, desired, currentArea, worldMask, ignoreArmRoot);
                    filtered = ProbeArm(focus, groundedStation, worldMask, out float stationDist, ignoreArmRoot, ignoreSlender: true);
                    armDist = stationDist;
                    Vector3 stDelta = filtered - focus;
                    armDir = stDelta.sqrMagnitude > 0.0001f ? stDelta / Mathf.Max(0.01f, stationDist) : (facing * Vector3.back);
                    hideCloseSubject = stationDist < closeHideDist;
                }
                else
                {
                    bool fastFalling = rawVerticalSpeed < -4.0f;
                    bool clampCabin = inCabin && mode == Perspective.Route && !fixedPoint;
                    if (clampCabin) desired = ClampToShipCabin(cabin, desired);
                    Vector3 dodged = ResolveDodgedTarget(p, focus, desired, currentArea, worldMask, ignoreArmRoot, fastFalling);
                    if (clampCabin) dodged = ClampToShipCabin(cabin, dodged);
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
                        float dirRate = currentArea == Area.Vehicle ? 7.5f : 9f;
                        armDir = Vector3.Slerp(armDir, targetDir, 1f - Mathf.Exp(-dt * dirRate * responseScale * catchUpBoost)).normalized;
                        float distAlpha = Shots.AsymmetricAlpha(armDist, targetDist, dt, 30f * responseScale, 3.4f * responseScale * catchUpBoost);
                        armDist = Mathf.Lerp(armDist, targetDist, distAlpha);
                    }

                    Vector3 smoothGoal = ApplyGroundClearance(p, focus + armDir * armDist, currentArea, worldMask, ignoreArmRoot, fastFalling);
                    if (clampCabin) smoothGoal = ClampToShipCabin(cabin, smoothGoal);
                    filtered = ProbeArm(focus, smoothGoal, worldMask, out float finalDist, ignoreArmRoot, ignoreSlender: true);
                    if (clampCabin)
                    {
                        filtered = ClampToShipCabin(cabin, filtered);
                        finalDist = (filtered - focus).magnitude;
                    }
                    armDist = Mathf.Min(armDist, finalDist);
                    hideCloseSubject = finalDist < closeHideDist;
                }

                if (hideCloseSubject && time >= refresh)
                {
                    refresh = time + 0.5f;
                    RefreshHiddenRenderers(p);
                }

                Vector3 lookDelta = focus - filtered;
                bool fastAim = fastVerticalMode || Mathf.Abs(rawVerticalSpeed) > 4.0f;
                if (!fastAim && mode == Perspective.Route && fixedPoint && !directed)
                {
                    float lookDist = Mathf.Max(1.0f, lookDelta.magnitude);
                    float neededOmega = (smoothVel.magnitude / lookDist) * Mathf.Rad2Deg;
                    if (neededOmega > 35f) fastAim = true;
                }
                if (directed)
                {
                    var camera = round.spectateCamera;
                    Vector3 composition = focus - Vector3.up * (p.isCrouching ? .08f : .16f);
                    aim = director.Compose(filtered, composition, smoothVel, camera.fieldOfView,
                        camera.aspect, dt, responseScale);
                }
                else if (!placed)
                    aim = lookDelta.sqrMagnitude > 0.0004f ? Quaternion.LookRotation(lookDelta) : eye.rotation;
                else
                {
                    float aimResp = (fastAim ? 0.048f : 0.085f) / responseScale;
                    float aimCap = (cutaway ? 190f : (fastAim ? 420f : 290f)) * responseScale;
                    aim = UprightAim(aim, lookDelta, dt, aimResp, aimCap);
                }
                placed = true;
                position = filtered;
                rotation = aim;
            }
        }
        else
        {
            hideCloseSubject = false;
            if (hide.Count == 0 || time >= refresh)
            {
                refresh = time + 0.5f;
                RefreshHiddenRenderers(p);
            }

            // Smooth sudden single-frame remote pitch jumps (e.g. shovel/interaction glitches)
            // and lightly filter remote network yaw stepping without introducing visible lag.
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
                Quaternion pitchFiltered = (eye.parent != null ? eye.parent.rotation : Quaternion.identity) * Quaternion.Euler(localEuler);
                Vector3 rawEuler = pitchFiltered.eulerAngles;
                if (!hasFpYaw)
                {
                    fpYaw = rawEuler.y;
                    hasFpYaw = true;
                }
                else
                {
                    fpYaw = Shots.SmoothFirstPersonYaw(fpYaw, rawEuler.y, dt, 28f);
                }
                rotation = Quaternion.Euler(rawEuler.x, fpYaw, rawEuler.z);
            }
            else
            {
                hasFpPitch = false;
                hasFpYaw = false;
            }
            placed = true;
        }

        // Focus-relative spherical arc blend with per-frame anti-clip protection.
        bool blending = blendT < blendDur;
        if (blending)
        {
            Vector3 targetOffset = position - focus;
            bool exteriorRoute = mode == Perspective.Route && !directed;
            if ((exteriorRoute || mode == Perspective.Rail) && !blendFromEyes && blendT == 0f)
            {
                float angle = Vector3.Angle(blendFromOffset, targetOffset);
                float travel = Vector3.Distance(blendFromOffset, targetOffset);
                float maxCap = (blendElevator || currentArea == Area.Elevator) ? 0.42f : 1.65f;
                blendDur = Mathf.Min(maxCap, Mathf.Max(blendDur, Mathf.Max(angle / 92f, travel / 15f)));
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
                blendFromEyes = false;
                blendElevator = false;
                returningNative = false;
                blending = false;
            }
            else if (blendT >= blendDur && returningNative)
            {
                returningNative = false;
                blendFromEyes = false;
                blendElevator = false;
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
                if ((mode == Perspective.Route || mode == Perspective.Rail) && !blendFromEyes && fromDist > .75f && toDist > .75f)
                {
                    arcPos = focus + AdvanceLevelArc(blendFromOffset, targetOffset, t, dt,
                        ref blendYaw, ref blendHasYaw, ref blendPrevT,
                        blendElevator ? 320f : 260f);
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

                // Keep elevator doorway blends from sweeping straight through the player's torso.
                if (blendElevator)
                {
                    Vector3 rel = arcPos - focus;
                    Vector2 flatRel = new Vector2(rel.x, rel.z);
                    if (flatRel.magnitude < 0.52f && fromDist > 0.55f && toDist > 0.55f)
                    {
                        Vector3 side = Vector3.Cross(Vector3.up, targetOffset.sqrMagnitude > 0.01f ? targetOffset.normalized : Vector3.forward);
                        if (side.sqrMagnitude < 0.01f) side = Vector3.right;
                        side.Normalize();
                        arcPos = focus + side * 0.55f + Vector3.up * rel.y;
                    }
                }

                if ((arcPos - focus).magnitude > 0.25f)
                {
                    arcPos = ApplyGroundClearance(p, arcPos, currentArea, worldMask, ignoreArmRoot);
                    position = (cutaway && !indoorTracking) ? arcPos : ProbeArm(focus, arcPos, worldMask, out _, ignoreArmRoot, ignoreSlender: true);
                }
                else
                {
                    position = arcPos;
                }
                rotation = Quaternion.Slerp(blendFromRot, rotation, t);
                Vector3 toCenter = focus - position;
                float centerHoriz = new Vector2(toCenter.x, toCenter.z).magnitude;
                float centerWeight = blendFromEyes ? 0f : Shots.BlendCenterWeight(t, centerHoriz);
                if ((mode == Perspective.Route || mode == Perspective.Rail) && centerWeight > 0.001f)
                {
                    Quaternion centered = Quaternion.LookRotation(toCenter);
                    rotation = Quaternion.Slerp(rotation, centered, centerWeight);
                }
                if (hasLastPose && !returningNative)
                {
                    float maxBlendDeg = (blendElevator ? 380f : 320f) * responseScale * dt;
                    rotation = Quaternion.RotateTowards(lastWorldRot, rotation, maxBlendDeg);
                }
                blending = blendT < blendDur;
                if (!blending)
                {
                    if (mode == Perspective.Route || mode == Perspective.Rail)
                        aim = rotation;
                    blendFromEyes = false;
                    blendElevator = false;
                }
            }
        }

        // A remote teleport can arrive over several frames. Carry the old
        // viewing direction to the destination, then ease into the new rig.
        if (jump)
        {
            arrivalTime = 0f;
            arrivalHasYaw = false;
            arrivalPrevT = 0f;
            blendT = blendDur;
            blendFromEyes = false;
            blendElevator = false;
            blending = false;
        }
        if (mode == Perspective.Route && !blending && arrivalTime < Shots.ArrivalDuration)
        {
            float weight = Shots.ArrivalWeight(arrivalTime);
            // Interpolate in the horizontal plane so opposite bearings cannot arc overhead.
            Vector3 offset = AdvanceLevelArc(arrivalOffset, position - rawFocus, 1f - weight, dt,
                ref arrivalYaw, ref arrivalHasYaw, ref arrivalPrevT, 260f);
            position = (cutaway && !indoorTracking) ? rawFocus + offset : ProbeArm(rawFocus, rawFocus + offset, worldMask, out _, ignoreArmRoot, ignoreSlender: true);
            Vector3 look = rawFocus - position;
            float lookHorizSq = look.x * look.x + look.z * look.z;
            if (lookHorizSq > 0.25f)
            {
                Quaternion targetRot = Quaternion.Slerp(rotation, Quaternion.LookRotation(look), weight);
                rotation = hasLastPose
                    ? Quaternion.RotateTowards(lastWorldRot, targetRot, 340f * responseScale * dt)
                    : targetRot;
            }
            if (!jump) arrivalTime += dt;
        }
        else arrivalTime = 2f;

        // Single pose ownership: indoorTracking and indoorMonitor handle entrance geometry
        // inside their own planners instead of letting FrameEntrance hijack and snap on release.
        bool atEntrance = !indoorTracking && !indoorMonitor
            && (mode == Perspective.Route || mode == Perspective.Rail)
            && (currentArea == Area.Inside || currentArea == Area.Outside)
            && (time - enteredAreaTime) < 2.2f
            && FrameEntrance(subjPos, rawFocus, currentArea == Area.Inside, worldMask, closeHideDist, ref position, ref rotation);
        if (!atEntrance && cutaway && mode == Perspective.Rail && !blending)
            KeepRailClear(rawFocus, worldMask, dt, ignoreArmRoot, responseScale, closeHideDist, ref position, ref rotation);
        else railEscape = Vector3.zero;

        // A remote teleport can interpolate across floors before the area flag arrives.
        // Smoothly pull the subject back inside the central cone via UprightAim (rate-limited,
        // distance-ramped, zero zenith flip, zero 0.60m cliff bounce snap).
        // Skip when SoftZoneGimbal or IndoorDirector owns indoor aim.
        if ((mode == Perspective.Route || mode == Perspective.Rail) && !blending && !usedSpaceTracker && !directed)
        {
            Vector3 toSubject = rawFocus - position;
            float sq = toSubject.sqrMagnitude;
            if (sq > 0.2025f)
            {
                float dist = Mathf.Sqrt(sq);
                float errDeg = Vector3.Angle(rotation * Vector3.forward, toSubject);
                float catchupRate = Shots.EmergencyConeRate(errDeg, dist, 38f, 420f * responseScale);
                if (catchupRate > 0f)
                    rotation = UprightAim(rotation, toSubject, dt, 0.035f, catchupRate);
            }
        }

        // Gentle post-safety cabin clamp only if arrival/entrance pushed outside; never hard-snap rotation.
        if (inCabin && mode == Perspective.Route && !fixedPoint && !blending)
        {
            Vector3 safe = ClampToShipCabin(cabin, position);
            if ((safe - position).sqrMagnitude > .001f && (rawFocus - safe).sqrMagnitude > .2025f)
            {
                position = safe;
                rotation = UprightAim(rotation, rawFocus - safe, dt, 0.055f / responseScale, 280f * responseScale);
            }
        }

        // Prevent indoor cameras from slipping outside every DunGen tile bounding box under CullFactory.
        if (currentArea == Area.Inside && (mode == Perspective.Route || mode == Perspective.Rail))
            position = EnsureInsideDungeonForCullFactory(p, position);

        // Distance-staged 1st <-> 3rd person visibility prevents helmet/cosmetic clipping and floating arms.
        // Scale hide radii with subject size (e.g. HostRandomSize 0.35x-1.4x) and widen during Eyes blends.
        float eyeDist = (position - eye.position).magnitude;
        bool eyesTransition = mode == Perspective.Eyes || (blending && blendFromEyes);
        float hideRadius = eyesTransition ? eyeBlendHideDist : eyeBodyHideDist;
        showArmsNow = mode == Perspective.Eyes && p.IsOwner && (!blending || eyeDist <= EyeArmsShowDistance);
        hideBodyNow = (mode == Perspective.Eyes && (!blending || eyeDist <= hideRadius)) || eyeDist <= hideRadius || hideCloseSubject;
        if (hideBodyNow && (hide.Count == 0 || time >= refresh))
        {
            refresh = time + 0.5f;
            RefreshHiddenRenderers(p);
        }

        lastWorldPos = position;
        lastWorldRot = rotation;
        lastFocus = focus;
        hasLastPose = true;

        // Retain the automatic pose above. Apply world-space temporary mouse look with fast recenter.
        if (mode == Perspective.Route && !fixedPoint && !blending && !jump)
        {
            Vector3 autoFwd = rotation * Vector3.forward;
            float autoYaw = Mathf.Atan2(autoFwd.x, autoFwd.z) * Mathf.Rad2Deg;
            float autoPitch = -Mathf.Asin(Mathf.Clamp(autoFwd.y, -1f, 1f)) * Mathf.Rad2Deg;
            Quaternion prevView = routeLook.IsActive ? viewedRotation : rotation;
            Vector3 viewFwd = prevView * Vector3.forward;
            float viewYaw = Mathf.Atan2(viewFwd.x, viewFwd.z) * Mathf.Rad2Deg;
            float viewPitch = -Mathf.Asin(Mathf.Clamp(viewFwd.y, -1f, 1f)) * Mathf.Rad2Deg;
            routeLook.Input(pendingMouseDx, pendingMouseDy, viewYaw, viewPitch, dt);
            pendingMouseDx = pendingMouseDy = 0f;
            var (ry, rp) = routeLook.Evaluate(autoYaw, autoPitch, dt, responseScale);
            if (routeLook.IsActive)
                rotation = Quaternion.Euler(rp, ry, 0f);
        }
        else
        {
            routeLook.Reset();
            pendingMouseDx = pendingMouseDy = 0f;
        }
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
            // solid structural geometry genuinely blocks the subject (not brief doorframe/railing edges).
            float structVis = ScoreVisibility(p, position, worldMask, structural: true);
            bool coreBlocked = IndoorDirector.Blocked(position, headPtNow, worldMask)
                && IndoorDirector.Blocked(position, rawFocus, worldMask);
            bool rawCovered = structVis <= 0.25f || coreBlocked;
            occludedTime = rawCovered ? occludedTime + dt : 0f;
            bool fallbackCovered = rawCovered && ((structVis <= 0.01f && occludedTime >= 0.06f) || occludedTime >= 0.14f);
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
                    veil.Prepare(screen, borrowed, focus, p.transform.position, blurWeight, foregroundBlur, local, obstruction, bodyScale);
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

        // Temporary cabin wide-angle lens (Mineshaft elevator) or First-Person FOV (explicit config or live FOV Adjust).
        float effectiveFpFov = firstPersonFov >= 40f
            ? firstPersonFov
            : (ModCompat.TryGetFovAdjustFov(out float modFov) ? modFov : savedFov);
        float targetFov = currentArea == Area.Elevator
            ? Mathf.Max(90f, savedFov)
            : (mode == Perspective.Eyes ? effectiveFpFov : savedFov);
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
            // Minimal-ownership guard: only toggle renderers that are currently visible so third-party
            // culling hooks (e.g. OpenBodyCams / MoreCompany) never lose their own forceRenderingOff state.
            if (part && !part.forceRenderingOff)
            {
                saved.Add((part, false));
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
