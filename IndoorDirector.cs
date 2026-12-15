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
        if (!stationary) targetLead += Vector3.Cross(center, Vector3.up).normalized * .28f;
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
            Mathf.Min(6.5f, dt * (stationary ? 120f : 165f)));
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
    private sealed class Tripod
    {
        private Vector3 origin, target, pivot;
        private float elapsed, duration;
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
                duration = Mathf.Max(.44f, (target-origin).magnitude / 9.55f);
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
        private float bearing;
        private Tile room;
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
                crossing = false;
                direction = Vector3.zero;
            }
            if (tile && room && room != tile)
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
            if (tile) room = tile;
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
            float speed = velocity.magnitude;
            Vector3 arm = desired - focus;
            float radius = new Vector2(arm.x, arm.z).magnitude;
            if (radius > .1f)
            {
                float requested = Mathf.Atan2(arm.x, arm.z) * Mathf.Rad2Deg;
                if (reset) bearing = requested;
                bearing = Mathf.Repeat(bearing + Shots.BoomTurn(Mathf.DeltaAngle(bearing, requested), speed, dt), 360);
                desired = focus + Quaternion.Euler(0, bearing, 0) * new Vector3(0, arm.y, radius);
            }
            float curvature = Mathf.Sqrt(2*bend) / Mathf.Max(.8f,speed*.38f);
            float allowed = Mathf.Sqrt(7f/Mathf.Max(.05f,curvature));
            Vector3 feed = Vector3.ClampMagnitude(velocity,allowed) * .13f;
            Vector3 goal = ClearApproach(focus, desired + feed, position, mask);
            if (reset) position = goal;
            Vector3 error = goal - position;
            float rate = Mathf.Lerp(16, 10, Mathf.Clamp01((speed-allowed)*.5f)) * Mathf.Sqrt(response);
            position += new Vector3(x.Travel(error.x,dt,rate,2400),
                y.Travel(MotionAxis.Outside(error.y,.045f),dt,Mathf.Min(rate,8f),650),
                z.Travel(error.z,dt,rate,2400));
            return position;
        }

        private static Vector3 ClearApproach(Vector3 focus, Vector3 goal, Vector3 current, int mask)
        {
            Vector3 offset = goal - focus;
            float length = offset.magnitude;
            if (length < .1f) return goal;
            Vector3 axis = offset / length;
            if (!Structure(focus, axis, length, .22f, mask, out var hit))
                return goal;

            // Prefer the current shoulder and a shorter clear arm over a wall crossing.
            Vector3 best = axis * Mathf.Max(.85f, hit.distance - .12f);
            float score = best.magnitude;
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
                    if (value <= score) continue;
                    score = value;
                    best = ray * reach;
                }
            }
            return focus + best;
        }
    }
}
