// SPDX-License-Identifier: GPL-3.0-only
using DunGen;
using UnityEngine;
namespace AlanTeam.Watch;

// Route mode alone owns these states. Rail shots keep their authored timing.
internal sealed class IndoorDirector
{
    private static readonly RaycastHit[] contacts = new RaycastHit[16];
    private static bool Slender(Collider collider)
    {
        Vector3 size = collider is BoxCollider box
            ? Vector3.Scale(box.size, box.transform.lossyScale) : collider.bounds.size;
        return Shots.Slender(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
    }

    // A second query is needed only when the nearest hit is a narrow prop.
    internal static bool Structure(Vector3 start, Vector3 dir, float length, float radius, int mask, out RaycastHit hit)
    {
        const QueryTriggerInteraction ignore = QueryTriggerInteraction.Ignore;
        bool found = radius > 0 ? Physics.SphereCast(start,radius,dir,out hit,length,mask,ignore)
            : Physics.Raycast(start,dir,out hit,length,mask,ignore);
        if (!found || !Slender(hit.collider)) return found;
        int count = radius > 0 ? Physics.SphereCastNonAlloc(start,radius,dir,contacts,length,mask,ignore)
            : Physics.RaycastNonAlloc(start,dir,contacts,length,mask,ignore);
        if (count == contacts.Length) return true;
        float nearest = float.PositiveInfinity;
        for (int i=0; i<count; i++)
        {
            var next = contacts[i];
            if (next.distance >= nearest || Slender(next.collider)) continue;
            hit = next;
            nearest = next.distance;
        }
        return nearest < float.PositiveInfinity;
    }

    internal static bool Blocked(Vector3 from, Vector3 to, int mask)
    {
        Vector3 ray = to - from;
        return Structure(from,ray.normalized,ray.magnitude,0,mask,out _);
    }

    private readonly Dolly dolly = new Dolly();
    private readonly Tripod tripod = new Tripod();
    private MotionAxis yaw, pitch;
    private bool active, stationary;
    private Vector3 lead;
    private float heading, elevation, retreat, retreatSpeed;

    internal void Reset() => active = false;

    internal Vector3 Place(bool monitor, Vector3 destination, Vector3 focus, Vector3 velocity,
        Tile tile, int mask, float dt, float response)
    {
        if (!active || stationary != monitor)
        {
            active = false;
            stationary = monitor;
            lead = Vector3.zero;
            retreat = retreatSpeed = 0;
            yaw = pitch = default;
        }
        return monitor ? tripod.Place(destination, focus, dt, !active) :
            dolly.Place(destination, focus, velocity, tile, mask, dt, response, !active);
    }

    internal Quaternion Compose(Vector3 position, Vector3 focus, Vector3 velocity,
        float fov, float aspect, float dt, float response)
    {
        Vector3 center = focus - position;
        Vector3 targetLead = Vector3.ClampMagnitude(velocity * (stationary ? .045f : .15f), stationary ? .18f : .52f);
        if (!stationary && velocity.sqrMagnitude > .36f) targetLead += Vector3.Cross(center, Vector3.up).normalized * .12f;
        lead = Vector3.Lerp(lead, targetLead, 1 - Mathf.Exp(-dt * 6));
        Vector3 goal = center + lead;
        float flat = new Vector2(goal.x, goal.z).magnitude;
        float y = flat < .02f ? heading : Mathf.Atan2(goal.x, goal.z) * Mathf.Rad2Deg;
        float p = Mathf.Clamp(-Mathf.Atan2(goal.y, flat) * Mathf.Rad2Deg, -80, 80);
        if (!active) { heading = y; elevation = p; active = true; }
        float vertical = Mathf.Tan(fov * Mathf.Deg2Rad * .5f);
        float horizontal = vertical * aspect;
        float width = stationary ? .074f : Mathf.Lerp(.033f, .012f, velocity.magnitude / 5);
        float dx = MotionAxis.Outside(Mathf.DeltaAngle(heading, y), Mathf.Atan(horizontal * width) * Mathf.Rad2Deg);
        float dy = MotionAxis.Outside(p - elevation, Mathf.Atan(vertical * (stationary ? .09f : .049f)) * Mathf.Rad2Deg);
        // Leave the quiet band gradually. Catch up sooner at the edge of the image.
        float urgency = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(10, 34, Mathf.Abs(dx)));
        float rate = (stationary ? Mathf.Lerp(12, 18, urgency) : Shots.FollowPanRate(velocity.magnitude, urgency))
            * Mathf.Sqrt(response);
        // Azimuth becomes undefined directly beneath the lens. Ease off the pan
        // there and let tilt frame the crossing instead of spinning in place.
        float horizontalWeight = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.35f,1.75f,flat));
        float lastHeading = heading, lastElevation = elevation;
        heading += yaw.Travel(dx * horizontalWeight, dt, rate, (stationary ? 16500 : 34000) * response);
        elevation += pitch.Travel(dy, dt, Mathf.Min(rate * .64f, 11f), 10500 * response);
        // A nearby crossing subject takes precedence over inertia.
        Vector3 local = Quaternion.Inverse(Quaternion.Euler(elevation,heading,0)) * center;
        float actual = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
        float excess = MotionAxis.Outside(actual, Mathf.Atan(horizontal * .68f) * Mathf.Rad2Deg);
        heading += Mathf.Clamp(excess * 4, -32, 32) * dt * horizontalWeight;
        // A frame hitch must not turn the next rendered sample into a cut.
        Vector2 step = Vector2.ClampMagnitude(new Vector2(heading-lastHeading, elevation-lastElevation),
            Mathf.Min(6.5f, dt * Shots.PanCap(stationary, urgency)));
        heading = lastHeading + step.x;
        elevation = Mathf.Clamp(lastElevation + step.y, -84, 84);
        return Quaternion.Euler(elevation, heading, 0);
    }

    // Keep the planned station intact. During a crossing use the existing
    // optical axis to widen framing without rotating through the subject.
    internal Vector3 Frame(Vector3 position, Quaternion rotation, Vector3 focus,
        Vector3 velocity, float fov, float aspect, float dt)
    {
        Quaternion inverse = Quaternion.Inverse(rotation);
        Vector3 local = inverse * (focus - position);
        float vertical = Mathf.Tan(fov * Mathf.Deg2Rad * .5f);
        float Margin(Vector3 v) => Mathf.Max(Mathf.Abs(v.x) / (vertical * aspect),
            (Mathf.Abs(v.y) + .28f) / vertical) / .78f - v.z;
        float required = Margin(local);
        float future = Margin(local + inverse * Vector3.ClampMagnitude(velocity * .17f, 1.15f));
        float target = Mathf.Clamp(Mathf.Max(required, future), 0, 12);
        retreat = Mathf.SmoothDamp(retreat, target, ref retreatSpeed,
            target > retreat ? .09f : .36f, 11, dt);
        retreat = Mathf.Max(retreat, Mathf.Min(12, required * .94f));
        return position - rotation * Vector3.forward * retreat;
    }

    // A station is a world coordinate. Only a committed move can change it.
    internal bool MovingStation => active && stationary && tripod.Moving;

    private sealed class Tripod
    {
        private Vector3 origin, target, pivot;
        private float elapsed, duration;
        internal bool Moving => elapsed < duration;
        internal Vector3 Place(Vector3 requested, Vector3 focus, float dt, bool reset)
        {
            if (reset) { target = requested; elapsed = duration = 0; }
            if (elapsed >= duration)
            {
                if ((requested - target).sqrMagnitude < .01f) return target;
                pivot = focus;
                origin = target;
                target = requested;
                elapsed = 0;
                duration = Shots.StationSeconds((target-origin).magnitude);
            }
            elapsed += dt;
            if (elapsed >= duration) return target;
            float t = Shots.StationTravel(elapsed / duration);
            Vector3 a = origin - pivot, b = target - pivot;
            // Pass beside the subject without lifting the camera over their head.
            Vector3 side = Vector3.Cross(Vector3.up, b - a).normalized;
            Vector3 mid = (a + b) * .5f;
            if (Vector3.Dot(side, mid) < 0) side = -side;
            float arc = Mathf.Max(0, 1.6f - mid.magnitude);
            return Vector3.Lerp(origin, target, t) + side * (4 * t * (1 - t) * arc);
        }
    }

    private sealed class Dolly
    {
        private MotionAxis x,y,z;
        private Vector3 position, last, direction, portal;
        private float bearing, shoulder;
        private Tile room, pendingRoom;
        private float pendingTime, filteredSpeed;
        private bool crossing;

        internal Vector3 Place(Vector3 desired, Vector3 focus, Vector3 velocity, Tile tile,
            int mask, float dt, float response, bool reset)
        {
            if (reset)
            {
                x = y = z = default;
                position = desired;
                last = focus;
                room = tile;
                filteredSpeed = velocity.magnitude;
                pendingRoom = null;
                pendingTime = 0;
                crossing = false;
                direction = Vector3.zero;
            }
            // Ignore alternating tiles at a threshold without delaying a real teleport.
            if (!tile || tile == room || tile != pendingRoom) pendingTime = 0;
            pendingRoom = tile;
            if (tile && room && room != tile && (pendingTime += dt) >= .16f)
            {
                crossing = false;
                float best = 16;
                if (room.UsedDoorways != null)
                foreach (var door in room.UsedDoorways)
                {
                    if (!door || !door.ConnectedDoorway || door.ConnectedDoorway.Tile != tile) continue;
                    var point = door.transform.position;
                    point.y = focus.y + .38f;
                    float dist = (point - focus).sqrMagnitude;
                    if (dist >= best) continue;
                    portal = point;
                    best = dist;
                    crossing = true;
                }
            }
            if (tile && (!room || pendingTime >= .16f)) room = tile;
            Vector3 delta = focus - last;
            last = focus;
            delta.y = 0;
            float bend = direction.sqrMagnitude > .01f && delta.sqrMagnitude > .0004f
                ? 1 - Mathf.Clamp01(Vector3.Dot(direction.normalized,delta.normalized)) : 0;
            direction = Vector3.Lerp(direction,velocity,1-Mathf.Exp(-dt*4));
            // Guide the dolly through the connected doorway, releasing it once past the threshold.
            if (crossing)
            {
                Vector3 axis = focus - portal;
                if (axis.sqrMagnitude > 25 || Vector3.Dot(position-portal,axis) >= 0) crossing = false;
                else desired = Vector3.Lerp(desired,portal,Mathf.Clamp01(1-(desired-portal).magnitude/3.6f));
            }
            filteredSpeed = Shots.RouteSpeed(filteredSpeed, velocity.magnitude, dt);
            float speed = filteredSpeed;
            Vector3 arm = desired - focus;
            float radius = new Vector2(arm.x, arm.z).magnitude;
            if (radius > .1f)
            {
                float requested = Mathf.Atan2(arm.x, arm.z) * Mathf.Rad2Deg;
                if (reset) { bearing = requested; shoulder = 0; }
                // Brief hairpins should not pull the boom around the subject.
                float turnScale = crossing ? 1f : Mathf.Lerp(.72f, .43f, bend);
                bearing = Mathf.Repeat(bearing + Shots.BoomTurn(Mathf.DeltaAngle(bearing, requested), speed, dt) * turnScale, 360);
                desired = focus + Quaternion.Euler(0, bearing, 0) * new Vector3(0, arm.y, radius);
            }
            float curvature = Mathf.Sqrt(2*bend) / Mathf.Max(.8f,speed*.38f);
            float allowed = Mathf.Sqrt(7f/Mathf.Max(.05f,curvature));
            Vector3 feed = Vector3.ClampMagnitude(velocity,allowed) * Mathf.Lerp(.12f, .025f, bend);
            Vector3 goal = ClearApproach(focus, desired + feed, position, mask, dt);
            if (reset) position = goal;
            Vector3 error = goal - position;
            float rate = Mathf.Lerp(16, 10, Mathf.Clamp01((speed-allowed)*.5f)) * Mathf.Sqrt(response);
            position += new Vector3(x.Travel(error.x,dt,rate,2400),
                y.Travel(MotionAxis.Outside(error.y,.045f),dt,Mathf.Min(rate,8f),650),
                z.Travel(error.z,dt,rate,2400));
            return position;
        }

        private Vector3 ClearApproach(Vector3 focus, Vector3 goal, Vector3 current, int mask, float dt)
        {
            Vector3 offset = goal - focus;
            float length = offset.magnitude;
            if (length < .1f) return goal;
            Vector3 axis = offset / length;
            if (!Structure(focus, axis, length, .22f, mask, out var hit))
            {
                shoulder = Mathf.MoveTowards(shoulder, 0, dt * 90f);
                return goal;
            }

            // Prefer the current shoulder and a shorter clear arm over a wall crossing.
            Vector3 best = axis * Mathf.Max(.85f, hit.distance - .12f);
            float score = best.magnitude;
            float choice = 0;
            Vector3 previous = (current - focus).normalized;
            for (int step = 1; step <= 3; step++)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 ray = Quaternion.AngleAxis(24f * step * side, Vector3.up) * axis;
                    ray.y *= .7f;
                    ray.Normalize();
                    float reach = Structure(focus, ray, length, .22f, mask, out var wall)
                        ? wall.distance - .12f : length;
                    float value = reach - .34f * step - .9f * (1 - Vector3.Dot(ray, previous));
                    // Keep the same shoulder for marginal clearance gains. Allow
                    // immediate escape if the direct arm is crushed against a wall.
                    if (hit.distance > 1.12f && shoulder * side < 0) value -= .52f;
                    if (value <= score) continue;
                    choice = side * 24f * step;
                    score = value;
                    best = ray * reach;
                }
            }
            shoulder = choice == 0 ? Mathf.MoveTowards(shoulder, 0, dt * 90f) : choice;
            return focus + best;
        }
    }
}

// Relaxed Steadicam Indoor Tracker (β22):
// - Explicit hysteretic Holding bubble (1.35m H / 0.85m V, slowTime return): camera stands rock-still during micro-pacing, turns & looting
// - Input vertical micro-bob filter (<0.28m) + zero velocity lead below walking speed
// - Smoothly-filtered lookahead spatial planner (generous lazyW/dvW + low-pass smoothPlanVel + gentle cruise acceleration)
//   eliminates 22Hz candidate chatter while preserving 0%-wall/0%-offscreen 3D stairwell intelligence
// - Preserves V81 Layer 28 (Railing) + Layer 24 (MiscLevelGeometry) sight/collision planning, structural-only ForegroundVeil,
//   entrance half-space constraint, descent-safe walked-surface ground band, bidirectional floor-slab guards & tread-lip glide.
internal sealed class IndoorSpaceTracker
{
    private struct HistSample { internal float Time; internal Vector3 Pos; }
    private struct TrailNode { internal Vector3 Feet, Chest; internal float Arc, Time; }

    private const int MaxHist = 192;
    private const int MaxTrail = 256;
    private const int MaxCands = 44;
    private static readonly float[] SearchAngles = { 0f, 45f, -45f, 90f, -90f, 135f, -135f, 180f };
    private static readonly float[] RetreatAngles = { 0f, 35f, -35f, 75f, -75f };
    private static readonly float[] RolloutTaus = { 0.20f, 0.42f, 0.65f };

    private readonly HistSample[] hist = new HistSample[MaxHist];
    private int histStart, histCount;

    private readonly TrailNode[] trail = new TrailNode[MaxTrail];
    private int trailStart, trailCount;
    private float totalArc;

    private readonly Vector3[] cands = new Vector3[MaxCands];

    private Vector3 pos, vel, planVel, smoothPlanVel, lastSubj, subjVel, centroid, portalPoint, holdSubjPos;
    private Tile room, pendingRoom;
    private float time, replanTimer, standoff, pendingTime, spiralHold;
    private float filteredFootY, pacingSpeed, stillTime, slowTime, moveTime, blockedTime;
    private bool active, hasPortal, hasFilteredFootY, holding;
    private SoftZoneGimbal gimbal;

    internal void Reset()
    {
        active = false;
        histStart = histCount = 0;
        trailStart = trailCount = 0;
        totalArc = 0f;
        spiralHold = 0f;
        hasPortal = false;
        hasFilteredFootY = false;
        holding = true;
        room = pendingRoom = null;
        pendingTime = replanTimer = 0f;
        pacingSpeed = stillTime = slowTime = moveTime = blockedTime = 0f;
        planVel = smoothPlanVel = Vector3.zero;
        gimbal.Reset();
    }

    private void PushHist(float t, Vector3 p)
    {
        if (histCount == MaxHist)
        {
            histStart = (histStart + 1) % MaxHist;
            histCount--;
        }
        hist[(histStart + histCount) % MaxHist] = new HistSample { Time = t, Pos = p };
        histCount++;
        while (histCount > 2 && t - hist[histStart].Time > 1.35f)
        {
            histStart = (histStart + 1) % MaxHist;
            histCount--;
        }
    }

    private TrailNode GetTrail(int idx) => trail[(trailStart + idx) % MaxTrail];

    private void PushTrail(Vector3 feet, Vector3 chest, float t)
    {
        if (trailCount > 0)
        {
            Vector3 latest = GetTrail(trailCount - 1).Feet;
            float seg = (feet - latest).magnitude;
            if (seg < 0.25f) return;
            totalArc += seg;
        }
        if (trailCount == MaxTrail)
        {
            trailStart = (trailStart + 1) % MaxTrail;
            trailCount--;
        }
        trail[(trailStart + trailCount) % MaxTrail] = new TrailNode
        {
            Feet = feet,
            Chest = chest,
            Arc = totalArc,
            Time = t
        };
        trailCount++;
    }

    // Thick-sphere bidirectional LOS check on raw mask (NO Slender bypass) to detect railings,
    // chain-link cages, catwalk bars and one-sided thin floor/stair undersides.
    private static bool ThickBlocked(Vector3 from, Vector3 to, float radius, int mask)
    {
        Vector3 d = to - from;
        float len = d.magnitude;
        if (len <= radius + 0.24f) return false;
        Vector3 dir = d / len;
        if (Physics.SphereCast(from, radius, dir, out _, len - 0.22f, mask, QueryTriggerInteraction.Ignore))
            return true;
        return Physics.SphereCast(to - dir * 0.22f, radius, -dir, out _, len - 0.22f, mask, QueryTriggerInteraction.Ignore);
    }

    private static bool BiDirMoveBlocked(Vector3 from, Vector3 to, float radius, int mask, out RaycastHit hit)
    {
        Vector3 d = to - from;
        float len = d.magnitude;
        hit = default;
        if (len <= 0.001f) return false;
        Vector3 dir = d / len;
        if (Physics.SphereCast(from, radius, dir, out hit, len, mask, QueryTriggerInteraction.Ignore))
            return true;
        // Catch one-sided Unity MeshCollider stair/platform undersides from the reverse side.
        if (Physics.SphereCast(to, radius, -dir, out hit, len, mask, QueryTriggerInteraction.Ignore))
        {
            hit.normal = -hit.normal;
            return true;
        }
        return false;
    }

    private static bool VisualObstructed(Vector3 from, Vector3 chest, int mask)
    {
        Vector3 waist = chest - Vector3.up * 0.42f;
        return ThickBlocked(from, chest, 0.18f, mask) || ThickBlocked(from, waist, 0.18f, mask);
    }

    private static bool FloorSlabSeparates(Vector3 cam, Vector3 chest, int groundMask)
    {
        if (cam.y >= chest.y - 0.48f) return false;
        return Physics.Linecast(chest, cam, groundMask, QueryTriggerInteraction.Ignore)
            || Physics.Linecast(cam, chest, groundMask, QueryTriggerInteraction.Ignore);
    }

    private void ComputeTrailSeat(Vector3 subjFeet, Vector3 chest, float arcBack, out Vector3 seatFeet, out Vector3 seatEye)
    {
        if (trailCount < 2)
        {
            seatFeet = trailCount == 1 ? GetTrail(0).Feet : subjFeet;
            seatEye = chest + Vector3.up * 0.45f;
            return;
        }
        float targetArc = totalArc - arcBack;
        for (int i = trailCount - 2; i >= 0; i--)
        {
            var a = GetTrail(i);
            var b = GetTrail(i + 1);
            if (a.Arc <= targetArc && targetArc <= b.Arc && b.Arc > a.Arc + 1e-4f)
            {
                float t = (targetArc - a.Arc) / (b.Arc - a.Arc);
                seatFeet = Vector3.Lerp(a.Feet, b.Feet, t);
                seatEye = Vector3.Lerp(a.Chest, b.Chest, t) + Vector3.up * 0.45f;
                return;
            }
        }
        var first = GetTrail(0);
        seatFeet = first.Feet;
        seatEye = first.Chest + Vector3.up * 0.45f;
    }

    private void ComputeLocalFloorAndSlope(
        Vector3 curPos, Vector3 subjFeet, Vector3 seatFeet, int groundMask,
        out float localFloorY, out float slopeVy, out int camTrailIdx)
    {
        localFloorY = Mathf.Min(subjFeet.y, seatFeet.y);
        slopeVy = 0f;
        camTrailIdx = Mathf.Max(0, trailCount - 1);
        if (trailCount < 2) return;

        float bestD2 = float.PositiveInfinity;
        int bestIdx = trailCount - 2;
        float bestFloor = subjFeet.y;
        bool found = false;
        float minArc = totalArc - 14f;
        float refTime = stillTime > 0.3f ? GetTrail(trailCount - 1).Time : time;

        for (int i = trailCount - 2; i >= 0; i--)
        {
            var a = GetTrail(i);
            var b = GetTrail(i + 1);
            if (a.Arc < minArc || refTime - a.Time > 3.2f) break;
            float lx = b.Feet.x - a.Feet.x, lz = b.Feet.z - a.Feet.z;
            float l2 = lx * lx + lz * lz;
            float t = l2 < 1e-5f ? 0f : Mathf.Clamp01(((curPos.x - a.Feet.x) * lx + (curPos.z - a.Feet.z) * lz) / l2);
            Vector3 visit = Vector3.Lerp(a.Feet, b.Feet, t);
            float fy = visit.y;
            if (fy > curPos.y + 0.45f || curPos.y - fy > 3.5f) continue;
            float dx = visit.x - curPos.x, dz = visit.z - curPos.z;
            float d2 = dx * dx + dz * dz;
            if (d2 < bestD2)
            {
                bestD2 = d2;
                bestIdx = i;
                bestFloor = fy;
                found = true;
            }
        }

        float maxAllowedFloor = Mathf.Max(subjFeet.y, seatFeet.y) + 0.25f;
        if (found)
        {
            localFloorY = Mathf.Min(bestFloor, maxAllowedFloor);
            camTrailIdx = bestIdx;

            int first = bestIdx;
            int last = Mathf.Min(trailCount - 1, bestIdx + 1);
            float behind = 0f, ahead = 0f;
            while (first > 0 && behind < 0.6f)
            {
                Vector3 d = GetTrail(first).Feet - GetTrail(first - 1).Feet;
                behind += Mathf.Sqrt(d.x * d.x + d.z * d.z);
                first--;
            }
            while (last + 1 < trailCount && ahead < 3.0f)
            {
                Vector3 d = GetTrail(last + 1).Feet - GetTrail(last).Feet;
                ahead += Mathf.Sqrt(d.x * d.x + d.z * d.z);
                last++;
            }
            Vector3 span = GetTrail(last).Feet - GetTrail(first).Feet;
            float f2 = span.x * span.x + span.z * span.z;
            if (f2 > 0.04f)
            {
                float dotFlat = vel.x * span.x + vel.z * span.z;
                slopeVy = Mathf.Clamp(dotFlat * span.y / f2, -9.5f, 9.5f);
            }
        }

        if (Physics.Raycast(curPos + Vector3.up * 0.30f, Vector3.down, out var flHit, 4.0f, groundMask, QueryTriggerInteraction.Ignore)
            && flHit.normal.y >= 0.65f && flHit.point.y <= maxAllowedFloor)
        {
            if (!found || Mathf.Abs(flHit.point.y - localFloorY) <= 0.90f)
                localFloorY = Mathf.Max(localFloorY, flHit.point.y);
        }
    }

    private float ComputeSignedTurnDeg()
    {
        if (histCount < 4) return 0f;
        Vector3 lastP = hist[histStart].Pos;
        bool hasYaw = false;
        float prevYaw = 0f, totalTurn = 0f;
        for (int i = 1; i < histCount; i++)
        {
            Vector3 p = hist[(histStart + i) % MaxHist].Pos;
            float dx = p.x - lastP.x, dz = p.z - lastP.z;
            if (dx * dx + dz * dz < 0.35f * 0.35f) continue;
            float y = Mathf.Atan2(dx, dz) * Mathf.Rad2Deg;
            if (hasYaw) totalTurn += Mathf.DeltaAngle(prevYaw, y);
            prevYaw = y;
            hasYaw = true;
            lastP = p;
        }
        return totalTurn;
    }

    private void UpdatePortal(Tile tile, Vector3 chest, float dt)
    {
        if (!tile || tile == room || tile != pendingRoom) pendingTime = 0f;
        pendingRoom = tile;
        if (tile && room && room != tile && (pendingTime += dt) >= 0.14f)
        {
            hasPortal = false;
            float best = 25f;
            if (room.UsedDoorways != null)
            {
                for (int i = 0; i < room.UsedDoorways.Count; i++)
                {
                    var door = room.UsedDoorways[i];
                    if (!door || !door.ConnectedDoorway || door.ConnectedDoorway.Tile != tile) continue;
                    Vector3 pt;
                    if (door.Socket != null && door.Socket.Size.y > 0.5f)
                        pt = door.transform.TransformPoint(new Vector3(0f, Mathf.Clamp(door.Socket.Size.y * 0.55f, 0.8f, 1.55f), 0f));
                    else
                    {
                        pt = door.transform.position;
                        pt.y = chest.y + 0.35f;
                    }
                    float sq = (pt - chest).sqrMagnitude;
                    if (sq >= best) continue;
                    best = sq;
                    portalPoint = pt;
                    hasPortal = true;
                }
            }
        }
        if (tile && (!room || pendingTime >= 0.14f)) room = tile;
        if (hasPortal)
        {
            Vector3 axis = chest - portalPoint;
            if (axis.sqrMagnitude > 49f || Vector3.Dot(pos - portalPoint, axis) >= 0.15f)
                hasPortal = false;
        }
    }

    private bool FindProgressiveGuide(Vector3 chest, int camTrailIdx, int moveMask, int sightMask, out Vector3 guide)
    {
        if (hasPortal && !VisualObstructed(portalPoint, chest, sightMask))
        {
            guide = portalPoint;
            return true;
        }
        bool hasVis = false;
        Vector3 bestVis = chest + Vector3.up * 0.45f;
        int startIdx = Mathf.Clamp(camTrailIdx, 0, Mathf.Max(0, trailCount - 1));
        for (int i = startIdx; i < trailCount; i++)
        {
            Vector3 pt = GetTrail(i).Chest + Vector3.up * 0.45f;
            if (VisualObstructed(pt, chest, sightMask)) continue;
            if (!hasVis) { bestVis = pt; hasVis = true; }
            if (!ThickBlocked(pos, pt, 0.15f, moveMask))
            {
                guide = pt;
                return true;
            }
        }
        for (int i = trailCount - 1; i >= startIdx; i--)
        {
            Vector3 pt = GetTrail(i).Chest + Vector3.up * 0.45f;
            if ((pt - pos).sqrMagnitude < 0.36f) continue;
            if (!ThickBlocked(pos, pt, 0.15f, moveMask))
            {
                guide = pt;
                return true;
            }
        }
        if (hasVis) { guide = bestVis; return true; }
        if (hasPortal) { guide = portalPoint; return true; }
        guide = chest + Vector3.up * 0.45f;
        return false;
    }

    private float ScoreArc(
        Vector3 vCand, Vector3 chest, Vector3 anchor, float targetStandoff, float loopRadius,
        float straightness, float grade, bool inSpiral, bool headOn, bool visObstructed, bool vertGap,
        bool hasGuide, Vector3 guide, Vector3 trailSeat, float trailWGate,
        float minSafeY, float targetHeightOff, bool hasEntrance, Vector3 entrancePos, Vector3 entranceInward,
        float fovDeg, float aspect, int moveMask, int sightMask, int groundMask, float subjSpd)
    {
        float dv = (vCand - vel).magnitude;
        float spd = vCand.magnitude;
        // Generous laziness & continuity inertia give weighted Steadicam motion instead of rigid twitching.
        float lazyW = (visObstructed || vertGap || headOn || subjSpd > 4.8f) ? 0.08f : 0.52f;
        float dvW = (inSpiral || headOn) ? 0.32f : 0.55f;
        float cost = dvW * dv * dv + lazyW * spd + 0.03f * spd * spd;

        float curDSub = (pos - chest).magnitude;
        Vector3 predAncVel = subjVel * (0.35f + 0.60f * straightness);
        Quaternion viewRot = Quaternion.Euler(gimbal.Pitch, gimbal.Yaw, 0f);
        Vector3 right = viewRot * Vector3.right;
        Vector3 up = viewRot * Vector3.up;
        Vector3 fwd = viewRot * Vector3.forward;
        float tanV = Mathf.Tan(fovDeg * 0.5f * Mathf.Deg2Rad);
        float tanH = tanV * Mathf.Max(0.5f, aspect);

        for (int idx = 0; idx < 3; idx++)
        {
            float tau = RolloutTaus[idx];
            Vector3 pCam = pos + vCand * tau;
            Vector3 pSub = chest + subjVel * (tau * 0.62f);
            Vector3 pAnc = anchor + predAncVel * tau;

            Vector3 diffAnc = pCam - pAnc;
            float dAnc = Mathf.Sqrt(diffAnc.x * diffAnc.x + diffAnc.z * diffAnc.z);
            float dSub = (pCam - pSub).magnitude;

            if (!visObstructed)
            {
                // Wide 2.2m spatial breathing ring avoids chasing every small turn.
                float loA = inSpiral ? (loopRadius + 1.15f) : Mathf.Max(2.35f, targetStandoff - 0.95f);
                float hiA = inSpiral ? (loopRadius + 2.40f) : (targetStandoff + 1.25f);
                if (dAnc < loA) { float e = loA - dAnc; cost += (inSpiral ? 14.0f : 4.2f) * e * e; }
                else if (dAnc > hiA) { float e = dAnc - hiA; cost += 3.2f * e * e; }
            }

            float minD = inSpiral ? 2.85f : (subjSpd > 2.2f ? 2.55f : 2.05f);
            if (dSub < minD) { float e = minD - dSub; cost += 34.0f * e * e; }
            else if (dSub > 5.4f) { float e = dSub - 5.4f; cost += 3.8f * e * e; }

            cost += 0.50f * Mathf.Abs(dSub - curDSub);

            if (pCam.y < minSafeY)
            {
                float fe = minSafeY - pCam.y;
                cost += 75.0f * fe * fe;
            }
            float vErr = Mathf.Abs(pCam.y - (pSub.y + targetHeightOff));
            if (vErr > 0.95f)
            {
                float ve = vErr - 0.95f;
                cost += 15.0f * ve * ve;
            }

            if (hasEntrance)
            {
                float inside = Vector3.Dot(pCam - entrancePos, entranceInward);
                if (inside < 0.35f)
                {
                    float ie = 0.35f - inside;
                    cost += 180.0f * (0.25f + ie * ie);
                }
            }

            Vector3 rel = pSub - pCam;
            float lz = Vector3.Dot(rel, fwd);
            if (lz < 1.80f)
            {
                float e = 1.80f - lz;
                cost += 30.0f * e * e;
            }
            else
            {
                float u = 0.5f + 0.5f * (Vector3.Dot(rel, right) / (lz * tanH));
                float v = 0.5f + 0.5f * (Vector3.Dot(rel, up) / (lz * tanV));
                // Match the gimbal's relaxed central breathing zone instead of over-centering.
                float eu = Mathf.Max(0f, Mathf.Abs(u - 0.5f) - 0.30f);
                float margin = Mathf.Clamp(0.42f / (lz * tanV), 0.18f, 0.30f);
                float ev = Mathf.Max(0f, Mathf.Abs(v - 0.5f) - (0.44f - margin));
                cost += 7.5f * (eu * eu + ev * ev);
            }

            if (hasGuide)
            {
                cost += 3.2f * (pCam - guide).magnitude;
            }
            else if (trailWGate > 0.01f)
            {
                float wTs = inSpiral ? 1.6f : ((grade > 0.20f || straightness < 0.45f) ? 1.5f : 0.85f);
                cost += wTs * trailWGate * (pCam - trailSeat).magnitude;
            }

            if (idx < 2)
            {
                if (Physics.CheckSphere(pCam, 0.19f, moveMask, QueryTriggerInteraction.Ignore))
                    cost += 220.0f;
                if (BiDirMoveBlocked(pos, pCam, 0.15f, moveMask, out _))
                    cost += 70.0f;
                if (ThickBlocked(pCam, pSub, 0.15f, sightMask) || ThickBlocked(pCam, pSub - Vector3.up * 0.40f, 0.15f, sightMask))
                    cost += 85.0f;
                else if (Mathf.Abs(pCam.y - pSub.y) > 1.1f &&
                    ThickBlocked(pCam, pSub + Vector3.up * 0.55f, 0.12f, sightMask))
                    cost += 24.0f;
                if (FloorSlabSeparates(pCam, pSub, groundMask))
                    cost += 180.0f;
                if (IndoorDirector.Blocked(pCam, pSub, moveMask))
                    cost += 40.0f;
            }
        }
        return cost;
    }

    internal void Step(
        Vector3 currentPos, Quaternion currentRot, Vector3 subjectFeet, bool crouching,
        Tile tile, int moveMask, int sightMask, int groundMask,
        bool hasEntrance, Vector3 entrancePos, Vector3 entranceInward,
        float fovDeg, float aspect, float dt, float zoom,
        float responseScale, float headroomOffset, out Vector3 outPos, out Quaternion outRot)
    {
        dt = Mathf.Clamp(dt, 1e-4f, 0.09f);
        float resp = Mathf.Sqrt(Mathf.Max(0.25f, responseScale));
        float chestOff = crouching ? 0.76f : 1.15f;
        Vector3 rawChest = subjectFeet + Vector3.up * chestOff;

        if (!active)
        {
            active = true;
            pos = currentPos;
            vel = planVel = smoothPlanVel = subjVel = Vector3.zero;
            lastSubj = subjectFeet;
            holdSubjPos = subjectFeet;
            filteredFootY = subjectFeet.y;
            hasFilteredFootY = true;
            holding = true;
            centroid = rawChest;
            time = replanTimer = pendingTime = spiralHold = totalArc = 0f;
            pacingSpeed = stillTime = slowTime = moveTime = blockedTime = 0f;
            histStart = histCount = 0;
            trailStart = trailCount = 0;
            room = tile;
            pendingRoom = null;
            hasPortal = false;
            PushHist(0f, rawChest);
            PushTrail(subjectFeet, rawChest, 0f);
            Vector3 d0 = currentPos - rawChest;
            standoff = Mathf.Clamp(Mathf.Sqrt(d0.x * d0.x + d0.z * d0.z), 2.85f * zoom, 4.10f * zoom);
            Vector3 fwd0 = currentRot * Vector3.forward;
            float y0 = Mathf.Atan2(fwd0.x, fwd0.z) * Mathf.Rad2Deg;
            float p0 = -Mathf.Asin(Mathf.Clamp(fwd0.y, -1f, 1f)) * Mathf.Rad2Deg;
            Vector3 toChest = rawChest - currentPos;
            gimbal.Reset(y0, p0, toChest.x, toChest.y, toChest.z);
        }

        time += dt;
        Vector3 subjDelta = subjectFeet - lastSubj;
        bool teleported = subjDelta.sqrMagnitude > 9f;
        if (teleported)
        {
            trailStart = trailCount = 0;
            totalArc = 0f;
            spiralHold = 0f;
            filteredFootY = subjectFeet.y;
            holdSubjPos = subjectFeet;
            holding = false;
            PushTrail(subjectFeet, rawChest, time);
        }
        Vector3 instVel = teleported ? Vector3.zero : Vector3.ClampMagnitude(subjDelta / dt, 16f);
        lastSubj = subjectFeet;

        // 1. Vertical micro-bob filter (absorbs <0.28m step bob, grating seams & small hops).
        if (!hasFilteredFootY) { filteredFootY = subjectFeet.y; hasFilteredFootY = true; }
        float footErrY = subjectFeet.y - filteredFootY;
        if (Mathf.Abs(footErrY) > 0.85f || Mathf.Abs(instVel.y) > 3.0f)
            filteredFootY = Mathf.Lerp(filteredFootY, subjectFeet.y, 1f - Mathf.Exp(-dt / 0.05f));
        else if (Mathf.Abs(footErrY) > 0.28f)
            filteredFootY = Mathf.Lerp(filteredFootY, subjectFeet.y - Mathf.Sign(footErrY) * 0.10f, 1f - Mathf.Exp(-dt / 0.15f));
        else if (Mathf.Abs(footErrY) > 0.16f)
            filteredFootY = Mathf.Lerp(filteredFootY, subjectFeet.y, 1f - Mathf.Exp(-dt / 1.2f));
        Vector3 smoothChest = new Vector3(subjectFeet.x, filteredFootY + chestOff, subjectFeet.z);

        // 2. Asymmetric pacing timers (quick settle on stop, unhurried wake on micro-shift).
        subjVel = Vector3.Lerp(subjVel, instVel, 1f - Mathf.Exp(-dt * 5.2f));
        float instSpd = instVel.magnitude;
        float tauSpd = instSpd < pacingSpeed ? 0.08f : 0.15f;
        pacingSpeed = Mathf.Lerp(pacingSpeed, instSpd, 1f - Mathf.Exp(-dt / tauSpd));
        float subjSpd = pacingSpeed;
        float subjFlatSpd = Mathf.Sqrt(subjVel.x * subjVel.x + subjVel.z * subjVel.z);

        stillTime = subjSpd < 0.25f ? stillTime + dt : 0f;
        slowTime = subjSpd < 0.65f ? slowTime + dt : 0f;
        moveTime = subjSpd > 1.15f ? moveTime + dt : 0f;

        PushHist(time, rawChest);
        PushTrail(subjectFeet, rawChest, time);
        UpdatePortal(tile, rawChest, dt);

        // 3. 1.35s kinematic straightness, signed curvature & spatial centroid.
        float arcFlat = 0f, sumX = 0f, sumZ = 0f, sumRecentY = 0f;
        int recentN = 0;
        Vector3 prevP = hist[histStart].Pos;
        for (int i = 0; i < histCount; i++)
        {
            var s = hist[(histStart + i) % MaxHist];
            sumX += s.Pos.x;
            sumZ += s.Pos.z;
            if (time - s.Time <= 0.24f) { sumRecentY += s.Pos.y; recentN++; }
            if (i > 0)
            {
                float dx = s.Pos.x - prevP.x, dz = s.Pos.z - prevP.z;
                arcFlat += Mathf.Sqrt(dx * dx + dz * dz);
                prevP = s.Pos;
            }
        }
        Vector3 oldest = hist[histStart].Pos;
        Vector3 newest = hist[(histStart + histCount - 1) % MaxHist].Pos;
        float chordFlat = Mathf.Sqrt((newest.x - oldest.x) * (newest.x - oldest.x) + (newest.z - oldest.z) * (newest.z - oldest.z));
        float straightness = Mathf.Clamp01(chordFlat / Mathf.Max(0.55f, arcFlat));
        float signedTurn = Mathf.Abs(ComputeSignedTurnDeg());

        float meanX = sumX / Mathf.Max(1, histCount);
        float meanZ = sumZ / Mathf.Max(1, histCount);
        float recentY = recentN > 0 ? sumRecentY / recentN : rawChest.y;
        Vector3 blendTarget = new Vector3(
            Mathf.Lerp(meanX, rawChest.x, 0.72f * straightness),
            recentY,
            Mathf.Lerp(meanZ, rawChest.z, 0.72f * straightness));
        Vector3 cDelta = blendTarget - centroid;
        if (Mathf.Sqrt(cDelta.x * cDelta.x + cDelta.z * cDelta.z) > 0.35f || Mathf.Abs(cDelta.y) > 0.20f)
            centroid = Vector3.Lerp(centroid, blendTarget, 1f - Mathf.Exp(-dt * (1.4f + 3.0f * straightness) * resp));

        float loopRadius = 0f;
        if (histCount > 4)
        {
            for (int i = 0; i < histCount; i++)
            {
                Vector3 hp = hist[(histStart + i) % MaxHist].Pos;
                float r = Mathf.Sqrt((hp.x - centroid.x) * (hp.x - centroid.x) + (hp.z - centroid.z) * (hp.z - centroid.z));
                if (r > loopRadius) loopRadius = r;
            }
        }

        if (signedTurn > 195f && straightness < 0.42f && subjFlatSpd > 2.5f) spiralHold = 1.4f;
        else spiralHold = Mathf.Max(0f, spiralHold - dt);
        bool inSpiral = spiralHold > 0f;

        // 4. Walked-surface ground band + V81 Railing/MiscLevelGeometry visibility & safety checks.
        float grade = Mathf.Abs(subjVel.y) / Mathf.Max(1f, subjFlatSpd);
        float wantStandoff = inSpiral
            ? Mathf.Clamp((3.65f + 0.30f * loopRadius) * zoom, 2.75f * zoom, 4.35f * zoom)
            : Mathf.Clamp((3.35f + 0.22f * loopRadius - 0.20f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.60f, grade))) * zoom, 2.75f * zoom, 4.35f * zoom);
        Vector3 away = pos - rawChest;
        away.y = 0f;
        away = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.back;
        if (Physics.SphereCast(rawChest, 0.20f, away, out var wallHit, wantStandoff + 0.45f, moveMask, QueryTriggerInteraction.Ignore))
            wantStandoff = Mathf.Clamp(Mathf.Min(wantStandoff, wallHit.distance - 0.28f), 2.05f, 4.35f * zoom);
        standoff = Mathf.MoveTowards(standoff, wantStandoff, 1.4f * dt);

        ComputeTrailSeat(subjectFeet, rawChest, Mathf.Min(standoff, 3.15f * zoom), out Vector3 seatFeet, out Vector3 trailSeat);
        if (trailSeat.y < seatFeet.y + 1.32f) trailSeat.y = seatFeet.y + 1.32f;

        if (inSpiral)
        {
            Vector3 radialOut = trailSeat - centroid;
            radialOut.y = 0f;
            radialOut = radialOut.sqrMagnitude > 0.01f ? radialOut.normalized : away;
            Vector3 probeOrigin = new Vector3(trailSeat.x, rawChest.y + 0.48f, trailSeat.z);
            float outClr = Physics.SphereCast(probeOrigin, 0.22f, radialOut, out var outHit, 2.0f, moveMask, QueryTriggerInteraction.Ignore)
                ? outHit.distance : 2.0f;
            trailSeat = probeOrigin + radialOut * Mathf.Clamp(outClr - 0.28f, 0f, 1.65f);
        }

        ComputeLocalFloorAndSlope(pos, subjectFeet, seatFeet, groundMask, out float localFloorY, out float slopeVy, out int camTrailIdx);
        float minSafeY = localFloorY + 0.88f;
        bool descending = subjVel.y < -0.45f || subjectFeet.y < pos.y - 1.35f;
        float targetHeightOff = Mathf.Clamp(0.50f + headroomOffset, 0.24f, 0.78f);

        float curDist = (pos - rawChest).magnitude;
        Vector3 toCamDir = curDist > 0.01f ? (pos - rawChest) / curDist : Vector3.back;
        float closingSpeed = Vector3.Dot(subjVel, toCamDir);
        bool floorSep = FloorSlabSeparates(pos, rawChest, groundMask);
        bool visObstructed = VisualObstructed(pos, rawChest, sightMask) || floorSep;
        blockedTime = visObstructed ? blockedTime + dt : 0f;

        bool vertGap = Mathf.Abs(pos.y - (rawChest.y + targetHeightOff)) > 1.15f;
        // Wake smoothly before camera drops beneath climbing feet on stairs (still allows flat-floor hops untouched).
        bool underFloor = pos.y < minSafeY - 0.10f || pos.y < subjectFeet.y + 0.75f;
        bool outsideEntrance = hasEntrance && Vector3.Dot(pos - entrancePos, entranceInward) < 0.35f;
        bool sprintFast = subjSpd > 2.2f;
        bool headOn = !floorSep && ((closingSpeed > (sprintFast ? 0.85f : 1.20f) && curDist < (sprintFast ? 3.95f : 3.20f))
            || curDist < (sprintFast ? 2.50f : 1.85f));
        bool stillHardLock = stillTime > 1.40f && (!visObstructed || stillTime > 2.15f);

        // 5. Hysteretic Holding Bubble: camera stays rock-still while subject paces/turns/loots inside comfort zone.
        if (stillHardLock)
        {
            holding = true;
            holdSubjPos = subjectFeet;
        }
        else if (holding)
        {
            float bx = subjectFeet.x - holdSubjPos.x, bz = subjectFeet.z - holdSubjPos.z;
            float bubbleFlat = Mathf.Sqrt(bx * bx + bz * bz);
            float bubbleY = Mathf.Abs(subjectFeet.y - holdSubjPos.y);
            bool obsWake = blockedTime > (sprintFast ? 0.06f : 0.18f);
            if (obsWake || underFloor || outsideEntrance || headOn || vertGap
                || bubbleFlat > 1.35f || bubbleY > 0.55f
                || curDist > 4.95f * zoom || curDist < 1.90f
                || (moveTime > 0.38f && bubbleFlat > 0.75f))
            {
                holding = false;
            }
        }
        else
        {
            bool comfortable = !visObstructed && !underFloor && !outsideEntrance && !vertGap && !headOn
                && curDist >= 2.10f && curDist <= 4.40f * zoom;
            if (comfortable && slowTime >= 0.25f)
            {
                holding = true;
                holdSubjPos = subjectFeet;
            }
        }

        // 6. Smoothly-filtered lookahead spatial planner ONLY when awake (no discrete candidate chatter).
        bool hasGuide = false;
        Vector3 guide = trailSeat;
        float maxAcc;
        if (holding)
        {
            planVel = Vector3.zero;
            smoothPlanVel = Vector3.zero;
            maxAcc = 6.5f * resp;
        }
        else
        {
            bool needGuide = floorSep || ((visObstructed || hasPortal || vertGap) && curDist >= 1.50f && (!inSpiral || vertGap));
            hasGuide = needGuide && FindProgressiveGuide(rawChest, camTrailIdx, moveMask, sightMask, out guide);

            replanTimer -= dt;
            if (replanTimer <= 0f)
            {
                replanTimer = 0.055f;
                float desiredY = (inSpiral || descending || vertGap || headOn)
                    ? (rawChest.y + targetHeightOff)
                    : Mathf.Max(minSafeY, trailSeat.y);
                desiredY = Mathf.Max(desiredY, minSafeY);
                float vyBase = Mathf.Clamp((inSpiral ? subjVel.y : slopeVy) + (desiredY - pos.y) * 4.4f, -10.0f, 10.0f);
                float maxSpd = Mathf.Clamp(Mathf.Max(6.8f, subjSpd + 3.0f), 6.8f, 13.0f);

                Vector3 toAnc = centroid - pos;
                toAnc.y = 0f;
                toAnc = toAnc.sqrMagnitude > 0.01f ? toAnc.normalized : Vector3.forward;

                int n = 0;
                cands[n++] = Vector3.zero;
                cands[n++] = new Vector3(0f, vyBase, 0f);
                cands[n++] = vel;
                cands[n++] = vel * 0.55f;
                cands[n++] = Vector3.ClampMagnitude(subjVel, maxSpd);

                if (headOn)
                {
                    float retreatSpd = Mathf.Clamp(Mathf.Max(5.0f, closingSpeed + 2.8f), 5.0f, maxSpd);
                    for (int a = 0; a < RetreatAngles.Length && n < MaxCands; a++)
                    {
                        Vector3 dXz = Quaternion.Euler(0f, RetreatAngles[a], 0f) * away;
                        cands[n++] = new Vector3(dXz.x * retreatSpd, vyBase, dXz.z * retreatSpd);
                    }
                }
                else
                {
                    Vector3 toTs = trailSeat - pos;
                    float tsD = toTs.magnitude;
                    if (tsD > 0.05f)
                    {
                        Vector3 dirTs = toTs / tsD;
                        cands[n++] = dirTs * Mathf.Min(maxSpd, Mathf.Max(2.8f, tsD * 2.0f));
                        cands[n++] = dirTs * Mathf.Min(maxSpd, Mathf.Max(5.2f, subjSpd + 1.5f));
                        float xzSpd = Mathf.Min(maxSpd, tsD * 2.4f);
                        cands[n++] = new Vector3(dirTs.x * xzSpd, vyBase, dirTs.z * xzSpd);
                    }
                }

                if (hasGuide && n + 2 <= MaxCands)
                {
                    Vector3 toG = guide - pos;
                    toG = toG.sqrMagnitude > 0.01f ? toG.normalized : toAnc;
                    cands[n++] = toG * 4.6f;
                    cands[n++] = toG * maxSpd;
                }

                float spdHi = (visObstructed || vertGap || inSpiral || subjSpd > 4.5f) ? maxSpd * 0.80f : 4.8f;
                for (int a = 0; a < SearchAngles.Length && n < MaxCands; a++)
                {
                    Vector3 dXz = Quaternion.Euler(0f, SearchAngles[a], 0f) * toAnc;
                    cands[n++] = new Vector3(dXz.x * 3.0f, vyBase * 0.6f, dXz.z * 3.0f);
                }
                for (int a = 0; a < SearchAngles.Length && n < MaxCands; a++)
                {
                    Vector3 dXz = Quaternion.Euler(0f, SearchAngles[a], 0f) * toAnc;
                    cands[n++] = new Vector3(dXz.x * spdHi, vyBase, dXz.z * spdHi);
                }

                float trailWGate = headOn ? 0f : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2.55f, 3.30f, curDist));
                Vector3 bestV = Vector3.zero;
                float bestC = float.PositiveInfinity;
                for (int i = 0; i < n; i++)
                {
                    float c = ScoreArc(cands[i], rawChest, centroid, standoff, loopRadius,
                        straightness, grade, inSpiral, headOn, visObstructed, vertGap,
                        hasGuide, guide, trailSeat, trailWGate,
                        minSafeY, targetHeightOff, hasEntrance, entrancePos, entranceInward,
                        fovDeg, aspect, moveMask, sightMask, groundMask, subjSpd);
                    if (c < bestC) { bestC = c; bestV = cands[i]; }
                }
                planVel = Vector3.ClampMagnitude(bestV, maxSpd);
            }

            // Low-pass filter planned velocity: silky Steadicam XZ glide + responsive vertical stair tracking.
            float alphaXz = 1f - Mathf.Exp(-dt * ((headOn || visObstructed || inSpiral) ? 12.0f : 6.5f));
            float alphaY = 1f - Mathf.Exp(-dt * ((underFloor || vertGap || descending || inSpiral) ? 14.0f : 8.0f));
            smoothPlanVel = new Vector3(
                Mathf.Lerp(smoothPlanVel.x, planVel.x, alphaXz),
                Mathf.Lerp(smoothPlanVel.y, planVel.y, alphaY),
                Mathf.Lerp(smoothPlanVel.z, planVel.z, alphaXz));

            float sprintF = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.8f, 5.2f, subjSpd));
            maxAcc = (inSpiral || headOn) ? 18.0f : ((visObstructed || vertGap || underFloor) ? 15.5f : (7.0f + 7.5f * sprintF));
            maxAcc *= resp;
        }

        vel = Vector3.MoveTowards(vel, smoothPlanVel, maxAcc * dt);
        if (holding && vel.magnitude < 0.05f) vel = Vector3.zero;

        Vector3 move = vel * dt;
        Vector3 nxt = pos + move;

        // 7. Descent-safe floor guard + bidirectional wall-slide + stair tread-lip glide.
        float floorGuard = Mathf.Min(localFloorY, Mathf.Max(subjectFeet.y, seatFeet.y)) + 0.72f;
        if (!descending && pos.y >= floorGuard - 0.15f && nxt.y < floorGuard)
        {
            nxt.y = floorGuard;
            if (vel.y < 0f) vel.y = 0f;
            move = nxt - pos;
        }

        if (move.sqrMagnitude > 1e-6f && BiDirMoveBlocked(pos, nxt, 0.18f, moveMask, out var slideHit))
        {
            Vector3 slid = Vector3.ProjectOnPlane(move, slideHit.normal);
            Vector3 alt = pos + slid;
            Vector3 altY = new Vector3(pos.x, nxt.y, pos.z);
            Vector3 altXz = new Vector3(nxt.x, pos.y, nxt.z);
            bool stuckOnTread = descending && slideHit.normal.y > 0.50f && pos.y - rawChest.y > 1.5f;
            float slidHoriz = Mathf.Sqrt(slid.x * slid.x + slid.z * slid.z);
            if ((!stuckOnTread || slidHoriz > 2.0f * dt) && slid.sqrMagnitude > 0.04f * move.sqrMagnitude
                && !Physics.CheckSphere(alt, 0.18f, moveMask, QueryTriggerInteraction.Ignore)
                && !BiDirMoveBlocked(pos, alt, 0.16f, moveMask, out _))
            {
                nxt = alt;
                vel = Vector3.ProjectOnPlane(vel, slideHit.normal);
            }
            else if (Mathf.Abs(move.y) > 0.002f && !Physics.CheckSphere(altY, 0.16f, moveMask, QueryTriggerInteraction.Ignore)
                && !BiDirMoveBlocked(pos, altY, 0.14f, moveMask, out _))
            {
                nxt = altY;
                vel = new Vector3(vel.x * 0.3f, vel.y, vel.z * 0.3f);
            }
            else if (stuckOnTread)
            {
                Vector3 toTarget = (hasGuide ? guide : trailSeat) - pos;
                toTarget.y = 0f;
                Vector3 horizDir = toTarget.sqrMagnitude > 0.04f ? toTarget.normalized : away;
                Vector3 glide = pos + horizDir * Mathf.Max(move.magnitude, 4.8f * dt);
                if (!Physics.CheckSphere(glide, 0.16f, moveMask, QueryTriggerInteraction.Ignore)
                    && !BiDirMoveBlocked(pos, glide, 0.14f, moveMask, out _))
                {
                    nxt = glide;
                    vel = new Vector3(horizDir.x * 4.8f, 0f, horizDir.z * 4.8f);
                }
                else
                {
                    Vector3 pushed = pos + slideHit.normal * 0.04f;
                    nxt = !Physics.CheckSphere(pushed, 0.18f, moveMask, QueryTriggerInteraction.Ignore) ? pushed : pos;
                    vel *= 0.35f;
                }
            }
            else if (!Physics.CheckSphere(altXz, 0.16f, moveMask, QueryTriggerInteraction.Ignore)
                && !BiDirMoveBlocked(pos, altXz, 0.14f, moveMask, out _))
            {
                nxt = altXz;
                vel = new Vector3(vel.x, vel.y * 0.3f, vel.z);
            }
            else
            {
                Vector3 pushed = pos + slideHit.normal * 0.04f;
                nxt = !Physics.CheckSphere(pushed, 0.18f, moveMask, QueryTriggerInteraction.Ignore) ? pushed : pos;
                vel *= 0.35f;
            }
        }
        else if (Physics.CheckSphere(nxt, 0.18f, moveMask, QueryTriggerInteraction.Ignore))
        {
            nxt = pos;
            vel *= 0.35f;
        }
        pos = nxt;

        // 8. Relaxed 3-zone gimbal: micro-bob filtered chest, zero velocity lead below walking pace, gentle 1.1-2.7s idle recenter.
        float leadW = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2.0f, 5.0f, subjSpd));
        Vector3 leadChest = smoothChest + new Vector3(
            subjVel.x * 0.07f * leadW,
            subjVel.y * 0.13f * leadW,
            subjVel.z * 0.07f * leadW);
        var (ny, np) = gimbal.Step(
            pos.x, pos.y, pos.z,
            smoothChest.x, smoothChest.y, smoothChest.z,
            leadChest.x, leadChest.y, leadChest.z,
            smoothChest.x, smoothChest.y, smoothChest.z,
            stillTime, fovDeg, aspect, dt, responseScale, subjSpd);

        outPos = pos;
        outRot = Quaternion.Euler(np, ny, 0f);
    }
}
