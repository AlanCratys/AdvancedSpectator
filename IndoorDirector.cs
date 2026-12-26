// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Diagnostics;
using DunGen;
using UnityEngine;
using UnityEngine.AI;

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
        bool found = radius > 0 ? Physics.SphereCast(start, radius, dir, out hit, length, mask, ignore)
            : Physics.Raycast(start, dir, out hit, length, mask, ignore);
        if (!found || !Slender(hit.collider)) return found;
        int count = radius > 0 ? Physics.SphereCastNonAlloc(start, radius, dir, contacts, length, mask, ignore)
            : Physics.RaycastNonAlloc(start, dir, contacts, length, mask, ignore);
        if (count == contacts.Length) return true;
        float nearest = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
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
        float len = ray.magnitude;
        if (len < 0.001f) return false;
        return Structure(from, ray / len, len, 0, mask, out _);
    }

    private readonly Dolly dolly = new Dolly();
    private readonly Tripod tripod = new Tripod();
    private readonly List<IndoorSpaceTracker.IndoorWorld.Portal> tmpPortals = new(16);
    private readonly List<IndoorSpaceTracker.IndoorWorld.Portal> tmpPortals2 = new(16);
    private readonly List<Vector3> tmpLookNav = new(32);
    private readonly Vector3[] futurePts = new Vector3[6];
    private bool active, stationary, hasClearFocus;
    private Vector3 lastClearFocus;
    private float heading, elevation, goalHeading, goalElevation, yawVel, pitchVel, retreat, retreatSpeed;

    internal bool IsActive => active && stationary;

    internal void Reset()
    {
        active = false;
        hasClearFocus = false;
        yawVel = pitchVel = 0f;
        tripod.Reset();
    }

    internal void SeedMonitor(Vector3 pos, Quaternion rot)
    {
        active = true;
        stationary = true;
        retreat = retreatSpeed = 0f;
        yawVel = pitchVel = 0f;
        Vector3 fwd = rot * Vector3.forward;
        float flat = new Vector2(fwd.x, fwd.z).magnitude;
        heading = goalHeading = flat > 1e-4f ? Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg : 0f;
        elevation = goalElevation = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(fwd.y, -1f, 1f)) * Mathf.Rad2Deg, -78f, 78f);
        tripod.Seed(pos);
    }

    internal void RecordClearFocus(Vector3 focus, bool clear)
    {
        if (clear)
        {
            lastClearFocus = focus;
            hasClearFocus = true;
        }
    }

    internal void SnapMonitor(Vector3 pos, Vector3 focus)
    {
        active = true;
        stationary = true;
        retreat = retreatSpeed = 0f;
        yawVel = pitchVel = 0f;
        Vector3 look = focus - pos;
        float flat = new Vector2(look.x, look.z).magnitude;
        heading = goalHeading = flat > 1e-4f ? Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg : heading;
        elevation = goalElevation = Mathf.Clamp(-Mathf.Atan2(look.y, Mathf.Max(0.02f, flat)) * Mathf.Rad2Deg, -78f, 78f);
        tripod.SnapCut(pos);
    }

    internal Vector3 PlaceMonitor(Vector3 destination, Vector3 focus,
        IndoorSpaceTracker.IndoorWorld world, int moveMask, float dt)
    {
        bool reset = !active || !stationary;
        if (reset)
        {
            active = false;
            stationary = true;
            retreat = retreatSpeed = 0f;
            yawVel = pitchVel = 0f;
        }
        Vector3 aimFwd = active ? (Quaternion.Euler(elevation, heading, 0f) * Vector3.forward) : Vector3.zero;
        return tripod.PlaceRoute(destination, focus, hasClearFocus, lastClearFocus, aimFwd, world, moveMask, dt, reset);
    }

    internal bool EstimateTransitionDirect(Vector3 from, Vector3 to, IndoorSpaceTracker.IndoorWorld world, int moveMask)
        => world.TravelClear(from, to, moveMask, 0.24f);

    // Lightweight 1-2 ray proactive horizon probe: predicts whether the current monitor station will
    // lose line-of-sight or go out of range within ~0.9s along the player's heading/portal corridor.
    internal void CheckStationHorizon(
        IndoorSpaceTracker.IndoorWorld world,
        Vector3 stationPos, Vector3 focus, Vector3 travelDir, float speed,
        float maxDist, int moveMask,
        out bool predictedBlocked, out bool predictedOutOfRange)
    {
        predictedBlocked = false;
        predictedOutOfRange = false;
        if (speed < 1.0f) return;
        world.Sync();

        Vector3 dir = new Vector3(travelDir.x, 0f, travelDir.z);
        if (dir.sqrMagnitude < 1e-4f) return;
        dir.Normalize();

        float lead = Mathf.Clamp(speed * 0.90f, 2.2f, 6.2f);
        Vector3 pred = focus + dir * lead;

        // If a forward wall blocks the straight probe within lead, bend along wall tangent to sense a turn.
        if (Physics.Raycast(focus, dir, out var wallHit, lead, moveMask, QueryTriggerInteraction.Ignore))
        {
            Vector3 corner = wallHit.point - dir * 0.45f;
            float rem = Mathf.Max(0.5f, lead - wallHit.distance);
            Vector3 wn = new Vector3(wallHit.normal.x, 0f, wallHit.normal.z);
            if (wn.sqrMagnitude > 0.01f)
            {
                wn.Normalize();
                Vector3 tLeft = new Vector3(-wn.z, 0f, wn.x);
                Vector3 tRight = -tLeft;
                float lReach = Physics.Raycast(corner, tLeft, out var lh, rem + 2.5f, moveMask, QueryTriggerInteraction.Ignore) ? lh.distance : rem + 2.5f;
                float rReach = Physics.Raycast(corner, tRight, out var rh, rem + 2.5f, moveMask, QueryTriggerInteraction.Ignore) ? rh.distance : rem + 2.5f;
                Vector3 bendDir = lReach >= rReach ? tLeft : tRight;
                float bendDist = Mathf.Min(rem, Mathf.Max(0.4f, Mathf.Max(lReach, rReach) - 0.35f));
                pred = corner + bendDir * bendDist;
            }
            else
            {
                pred = corner;
            }
        }

        float predDist = (pred - stationPos).magnitude;
        predictedOutOfRange = predDist > maxDist * 0.94f;
        predictedBlocked = !world.SightClear(stationPos, pred, moveMask);
    }

    // Predictive indoor fixed-monitor planner v2:
    // 1) Predicts curved corridor trajectory via 2-hop DunGen portal topology + NavMesh + wall-tangent corner probing.
    // 2) Maximizes continuous visibility horizon (truncates after wall occlusion) while checking ±11° framing aperture
    //    (anti-keyhole / anti-beam), sightMask clutter clarity, and minimum path lateral clearance (anti-zenith / anti-close).
    // 3) Populates junction-corner "two-corridor" CCTV vantages alongside room corners and downstream wall tucks.
    internal bool FindPredictiveStation(
        IndoorSpaceTracker.IndoorWorld world,
        Vector3 focus, Vector3 feet, Vector3 travelDir, float speed,
        int moveMask, int sightMask, float zoom,
        bool hasEntrance, Vector3 entrancePos, Vector3 entranceInward,
        Func<Vector3, float> visibilityScore,
        Func<Vector3, float> sightClarityScore,
        bool hasCurrentStation, Vector3 currentStation,
        out Vector3 bestStation, out float bestScoreOut, out float currentScoreOut)
    {
        bestStation = default;
        bestScoreOut = float.NegativeInfinity;
        currentScoreOut = float.NegativeInfinity;
        world.Sync();

        Vector3 dir = new Vector3(travelDir.x, 0f, travelDir.z);
        dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.forward;
        Vector3 side = Vector3.Cross(Vector3.up, dir).normalized;

        float maxDist = 17.5f * Mathf.Max(1f, zoom);
        float minDist = 2.05f;
        float idealDist = Mathf.Clamp(9.6f * zoom, 6.2f, maxDist * 0.78f);

        bool hasRoom = world.TryGetRoom(focus, moveMask, out Tile roomTile);
        bool hasPortal1 = false, hasPortal2 = false;
        IndoorSpaceTracker.IndoorWorld.Portal portal1 = default, portal2 = default;

        bool PickBestPortal(Tile tile, Vector3 fromPt, Vector3 headingDir, int excludeToId,
            List<IndoorSpaceTracker.IndoorWorld.Portal> buf, out IndoorSpaceTracker.IndoorWorld.Portal chosen)
        {
            chosen = default;
            if (!tile) return false;
            world.GetPortals(tile.GetInstanceID(), buf);
            float bestPs = float.NegativeInfinity;
            bool ok = false;
            for (int i = 0; i < buf.Count; i++)
            {
                var p = buf[i];
                if (p.ToId == excludeToId) continue;
                Vector3 toP = p.Center - fromPt;
                Vector3 flatTo = new Vector3(toP.x, 0f, toP.z);
                float pd = flatTo.magnitude;
                if (pd < 0.7f || pd > 17.0f || Mathf.Abs(toP.y) > 4.2f) continue;
                float align = Vector3.Dot(flatTo / pd, headingDir);
                if (align < 0.22f) continue;
                if (!world.SightClear(fromPt, p.Center, moveMask)) continue;
                float ps = align * 2.6f - pd * 0.065f;
                if (ps > bestPs)
                {
                    bestPs = ps;
                    chosen = p;
                    ok = true;
                }
            }
            return ok;
        }

        if (hasRoom && roomTile)
        {
            hasPortal1 = PickBestPortal(roomTile, focus, dir, -1, tmpPortals, out portal1);
            if (hasPortal1 && portal1.ToTile)
            {
                Vector3 p1Out = portal1.Exit - portal1.Entry;
                p1Out.y = 0f;
                Vector3 p1Dir = p1Out.sqrMagnitude > 0.01f ? p1Out.normalized : dir;
                hasPortal2 = PickBestPortal(portal1.ToTile, portal1.Center, p1Dir, roomTile.GetInstanceID(), tmpPortals2, out portal2);
            }
        }

        // Build curved look-ahead waypoints (up to 6 points, 2.5..16.5 m) using:
        // (a) NavMesh corridor path toward downstream portal when available (tracks stairs + bends),
        // (b) 2-hop DunGen portal polyline + wall-tangent corner probing as general fallback.
        float lookScale = speed >= 0.70f ? 1.0f : 0.45f;
        float[] lookSteps = { 2.6f * lookScale, 5.4f * lookScale, 8.4f * lookScale, 11.4f * lookScale, 14.4f * lookScale, 16.8f * lookScale };
        int futureCount = 0;
        bool hasTurnCorner = false;
        Vector3 turnCornerPt = default;
        Vector3 turnAfterDir = dir;

        Vector3 navGoal = default;
        bool tryNav = false;
        if (hasPortal2) { navGoal = portal2.Exit; tryNav = true; }
        else if (hasPortal1)
        {
            Vector3 p1Out = portal1.Exit - portal1.Entry;
            p1Out.y = 0f;
            Vector3 p1Dir = p1Out.sqrMagnitude > 0.01f ? p1Out.normalized : dir;
            navGoal = portal1.Center + p1Dir * 7.5f;
            tryNav = true;
        }

        if (tryNav && world.TryGetNavRoute(focus, navGoal, moveMask, tmpLookNav) && tmpLookNav.Count >= 2)
        {
            int stepIdx = 0;
            float walked = 0f;
            Vector3 prevN = tmpLookNav[0];
            for (int seg = 1; seg < tmpLookNav.Count && stepIdx < lookSteps.Length && futureCount < futurePts.Length; seg++)
            {
                Vector3 nextN = tmpLookNav[seg];
                float segLen = (nextN - prevN).magnitude;
                if (segLen < 0.05f) continue;
                Vector3 segDir = (nextN - prevN) / segLen;
                if (!hasTurnCorner && seg >= 2)
                {
                    Vector3 prevSeg = tmpLookNav[seg - 1] - tmpLookNav[seg - 2];
                    prevSeg.y = 0f;
                    Vector3 curSeg = new Vector3(segDir.x, 0f, segDir.z);
                    if (prevSeg.sqrMagnitude > 0.04f && curSeg.sqrMagnitude > 0.04f
                        && Vector3.Dot(prevSeg.normalized, curSeg.normalized) < 0.72f)
                    {
                        hasTurnCorner = true;
                        turnCornerPt = tmpLookNav[seg - 1];
                        turnAfterDir = curSeg.normalized;
                    }
                }
                while (stepIdx < lookSteps.Length && walked + segLen >= lookSteps[stepIdx])
                {
                    float need = lookSteps[stepIdx] - walked;
                    futurePts[futureCount++] = prevN + segDir * need;
                    stepIdx++;
                }
                walked += segLen;
                prevN = nextN;
            }
        }

        if (futureCount < 2)
        {
            futureCount = 0;
            Vector3 curPt = focus;
            Vector3 curDir = dir;
            float p1Dist = hasPortal1 ? Vector3.Distance(focus, portal1.Center) : float.PositiveInfinity;
            float p2Dist = hasPortal1 && hasPortal2 ? p1Dist + Vector3.Distance(portal1.Center, portal2.Center) : float.PositiveInfinity;
            bool usedP1 = false, usedP2 = false;
            float prevTargetStep = 0f;

            for (int k = 0; k < lookSteps.Length && futureCount < futurePts.Length; k++)
            {
                float targetStep = lookSteps[k];
                float segDist = targetStep - prevTargetStep;
                Vector3 pt;
                if (hasPortal2 && targetStep >= p2Dist)
                {
                    if (!usedP2)
                    {
                        usedP2 = true;
                        Vector3 o2 = portal2.Exit - portal2.Entry; o2.y = 0f;
                        curDir = o2.sqrMagnitude > 0.01f ? o2.normalized : curDir;
                        curPt = portal2.Center;
                        segDist = Mathf.Max(0.4f, targetStep - p2Dist);
                    }
                    pt = curPt + curDir * segDist;
                }
                else if (hasPortal1 && targetStep >= p1Dist)
                {
                    if (!usedP1)
                    {
                        usedP1 = true;
                        Vector3 o1 = portal1.Exit - portal1.Entry; o1.y = 0f;
                        curDir = o1.sqrMagnitude > 0.01f ? o1.normalized : curDir;
                        curPt = portal1.Center;
                        segDist = Mathf.Max(0.4f, targetStep - p1Dist);
                    }
                    pt = curPt + curDir * segDist;
                }
                else
                {
                    pt = curPt + curDir * segDist;
                }

                if (!world.SightClear(curPt, pt, moveMask))
                {
                    // Wall-tangent corner turn probe: follow L-shaped hallways instead of giving up.
                    if (Physics.Raycast(curPt, curDir, out var hit, segDist + 0.5f, moveMask, QueryTriggerInteraction.Ignore))
                    {
                        Vector3 corner = hit.point - curDir * 0.55f;
                        Vector3 wn = new Vector3(hit.normal.x, 0f, hit.normal.z);
                        if (wn.sqrMagnitude > 0.01f)
                        {
                            wn.Normalize();
                            Vector3 tLeft = new Vector3(-wn.z, 0f, wn.x);
                            Vector3 tRight = -tLeft;
                            float lClear = Physics.Raycast(corner, tLeft, out var lh, 8f, moveMask, QueryTriggerInteraction.Ignore) ? lh.distance : 8f;
                            float rClear = Physics.Raycast(corner, tRight, out var rh, 8f, moveMask, QueryTriggerInteraction.Ignore) ? rh.distance : 8f;
                            Vector3 bestTurn = lClear >= rClear ? tLeft : tRight;
                            float bestReach = Mathf.Max(lClear, rClear);
                            if (bestReach > 1.8f)
                            {
                                if (!hasTurnCorner)
                                {
                                    hasTurnCorner = true;
                                    turnCornerPt = corner;
                                    turnAfterDir = bestTurn;
                                }
                                float rem = Mathf.Min(Mathf.Max(0.8f, segDist - hit.distance + 0.6f), bestReach - 0.5f);
                                pt = corner + bestTurn * rem;
                                curDir = bestTurn;
                                if (!world.SightClear(corner, pt, moveMask)) break;
                            }
                            else break;
                        }
                        else break;
                    }
                    else break;
                }

                futurePts[futureCount++] = pt;
                curPt = pt;
                prevTargetStep = targetStep;
            }
        }

        float ComputeMinPathClearance(Vector3 cand)
        {
            float minD = new Vector2(cand.x - focus.x, cand.z - focus.z).magnitude;
            Vector3 a = focus;
            for (int k = 0; k < futureCount; k++)
            {
                Vector3 b = futurePts[k];
                float ax = a.x, az = a.z, bx = b.x, bz = b.z;
                float abx = bx - ax, abz = bz - az;
                float abSq = abx * abx + abz * abz;
                float t = abSq > 1e-4f ? Mathf.Clamp01(((cand.x - ax) * abx + (cand.z - az) * abz) / abSq) : 0f;
                float dx = cand.x - (ax + abx * t);
                float dz = cand.z - (az + abz * t);
                float d = Mathf.Sqrt(dx * dx + dz * dz);
                if (d < minD) minD = d;
                a = b;
            }
            return minD;
        }

        // ±11 deg 4-ray aperture cone check near the camera: catches narrow doorway keyholes and trusses.
        float ComputeApertureClarity(Vector3 cand, Vector3 targetPt, float dist)
        {
            Vector3 toT = targetPt - cand;
            if (dist < 0.8f || toT.sqrMagnitude < 0.1f) return 1f;
            Vector3 fwd = toT / dist;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            right = right.sqrMagnitude > 1e-4f ? right.normalized : Vector3.right;
            Vector3 up = Vector3.Cross(fwd, right).normalized;
            float probeLen = Mathf.Min(2.3f, dist * 0.48f);
            const float spread = 0.195f; // ~11 deg
            int clear = 0;
            if (!Physics.Raycast(cand, (fwd + right * spread).normalized, probeLen, sightMask, QueryTriggerInteraction.Ignore)) clear++;
            if (!Physics.Raycast(cand, (fwd - right * spread).normalized, probeLen, sightMask, QueryTriggerInteraction.Ignore)) clear++;
            if (!Physics.Raycast(cand, (fwd + up * spread).normalized, probeLen, sightMask, QueryTriggerInteraction.Ignore)) clear++;
            if (!Physics.Raycast(cand, (fwd - up * spread * 0.75f).normalized, probeLen, sightMask, QueryTriggerInteraction.Ignore)) clear++;
            return clear * 0.25f;
        }

        float ScoreStationPoint(Vector3 cand, bool isCorner, bool isNextRoom, bool isJunction)
        {
            float dist = (cand - focus).magnitude;
            if (dist < minDist || dist > maxDist) return float.NegativeInfinity;
            if (!world.SightClear(cand, focus, moveMask)) return float.NegativeInfinity;

            float visNow = visibilityScore(cand);
            if (visNow < 0.72f) return float.NegativeInfinity;

            float sightClarity = sightClarityScore != null ? sightClarityScore(cand) : visNow;
            float aperture = ComputeApertureClarity(cand, focus, dist);

            // Continuous visibility horizon: stops crediting distant waypoints once a real wall cuts off the path.
            float futureRunway = 0f;
            int consecutiveWallMiss = 0;
            for (int k = 0; k < futureCount; k++)
            {
                float w = k == 0 ? 1.0f : k == 1 ? 1.35f : k == 2 ? 1.55f : k == 3 ? 1.45f : 1.15f;
                float df = (cand - futurePts[k]).magnitude;
                bool structClear = df >= 1.25f && df <= maxDist + 2.0f && world.SightClear(cand, futurePts[k], moveMask);
                if (structClear)
                {
                    consecutiveWallMiss = 0;
                    bool fullSight = world.SightClear(cand, futurePts[k], sightMask);
                    futureRunway += fullSight ? w : w * 0.68f;
                }
                else
                {
                    consecutiveWallMiss++;
                    if (consecutiveWallMiss >= 2) break;
                }
            }

            Vector3 rel = cand - focus;
            float along = rel.x * dir.x + rel.z * dir.z;
            float lateral = Mathf.Abs(rel.x * side.x + rel.z * side.z);
            float heightDelta = cand.y - focus.y;
            float minPathClear = ComputeMinPathClearance(cand);
            bool wallRoom = world.PointClear(cand, moveMask, 0.44f);
            bool ceilRoom = !Physics.Raycast(cand, Vector3.up, 0.48f, sightMask, QueryTriggerInteraction.Ignore);

            return Shots.ScorePredictiveStation(
                dist, minDist, maxDist, idealDist,
                along, lateral, heightDelta,
                speed, visNow, futureRunway,
                wallRoom, ceilRoom, isCorner, isNextRoom,
                outdoorAerial: false,
                sightClarity: sightClarity,
                apertureClear: aperture,
                minPathClearance: minPathClear,
                isJunctionCorner: isJunction);
        }

        if (hasCurrentStation)
        {
            float curSc = ScoreStationPoint(currentStation, isCorner: false, isNextRoom: false, isJunction: false);
            if (!float.IsNegativeInfinity(curSc)) currentScoreOut = curSc;
        }

        float bestScore = float.NegativeInfinity;
        bool found = false;
        Vector3 bestPos = default;

        void Evaluate(Vector3 raw, bool isCorner, bool isNextRoom, bool inKnownTile, bool isJunction = false)
        {
            // Clamp under local ceiling so mounted cameras never sit inside pipes or ceiling beams.
            Vector3 probeBase = new Vector3(raw.x, Mathf.Min(raw.y, focus.y + 0.35f), raw.z);
            float ceilingY = raw.y;
            if (Physics.Raycast(probeBase, Vector3.up, out var ceil, 4.5f, moveMask, QueryTriggerInteraction.Ignore))
                ceilingY = Mathf.Min(raw.y, ceil.point.y - 0.38f);
            Vector3 cand = new Vector3(raw.x, Mathf.Max(focus.y + 0.30f, ceilingY), raw.z);

            // Never mount a fixed surveillance camera right inside a narrow doorway jamb.
            if (world.InsideOpening(cand)) return;

            if (!world.PointClear(cand, moveMask, 0.24f))
            {
                Vector3 toFocus = focus - cand;
                float len = toFocus.magnitude;
                if (len < 0.8f) return;
                cand += (toFocus / len) * 0.38f;
                if (world.InsideOpening(cand) || !world.PointClear(cand, moveMask, 0.24f)) return;
            }

            // Keep entrance stations on the interior side so doorway spawn shots never clip behind the door.
            if (hasEntrance && (feet - entrancePos).sqrMagnitude < 20.25f)
            {
                Vector3 fromEnt = cand - entrancePos;
                fromEnt.y = 0f;
                if (fromEnt.sqrMagnitude > 0.04f && Vector3.Dot(fromEnt.normalized, entranceInward) < 0.15f)
                    return;
            }

            if (!inKnownTile && !Physics.Raycast(cand, Vector3.down, 18f, moveMask, QueryTriggerInteraction.Ignore))
                return;

            float score = ScoreStationPoint(cand, isCorner, isNextRoom, isJunction);
            if (score > bestScore)
            {
                bestScore = score;
                bestPos = cand;
                found = true;
            }
        }

        void SampleTileCorners(Tile tile, bool isNextRoom)
        {
            if (!tile || !tile.HasValidBounds) return;
            Bounds b = tile.Placement.LocalBounds;
            float insetX = Mathf.Min(0.75f, b.size.x * 0.22f);
            float insetZ = Mathf.Min(0.75f, b.size.z * 0.22f);
            float x0 = b.min.x + insetX, x1 = b.max.x - insetX;
            float z0 = b.min.z + insetZ, z1 = b.max.z - insetZ;
            Vector3 localFocus = tile.transform.InverseTransformPoint(focus);
            float cx = Mathf.Clamp(localFocus.x, x0, x1);
            float cz = Mathf.Clamp(localFocus.z, z0, z1);

            for (int tier = 0; tier < 2; tier++)
            {
                float lift = tier == 0 ? 1.95f : 1.15f;
                float y = Mathf.Clamp(localFocus.y + lift, b.min.y + 0.45f, Mathf.Max(b.min.y + 0.45f, b.max.y - 0.45f));
                Evaluate(tile.transform.TransformPoint(new Vector3(x0, y, z0)), true, isNextRoom, true);
                Evaluate(tile.transform.TransformPoint(new Vector3(x1, y, z0)), true, isNextRoom, true);
                Evaluate(tile.transform.TransformPoint(new Vector3(x1, y, z1)), true, isNextRoom, true);
                Evaluate(tile.transform.TransformPoint(new Vector3(x0, y, z1)), true, isNextRoom, true);
                if (tier == 0)
                {
                    Evaluate(tile.transform.TransformPoint(new Vector3(cx, y, z0)), false, isNextRoom, true);
                    Evaluate(tile.transform.TransformPoint(new Vector3(x1, y, cz)), false, isNextRoom, true);
                    Evaluate(tile.transform.TransformPoint(new Vector3(cx, y, z1)), false, isNextRoom, true);
                    Evaluate(tile.transform.TransformPoint(new Vector3(x0, y, cz)), false, isNextRoom, true);
                }
            }
        }

        // Pool 1: Current room corners & wall midpoints.
        if (hasRoom && roomTile) SampleTileCorners(roomTile, isNextRoom: false);

        // Pool 1.5: Junction-corner CCTV vantages at forward portal & detected corridor bend
        // (one elevated corner sees BOTH the approach hallway and the post-turn hallway).
        if (hasTurnCorner)
        {
            Vector3 cornerSide = Vector3.Cross(Vector3.up, turnAfterDir).normalized;
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 diag = (-turnAfterDir * 0.55f + cornerSide * s * 0.84f).normalized;
                float reach = 2.8f;
                if (Physics.SphereCast(turnCornerPt, 0.24f, diag, out var ch, reach, moveMask, QueryTriggerInteraction.Ignore))
                    reach = Mathf.Max(0.75f, ch.distance - 0.24f);
                Evaluate(turnCornerPt + diag * reach + Vector3.up * 1.95f, true, false, true, isJunction: true);
            }
        }
        if (hasPortal1)
        {
            Vector3 pOut = portal1.Exit - portal1.Entry; pOut.y = 0f;
            Vector3 pDir = pOut.sqrMagnitude > 0.01f ? pOut.normalized : dir;
            Vector3 pSide = Vector3.Cross(Vector3.up, pDir).normalized;
            for (int s = -1; s <= 1; s += 2)
            {
                // Just outside and just inside the portal, offset laterally out of the jamb opening.
                Evaluate(portal1.Center + pDir * 1.45f + pSide * (s * 1.55f) + Vector3.up * 1.85f, true, true, true, isJunction: true);
                Evaluate(portal1.Center - pDir * 1.45f + pSide * (s * 1.55f) + Vector3.up * 1.85f, true, false, true, isJunction: true);
            }
        }

        // Pool 2: Predictive curved-corridor wall tucks along futurePts + downstream room corners.
        float p1GateDist = hasPortal1 ? Vector3.Distance(focus, portal1.Center) : float.PositiveInfinity;
        for (int k = futureCount - 1; k >= 0; k--)
        {
            Vector3 anchor = futurePts[k];
            Vector3 aDir = k > 0 ? new Vector3(anchor.x - futurePts[k - 1].x, 0f, anchor.z - futurePts[k - 1].z) : dir;
            aDir = aDir.sqrMagnitude > 0.01f ? aDir.normalized : dir;
            Vector3 aSide = Vector3.Cross(Vector3.up, aDir).normalized;
            bool nextRoomAnchor = hasPortal1 && Vector3.Distance(focus, anchor) > p1GateDist;
            bool anchorInTile = (hasRoom && roomTile && IndoorSpaceTracker.IndoorWorld.ContainsTile(roomTile, anchor))
                || (hasPortal1 && portal1.ToTile && IndoorSpaceTracker.IndoorWorld.ContainsTile(portal1.ToTile, anchor))
                || (hasPortal2 && portal2.ToTile && IndoorSpaceTracker.IndoorWorld.ContainsTile(portal2.ToTile, anchor));

            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 ray = aSide * s;
                float lateralReach = 4.2f;
                if (Physics.SphereCast(anchor, 0.24f, ray, out var sideHit, lateralReach, moveMask, QueryTriggerInteraction.Ignore))
                    lateralReach = Mathf.Max(0.45f, sideHit.distance - 0.24f);
                Vector3 nearSide = anchor + ray * Mathf.Min(lateralReach, 1.65f);
                Evaluate(nearSide + Vector3.up * 1.85f, true, nextRoomAnchor, anchorInTile);
                if (lateralReach > 2.15f)
                {
                    Vector3 wallTuck = anchor + ray * Mathf.Min(lateralReach, 3.75f);
                    Evaluate(wallTuck + Vector3.up * 1.90f, true, nextRoomAnchor, anchorInTile);
                    Evaluate(wallTuck + Vector3.up * 1.15f, false, nextRoomAnchor, anchorInTile);
                }
            }
        }
        if (hasPortal1 && portal1.ToTile) SampleTileCorners(portal1.ToTile, isNextRoom: true);
        if (hasPortal2 && portal2.ToTile) SampleTileCorners(portal2.ToTile, isNextRoom: true);

        // Pool 3: Local radial fallback only if Pools 1 & 2 failed (e.g. tight caves / irregular shafts).
        if (!found)
        {
            float r = Mathf.Clamp(4.6f * zoom, 3.0f, 6.8f);
            for (int tier = 0; tier < 2; tier++)
            {
                float h = tier == 0 ? 1.55f : 0.85f;
                for (int i = 0; i < 8; i++)
                {
                    float ang = i * 45f + (tier == 0 ? 22.5f : 0f);
                    Vector3 rayDir = Quaternion.Euler(0f, ang, 0f) * dir;
                    float reach = r;
                    if (Physics.SphereCast(focus, 0.24f, rayDir, out var hit, r, moveMask, QueryTriggerInteraction.Ignore))
                        reach = Mathf.Max(0.5f, hit.distance - 0.24f);
                    Evaluate(focus + rayDir * reach + Vector3.up * h, false, false, false);
                }
            }
        }

        bestStation = bestPos;
        bestScoreOut = bestScore;
        return found;
    }

    internal Vector3 Place(bool monitor, Vector3 destination, Vector3 focus, Vector3 velocity,
        Tile tile, int mask, float dt, float response)
    {
        if (!active || stationary != monitor)
        {
            active = false;
            stationary = monitor;
            retreat = retreatSpeed = 0;
            yawVel = pitchVel = 0f;
        }
        return monitor ? tripod.Place(destination, focus, dt, !active) :
            dolly.Place(destination, focus, velocity, tile, mask, dt, response, !active);
    }

    internal Quaternion Compose(Vector3 position, Vector3 focus, Vector3 velocity,
        float fov, float aspect, float dt, float response)
    {
        Vector3 center = focus - position;
        float flat = new Vector2(center.x, center.z).magnitude;
        float y = flat < .02f ? heading : Mathf.Atan2(center.x, center.z) * Mathf.Rad2Deg;
        float p = Mathf.Clamp(-Mathf.Atan2(center.y, flat) * Mathf.Rad2Deg, -78f, 78f);
        if (!active)
        {
            heading = goalHeading = y;
            elevation = goalElevation = p;
            yawVel = pitchVel = 0f;
            active = true;
        }

        // Fixed monitor uses zero-lookahead, strictly monotonic no-overshoot critically damped pan/tilt
        // instead of 3rd-order ringing MotionAxis.Travel so stop/pass-by framing stays buttery and never bounces.
        float resp = Mathf.Sqrt(Mathf.Max(0.25f, response));
        float vertical = Mathf.Tan(fov * Mathf.Deg2Rad * .5f);
        float horizontal = vertical * aspect;
        float deadH = Mathf.Atan(horizontal * (stationary ? .022f : .026f)) * Mathf.Rad2Deg;
        float deadV = Mathf.Atan(vertical * (stationary ? .034f : .042f)) * Mathf.Rad2Deg;

        float horizontalWeight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.28f, 1.25f, flat));
        float dGoalY = MotionAxis.Outside(Mathf.DeltaAngle(goalHeading, y), deadH) * horizontalWeight;
        float dGoalP = MotionAxis.Outside(p - goalElevation, deadV);
        goalHeading = Mathf.Repeat(goalHeading + dGoalY, 360f);
        goalElevation = Mathf.Clamp(goalElevation + dGoalP, -78f, 78f);

        float lastHeading = heading, lastElevation = elevation;
        float tauY = (stationary ? .115f : .14f) / resp;
        float tauP = (stationary ? .155f : .19f) / resp;
        float nextH = SoftZoneGimbal.DampAngleNoOvershoot(heading, goalHeading, ref yawVel, tauY, 210f * resp, dt);
        float nextP = SoftZoneGimbal.DampLinearNoOvershoot(elevation, goalElevation, ref pitchVel, tauP, 175f * resp, dt);

        // Unified per-frame turn cap guarantees peak <= 6.2 deg/frame at 30 Hz with zero overshoot.
        float stepCap = stationary
            ? Mathf.Min(6.2f, dt * 185f * resp)
            : Mathf.Min(6.8f, dt * 210f * resp);
        Vector2 step = Vector2.ClampMagnitude(
            new Vector2(Mathf.DeltaAngle(lastHeading, nextH), nextP - lastElevation),
            stepCap);
        heading = Mathf.Repeat(lastHeading + step.x, 360f);
        elevation = Mathf.Clamp(lastElevation + step.y, -78f, 78f);
        if (step.magnitude >= stepCap - 1e-4f && dt > 1e-4f)
        {
            yawVel = step.x / dt;
            pitchVel = step.y / dt;
        }
        return Quaternion.Euler(elevation, heading, 0f);
    }

    // Bounded collision-checked framing retreat: never push a fixed monitor camera
    // backward through dungeon walls into the exterior void.
    internal Vector3 Frame(Vector3 position, Quaternion rotation, Vector3 focus,
        Vector3 velocity, float fov, float aspect, float dt, int worldMask)
    {
        Quaternion inverse = Quaternion.Inverse(rotation);
        Vector3 local = inverse * (focus - position);
        float vertical = Mathf.Tan(fov * Mathf.Deg2Rad * .5f);
        float Margin(Vector3 v) => Mathf.Max(Mathf.Abs(v.x) / (vertical * aspect),
            (Mathf.Abs(v.y) + .28f) / vertical) / .78f - v.z;
        float required = Margin(local);
        float future = Margin(local + inverse * Vector3.ClampMagnitude(velocity * .17f, 1.15f));
        float rawTarget = Mathf.Clamp(Mathf.Max(required, future), 0f, 2.8f);
        // Keep the monitor tripod rock-still unless the subject genuinely crowds the lens.
        if (rawTarget < 0.18f && retreat < 0.04f)
        {
            retreat = 0f;
            retreatSpeed = 0f;
            return position;
        }
        float target = rawTarget < 0.12f ? 0f : rawTarget;
        if (Mathf.Abs(target - retreat) < 0.06f && Mathf.Abs(retreatSpeed) < 0.05f)
        {
            retreatSpeed = 0f;
        }
        else
        {
            retreat = Mathf.SmoothDamp(retreat, target, ref retreatSpeed,
                target > retreat ? .12f : .40f, 8f, dt);
        }
        retreat = Mathf.Clamp(Mathf.Max(retreat, required * .90f), 0f, 2.8f);
        if (retreat <= 0.02f) { retreat = 0f; retreatSpeed = 0f; return position; }

        Vector3 back = -(rotation * Vector3.forward);
        float allowed = retreat;
        if (Structure(position, back, retreat, 0.24f, worldMask, out var wallHit))
            allowed = Mathf.Max(0f, wallHit.distance - 0.16f);
        Vector3 candidate = position + back * allowed;
        if (allowed > 0.01f && Physics.CheckSphere(candidate, 0.22f, worldMask, QueryTriggerInteraction.Ignore))
        {
            allowed = Mathf.Max(0f, allowed - 0.18f);
            candidate = position + back * allowed;
            if (Physics.CheckSphere(candidate, 0.22f, worldMask, QueryTriggerInteraction.Ignore))
                return position;
        }
        retreat = allowed;
        return candidate;
    }

    internal bool MovingStation => active && stationary && tripod.Moving;

    private sealed class Tripod
    {
        private readonly List<Vector3> route = new(16);
        private readonly List<Vector3> tmpNav = new(32);
        private readonly List<float> cumArc = new(16);
        private Vector3 origin, target, pivot, currentPos;
        private float elapsed, duration, arcProgress, glideSpeed, totalLen;
        private bool moving, seeded;

        internal bool Moving => moving || elapsed < duration;

        internal void Reset()
        {
            moving = seeded = false;
            elapsed = duration = arcProgress = glideSpeed = totalLen = 0f;
            route.Clear();
            cumArc.Clear();
        }

        internal void Seed(Vector3 pos)
        {
            currentPos = target = origin = pos;
            moving = false;
            seeded = true;
            elapsed = duration = arcProgress = glideSpeed = totalLen = 0f;
            route.Clear();
            cumArc.Clear();
        }

        internal void SnapCut(Vector3 pos)
        {
            Vector3 from = currentPos;
            origin = from;
            currentPos = target = pos;
            moving = false;
            seeded = true;
            elapsed = duration = glideSpeed = 0f;
            route.Clear();
            cumArc.Clear();
            float len = (pos - from).magnitude;
            route.Add(from);
            route.Add(pos);
            cumArc.Add(0f);
            cumArc.Add(len);
            totalLen = arcProgress = len;
        }

        internal Vector3 PlaceRoute(
            Vector3 requested, Vector3 focus, bool hasClearFocus, Vector3 lastClearFocus,
            Vector3 currentAimFwd, IndoorSpaceTracker.IndoorWorld world, int moveMask, float dt, bool reset)
        {
            if (reset && !seeded)
            {
                Seed(requested);
                return target;
            }
            seeded = false;

            if (!moving)
            {
                if ((requested - target).sqrMagnitude < 0.04f)
                    return target;

                BuildCorridorRoute(currentPos, requested, focus, hasClearFocus, lastClearFocus, world, moveMask);
                target = requested;
                arcProgress = 0f;
                glideSpeed = 0f;
                moving = totalLen > 0.04f;
                if (!moving) { currentPos = target; return target; }
            }

            float rem = Mathf.Max(0f, totalLen - arcProgress);
            Vector3 toSubj = focus - currentPos;
            float distToFocus = toSubj.magnitude;
            Vector3 moveDir = SegmentDirection(arcProgress);
            float sinTheta = distToFocus > 0.05f && moveDir.sqrMagnitude > 0.01f
                ? Vector3.Cross(moveDir, toSubj / distToFocus).magnitude
                : 1f;
            float aimLagDeg = currentAimFwd.sqrMagnitude > 0.5f && distToFocus > 0.1f
                ? Vector3.Angle(currentAimFwd, toSubj / distToFocus)
                : 0f;
            float wantSpeed = Shots.PredictiveGlideSpeed(rem, distToFocus, totalLen, sinTheta, aimLagDeg);
            glideSpeed = Mathf.MoveTowards(glideSpeed, wantSpeed, 58f * dt);
            arcProgress = Mathf.Min(totalLen, arcProgress + glideSpeed * dt);
            currentPos = SampleRoute(arcProgress);

            if (arcProgress >= totalLen - 0.025f)
            {
                currentPos = target;
                moving = false;
                glideSpeed = 0f;
                return currentPos;
            }
            return AvoidSubjectBody(currentPos, focus, moveDir, world, moveMask);
        }

        private Vector3 SegmentDirection(float s)
        {
            if (route.Count < 2) return Vector3.zero;
            int seg = 1;
            while (seg < cumArc.Count - 1 && cumArc[seg] < s) seg++;
            Vector3 d = route[seg] - route[seg - 1];
            return d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.zero;
        }

        private void BuildCorridorRoute(
            Vector3 from, Vector3 to, Vector3 focus, bool hasClearFocus, Vector3 lastClearFocus,
            IndoorSpaceTracker.IndoorWorld world, int moveMask)
        {
            route.Clear();
            route.Add(from);

            if (world.TravelClear(from, to, moveMask, 0.24f))
            {
                // If direct path passes very close to the player's body, gently arch above/beside them
                // when clear so angular turn stays low and smooth.
                Vector3 ab = to - from;
                float abSq = ab.sqrMagnitude;
                float t = abSq > 1e-4f ? Mathf.Clamp01(Vector3.Dot(focus - from, ab) / abSq) : 0f;
                Vector3 closest = from + ab * t;
                if (t > 0.12f && t < 0.88f && (closest - focus).sqrMagnitude < 2.25f)
                {
                    Vector3 flatAb = new Vector3(ab.x, 0f, ab.z);
                    Vector3 side = flatAb.sqrMagnitude > 0.01f
                        ? Vector3.Cross(Vector3.up, flatAb.normalized)
                        : Vector3.right;
                    Vector3 liftMid = LiftUnderCeiling(closest + Vector3.up * 1.55f, focus.y, moveMask);
                    Vector3[] tries =
                    {
                        liftMid,
                        LiftUnderCeiling(closest + side * 1.85f + Vector3.up * 0.95f, focus.y, moveMask),
                        LiftUnderCeiling(closest - side * 1.85f + Vector3.up * 0.95f, focus.y, moveMask)
                    };
                    for (int i = 0; i < tries.Length; i++)
                    {
                        if (world.TravelClear(from, tries[i], moveMask, 0.24f)
                            && world.TravelClear(tries[i], to, moveMask, 0.24f))
                        {
                            route.Add(tries[i]);
                            break;
                        }
                    }
                }
                route.Add(to);
            }
            else
            {
                bool routed = false;
                if (world.TryGetNavRoute(from, to, moveMask, tmpNav) && tmpNav.Count >= 2)
                {
                    // Lift interior NavMesh corners near corridor ceiling (~2.65 m above floor, clamped
                    // under actual ceiling) so an overtaking monitor glides cleanly overhead instead of
                    // flying through the running player's backpack or head.
                    for (int i = 1; i < tmpNav.Count - 1; i++)
                        tmpNav[i] = LiftUnderCeiling(tmpNav[i] + Vector3.up * 1.40f, focus.y, moveMask);

                    int anchor = 0;
                    bool ok = true;
                    while (anchor < tmpNav.Count - 1)
                    {
                        int chosen = -1;
                        for (int cand = tmpNav.Count - 1; cand > anchor; cand--)
                        {
                            if (world.TravelClear(tmpNav[anchor], tmpNav[cand], moveMask, 0.24f))
                            {
                                chosen = cand;
                                break;
                            }
                        }
                        if (chosen < 0) { ok = false; break; }
                        if ((route[route.Count - 1] - tmpNav[chosen]).sqrMagnitude > 0.04f)
                            route.Add(tmpNav[chosen]);
                        anchor = chosen;
                    }
                    if (ok && route.Count >= 2)
                    {
                        route[route.Count - 1] = to;
                        routed = true;
                    }
                    else
                    {
                        route.Clear();
                        route.Add(from);
                    }
                }

                if (!routed && hasClearFocus)
                {
                    Vector3 cornerLift = LiftUnderCeiling(lastClearFocus + Vector3.up * 1.40f, focus.y, moveMask);
                    if (world.TravelClear(from, cornerLift, moveMask, 0.24f)
                        && world.TravelClear(cornerLift, to, moveMask, 0.24f))
                    {
                        route.Add(cornerLift);
                        route.Add(to);
                        routed = true;
                    }
                }

                if (!routed) route.Add(to);
            }

            cumArc.Clear();
            cumArc.Add(0f);
            totalLen = 0f;
            for (int i = 1; i < route.Count; i++)
            {
                totalLen += (route[i] - route[i - 1]).magnitude;
                cumArc.Add(totalLen);
            }
        }

        private static Vector3 AvoidSubjectBody(Vector3 pos, Vector3 focus, Vector3 moveDir,
            IndoorSpaceTracker.IndoorWorld world, int moveMask)
        {
            Vector3 delta = pos - focus;
            float distSq = delta.sqrMagnitude;
            if (distSq >= 3.4225f) return pos; // >= 1.85 m clear
            float need = 1.85f - Mathf.Sqrt(Mathf.Max(1e-4f, distSq));
            Vector3 flatMove = new Vector3(moveDir.x, 0f, moveDir.z);
            Vector3 side = flatMove.sqrMagnitude > 0.01f
                ? Vector3.Cross(Vector3.up, flatMove.normalized)
                : Vector3.right;
            Vector3 flatDelta = new Vector3(delta.x, 0f, delta.z);
            float prefSign = Vector3.Dot(flatDelta, side) >= 0f ? 1f : -1f;

            // Prefer diagonal side-and-up shoulder clearance so overtaking never crosses directly over zenith.
            for (int s = 0; s < 2; s++)
            {
                Vector3 lateral = side * (s == 0 ? prefSign : -prefSign);
                Vector3 diag = (lateral * 0.72f + Vector3.up * 0.69f).normalized;
                Vector3 lifted = LiftUnderCeiling(pos + diag * (need + 0.40f), focus.y, moveMask);
                if (world.PointClear(lifted, moveMask, 0.24f) && world.SightClear(lifted, focus, moveMask))
                    return lifted;
            }
            Vector3 upOnly = LiftUnderCeiling(new Vector3(pos.x, focus.y + 1.85f, pos.z), focus.y, moveMask);
            return world.PointClear(upOnly, moveMask, 0.24f) ? upOnly : pos;
        }

        private static Vector3 LiftUnderCeiling(Vector3 candidate, float baseY, int moveMask)
        {
            float rayY = Mathf.Min(candidate.y - 0.45f, baseY + 0.15f);
            Vector3 origin = new Vector3(candidate.x, rayY, candidate.z);
            float probeLen = Mathf.Max(2.2f, candidate.y - rayY + 0.8f);
            if (Physics.Raycast(origin, Vector3.up, out var hit, probeLen, moveMask, QueryTriggerInteraction.Ignore))
                candidate.y = Mathf.Min(candidate.y, hit.point.y - 0.38f);
            return candidate;
        }

        private Vector3 SampleRoute(float s)
        {
            if (route.Count == 0) return target;
            if (route.Count == 1 || s <= 0f) return route[0];
            if (s >= totalLen) return route[route.Count - 1];

            int seg = 1;
            while (seg < cumArc.Count - 1 && cumArc[seg] < s) seg++;
            float a0 = cumArc[seg - 1];
            float a1 = cumArc[seg];
            float frac = a1 > a0 + 1e-4f ? (s - a0) / (a1 - a0) : 1f;
            return Vector3.Lerp(route[seg - 1], route[seg], frac);
        }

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
                duration = Shots.StationSeconds((target - origin).magnitude);
            }
            elapsed += dt;
            if (elapsed >= duration) return target;
            float t = Shots.StationTravel(elapsed / duration);
            Vector3 a = origin - pivot, b = target - pivot;
            Vector3 side = Vector3.Cross(Vector3.up, b - a).normalized;
            Vector3 mid = (a + b) * .5f;
            if (Vector3.Dot(side, mid) < 0) side = -side;
            float arc = Mathf.Max(0, 1.6f - mid.magnitude);
            return Vector3.Lerp(origin, target, t) + side * (4 * t * (1 - t) * arc);
        }
    }

    private sealed class Dolly
    {
        private MotionAxis x, y, z;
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
                ? 1 - Mathf.Clamp01(Vector3.Dot(direction.normalized, delta.normalized)) : 0;
            direction = Vector3.Lerp(direction, velocity, 1 - Mathf.Exp(-dt * 4));
            if (crossing)
            {
                Vector3 axis = focus - portal;
                if (axis.sqrMagnitude > 25 || Vector3.Dot(position - portal, axis) >= 0) crossing = false;
                else desired = Vector3.Lerp(desired, portal, Mathf.Clamp01(1 - (desired - portal).magnitude / 3.6f));
            }
            filteredSpeed = Shots.RouteSpeed(filteredSpeed, velocity.magnitude, dt);
            float speed = filteredSpeed;
            Vector3 arm = desired - focus;
            float radius = new Vector2(arm.x, arm.z).magnitude;
            if (radius > .1f)
            {
                float requested = Mathf.Atan2(arm.x, arm.z) * Mathf.Rad2Deg;
                if (reset) { bearing = requested; shoulder = 0; }
                float turnScale = crossing ? 1f : Mathf.Lerp(.72f, .43f, bend);
                bearing = Mathf.Repeat(bearing + Shots.BoomTurn(Mathf.DeltaAngle(bearing, requested), speed, dt) * turnScale, 360);
                desired = focus + Quaternion.Euler(0, bearing, 0) * new Vector3(0, arm.y, radius);
            }
            float curvature = Mathf.Sqrt(2 * bend) / Mathf.Max(.8f, speed * .38f);
            float allowed = Mathf.Sqrt(7f / Mathf.Max(.05f, curvature));
            Vector3 feed = Vector3.ClampMagnitude(velocity, allowed) * Mathf.Lerp(.12f, .025f, bend);
            Vector3 goal = ClearApproach(focus, desired + feed, position, mask, dt);
            if (reset) position = goal;
            Vector3 error = goal - position;
            float rate = Mathf.Lerp(16, 10, Mathf.Clamp01((speed - allowed) * .5f)) * Mathf.Sqrt(response);
            position += new Vector3(x.Travel(error.x, dt, rate, 2400),
                y.Travel(MotionAxis.Outside(error.y, .045f), dt, Mathf.Min(rate, 8f), 650),
                z.Travel(error.z, dt, rate, 2400));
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

// Standard Footprint-Trail Pure-Pursuit Indoor Tracker (inspired by Enhanced-Spectator's MonitorCameraAgent):
// - Follows the watched player's actual walked path through doorways, stairs, catwalks and caves using one
//   continuous jerk-limited speed law (no artificial holding-bubble freeze behind doorways).
// - Merges collinear walk steps and takes clear open-floor shortcuts / loop rebases while preserving real corners.
// - Soft-passes connected DunGen doorway apertures and audited V81 door meshes; never drops through floors/gratings.
// - Falls back to budgeted room-portal BFS + Unity NavMesh + bounded 3D A* when recovering from occlusion or drops.
// - Pairs with the reworked standard SoftZoneGimbal (5.5% H / 7.5% V deadzone + critically damped 0.14s/0.20s aim)
//   and real HostRandomSize-scaled player height.
internal sealed class IndoorSpaceTracker
{
    private const float ExtremeDistance = 55f;
    private const float FollowingGap = 3.55f;
    private const float CrouchGap = 2.45f;
    private const float SpeedGap = 0.28f;
    private const float FramingOut = 0.60f;
    private const float FramingIn = 0.95f;
    private const float RouteLead = 0.35f;
    private const float MergeTolerance = 0.30f;
    private const float MergeSlope = 0.04f;
    private const float MergeTurn = 5f;
    private const float MergeDip = 0.80f;
    private const float MergeHeadroom = 0.40f;
    private const float ClimbLag = 0.15f;
    private const float LongAir = 0.90f;
    private const float GuideHeadroom = 0.20f;
    private const float ShortcutReach = 2.0f;
    private const float ShortcutTurn = 30f;
    private const float StepReach = 1.55f;
    private const float LateralAcceleration = 13f;
    private const float VerticalBendWeight = 0.35f;
    private const float ShortcutInterval = 0.20f;
    private const float ShortcutRange = 12f;
    private const float RestTurn = 6f;
    private const float ArriveRadius = 0.58f;
    private const float LeaveRadius = 2.8f;
    private const float HoverReach = 2.5f;
    private const float UrgentCornering = 4.5f;
    private const float CameraRadius = 0.24f;

    private readonly struct Footprint
    {
        internal readonly Vector3 Position;
        internal readonly float Arc;
        internal Footprint(Vector3 position, float arc) { Position = position; Arc = arc; }
    }

    private enum StationMotion { None, Braking, Finding, Planning, Travelling }

    private readonly List<Footprint> trail = new(512);
    private readonly List<Vector3> route = new(512);
    private readonly List<float> routeArcs = new(512);
    private readonly List<Vector3> planned = new(128);
    private readonly List<Vector3> mergeSpan = new(24);
    private readonly IndoorWorld world = new();
    private readonly IndoorRoutePlanner planner = new();
    private SoftZoneGimbal gimbal;

    private bool active, moving, hasFocus, pending, seedPending, sightBlocked, tailFromTrail, hasSubjectSample;
    private bool referenceTravel;
    private StationMotion stationMotion;
    private int stationCandidate, cursor = 1, worldRevision = -1;
    private float time, speed, accel, nextShortcut, turnSign = 1f;
    private float focusY, routeHeight, cameraHeight = 0.55f, heightTarget = 0.55f;
    private float queuedArc = -FollowingGap, tailArc = -FollowingGap, pendingArc;
    private float stillTime, occludedTime, stalledTime, nextSight, progressWindowArc, routeProgress;
    private float subjectArc, subjectSpeed, followError, nextRebase, airTime, framingGap = FollowingGap;
    private float pendingSince, stationArc, stationSearchStarted;
    private Vector3 pos, vel, lastFocus, lastSubject, direction, levelDir = Vector3.forward, heading = Vector3.forward;
    private Vector3 subjectVel;

    internal bool SightBlocked => active && sightBlocked;
    internal IndoorWorld World => world;

    // Finds a clean unobstructed vantage behind/beside the subject on initial entry so the camera
    // never seeds 1.2m directly in front of the player's nose at a facility doorway.
    internal bool TrySeedStation(
        Vector3 focus, Vector3 subjectForward, int moveMask, int sightMask,
        bool hasEntrance, Vector3 entrancePos, Vector3 entranceInward, out Vector3 station)
    {
        world.Sync();
        Vector3 fwd = Flat(subjectForward);
        if (fwd.sqrMagnitude > 0.01f) heading = fwd.normalized;
        else if (hasEntrance && entranceInward.sqrMagnitude > 0.01f) heading = entranceInward.normalized;
        return TryFindClearStation(focus, moveMask, sightMask, hasEntrance, entrancePos, entranceInward, out station);
    }

    internal void Reset()
    {
        active = moving = hasFocus = pending = seedPending = sightBlocked = false;
        tailFromTrail = hasSubjectSample = referenceTravel = false;
        stationMotion = StationMotion.None;
        stationCandidate = 0;
        cursor = 1;
        time = speed = accel = nextShortcut = 0f;
        turnSign = 1f;
        cameraHeight = heightTarget = 0.55f;
        queuedArc = tailArc = -FollowingGap;
        stillTime = occludedTime = stalledTime = nextSight = progressWindowArc = routeProgress = 0f;
        subjectArc = subjectSpeed = followError = nextRebase = airTime = 0f;
        framingGap = FollowingGap;
        pendingSince = stationArc = 0f;
        stationSearchStarted = float.NaN;
        vel = direction = subjectVel = Vector3.zero;
        levelDir = heading = Vector3.forward;
        trail.Clear();
        route.Clear();
        routeArcs.Clear();
        planned.Clear();
        mergeSpan.Clear();
        planner.Clear();
        gimbal.Reset();
    }

    internal void Step(
        Vector3 currentPos, Quaternion currentRot, Vector3 subjectFeet, Vector3 subjectChest,
        Vector3 subjectForward, bool crouching, bool grounded,
        int moveMask, int sightMask, int groundMask,
        bool hasEntrance, Vector3 entrancePos, Vector3 entranceInward,
        float fovDeg, float aspect, float dt, float zoom,
        float responseScale, out Vector3 outPos, out Quaternion outRot)
    {
        dt = Mathf.Clamp(dt, 1e-4f, 0.09f);
        time += dt;
        world.Sync();

        float chestOff = Mathf.Clamp(subjectChest.y - subjectFeet.y, 0.35f, 2.20f);
        float bodyScale = Mathf.Clamp(chestOff / 1.12f, 0.45f, 1.50f);
        float normalHeight = Mathf.Lerp(0.36f, 0.54f, Mathf.InverseLerp(0.45f, 1.0f, bodyScale));
        float raisedHeight = Mathf.Lerp(0.52f, 0.78f, Mathf.InverseLerp(0.45f, 1.0f, bodyScale));

        if (!active)
        {
            active = true;
            pos = currentPos;
            vel = Vector3.zero;
            speed = accel = 0f;
            worldRevision = world.Revision;
            Vector3 fwd = Flat(subjectForward);
            heading = fwd.sqrMagnitude > 0.01f ? fwd.normalized : Vector3.forward;
            InitializeFocus(subjectChest, normalHeight);
            Vector3 camFwd = currentRot * Vector3.forward;
            float y0 = Mathf.Atan2(camFwd.x, camFwd.z) * Mathf.Rad2Deg;
            float p0 = -Mathf.Asin(Mathf.Clamp(camFwd.y, -1f, 1f)) * Mathf.Rad2Deg;
            Vector3 toChest = subjectChest - currentPos;
            gimbal.Reset(y0, p0, toChest.x, toChest.y, toChest.z);
            seedPending = true;
        }

        if (worldRevision != world.Revision)
        {
            worldRevision = world.Revision;
            ResetRoute(new Vector3(subjectChest.x, focusY, subjectChest.z));
            if (stationMotion != StationMotion.None)
            {
                stationMotion = StationMotion.Braking;
                stationCandidate = 0;
                stationSearchStarted = float.NaN;
            }
        }

        // Detect large teleports or extreme separation and snap cleanly to an unobstructed same-room station.
        float straightGap = (subjectChest - pos).magnitude;
        bool subjectTeleported = hasFocus && (subjectChest - lastFocus).sqrMagnitude > 25f;
        if (subjectTeleported || straightGap >= ExtremeDistance)
        {
            if (TryFindClearStation(subjectChest, moveMask, sightMask, hasEntrance, entrancePos, entranceInward, out Vector3 station))
            {
                pos = station;
                vel = Vector3.zero;
                speed = accel = 0f;
                cameraHeight = heightTarget = Mathf.Clamp(station.y - subjectChest.y, 0.25f, raisedHeight);
                ResetRoute(subjectChest);
                stationMotion = StationMotion.None;
                seedPending = false;
                stillTime = occludedTime = stalledTime = 0f;
                sightBlocked = false;
                Vector3 look = subjectChest - pos;
                if (look.sqrMagnitude > 0.001f)
                {
                    Quaternion snap = Quaternion.LookRotation(look, Vector3.up);
                    Vector3 f = snap * Vector3.forward;
                    gimbal.Reset(Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg,
                        -Mathf.Asin(Mathf.Clamp(f.y, -1f, 1f)) * Mathf.Rad2Deg, look.x, look.y, look.z);
                }
            }
            else if (subjectTeleported)
            {
                ResetRoute(subjectChest);
            }
        }

        // Verify initial seed pose: if placed outside room, inside backface, or behind a fence/wall, recover cleanly.
        if (seedPending)
        {
            seedPending = false;
            bool clearHere = world.TravelClear(pos, pos, moveMask, CameraRadius);
            bool sightHere = world.SightClear(pos, subjectChest, sightMask);
            bool outsideEntrance = hasEntrance && Vector3.Dot(pos - entrancePos, entranceInward) < 0.25f;
            bool wrongRoom = world.TryGetRoom(subjectChest, moveMask, out Tile subjRoom)
                && (!world.TryGetRoom(pos, moveMask, out Tile camRoom) || camRoom != subjRoom);
            if (!clearHere || !sightHere || outsideEntrance || wrongRoom)
                BeginStationMotion();
        }

        ObserveSubject(subjectChest, grounded, dt);
        cameraHeight += (heightTarget - cameraHeight) * (1f - Mathf.Exp(-dt / 0.55f));
        Vector3 aimFocus = new Vector3(subjectChest.x, focusY, subjectChest.z);
        float gap = (aimFocus - pos).magnitude;
        Vector3 trailPoint = new Vector3(subjectChest.x, routeHeight + cameraHeight, subjectChest.z);
        RecordTrail(trailPoint, moveMask, normalHeight, raisedHeight);
        ObserveProgress(trailPoint, dt);

        if (time >= nextSight)
        {
            nextSight = time + 0.08f;
            bool chestClear = world.SightClear(pos, subjectChest, sightMask);
            bool headClear = chestClear || world.SightClear(pos, subjectChest + Vector3.up * (chestOff * 0.35f), sightMask);
            sightBlocked = !headClear;
            if (!sightBlocked) occludedTime = 0f;
        }
        occludedTime = sightBlocked ? occludedTime + dt : 0f;

        // Recover to an unobstructed vantage if blocked while subject is paused, OR persistently blocked & stalled.
        if (stationMotion == StationMotion.None)
        {
            bool blockedStationary = stillTime >= 0.55f && occludedTime >= 0.55f;
            bool blockedStalled = occludedTime >= 1.35f && (stalledTime >= 0.45f || gap > 7.5f);
            bool outsideDoor = hasEntrance && Vector3.Dot(pos - entrancePos, entranceInward) < 0.15f && (subjectFeet - entrancePos).sqrMagnitude < 25f;
            if (blockedStationary || blockedStalled || outsideDoor)
                BeginStationMotion();
        }

        Vector3 before = pos;
        if (stationMotion != StationMotion.None)
            UpdateStationMotion(subjectChest, moveMask, sightMask, hasEntrance, entrancePos, entranceInward, dt, responseScale);
        else
            Follow(subjectChest, aimFocus, crouching, moveMask, sightMask, groundMask, dt, zoom, responseScale, gap);

        if (dt > 1e-4f) vel = (pos - before) / dt;

        // Standard Cinemachine-style aiming: tight 5.5% H / 7.5% V deadzone + critically damped smooth tracking.
        float leadW = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2.2f, 5.5f, subjectSpeed));
        Vector3 leadFocus = aimFocus + Vector3.ClampMagnitude(subjectVel * (0.06f * leadW), 0.35f);
        var (ny, np) = gimbal.Step(
            pos.x, pos.y, pos.z,
            aimFocus.x, aimFocus.y, aimFocus.z,
            leadFocus.x, leadFocus.y, leadFocus.z,
            aimFocus.x, aimFocus.y, aimFocus.z,
            stillTime, fovDeg, aspect, dt, responseScale, subjectSpeed);

        lastFocus = subjectChest;
        hasFocus = true;
        outPos = pos;
        outRot = Quaternion.Euler(np, ny, 0f);
    }

    private void BeginStationMotion()
    {
        stationSearchStarted = pending ? pendingSince : float.NaN;
        planner.Clear();
        pending = false;
        stationMotion = StationMotion.Braking;
        stationCandidate = 0;
    }

    private void InitializeFocus(Vector3 chest, float normalHeight)
    {
        hasFocus = true;
        lastFocus = chest;
        focusY = routeHeight = chest.y;
        cameraHeight = heightTarget = Mathf.Clamp(pos.y - chest.y, 0.28f, normalHeight + 0.25f);
        Vector3 dir = Flat(chest - pos);
        if (dir.sqrMagnitude > 0.09f) heading = dir.normalized;
        trail.Clear();
        trail.Add(new Footprint(chest + Vector3.up * cameraHeight, 0f));
        subjectArc = 0f;
        hasSubjectSample = false;
    }

    private void ObserveSubject(Vector3 chest, bool grounded, float dt)
    {
        Vector3 delta = chest - lastFocus;
        Vector3 horiz = Flat(delta);
        float horizSpd = dt > 1e-4f ? horiz.magnitude / dt : 0f;
        Vector3 instVel = dt > 1e-4f ? Vector3.ClampMagnitude(delta / dt, 18f) : Vector3.zero;
        subjectVel = Vector3.Lerp(subjectVel, instVel, 1f - Mathf.Exp(-dt / 0.12f));
        float smoothFlatSpd = Flat(subjectVel).magnitude;
        stillTime = smoothFlatSpd < 0.20f && horizSpd < 0.35f && Mathf.Abs(subjectVel.y) < 0.25f ? stillTime + dt : 0f;
        if (smoothFlatSpd > 0.55f) heading = Flat(subjectVel).normalized;

        airTime = grounded ? 0f : airTime + dt;
        bool supported = grounded || airTime > LongAir;
        if (supported || chest.y < routeHeight - 0.25f)
            routeHeight = chest.y;

        float errY = chest.y - focusY;
        // Filter minor jump/rubble bob without lagging behind real climbs or drops.
        if (supported && Mathf.Abs(errY) > 0.24f)
            focusY += (errY - Mathf.Sign(errY) * 0.10f) * (1f - Mathf.Exp(-dt / 0.11f));
        else if (!supported && errY < -0.22f)
            focusY += (errY + 0.10f) * (1f - Mathf.Exp(-dt / 0.09f));
        else if (Mathf.Abs(errY) > 0.02f && stillTime > 0.20f)
            focusY = Mathf.Lerp(focusY, chest.y, 1f - Mathf.Exp(-dt / 0.18f));
    }

    private void ObserveProgress(Vector3 trailPoint, float dt)
    {
        Footprint last = trail[trail.Count - 1];
        subjectArc = last.Arc + (trailPoint - last.Position).magnitude;
        if (dt > 1e-4f && hasSubjectSample)
        {
            float rate = Mathf.Min((trailPoint - lastSubject).magnitude / dt, 20f);
            subjectSpeed += (rate - subjectSpeed) * (1f - Mathf.Exp(-dt / 0.12f));
        }
        lastSubject = trailPoint;
        hasSubjectSample = true;
    }

    private void RecordTrail(Vector3 point, int moveMask, float normalHeight, float raisedHeight)
    {
        Footprint last = trail[trail.Count - 1];
        float distance = (point - last.Position).magnitude;
        if (distance < 0.38f) return;

        // Ride higher where headroom exists; stay low under caves, ducts and low beams.
        Vector3 eyeLine = new Vector3(point.x, routeHeight + normalHeight, point.z);
        heightTarget = world.TravelClear(eyeLine, eyeLine + Vector3.up * (raisedHeight - normalHeight + 0.20f), moveMask, CameraRadius)
            ? raisedHeight : normalHeight;

        Vector3 preferred = new Vector3(point.x, focusY + cameraHeight, point.z);
        if (preferred.y >= point.y - ClimbLag && world.TravelClear(point, preferred, moveMask, CameraRadius))
            point = preferred;

        distance = (point - last.Position).magnitude;
        if (distance < 0.38f) return;

        if (trail.Count >= 512)
        {
            int passed = 0;
            while (passed + 1 < trail.Count && trail[passed + 1].Arc < queuedArc) passed++;
            if (passed > 0) trail.RemoveRange(0, passed);
            else return;
        }
        trail.Add(new Footprint(point, last.Arc + distance));
    }

    private float Eligible() => Mathf.Max(trail[0].Arc, subjectArc - RouteLead);

    private bool HasEligibleFootprint()
    {
        float eligible = Eligible();
        for (int i = trail.Count - 1; i >= 0 && trail[i].Arc > queuedArc + 0.01f; i--)
            if (trail[i].Arc <= eligible) return true;
        return false;
    }

    private void Follow(
        Vector3 rawChest, Vector3 aimFocus, bool crouching,
        int moveMask, int sightMask, int groundMask, float dt, float zoom, float responseScale, float gap)
    {
        if (pending)
        {
            planner.Tick(world, moveMask, time);
            if (planner.Status == IndoorRoutePlanner.PlanStatus.Complete
                || planner.Status == IndoorRoutePlanner.PlanStatus.Unavailable
                || time - pendingSince >= 0.75f)
                CommitPlan(pendingArc);
        }

        float stance = (crouching ? CrouchGap : FollowingGap) * zoom;
        framingGap += (stance - framingGap) * (1f - Mathf.Exp(-dt / (stance > framingGap ? FramingOut : FramingIn)));
        float desiredGap = framingGap + SpeedGap * subjectSpeed;
        // Close in slightly when occluded so the camera briskly clears corners, doorways and fences.
        if (sightBlocked) desiredGap = Mathf.Min(desiredGap, 2.25f * zoom);

        float storey = TrailPursuitMath.StoreyBlend(aimFocus.y, pos.y - cameraHeight);
        if (!pending)
        {
            RebaseNearSubject(sightMask, gap);
            if (cursor < route.Count || gap > desiredGap * 0.92f || storey > 0f || sightBlocked)
                ExtendRoute(moveMask, sightMask);
        }

        // Single continuous speed law: match subject pace and close remaining path error smoothly.
        float distance = PathGap();
        if (!sightBlocked)
            distance = Mathf.Lerp(Mathf.Min(distance, gap * 1.25f), distance, storey);
        followError = distance - desiredGap;

        // Never park stranded in mid-air above a drop or stairwell opening.
        if (followError < 1.0f && cursor < route.Count && route[route.Count - 1].y < pos.y - 0.5f
            && world.TravelClear(pos, pos + Vector3.down * HoverReach, moveMask, CameraRadius * 0.85f))
            followError = 1.0f;

        float far = Mathf.Max(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(10f, 18f, gap)),
            Mathf.Clamp01((followError - 2.5f) / 5.5f));
        float pace = subjectSpeed;
        float gear = 0.5f * Mathf.InverseLerp(6.5f, 9.5f, pace);
        float resp = Mathf.Sqrt(Mathf.Max(0.35f, responseScale));

        float approachGain = 2.0f * resp;
        float arrivalAcc = Mathf.Lerp(Mathf.Max(4.2f * resp, 0.5f * pace), 9.5f, far);
        float target = subjectSpeed + TrailPursuitMath.Approach(followError, approachGain, arrivalAcc);
        float speedCap = Mathf.Lerp(Mathf.Max(14f * resp, 1.5f * pace), 36f, far);
        target = Mathf.Clamp(target, 0f, speedCap);

        float close = Mathf.Clamp01(-followError / 1.4f);
        float drive = Mathf.Max(far, gear);
        float maxAcc = Mathf.Lerp(Mathf.Max(8.5f * resp, pace), 20f, drive);
        float maxBrake = Mathf.Max(Mathf.Lerp(10.5f, 16f, drive), 10.5f + 15f * close);
        float maxJerk = Mathf.Max(Mathf.Lerp(45f, 120f, drive), 45f + 180f * close);

        if (cursor >= route.Count)
        {
            if (speed > 0f) CoastToStop(dt);
        }
        else
        {
            float urgency = Mathf.Max(drive, Mathf.Clamp01((followError - 2f) / 5.5f));
            if (sightBlocked) urgency = Mathf.Max(urgency, 0.45f);
            MoveAlongRoute(moveMask, sightMask, groundMask, dt, target, maxAcc, maxBrake, maxJerk, true, urgency);
        }

        // Polite Steadicam head-on yield: when the player makes a 180-degree U-turn in a corridor
        // or steps straight out of an entrance directly toward the stationary lens, glide back/aside
        // along a clear path instead of letting them walk through the camera at 0.3m.
        if (followError <= 0.1f && gap < 1.75f)
        {
            Vector3 awayFlat = Flat(pos - rawChest);
            float awayLen = awayFlat.magnitude;
            Vector3 awayDir = awayLen > 0.05f ? awayFlat / awayLen : -heading;
            float closing = Vector3.Dot(Flat(subjectVel), awayDir);
            if (closing > 0.85f || (gap < 1.15f && subjectSpeed > 0.45f))
            {
                Vector3 fwdFlat = Flat(subjectVel).sqrMagnitude > 0.16f ? Flat(subjectVel).normalized : heading;
                Vector3 right = Vector3.Cross(Vector3.up, fwdFlat).normalized;
                if (Vector3.Dot(right, awayDir) < 0f) right = -right;
                Vector3 yieldDir = Vector3.zero;
                for (int c = 0; c < 5; c++)
                {
                    Vector3 cand = c switch
                    {
                        0 => (awayDir + right * 0.55f).normalized,
                        1 => awayDir,
                        2 => right,
                        3 => (awayDir - right * 0.55f).normalized,
                        _ => -right
                    };
                    if (world.TravelClear(pos, pos + cand * 0.70f, moveMask, CameraRadius))
                    {
                        yieldDir = cand;
                        break;
                    }
                }
                if (yieldDir.sqrMagnitude > 0.5f)
                {
                    float ySpd = Mathf.Clamp(Mathf.Max(closing + 1.4f, 2.2f), 2.0f, 4.4f);
                    pos += yieldDir * (ySpd * dt);
                    if (cursor < route.Count && cursor > 0) route[cursor - 1] = pos;
                }
            }
        }

        moving = speed > 0.01f || (followError > 0.05f && cursor < route.Count);
        bool wantsProgress = (followError > 0.85f || sightBlocked) && (pending || cursor < route.Count || HasEligibleFootprint());
        if (wantsProgress) stalledTime += dt;
        if (!wantsProgress || routeProgress - progressWindowArc >= 0.15f)
        {
            stalledTime = 0f;
            progressWindowArc = routeProgress;
        }
    }

    private void UpdateStationMotion(
        Vector3 chest, int moveMask, int sightMask,
        bool hasEntrance, Vector3 entrancePos, Vector3 entranceInward,
        float dt, float responseScale)
    {
        if (stationMotion == StationMotion.Braking)
        {
            if (cursor < route.Count && speed > 0f)
                MoveAlongRoute(moveMask, sightMask, moveMask, dt, 0f, 0f, 15f, 90f, false, 0f);
            else
                CoastToStop(dt);
            moving = speed > 0.05f;
            if (moving) return;
            speed = accel = 0f;
            ClearRoute();
            stationMotion = StationMotion.Finding;
        }
        if (stationMotion == StationMotion.Finding)
        {
            if (!TryFindClearStation(chest, moveMask, sightMask, hasEntrance, entrancePos, entranceInward, out Vector3 station))
            {
                stationMotion = StationMotion.None;
                return;
            }
            stationArc = trail[trail.Count - 1].Arc;
            planner.Request(world, pos, station, moveMask, time);
            pendingSince = float.IsNaN(stationSearchStarted) ? time : stationSearchStarted;
            stationMotion = StationMotion.Planning;
        }
        if (stationMotion == StationMotion.Planning)
        {
            planner.Tick(world, moveMask, time);
            if (planner.Status != IndoorRoutePlanner.PlanStatus.Complete
                && planner.Status != IndoorRoutePlanner.PlanStatus.Unavailable
                && time - pendingSince < 0.65f)
                return;
            AppendRoute(pos);
            CommitPlan(float.NaN);
            stationMotion = StationMotion.Travelling;
        }
        if (stationMotion == StationMotion.Travelling)
        {
            float remaining = RemainingRoute();
            float far = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(8f, 18f, remaining));
            float resp = Mathf.Sqrt(Mathf.Max(0.35f, responseScale));
            float target = Mathf.Min(Mathf.Max(Mathf.Sqrt(2f * Mathf.Lerp(5.5f, TrailPursuitMath.EnvelopeBraking, far) * remaining), 0.18f),
                Mathf.Lerp(12f * resp, 34f, far));
            MoveAlongRoute(moveMask, sightMask, moveMask, dt, target, Mathf.Lerp(9f, 20f, far), 15f, Mathf.Lerp(65f, 120f, far), false, far);
            moving = cursor < route.Count;
            if (moving) return;
            ClearRoute();
            stationMotion = StationMotion.None;
            referenceTravel = false;
            queuedArc = tailArc = stationArc;
            stillTime = occludedTime = stalledTime = 0f;
            sightBlocked = false;
            nextSight = time;
        }
    }

    private void CommitPlan(float trailArcVal)
    {
        planned.Clear();
        if (planner.Status == IndoorRoutePlanner.PlanStatus.Complete) planner.CopyPath(planned);
        else { planner.CopyReferencePath(planned); referenceTravel = true; }
        for (int i = 1; i < planned.Count; i++)
            AppendRoute(planned[i], i == planned.Count - 1 ? trailArcVal : float.NaN);
        if (!float.IsNaN(trailArcVal)) queuedArc = trailArcVal;
        pending = false;
        planner.Clear();
    }

    private void CoastToStop(float dt)
    {
        speed = Mathf.MoveTowards(speed, 0f, 28f * dt);
        accel = 0f;
        if (vel.sqrMagnitude > 1e-4f)
            pos += vel.normalized * (speed * dt);
    }

    private void ExtendRoute(int moveMask, int sightMask)
    {
        if (route.Count == 0) { AppendRoute(pos); cursor = 1; }
        float eligible = Eligible();
        if (cursor >= route.Count)
        {
            for (int i = 0; i < trail.Count && trail[i].Arc <= eligible; i++)
                if (trail[i].Arc > queuedArc && (pos - trail[i].Position).sqrMagnitude < 0.64f)
                    queuedArc = tailArc = trail[i].Arc;
        }

        for (int n = 0; n < 8; n++)
        {
            int index = 0;
            while (index < trail.Count && trail[index].Arc <= queuedArc + 0.01f) index++;
            if (index >= trail.Count || trail[index].Arc > eligible) return;
            Footprint target = trail[index];
            if (TryMergeTail(sightMask, target))
            {
                queuedArc = target.Arc;
                continue;
            }
            Vector3 start = route[route.Count - 1];
            // Consecutive player-walked footfalls are the true corridor (never vetoed by doorframe/stair jitter).
            if ((target.Position - start).sqrMagnitude <= StepReach * StepReach)
            {
                referenceTravel = false;
                AppendRoute(target.Position, target.Arc);
                queuedArc = target.Arc;
                tailFromTrail = true;
                continue;
            }
            if (world.TravelClear(start, target.Position, moveMask, CameraRadius))
            {
                referenceTravel = false;
                AppendRoute(target.Position, target.Arc);
                queuedArc = target.Arc;
                tailFromTrail = true;
            }
            else
            {
                pendingArc = target.Arc;
                pending = true;
                pendingSince = time;
                planner.Request(world, start, target.Position, moveMask, time);
                return;
            }
        }
    }

    private bool TryMergeTail(int moveMask, Footprint footprint)
    {
        int last = route.Count - 1;
        if (!tailFromTrail || referenceTravel || last <= cursor + 1 || mergeSpan.Count >= 24) return false;
        Vector3 anchor = route[last - 1], tail = route[last], point = footprint.Position;
        if (Vector3.Dot(tail - anchor, point - tail) <= 0f) return false;
        float leave = Vector3.Angle(Flat(anchor - route[last - 2]), Flat(point - anchor));
        float tolerance = Mathf.Min(MergeTolerance, MergeSlope * Flat(point - anchor).magnitude);
        bool hugs = leave <= MergeTurn && Vector3.Angle(Flat(point - tail), Flat(point - anchor)) <= MergeTurn
            && Beside(tail, anchor, point, tolerance, MergeHeadroom);
        for (int i = 0; hugs && i < mergeSpan.Count; i++)
            hugs = Beside(mergeSpan[i], anchor, point, tolerance, MergeHeadroom);
        if (!hugs)
        {
            if (leave > ShortcutTurn || !Beside(tail, anchor, point, ShortcutReach, MergeHeadroom)) return false;
            for (int i = 0; i < mergeSpan.Count; i++)
                if (!Beside(mergeSpan[i], anchor, point, ShortcutReach, MergeHeadroom)) return false;
            if (!world.TravelClear(anchor, point, moveMask, CameraRadius)) return false;
        }
        mergeSpan.Add(tail);
        route[last] = point;
        routeArcs[last] = footprint.Arc;
        tailArc = footprint.Arc;
        return true;
    }

    private void RebaseNearSubject(int moveMask, float gap)
    {
        if (speed > 0.08f || sightBlocked || referenceTravel || time < nextRebase || PathGap() < gap * 1.5f + 2.8f) return;
        nextRebase = time + 0.25f;
        float ahead = queuedArc;
        for (int i = cursor; i < routeArcs.Count; i++)
            if (!float.IsNaN(routeArcs[i])) { ahead = routeArcs[i]; break; }
        float eligible = Eligible();
        int probes = 0;
        for (int i = trail.Count - 1; i >= 0 && probes < 3; i--)
        {
            Footprint fp = trail[i];
            if (fp.Arc <= ahead + 3.5f) return;
            if (fp.Arc > eligible || (fp.Position - pos).sqrMagnitude > 16f) continue;
            probes++;
            if (!world.TravelClear(pos, fp.Position, moveMask, CameraRadius)) continue;
            ClearRoute();
            AppendRoute(pos);
            cursor = 1;
            AppendRoute(fp.Position, fp.Arc);
            queuedArc = fp.Arc;
            tailFromTrail = true;
            return;
        }
    }

    private void AppendRoute(Vector3 point, float trailArcVal = float.NaN)
    {
        if (!float.IsNaN(trailArcVal)) tailArc = trailArcVal;
        tailFromTrail = false;
        if (route.Count > 0 && (point - route[route.Count - 1]).sqrMagnitude <= 0.0025f) return;
        route.Add(point);
        routeArcs.Add(trailArcVal);
        mergeSpan.Clear();
    }

    private void MoveAlongRoute(
        int moveMask, int sightMask, int groundMask, float dt, float target,
        float maxAccel, float maxBrake, float maxJerk, bool following, float urgency)
    {
        AdvanceCursor();
        if (cursor >= route.Count) { speed = accel = 0f; return; }
        if (following) TakeShortcut(sightMask);

        float strength = Mathf.Lerp(1f, UrgentCornering, urgency);
        float lateral = LateralAcceleration * strength;
        float braking = TrailPursuitMath.EnvelopeBraking * strength;
        float look = Mathf.Clamp(0.80f + 0.28f * speed, 0.95f, 4.5f);
        Vector3 guide = ResolveGuide(sightMask, look);
        Vector3 toward = guide - pos;
        float dist = toward.magnitude;
        Vector3 desired = dist > 1e-4f ? toward / dist : direction;

        if (speed < 0.05f || direction.sqrMagnitude < 0.5f)
        {
            direction = desired;
            KeepLevel(desired);
        }

        float bend = Mathf.Deg2Rad * Vector3.Angle(Weighted(direction), Weighted(desired));
        float curvature = 2f * Mathf.Sin(Mathf.Min(bend, Mathf.PI * 0.5f)) / Mathf.Max(dist, 0.30f);
        float bendSpeed = bend > Mathf.PI * 0.5f ? 1.5f : (curvature > 1e-4f ? Mathf.Sqrt(lateral / curvature) : 240f);
        float carried = following && !pending && tailFromTrail && subjectArc - tailArc < RouteLead + 1.2f
            ? 0.80f * subjectSpeed : 0f;
        float ceiling = Mathf.Min(BendEnvelope(lateral, braking, look),
            carried + Mathf.Sqrt(2f * TrailPursuitMath.EnvelopeBraking * RemainingRoute()));

        speed = TrailPursuitMath.StepSpeed(speed, ref accel, Mathf.Min(target, Mathf.Min(bendSpeed, ceiling)),
            ceiling, maxAccel, maxBrake, maxJerk, dt);

        float turnBudget = (Mathf.Min(speed * curvature, lateral / Mathf.Max(speed, 0.5f)) + RestTurn / (1f + speed)) * dt;
        Turn(desired, turnBudget);

        float step = speed * dt;
        Vector3 nxt = pos + direction * step;

        // Guard against sinking beneath floor slabs or metal catwalk grating while descending/turning.
        if (step > 1e-4f && Physics.SphereCast(pos, 0.16f, direction, out var hit, step, groundMask, QueryTriggerInteraction.Ignore)
            && Mathf.Abs(hit.normal.y) > 0.65f && Vector3.Dot(direction, hit.normal) < -0.15f)
        {
            Vector3 slid = Vector3.ProjectOnPlane(direction * step, hit.normal);
            if (slid.sqrMagnitude > 1e-6f)
            {
                nxt = pos + slid + hit.normal * 0.02f;
                direction = slid.normalized;
            }
        }

        pos = nxt;
        routeProgress += step;
        AdvanceCursor();
    }

    private Vector3 ResolveGuide(int moveMask, float look)
    {
        for (int attempt = 0; attempt < 3; attempt++, look *= 0.5f)
        {
            Vector3 from = pos, guide = pos;
            float left = look;
            int index = cursor;
            for (; index < route.Count; index++)
            {
                float leg = (route[index] - from).magnitude;
                if (leg >= left)
                {
                    guide = from + (route[index] - from) * (left / Mathf.Max(leg, 1e-4f));
                    break;
                }
                left -= leg;
                from = guide = route[index];
            }
            if (index == cursor) return guide;
            bool beside = true;
            for (int i = cursor; beside && i < index && i < route.Count; i++)
                beside = Beside(route[i], pos, guide, MergeTolerance, GuideHeadroom);
            if (beside || world.TravelClear(pos, guide, moveMask, CameraRadius)) return guide;
        }
        return route[cursor];
    }

    private float BendEnvelope(float lateral, float braking, float look)
    {
        float limit = 240f;
        float dist = (route[cursor] - pos).magnitude;
        Vector3 incoming = route[cursor] - route[cursor - 1];
        for (int i = cursor; i + 1 < route.Count && dist < 28f; i++)
        {
            Vector3 outgoing = route[i + 1] - route[i];
            float angle = Vector3.Angle(Weighted(incoming), Weighted(outgoing));
            if (angle > 3f && incoming.sqrMagnitude > 1e-4f && outgoing.sqrMagnitude > 1e-4f)
            {
                float spd = TrailPursuitMath.BendSpeed(angle, lateral, look);
                limit = Mathf.Min(limit, Mathf.Sqrt(spd * spd + 2f * braking * dist));
            }
            dist += outgoing.magnitude;
            incoming = outgoing;
        }
        return limit;
    }

    private void Turn(Vector3 desired, float stepRad)
    {
        KeepLevel(direction);
        Vector3 to = Flat(desired);
        if (to.sqrMagnitude > 0.0004f)
        {
            float yaw = Vector3.SignedAngle(levelDir, to, Vector3.up);
            if (Mathf.Abs(yaw) > 170f) yaw = Mathf.Abs(yaw) * turnSign;
            else if (Mathf.Abs(yaw) > 10f) turnSign = Mathf.Sign(yaw);
            float deg = stepRad * Mathf.Rad2Deg;
            levelDir = Quaternion.AngleAxis(Mathf.Clamp(yaw, -deg, deg), Vector3.up) * levelDir;
        }
        float pitch = Mathf.MoveTowards(Mathf.Asin(Mathf.Clamp(direction.y, -1f, 1f)),
            Mathf.Asin(Mathf.Clamp(desired.y, -1f, 1f)), stepRad / VerticalBendWeight);
        direction = levelDir * Mathf.Cos(pitch) + Vector3.up * Mathf.Sin(pitch);
    }

    private void KeepLevel(Vector3 dir)
    {
        Vector3 flat = Flat(dir);
        if (flat.sqrMagnitude > 0.0004f) levelDir = flat.normalized;
    }

    private void AdvanceCursor()
    {
        while (cursor < route.Count)
        {
            Vector3 start = route[cursor - 1], end = route[cursor];
            Vector3 offset = end - pos;
            bool beside = cursor + 1 < route.Count && !float.IsNaN(routeArcs[cursor])
                ? Mathf.Abs(offset.y) <= 1f && (Flat(offset).sqrMagnitude <= ArriveRadius * ArriveRadius
                    || (speed > 0.05f && offset.sqrMagnitude <= LeaveRadius * LeaveRadius && Vector3.Dot(Flat(direction), Flat(offset)) < 0f))
                : offset.sqrMagnitude <= 0.0025f;
            bool reached = beside || Vector3.Dot(pos - end, end - start) >= 0f;
            bool onNext = cursor + 1 < route.Count && Vector3.Dot(pos - end, route[cursor + 1] - end) > 0f
                && SegmentDistance(pos, end, route[cursor + 1]) < SegmentDistance(pos, start, end);
            if (!reached && !onNext) break;
            cursor++;
        }
        if (cursor >= 64)
        {
            int drop = cursor - 2;
            route.RemoveRange(0, drop);
            routeArcs.RemoveRange(0, drop);
            cursor = 2;
        }
    }

    private void TakeShortcut(int moveMask)
    {
        if (time < nextShortcut || cursor + 1 >= route.Count) return;
        nextShortcut = time + ShortcutInterval;
        float along = (route[cursor] - pos).magnitude;
        int first = Mathf.Min(route.Count - 1, cursor + 32);
        int stride = Mathf.Max(1, (first - cursor) / 4);
        int probes = 0;
        for (int i = first; i > cursor; i--)
        {
            float straight = (route[i] - pos).magnitude;
            if (straight > ShortcutRange) continue;
            float routed = along;
            for (int j = cursor + 1; j <= i; j++) routed += (route[j] - route[j - 1]).magnitude;
            if (routed < straight * 1.3f + 2f) continue;
            if (straight > StepReach || float.IsNaN(routeArcs[i]))
            {
                if (probes >= 4 || (first - i) % stride != 0) continue;
                probes++;
                if (!world.TravelClear(pos, route[i], moveMask, CameraRadius)) continue;
            }
            route[i - 1] = pos;
            cursor = i;
            mergeSpan.Clear();
            return;
        }
    }

    private bool TryFindClearStation(
        Vector3 focus, int moveMask, int sightMask,
        bool hasEntrance, Vector3 entrancePos, Vector3 entranceInward, out Vector3 station)
    {
        bool hasSubjRoom = world.TryGetRoom(focus, moveMask, out Tile subjRoom);
        bool hasAdjacent = false;
        Vector3 bestAdjacent = default;
        for (int i = 0; i < 48; i++)
        {
            int idx = (stationCandidate + i) % 48;
            int dirIdx = idx % 8, band = idx / 8;
            float angle = dirIdx == 0 ? 0f : dirIdx == 7 ? 180f : ((dirIdx + 1) / 2) * 45f * (dirIdx % 2 == 1 ? 1f : -1f);
            Vector3 dir = Quaternion.AngleAxis(angle, Vector3.up) * (-heading);
            float dist = band < 2 ? 3.8f : band < 4 ? 2.7f : 1.55f;
            Vector3 candidate = focus + dir * dist + Vector3.up * (band % 2 == 0 ? 0.55f : 0.25f);
            if (hasEntrance && (focus - entrancePos).sqrMagnitude < 36f
                && Vector3.Dot(candidate - entrancePos, entranceInward) < 0.30f)
                continue;
            // Do not pick a seed directly ahead of a player walking inward from a doorway.
            if (hasEntrance && (focus - entrancePos).sqrMagnitude < 25f
                && Vector3.Dot(dir, heading) > 0.50f)
                continue;
            if (!world.TravelClear(candidate, candidate, sightMask, CameraRadius)) continue;
            if (!world.SightClear(candidate, focus, sightMask)) continue;
            bool sameRoom = !hasSubjRoom || (world.TryGetRoom(candidate, moveMask, out Tile camRoom) && camRoom == subjRoom);
            if (sameRoom)
            {
                stationCandidate = 0;
                station = candidate;
                return true;
            }
            if (!hasAdjacent && world.TravelClear(candidate, focus, moveMask, CameraRadius * 0.85f))
            {
                hasAdjacent = true;
                bestAdjacent = candidate;
            }
        }
        stationCandidate = 0;
        if (hasAdjacent)
        {
            station = bestAdjacent;
            return true;
        }
        // Fallback: safe pulled-in point on the clear side of the subject.
        Vector3 fallback = focus - heading * 1.6f + Vector3.up * 0.35f;
        if (hasEntrance && Vector3.Dot(fallback - entrancePos, entranceInward) < 0.25f)
            fallback = focus + entranceInward * 1.8f + Vector3.up * 0.35f;
        if (Physics.SphereCast(focus, CameraRadius, (fallback - focus).normalized, out var hit, (fallback - focus).magnitude, moveMask, QueryTriggerInteraction.Ignore))
            fallback = focus + (fallback - focus).normalized * Mathf.Max(0.45f, hit.distance - 0.12f);
        station = fallback;
        return true;
    }

    private void ClearRoute()
    {
        planner.Clear();
        route.Clear();
        routeArcs.Clear();
        planned.Clear();
        mergeSpan.Clear();
        cursor = 1;
        pending = moving = tailFromTrail = false;
        progressWindowArc = routeProgress;
    }

    private void ResetRoute(Vector3 focus)
    {
        ClearRoute();
        trail.Clear();
        queuedArc = tailArc = -FollowingGap;
        referenceTravel = false;
        focusY = routeHeight = focus.y;
        trail.Add(new Footprint(focus + Vector3.up * cameraHeight, 0f));
        lastFocus = focus;
        hasFocus = true;
        subjectArc = 0f;
        hasSubjectSample = false;
    }

    private float PathGap()
    {
        Vector3 end = cursor < route.Count ? route[route.Count - 1] : pos;
        float result = RemainingRoute();
        for (int i = 0; i < trail.Count; i++)
            if (trail[i].Arc > tailArc + 0.01f)
                return result + (trail[i].Position - end).magnitude + Mathf.Max(0f, subjectArc - trail[i].Arc);
        return result + Mathf.Max(0f, subjectArc - tailArc);
    }

    private float RemainingRoute()
    {
        if (cursor >= route.Count) return 0f;
        float result = (route[cursor] - pos).magnitude;
        for (int i = cursor + 1; i < route.Count; i++)
            result += (route[i] - route[i - 1]).magnitude;
        return result;
    }

    private static Vector3 Weighted(Vector3 v) => new Vector3(v.x, v.y * VerticalBendWeight, v.z);
    private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    private static bool Beside(Vector3 point, Vector3 a, Vector3 b, float sideways, float headroom)
    {
        Vector3 ab = Flat(b - a);
        float len = ab.sqrMagnitude;
        float t = len > 1e-6f ? Mathf.Clamp01(Vector3.Dot(Flat(point - a), ab) / len) : 0f;
        Vector3 closest = Vector3.Lerp(a, b, t);
        float rise = point.y - closest.y;
        return Flat(point - closest).magnitude <= sideways && rise <= headroom && -rise <= MergeDip;
    }

    private static float SegmentDistance(Vector3 point, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        float len = ab.sqrMagnitude;
        float t = len > 1e-6f ? Mathf.Clamp01(Vector3.Dot(point - a, ab) / len) : 0f;
        return (a + ab * t - point).magnitude;
    }

    // Cached DunGen topology, audited door soft-pass and zero-alloc physics probes.
    internal sealed class IndoorWorld
    {
        internal readonly struct Portal
        {
            internal readonly int FromId, ToId;
            internal readonly Tile ToTile;
            internal readonly Vector3 Entry, Center, Exit;
            internal Portal(int fromId, int toId, Tile toTile, Vector3 entry, Vector3 center, Vector3 exit)
            {
                FromId = fromId; ToId = toId; ToTile = toTile;
                Entry = entry; Center = center; Exit = exit;
            }
        }

        private readonly struct Opening
        {
            private readonly Matrix4x4 worldToLocal;
            private readonly Vector2 size;
            internal Opening(Matrix4x4 matrix, Vector2 socketSize) { worldToLocal = matrix; size = socketSize; }
            internal bool Contains(Vector3 point)
            {
                Vector3 p = worldToLocal.MultiplyPoint3x4(point);
                return Mathf.Abs(p.x) <= size.x * 0.5f + 0.30f && p.y >= 0.25f && p.y <= size.y + 0.25f && Mathf.Abs(p.z) <= 0.45f;
            }
        }

        private Dungeon cachedDungeon;
        private int cachedTileCount;
        private readonly List<Tile> tiles = new();
        private readonly Dictionary<int, Tile> tilesById = new();
        private readonly Dictionary<int, List<Portal>> portals = new();
        private readonly List<Opening> openings = new();
        private readonly Dictionary<int, bool> doorCache = new();
        private readonly RaycastHit[] hits = new RaycastHit[32];
        private readonly Collider[] overlaps = new Collider[32];
        private readonly NavMeshPath navPath = new();
        private readonly Vector3[] navCorners = new Vector3[64];
        private int navFrame = -1;

        internal int Revision { get; private set; }

        internal void Sync()
        {
            var runtime = RoundManager.Instance ? RoundManager.Instance.dungeonGenerator : null;
            var dungeon = runtime != null ? runtime.Generator.CurrentDungeon : null;
            if (dungeon == cachedDungeon && (dungeon == null || dungeon.AllTiles.Count == cachedTileCount)) return;
            cachedDungeon = dungeon;
            cachedTileCount = dungeon != null ? dungeon.AllTiles.Count : 0;
            tiles.Clear();
            tilesById.Clear();
            portals.Clear();
            openings.Clear();
            doorCache.Clear();
            Revision++;
            if (dungeon == null || dungeon.AllTiles == null) return;

            for (int i = 0; i < dungeon.AllTiles.Count; i++)
            {
                var tile = dungeon.AllTiles[i];
                if (!tile || !tile.HasValidBounds) continue;
                int id = tile.GetInstanceID();
                tiles.Add(tile);
                tilesById[id] = tile;
                var list = new List<Portal>();
                portals[id] = list;
                if (tile.UsedDoorways == null) continue;
                for (int d = 0; d < tile.UsedDoorways.Count; d++)
                {
                    var door = tile.UsedDoorways[d];
                    if (!door || !door.ConnectedDoorway || !door.ConnectedDoorway.Tile) continue;
                    Vector2 sz = door.Socket != null ? door.Socket.Size : new Vector2(2f, 2.5f);
                    Vector3 center = door.transform.TransformPoint(new Vector3(0f, Mathf.Clamp(sz.y * 0.55f, 0.75f, 1.55f), 0f));
                    Vector3 fwd = door.transform.forward;
                    list.Add(new Portal(id, door.ConnectedDoorway.Tile.GetInstanceID(), door.ConnectedDoorway.Tile,
                        center - fwd * 0.75f, center, center + fwd * 0.75f));
                    openings.Add(new Opening(door.transform.worldToLocalMatrix, sz));
                }
            }
        }

        internal bool TryGetTileById(int id, out Tile tile) => tilesById.TryGetValue(id, out tile);

        internal void GetPortals(int tileId, List<Portal> result)
        {
            result.Clear();
            if (portals.TryGetValue(tileId, out var list)) result.AddRange(list);
        }

        internal bool TryGetRoom(Vector3 position, int mask, out Tile room)
        {
            room = null;
            if (tiles.Count == 0) return false;
            if (Physics.Raycast(position + Vector3.up * 0.25f, Vector3.down, out var hit, 12f, mask, QueryTriggerInteraction.Ignore))
            {
                var t = hit.collider.GetComponentInParent<Tile>();
                if (t && t.Dungeon == cachedDungeon && ContainsTile(t, position))
                {
                    room = t;
                    return true;
                }
            }
            float bestVol = float.PositiveInfinity;
            for (int i = 0; i < tiles.Count; i++)
            {
                var t = tiles[i];
                if (!ContainsTile(t, position)) continue;
                Vector3 sz = t.Placement.LocalBounds.size;
                float vol = sz.x * sz.y * sz.z;
                if (vol < bestVol) { bestVol = vol; room = t; }
            }
            return room != null;
        }

        internal static bool ContainsTile(Tile tile, Vector3 position)
        {
            if (!tile || !tile.HasValidBounds || !tile.gameObject.activeInHierarchy) return false;
            Bounds b = tile.Placement.LocalBounds;
            b.Expand(0.6f);
            return b.Contains(tile.transform.InverseTransformPoint(position));
        }

        internal bool TravelClear(Vector3 from, Vector3 to, int mask, float radius)
        {
            if (!PointClear(to, mask, radius)) return false;
            Vector3 d = to - from;
            float len = d.magnitude;
            if (len < 1e-4f) return true;
            Vector3 dir = d / len;

            int count = Physics.SphereCastNonAlloc(from, radius, dir, hits, len, mask, QueryTriggerInteraction.Ignore);
            if (count == hits.Length) return false;
            for (int i = 0; i < count; i++)
            {
                var h = hits[i];
                if (h.distance <= 1e-4f)
                {
                    if (!IsAuditedDoor(h.collider) && !InsideOpening(from)) return false;
                    continue;
                }
                if (!IgnoredTravelHit(h.collider, h.point, h.normal)) return false;
            }

            // Center ray in both directions catches thin / single-sided floor & stair undersides.
            count = Physics.RaycastNonAlloc(from, dir, hits, len, mask, QueryTriggerInteraction.Ignore);
            if (count == hits.Length) return false;
            for (int i = 0; i < count; i++)
                if (!IgnoredTravelHit(hits[i].collider, hits[i].point, hits[i].normal)) return false;

            count = Physics.RaycastNonAlloc(to, -dir, hits, len, mask, QueryTriggerInteraction.Ignore);
            if (count == hits.Length) return false;
            for (int i = 0; i < count; i++)
                if (!IgnoredTravelHit(hits[i].collider, hits[i].point, -hits[i].normal)) return false;

            return true;
        }

        internal bool SightClear(Vector3 from, Vector3 to, int sightMask)
        {
            Vector3 d = to - from;
            float len = d.magnitude;
            if (len < 0.05f) return true;
            Vector3 dir = d / len;

            int count = Physics.RaycastNonAlloc(from, dir, hits, len, sightMask, QueryTriggerInteraction.Ignore);
            if (count == hits.Length) return false;
            for (int i = 0; i < count; i++)
                if (!IsAuditedDoor(hits[i].collider)) return false;

            count = Physics.RaycastNonAlloc(to, -dir, hits, len, sightMask, QueryTriggerInteraction.Ignore);
            if (count == hits.Length) return false;
            for (int i = 0; i < count; i++)
                if (!IsAuditedDoor(hits[i].collider)) return false;

            return true;
        }

        internal bool TryGetNavRoute(Vector3 from, Vector3 to, int mask, List<Vector3> result)
        {
            result.Clear();
            if (navFrame == Time.frameCount) return false;
            navFrame = Time.frameCount;
            if (!Physics.Raycast(from, Vector3.down, out var fA, 12f, mask, QueryTriggerInteraction.Ignore)) return false;
            if (!Physics.Raycast(to, Vector3.down, out var fB, 12f, mask, QueryTriggerInteraction.Ignore)) return false;
            if (!NavMesh.SamplePosition(fA.point, out var a, 0.9f, NavMesh.AllAreas)
                || !NavMesh.SamplePosition(fB.point, out var b, 0.9f, NavMesh.AllAreas))
                return false;
            if (Mathf.Abs(a.position.y - fA.point.y) > 0.6f || Mathf.Abs(b.position.y - fB.point.y) > 0.6f)
                return false;
            if (!NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, navPath)
                || navPath.status != NavMeshPathStatus.PathComplete)
                return false;
            int count = navPath.GetCornersNonAlloc(navCorners);
            if (count < 2 || count >= navCorners.Length) return false;
            result.Add(from);
            for (int i = 1; i < count - 1; i++) result.Add(navCorners[i] + Vector3.up * 1.25f);
            result.Add(to);
            return true;
        }

        internal bool PointClear(Vector3 point, int mask, float radius)
        {
            int count = Physics.OverlapSphereNonAlloc(point, radius, overlaps, mask, QueryTriggerInteraction.Ignore);
            if (count == overlaps.Length) return false;
            for (int i = 0; i < count; i++)
            {
                var c = overlaps[i];
                if (!c || IsAuditedDoor(c) || InsideOpening(point)) continue;
                return false;
            }
            return true;
        }

        private bool IgnoredTravelHit(Collider c, Vector3 hitPoint, Vector3 normal)
        {
            if (!c) return true;
            if (IsAuditedDoor(c)) return true;
            // Floors & ceilings always remain solid; only waive vertical doorway jambs inside real connected openings.
            if (Mathf.Abs(normal.y) > 0.55f) return false;
            return InsideOpening(hitPoint);
        }

        internal bool InsideOpening(Vector3 point)
        {
            for (int i = 0; i < openings.Count; i++)
                if (openings[i].Contains(point)) return true;
            return false;
        }

        private bool IsAuditedDoor(Collider c)
        {
            if (!c) return false;
            int id = c.GetInstanceID();
            if (doorCache.TryGetValue(id, out bool isDoor)) return isDoor;
            if (doorCache.Count >= 2048) doorCache.Clear();
            string path = "";
            isDoor = false;
            for (Transform node = c.transform; node != null; node = node.parent)
            {
                string name = node.name.Replace("(Clone)", "").Trim();
                if (IsAuditedDoorPath(name, path)) { isDoor = true; break; }
                path = path.Length == 0 ? name : name + "/" + path;
                if (path.Length > 260) break;
            }
            doorCache[id] = isDoor;
            return isDoor;
        }

        private static bool IsAuditedDoorPath(string root, string path)
        {
            switch (root)
            {
                case "OfficeDoor":
                case "NormalDoor":
                    return path == "DoorMesh/Cube";
                case "SteelDoorMapModel":
                case "FancyDoorMapModel":
                case "FancyDoorMapModelGlass":
                case "FancyDoorMapModelDarkWoodFrame":
                    return path == "SteelDoor (1)/DoorMesh/Cube";
                case "YellowMineDoor":
                    return path == "MineDoorFrame" || path == "MineDoorFrame/LOSBlocker"
                        || path == "MineDoorMesh/Cube" || path == "MineDoorMesh/LOSBlocker";
                case "BathroomShowerDoor":
                    return path == "ShowerDoorContainer/BathroomShowerDoor/Cube";
                case "GlassDoubleDoorsMapModel":
                    return path == "SteelDoorAnim/DoorMesh/DoorLeftTrigger" || path == "SteelDoorAnim/DoorMesh (1)/DoorRightTrigger";
                case "BigDoor":
                    return path == "BigDoorLeft" || path == "BigDoorRight" || path == "Cube"
                        || path.StartsWith("Cube.001/Colliders/Cube", StringComparison.Ordinal);
                default:
                    return false;
            }
        }
    }

    // Budgeted room-portal BFS -> NavMesh -> bounded 3D A* path planner (<= 0.8ms/frame).
    private sealed class IndoorRoutePlanner
    {
        internal enum PlanStatus { Idle, Searching, Complete, Unavailable }

        private struct Node { internal Vector3Int Cell; internal int Parent; internal float Cost, Priority; internal bool Closed; }
        private readonly struct HeapEntry
        {
            internal readonly int Index;
            internal readonly float Priority;
            internal HeapEntry(int index, float priority) { Index = index; Priority = priority; }
        }

        private const int NodeLimit = 1024;
        private const int HeapLimit = 2048;
        private static readonly Vector3Int[] Dirs = MakeDirs();

        private readonly List<Vector3> path = new(64), goals = new(32), nav = new(64), rev = new(64);
        private readonly List<IndoorWorld.Portal> tmpPortals = new(16), itinerary = new(24);
        private readonly List<int> roomQueue = new(64);
        private readonly Dictionary<int, IndoorWorld.Portal> roomParents = new();
        private readonly Dictionary<Vector3Int, int> visited = new();
        private readonly List<Node> nodes = new(NodeLimit);
        private readonly List<HeapEntry> heap = new(HeapLimit);
        private readonly Stopwatch watch = new();

        private Vector3 from, destination, start, goal;
        private Bounds legBounds;
        private float cell = 1.0f;
        private int revision = -1, roomCursor, leg, stage, navCursor, expanding = -1, neighbor;
        private bool checkedGoal;

        internal PlanStatus Status { get; private set; }

        internal void Clear()
        {
            Status = PlanStatus.Idle;
            path.Clear(); goals.Clear(); nav.Clear(); rev.Clear(); itinerary.Clear();
            roomQueue.Clear(); roomParents.Clear(); nodes.Clear(); heap.Clear(); visited.Clear();
            stage = roomCursor = leg = 0;
            expanding = -1;
        }

        internal void Request(IndoorWorld world, Vector3 startPos, Vector3 goalPos, int moveMask, float now)
        {
            Clear();
            from = startPos;
            destination = goalPos;
            revision = world.Revision;
            Status = PlanStatus.Searching;
        }

        internal void Tick(IndoorWorld world, int moveMask, float now)
        {
            if (Status != PlanStatus.Searching) return;
            if (world.Revision != revision) { Status = PlanStatus.Unavailable; return; }
            watch.Restart();
            int work = 0;
            while (Status == PlanStatus.Searching && work++ < 128 && watch.Elapsed.TotalMilliseconds < 0.8)
            {
                if (stage == 0)
                {
                    path.Add(from);
                    if (world.TryGetRoom(from, moveMask, out Tile startTile)
                        && world.TryGetRoom(destination, moveMask, out Tile goalTile))
                    {
                        int sid = startTile.GetInstanceID(), gid = goalTile.GetInstanceID();
                        if (sid == gid)
                        {
                            goals.Add(destination);
                            stage = 2;
                        }
                        else
                        {
                            roomQueue.Add(sid);
                            roomParents[sid] = default;
                            stage = 1;
                            // Store goal tile id in navCursor temporarily for BFS.
                            navCursor = gid;
                        }
                    }
                    else
                    {
                        goals.Add(destination);
                        stage = 2;
                    }
                    continue;
                }
                if (stage == 1)
                {
                    if (roomCursor == roomQueue.Count)
                    {
                        goals.Add(destination);
                        stage = 2;
                        continue;
                    }
                    int curId = roomQueue[roomCursor++];
                    if (curId == navCursor)
                    {
                        int walk = curId;
                        int startId = roomQueue[0];
                        while (walk != startId && roomParents.TryGetValue(walk, out var p))
                        {
                            itinerary.Add(p);
                            walk = p.FromId;
                        }
                        itinerary.Reverse();
                        for (int i = 0; i < itinerary.Count; i++)
                        {
                            goals.Add(itinerary[i].Entry);
                            goals.Add(itinerary[i].Center);
                            goals.Add(itinerary[i].Exit);
                        }
                        goals.Add(destination);
                        stage = 2;
                        continue;
                    }
                    world.GetPortals(curId, tmpPortals);
                    for (int i = 0; i < tmpPortals.Count; i++)
                    {
                        var p = tmpPortals[i];
                        if (!roomParents.ContainsKey(p.ToId))
                        {
                            roomParents[p.ToId] = p;
                            roomQueue.Add(p.ToId);
                        }
                    }
                    if (roomQueue.Count > 256) { goals.Add(destination); stage = 2; }
                    continue;
                }
                if (stage == 2)
                {
                    if (leg >= goals.Count) { Status = PlanStatus.Complete; break; }
                    start = path[path.Count - 1];
                    goal = goals[leg];
                    legBounds = new Bounds((start + goal) * 0.5f, Vector3.zero);
                    legBounds.Encapsulate(start);
                    legBounds.Encapsulate(goal);
                    legBounds.Expand(new Vector3(6f, 10f, 6f));
                    if (world.TravelClear(start, goal, moveMask, CameraRadius))
                    {
                        Append(goal);
                        leg++;
                        continue;
                    }
                    stage = 3;
                    continue;
                }
                if (stage == 3)
                {
                    if (world.TryGetNavRoute(start, goal, moveMask, nav) && nav.Count >= 2)
                    {
                        // String-pull verified NavMesh corners.
                        int anchor = 0;
                        bool ok = true;
                        while (anchor < nav.Count - 1)
                        {
                            int chosen = -1;
                            for (int cand = nav.Count - 1; cand > anchor; cand--)
                            {
                                if (world.TravelClear(nav[anchor], nav[cand], moveMask, CameraRadius))
                                {
                                    chosen = cand;
                                    break;
                                }
                            }
                            if (chosen < 0) { ok = false; break; }
                            Append(nav[chosen]);
                            anchor = chosen;
                        }
                        if (ok) { leg++; stage = 2; continue; }
                    }
                    StartGrid();
                    break;
                }
                if (stage == 4)
                {
                    if (expanding < 0)
                    {
                        if (heap.Count == 0) { Status = PlanStatus.Unavailable; break; }
                        var entry = Pop();
                        var node = nodes[entry.Index];
                        if (node.Closed || entry.Priority > node.Priority + 1e-4f) continue;
                        node.Closed = true;
                        nodes[entry.Index] = node;
                        expanding = entry.Index;
                        neighbor = 0;
                        checkedGoal = false;
                    }
                    var cur = nodes[expanding];
                    Vector3 pt = start + (Vector3)cur.Cell * cell;
                    if (!checkedGoal)
                    {
                        checkedGoal = true;
                        if ((pt - goal).sqrMagnitude < cell * cell * 9f)
                        {
                            if (world.TravelClear(pt, goal, moveMask, CameraRadius))
                            {
                                CompleteLeg(expanding, world, moveMask);
                                continue;
                            }
                        }
                    }
                    if (neighbor >= Dirs.Length) { expanding = -1; continue; }
                    Vector3Int off = Dirs[neighbor++];
                    Vector3Int nextCell = cur.Cell + off;
                    Vector3 nextPt = start + (Vector3)nextCell * cell;
                    if (!legBounds.Contains(nextPt)) continue;
                    float cost = cur.Cost + ((Vector3)off).magnitude * cell;
                    bool seen = visited.TryGetValue(nextCell, out int idx);
                    if (seen && cost >= nodes[idx].Cost - 1e-4f) continue;
                    if (!world.TravelClear(pt, nextPt, moveMask, CameraRadius)) continue;
                    if (!seen)
                    {
                        if (nodes.Count >= NodeLimit) { Status = PlanStatus.Unavailable; break; }
                        idx = nodes.Count;
                        nodes.Add(default);
                        visited[nextCell] = idx;
                    }
                    var rep = new Node
                    {
                        Cell = nextCell,
                        Parent = expanding,
                        Cost = cost,
                        Priority = cost + (nextPt - goal).magnitude * 1.35f
                    };
                    nodes[idx] = rep;
                    if (heap.Count >= HeapLimit) { Status = PlanStatus.Unavailable; break; }
                    Push(new HeapEntry(idx, rep.Priority));
                }
            }
            watch.Stop();
        }

        internal void CopyPath(List<Vector3> result)
        {
            result.Clear();
            if (Status == PlanStatus.Complete) result.AddRange(path);
        }

        internal void CopyReferencePath(List<Vector3> result)
        {
            result.Clear();
            result.Add(from);
            for (int i = 1; i < path.Count; i++) result.Add(path[i]);
            for (int i = leg; i < goals.Count; i++)
                if ((result[result.Count - 1] - goals[i]).sqrMagnitude > 0.0025f) result.Add(goals[i]);
            if ((result[result.Count - 1] - destination).sqrMagnitude > 0.0025f) result.Add(destination);
        }

        private void StartGrid()
        {
            cell = 1.0f;
            nodes.Clear();
            heap.Clear();
            visited.Clear();
            expanding = -1;
            stage = 4;
            var root = new Node { Cell = Vector3Int.zero, Parent = -1, Cost = 0f, Priority = (goal - start).magnitude * 1.35f };
            nodes.Add(root);
            visited[Vector3Int.zero] = 0;
            Push(new HeapEntry(0, root.Priority));
        }

        private void CompleteLeg(int index, IndoorWorld world, int moveMask)
        {
            rev.Clear();
            while (index > 0)
            {
                rev.Add(start + (Vector3)nodes[index].Cell * cell);
                index = nodes[index].Parent;
            }
            nav.Clear();
            nav.Add(start);
            for (int i = rev.Count - 1; i >= 0; i--) nav.Add(rev[i]);
            nav.Add(goal);
            int anchor = 0;
            while (anchor < nav.Count - 1)
            {
                int chosen = anchor + 1;
                for (int cand = nav.Count - 1; cand > anchor + 1; cand--)
                    if (world.TravelClear(nav[anchor], nav[cand], moveMask, CameraRadius))
                    { chosen = cand; break; }
                Append(nav[chosen]);
                anchor = chosen;
            }
            leg++;
            stage = 2;
        }

        private void Append(Vector3 p)
        {
            if (path.Count == 0 || (path[path.Count - 1] - p).sqrMagnitude > 0.0025f) path.Add(p);
        }

        private void Push(HeapEntry entry)
        {
            int child = heap.Count;
            heap.Add(entry);
            while (child > 0)
            {
                int parent = (child - 1) / 2;
                if (heap[parent].Priority <= entry.Priority) break;
                heap[child] = heap[parent];
                child = parent;
            }
            heap[child] = entry;
        }

        private HeapEntry Pop()
        {
            var res = heap[0];
            var tail = heap[heap.Count - 1];
            heap.RemoveAt(heap.Count - 1);
            if (heap.Count == 0) return res;
            int parent = 0;
            while (parent * 2 + 1 < heap.Count)
            {
                int child = parent * 2 + 1;
                if (child + 1 < heap.Count && heap[child + 1].Priority < heap[child].Priority) child++;
                if (heap[child].Priority >= tail.Priority) break;
                heap[parent] = heap[child];
                parent = child;
            }
            heap[parent] = tail;
            return res;
        }

        private static Vector3Int[] MakeDirs()
        {
            var list = new List<Vector3Int>(26);
            for (int len = 1; len <= 3; len++)
                for (int x = -1; x <= 1; x++)
                    for (int y = -1; y <= 1; y++)
                        for (int z = -1; z <= 1; z++)
                            if (x * x + y * y + z * z == len) list.Add(new Vector3Int(x, y, z));
            return list.ToArray();
        }
    }
}
