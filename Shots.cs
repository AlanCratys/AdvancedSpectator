// SPDX-License-Identifier: GPL-3.0-only
using System;
namespace AlanTeam.Watch;

internal static class Shots
{
    // Yield custom spectator posing back to vanilla during ship takeoff/departure or external camera takeovers.
    internal static bool AllowCustomSpectateCamera(
        bool deadHud, bool overrideSpectate, bool shipIsLeaving,
        bool externalSpectate, bool hasSpectateCam, bool activeIsSpectate) =>
        deadHud && !overrideSpectate && !shipIsLeaving && !externalSpectate && hasSpectateCam && activeIsSpectate;

    // Continuous speed-adaptive critically-damped vertical focus follower:
    // Gently absorbs stair/walk bob at low vertical speed (0.20s) while smoothly tightening to
    // 0.032-0.045s during fast drops, climbs, vehicles, elevators or jetpack flight — preserving
    // vertical velocity with zero hard-snap sawtooth oscillation below genuine >8m teleports.
    internal static float SmoothFocusY(
        float currentY, float targetY, ref float velocity,
        float rawVerticalSpeed, float dt, bool fastMode)
    {
        float safeDt = Math.Clamp(dt, 0f, 0.1f);
        float err = MathF.Abs(targetY - currentY);
        if (err > 8.0f)
        {
            velocity = 0f;
            return targetY;
        }
        if (safeDt <= 0f) return currentY;
        float absVy = MathF.Abs(rawVerticalSpeed);
        float speedUrgency = Unit((absVy - 1.5f) / 4.5f);
        float errUrgency = Unit((err - 0.30f) / 0.55f);
        float urgency = MathF.Max(speedUrgency, errUrgency);
        float slowResp = fastMode ? 0.045f : 0.20f;
        float fastResp = fastMode ? 0.032f : 0.045f;
        float resp = slowResp + (fastResp - slowResp) * urgency;
        float omega = 2f / Math.Max(0.025f, resp);
        float offset = currentY - targetY;
        float term = (velocity + omega * offset) * safeDt;
        float decay = MathF.Exp(-omega * safeDt);
        velocity = (velocity - omega * term) * decay;
        return targetY + (offset + term) * decay;
    }

    // Bounded shortest-arc azimuth interpolation for monotonic blends (0 -> 1):
    // Tracks the live target bearing via remaining-fraction progress without accumulating
    // multi-revolution windup when targetOffset rotates mid-blend or passes near zenith.
    internal static float AdvanceArcYaw(
        ref float curYaw, ref bool hasYaw, ref float prevProgress,
        float startYaw, float endYaw, float endHorizRadius,
        float progress, float dt, float maxDegPerSec = 260f)
    {
        float p = Unit(progress);
        float safeDt = Math.Clamp(dt, 0f, 0.1f);
        if (!hasYaw)
        {
            curYaw = startYaw;
            prevProgress = 0f;
            hasYaw = true;
        }
        float dp = p - prevProgress;
        prevProgress = p;
        if (endHorizRadius < 0.22f || dp <= 0f)
            return curYaw;

        float rem = MathF.Max(1e-4f, 1f - (p - dp));
        float frac = Unit(dp / rem);
        // Smoothly damp target bearing influence when horizontal offset is near zenith (< 0.55m).
        float horizWeight = Unit((endHorizRadius - 0.22f) / 0.33f);
        float delta = ((endYaw - curYaw + 540f) % 360f + 360f) % 360f - 180f;
        float step = delta * frac * horizWeight;
        if (safeDt > 0f && maxDegPerSec > 0f)
        {
            float cap = maxDegPerSec * safeDt;
            step = Math.Clamp(step, -cap, cap);
        }
        curYaw += step;
        return curYaw;
    }

    // Bounded shortest-arc azimuth offset for non-monotonic doorway release (no multi-turn windup).
    internal static float BoundedArcDelta(float startYaw, float endYaw) =>
        ((endYaw - startYaw + 540f) % 360f + 360f) % 360f - 180f;

    // Authoritative vehicle-area classification guard for remote spectator clients:
    // Facility / ship rooms always override stale vehicle flags; otherwise accept either an active
    // nearby vehicle (seated driver/passenger or moving cargo-bed rider) or a valid outdoor vehicle animation.
    internal static bool ShouldClassifyAsVehicle(
        bool insideFactory, bool inShip, bool inVehicleAnim,
        bool hasNearbyVehicle, bool isSeatedInVehicle, float vehicleSpeedSq)
    {
        if (insideFactory || inShip) return false;
        if (hasNearbyVehicle && (isSeatedInVehicle || inVehicleAnim || vehicleSpeedSq > 2.25f)) return true;
        return inVehicleAnim;
    }

    // Smooth distance-ramped blend-centering weight (0 when close/overhead, continuous across 0.65..1.50m)
    // so ProbeArm distance rebounds during a blend never cause a 1-frame 0->0.99 LookRotation snap.
    internal static float BlendCenterWeight(float progress, float horizDist)
    {
        float p = Unit(progress);
        float distRamp = Unit((horizDist - 0.65f) / 0.85f);
        return 4f * p * (1f - p) * distRamp;
    }

    // Smooth distance-ramped emergency cone catch-up angular rate (deg/s):
    // Eliminates the hard 1-frame snap when crossing close-distance thresholds on steep slopes.
    internal static float EmergencyConeRate(
        float errDeg, float dist, float coneDeg = 38f, float maxDegPerSec = 420f)
    {
        if (errDeg <= coneDeg || dist <= 0.45f) return 0f;
        float distBlend = Unit((dist - 0.45f) / 0.45f);
        float excessBlend = Unit((errDeg - coneDeg) / 22f);
        return maxDegPerSec * distBlend * (0.35f + 0.65f * excessBlend);
    }

    // Zenith-singularity penalty for elevated dodge candidates: steeply overhead spots
    // (horiz < dy * 0.55) cause 180-deg yaw flips when the subject walks underneath on stairs.
    internal static float ZenithPenaltyFactor(float horizDist, float verticalRise)
    {
        if (verticalRise <= 0.35f) return 1f;
        float ratio = horizDist / MathF.Max(0.05f, verticalRise);
        // ratio >= 0.60 (~59 deg pitch) -> 1.0; ratio <= 0.22 (~78 deg overhead) -> 0.25
        return 0.25f + 0.75f * Unit((ratio - 0.22f) / 0.38f);
    }

    // Picks the farthest upper cabin corner in the Mineshaft elevator (with hysteresis) so
    // the camera never traps the player in a 0.18m corner hide.
    internal static int SelectElevatorCorner(int currentCorner, float localX, float localZ)
    {
        const float cx = 0.95f, cz = 0.95f;
        float bestDistSq = -1f;
        int bestIdx = 0;
        float curDistSq = -1f;
        for (int i = 0; i < 4; i++)
        {
            float x = (i == 0 || i == 2) ? cx : -cx;
            float z = (i == 0 || i == 1) ? -cz : cz;
            float dx = x - localX, dz = z - localZ;
            float d2 = dx * dx + dz * dz;
            if (d2 > bestDistSq) { bestDistSq = d2; bestIdx = i; }
            if (i == currentCorner) curDistSq = d2;
        }
        if (currentCorner >= 0 && currentCorner < 4 && curDistSq >= 0.5625f) // >= 0.75m clearance
        {
            float curD = MathF.Sqrt(curDistSq);
            float bestD = MathF.Sqrt(bestDistSq);
            if (bestD < curD + 0.45f) return currentCorner;
        }
        return bestIdx;
    }

    internal static (float x, float y, float z) ElevatorCornerOffset(int cornerIndex) => cornerIndex switch
    {
        1 => (-0.95f, 1.85f, -0.95f),
        2 => (0.95f, 1.85f, 0.95f),
        3 => (-0.95f, 1.85f, 0.95f),
        _ => (0.95f, 1.85f, -0.95f)
    };

    // Light low-latency remote first-person yaw smoothing to filter network tick stepping
    // without feeling sluggish; snaps cleanly on >95 deg teleports/respawns.
    internal static float SmoothFirstPersonYaw(float currentYaw, float targetYaw, float dt, float rate = 28f)
    {
        float delta = ((targetYaw - currentYaw + 540f) % 360f + 360f) % 360f - 180f;
        if (MathF.Abs(delta) > 95f) return targetYaw;
        float alpha = 1f - MathF.Exp(-Math.Clamp(dt, 0f, 0.1f) * Math.Max(1f, rate));
        return currentYaw + delta * alpha;
    }

    // A wall or door may be thin along one axis. A pipe is thin along two.
    internal static bool Slender(float x, float y, float z) =>
        (x < .38f ? 1 : 0) + (y < .38f ? 1 : 0) + (z < .38f ? 1 : 0) >= 2;

    // A brief occluder or a single out-of-range sample should not move the camera.
    // Losing the subject for real or crowding the lens (< ~1.15m) takes precedence over shot length.
    // While the subject is still approaching a predictively deployed station (radialSpeed < -0.35 m/s)
    // and their look-ahead path remains clear, hold steady instead of prematurely chasing.
    // Otherwise, proactive handover triggers BEFORE the player walks behind a wall or out of range.
    internal static bool NeedsStation(float distance, float range, float blockedFor,
        float framingFor, float age, bool indoor, bool transitioning, float radialSpeed = 0f,
        float tooCloseFor = 0f, bool predictedBlocked = false, bool predictedOutOfRange = false,
        float speed = 0f)
    {
        if (distance > range * 1.45f || distance < .55f) return true;
        if (transitioning) return false;
        if (tooCloseFor >= .25f) return true;
        if (blockedFor >= .45f && age >= .80f) return true;
        if (blockedFor >= .85f) return true;
        if (radialSpeed < -.35f && distance <= range * 1.35f && !predictedBlocked) return false;
        if ((predictedBlocked || predictedOutOfRange) && speed >= 1.05f && age >= (indoor ? 1.80f : 1.60f))
            return true;
        return framingFor >= .45f && age >= (indoor ? 3.5f : 3f);
    }

    // Blends velocity heading with body facing so predictive corridor look-ahead senses sharp
    // doorway / corner turns ~0.3s earlier instead of projecting into the dead-end wall ahead.
    internal static (float x, float z) PredictHeadingBlend(
        float velX, float velZ, float speed, float faceX, float faceZ)
    {
        float fLen = MathF.Sqrt(faceX * faceX + faceZ * faceZ);
        float fx = fLen > 1e-4f ? faceX / fLen : 0f;
        float fz = fLen > 1e-4f ? faceZ / fLen : 1f;
        float vLen = MathF.Sqrt(velX * velX + velZ * velZ);
        if (vLen < 0.45f || speed < 0.55f) return (fx, fz);

        float vx = velX / vLen, vz = velZ / vLen;
        if (fLen <= 1e-4f) return (vx, vz);

        float dot = Math.Clamp(vx * fx + vz * fz, -1f, 1f);
        // Straight sprint: 82% velocity + 18% facing lead; cornering (>55 deg turn): boost facing to 55%.
        float speedTrust = Unit((speed - 0.55f) / 2.2f);
        float turnIntent = Unit((0.58f - dot) / 0.85f);
        float faceWeight = Math.Clamp((1f - speedTrust) * 0.72f + 0.18f + turnIntent * 0.40f, 0.16f, 0.78f);
        float bx = vx * (1f - faceWeight) + fx * faceWeight;
        float bz = vz * (1f - faceWeight) + fz * faceWeight;
        float bLen = MathF.Sqrt(bx * bx + bz * bz);
        return bLen > 1e-4f ? (bx / bLen, bz / bLen) : (vx, vz);
    }

    // Decides whether a fixed-monitor station change should use a smooth same-room glide or a crisp
    // CCTV-style camera cut to the newly deployed forward vantage (prevents 2.5s 34m corridor flights
    // that arrive after a sprinting subject has already passed the station).
    internal static bool ShouldCutMonitorTransition(
        float travelMeters, bool directClear, bool wasBlocked,
        float subjectSpeed, int routeWaypoints, bool indoor)
    {
        if (travelMeters <= 0.35f) return false;
        float maxDirectGlide = indoor ? 9.5f : 13.5f;
        if (directClear && travelMeters <= maxDirectGlide && !wasBlocked)
            return false;
        if (travelMeters > (indoor ? 10.5f : 15.5f))
            return true;
        if (wasBlocked && travelMeters > 4.2f)
            return true;
        if (!directClear && (routeWaypoints >= 3 || subjectSpeed >= 3.0f))
            return true;
        return !directClear && travelMeters > 6.5f;
    }

    // Hysteresis guard for proactive (non-emergency) monitor repicks so the camera never hops
    // between two nearly equivalent corners while the current shot is still clean.
    internal static bool ShouldCommitProactiveStation(
        bool emergency, float travelMeters, float candidateScore, float currentScore, bool currentPredBlocked)
    {
        if (emergency) return true;
        if (travelMeters < 3.0f) return false;
        if (currentPredBlocked && candidateScore >= currentScore + 0.45f) return true;
        return candidateScore >= currentScore + 1.65f;
    }

    // Scores a candidate fixed-monitor mount for predictive deployment:
    // Strongly favors elevated diagonal vantages AHEAD of the subject's curved corridor/next room
    // with long continuous visibility horizon, clear framing aperture (no narrow doorway keyholes
    // or steel beam occlusion), and safe lateral clearance from the subject's path (no zenith flips).
    internal static float ScorePredictiveStation(
        float dist, float minDist, float maxDist, float idealDist,
        float along, float lateral, float heightDelta,
        float speed, float visNow, float futureRunwayScore,
        bool hasWallRoom, bool hasCeilingRoom, bool isRoomCorner, bool isNextRoom,
        bool outdoorAerial = false,
        float sightClarity = 1f,
        float apertureClear = 1f,
        float minPathClearance = 3.0f,
        bool isJunctionCorner = false)
    {
        if (dist < minDist || dist > maxDist || visNow < .70f) return float.NegativeInfinity;
        float horiz = MathF.Sqrt(along * along + lateral * lateral);
        float aheadCos = horiz > .05f ? along / horiz : 0f;
        float moveWeight = Unit((speed - .55f) / 1.45f);

        float score = visNow * 2.0f + futureRunwayScore * 1.15f;

        // Penalize railing/truss/mesh clutter on sightMask and doorway-keyhole / beam-edge framing.
        float safeSight = Unit(sightClarity);
        float safeAperture = Unit(apertureClear);
        score += 0.90f * safeSight - 2.10f * (1f - safeSight);
        if (safeAperture < 0.85f)
            score -= 3.10f * Unit((0.85f - safeAperture) / 0.85f);

        if (moveWeight > 0f)
        {
            // With crisp CCTV cuts on long transitions, stations land immediately ready ahead of
            // the subject: favor 4.5..13 m ahead so one steady shot spans approach -> pass -> recede.
            float leadFloor = Math.Clamp(speed * .60f, 1.4f, 4.2f);
            if (along > 1.2f)
            {
                // Diagonal front-quarter establishing angle (roughly 15..60 deg off travel axis).
                float forwardFactor = Unit(aheadCos / .65f) * (1f - .28f * Unit((aheadCos - .93f) / .07f));
                float latFloor = outdoorAerial ? 1.85f : .75f;
                float latSpan = outdoorAerial ? 2.15f : .95f;
                float lateralFactor = Unit((lateral - latFloor) / latSpan);
                float leadDepth = Unit((along - leadFloor * .45f) / MathF.Max(3.5f, leadFloor * 1.35f));
                score += moveWeight * (1.35f + 2.55f * leadDepth) * forwardFactor * lateralFactor;
                if (isNextRoom && along > 2.2f) score += moveWeight * 1.35f;
            }
            if (along > 0f && along < 3.8f && lateral < 1.10f)
            {
                // Avoid placing directly above/ahead of the player's nose where they walk straight underneath.
                score -= moveWeight * 2.55f;
            }
            if (outdoorAerial && along > 0f && lateral < 2.2f)
            {
                // Keep outdoor aerial mounts off the sprint centerline so fast runners sweep across frame
                // diagonally instead of passing directly underneath the gimbal.
                score -= moveWeight * 2.2f * (1f - Unit(lateral / 2.2f));
            }
            if (along < -.5f)
            {
                // Penalize trailing stations that the subject is already walking away from.
                score -= moveWeight * 2.35f * Unit((-aheadCos - .10f) / .80f);
            }

            // Enforce lateral clearance away from the predicted travel polyline so runners never
            // blitz directly underneath the lens (eliminates 0.6m close-ups and 130 deg zenith flips).
            float safeClear = outdoorAerial ? 2.60f : 1.35f;
            if (minPathClearance < safeClear)
            {
                float deficit = Unit((safeClear - minPathClearance) / MathF.Max(0.45f, safeClear - 0.35f));
                score -= moveWeight * 3.15f * deficit;
            }
        }
        else if (dist < (outdoorAerial ? 3.0f : 2.1f))
        {
            score -= 1.25f * Unit(((outdoorAerial ? 3.0f : 2.1f) - dist) / 1.0f);
        }

        float targetIdeal = idealDist * (0.72f + 0.28f * moveWeight);
        float distFit = 1f - Unit(MathF.Abs(dist - targetIdeal) / MathF.Max(2.5f, maxDist * .65f));
        score += 1.4f * distFit;

        float elev = heightDelta / MathF.Max(1.0f, dist);
        float elevFit = 1f - Unit(MathF.Abs(elev - .26f) / .34f);
        score += 1.1f * elevFit;
        if (heightDelta < .15f) score -= 1.2f;

        if (isJunctionCorner) score += 1.35f * (0.40f + 0.60f * moveWeight);
        if (hasWallRoom) score += .65f;
        if (hasCeilingRoom) score += .45f;
        if (isRoomCorner) score += .45f;
        return score;
    }

    // Distance-, geometry-, and aim-lag-safe glide speed during monitor station transitions:
    // Uses true transverse angular velocity omega = (v * sinTheta) / r so the relocating monitor
    // briskly overtakes a sprinting player along hallways (~0.7..1.0 s relocations, keeping still% high),
    // while smoothly throttling if aimLagDeg grows during an overhead pass so the player never exits frame.
    internal static float PredictiveGlideSpeed(float remainingMeters, float distToSubject,
        float totalLength, float transverseSin = 1f, float aimLagDeg = 0f)
    {
        if (remainingMeters <= .02f) return 0f;
        float cruise = Math.Clamp(14.5f + totalLength * .45f, 14.5f, 22.0f);
        float brake = MathF.Sqrt(2f * 36f * remainingMeters);
        float effSin = Math.Clamp(transverseSin, .25f, 1.0f);
        float minOvertake = remainingMeters > 1.2f ? 8.5f : 3.2f;
        float angularSafe = Math.Clamp((MathF.Max(1.0f, distToSubject) * 2.85f) / effSin, minOvertake, cruise);
        float lagScale = 1f - .84f * Unit((aimLagDeg - 10f) / 13f);
        return MathF.Min(cruise, MathF.Min(brake, angularSafe)) * lagScale;
    }

    internal static float StationSeconds(float length) => Math.Clamp(.58f + length * .105f, .58f, 1.72f);
    // Filter brief speed spikes without delaying hard stops at a portal.
    internal static float RouteSpeed(float current, float requested, float dt)
    {
        float rate = requested < current ? 9f : 5f;
        return current + (requested - current) * (1f - MathF.Exp(-rate * Math.Max(dt, 0f)));
    }

    internal static float PanCap(bool fixedCamera, float urgency) =>
        (fixedCamera ? 85f : 112f) + (fixedCamera ? 35f : 53f) * Unit(urgency);

    internal const float ArrivalDuration = 1.55f;
    internal static float ArrivalWeight(float elapsed)
    {
        float t = Unit(elapsed / ArrivalDuration);
        return t < .5f ? 1f - SmootherStep(t) : SmootherStep(1f - t);
    }

    // StationTravel peaks at 1.25 times the average angular speed.
    internal static float IndoorBlendSeconds(float minimum, float degrees, float travel = 0f) =>
        Math.Max(minimum, 1.25f * Math.Max(degrees / 135f, travel / 10f));

    // Limit the requested boom angle before the position servo. A trail that
    // doubles back on itself can reverse direction in a single network update.
    internal static float BoomTurn(float delta, float speed, float dt)
    {
        float limit = (112f + 58f * Unit((speed - 3f) / 4f)) * Math.Max(0f, dt);
        return Math.Clamp(delta, -limit, limit);
    }

    internal static float FollowPanRate(float speed, float urgency)
    {
        float cruise = 15f - 4f * SmootherStep((speed - 3.5f) / 3.5f);
        return cruise + (27f - cruise) * Unit(urgency);
    }

    // Integral of smoothstep ramps, with a constant-speed middle.
    // Zero acceleration at both joins and a peak of 1.25 times mean speed.
    internal static float StationTravel(float t)
    {
        t = Unit(t);
        bool reverse = t > .5f;
        float s = reverse ? 1-t : t;
        const float ramp = .2f;
        float u = s/ramp;
        float x = (s < ramp ? ramp*u*u*u*(1-.5f*u) : s-.5f*ramp)/(1-ramp);
        return reverse ? 1-x : x;
    }
    internal static int Cycle(int value,int delta,int count) => ((value+delta)%count+count)%count;
    internal static int Columns(int n) => n<=6 ? 1 : n<=14 ? 2 : n<=21 ? 3 : n<=32 ? 4 : 5;
    internal static float Unit(float t) => Math.Max(0,Math.Min(1,t));
    internal static float Pop(float t) => 1-MathF.Pow(1-Unit(t),3);
    internal static float SmootherStep(float t){t=Unit(t);return t*t*t*(t*(t*6f-15f)+10f);}
    internal static float GradeTime(float seconds) => Unit((seconds-6.92f)/.32f);

    internal static float ClampZoom(float current,float scrollDelta,float min=0.7f,float max=1.8f)
    {
        float clamped=Math.Clamp(current,min,max);
        if(MathF.Abs(scrollDelta)<0.01f)return clamped;
        float step=scrollDelta>0f ? -0.1f : 0.1f;
        return Math.Clamp(MathF.Round((clamped+step)*100f)/100f,min,max);
    }

    internal static float AsymmetricAlpha(float currentDist,float targetDist,float dt,float pullInRate=30f,float easeOutRate=3.4f)
    {
        float safeDt=Math.Max(0f,dt);
        float rate=targetDist<currentDist ? pullInRate : easeOutRate;
        return 1f-MathF.Exp(-safeDt*rate);
    }

    internal static float SmoothAngleDelta(float current,float target,float dt,float rate)
    {
        float delta=((target-current+540f)%360f+360f)%360f-180f;
        float alpha=1f-MathF.Exp(-Math.Max(0f,dt)*Math.Max(0f,rate));
        return current+delta*alpha;
    }

    internal static float ContextScale(bool inside,bool inShip,bool inVehicle) =>
        inVehicle ? 1.55f : inShip ? 0.72f : inside ? 1.0f : 1.35f;

    internal static float ClampPitchJump(float currentPitch,float targetPitch,float maxStepDeg)
    {
        float delta=((targetPitch-currentPitch+540f)%360f+360f)%360f-180f;
        float clamped=Math.Clamp(delta,-Math.Abs(maxStepDeg),Math.Abs(maxStepDeg));
        return currentPitch+clamped;
    }

    internal static float TrailBlendWeight(float dist,float minDist=0.6f,float maxDist=1.5f)
    {
        if(maxDist<=minDist)return dist>=maxDist ? 1f : 0f;
        return SmootherStep((dist-minDist)/(maxDist-minDist));
    }

    internal static float SpringDamp(float current,float target,ref float velocity,float dt,float response)
    {
        float safeDt=Math.Clamp(dt,0f,0.1f);
        if(safeDt<=0f)return current;
        float omega=2f/Math.Max(0.04f,response);
        float offset=current-target;
        float term=(velocity+omega*offset)*safeDt;
        float decay=MathF.Exp(-omega*safeDt);
        velocity=(velocity-omega*term)*decay;
        return target+(offset+term)*decay;
    }

    internal static (float distScale,float heightOffset) PostureFramingScale(bool sprinting,bool crouching) =>
        crouching ? (0.76f,-0.24f) : sprinting ? (1.18f,0.12f) : (1.0f,0f);

    internal static float ResponseMultiplier(int tier) => tier switch {
        <= 0 => 0.65f,
        >= 2 => 1.45f,
        _ => 1.0f
    };

    internal static (float yaw,float pitch,float roll) UprightLookAngles(
        float curYaw,float curPitch,float curRoll,
        float dx,float dy,float dz,
        float dt,float response,float maxDegPerSec)
    {
        float safeDt=Math.Clamp(dt,0f,0.1f);
        float lenSq=dx*dx+dy*dy+dz*dz;
        if(safeDt<=0f || lenSq<1e-6f)return (curYaw,curPitch,curRoll);
        float invLen=1f/MathF.Sqrt(lenSq);
        float nx=dx*invLen,ny=dy*invLen,nz=dz*invLen;
        float flat=MathF.Sqrt(nx*nx+nz*nz);
        float targetYaw=flat>1e-4f ? MathF.Atan2(nx,nz)*(180f/MathF.PI) : curYaw;
        float targetPitch=Math.Clamp(-MathF.Atan2(ny,flat)*(180f/MathF.PI),-84f,84f);

        float dYaw=((targetYaw-curYaw+540f)%360f+360f)%360f-180f;
        float dPitch=targetPitch-curPitch;
        if(MathF.Abs(dYaw) < .8f) dYaw = 0f;
        if(MathF.Abs(dPitch) < 1.1f) dPitch = 0f;
        float dRoll=-curRoll;
        float alpha=1f-MathF.Exp(-safeDt/Math.Max(0.03f,response));
        float stepYaw=dYaw*alpha,stepPitch=dPitch*alpha,stepRoll=dRoll*MathF.Min(1f,alpha*1.5f);

        float maxStep=Math.Max(15f,maxDegPerSec)*safeDt;
        float mag=MathF.Sqrt(stepYaw*stepYaw+stepPitch*stepPitch+stepRoll*stepRoll);
        if(mag>maxStep)
        {
            float s=maxStep/mag;
            stepYaw*=s;stepPitch*=s;stepRoll*=s;
        }
        return (curYaw+stepYaw,Math.Clamp(curPitch+stepPitch,-84f,84f),curRoll+stepRoll);
    }

    // Subject scale normalization for player-scaling mods (e.g. HostRandomSize / FunProportions).
    // Standard 1.0x players map identically to 1.0f with zero behavior change.
    internal static float SubjectHeightScale(float lossyScaleY) =>
        float.IsFinite(lossyScaleY) && lossyScaleY > 0.05f ? Math.Clamp(lossyScaleY, 0.35f, 2.2f) : 1f;

    internal static float SubjectWidthScale(float lossyScaleX, float lossyScaleZ)
    {
        float x = float.IsFinite(lossyScaleX) ? MathF.Abs(lossyScaleX) : 1f;
        float z = float.IsFinite(lossyScaleZ) ? MathF.Abs(lossyScaleZ) : 1f;
        float m = MathF.Max(x, z);
        return m > 0.05f ? Math.Clamp(m, 0.35f, 2.2f) : 1f;
    }

    internal static float ScaleFollowDistance(float baseDist, float heightScale) =>
        baseDist * Math.Clamp(1f + (heightScale - 1f) * 0.60f, 0.60f, 1.45f);

    internal static float ScaleFollowHeight(float baseHeight, float heightScale) =>
        baseHeight * Math.Clamp(1f + (heightScale - 1f) * 0.70f, 0.50f, 1.50f);

    internal static float ScaleHideRadius(float baseRadius, float widthScale, float heightScale)
    {
        float s = MathF.Max(widthScale, heightScale);
        float mult = Math.Clamp(1f + (s - 1f) * 0.75f, 0.48f, 1.55f);
        return Math.Clamp(baseRadius * mult, 0.24f, 1.65f);
    }

    // Adaptive off-screen LocalReveal RenderTexture size: half linear resolution (25% pixel area)
    // matching the main screen aspect ratio, 4px-aligned, capped at 1280x720 (e.g. 1080p -> 960x540,
    // 1440p/4K -> 1280x720, vanilla 860x520 -> 432x260) for crisp center framing at minimal GPU cost.
    internal static (int width, int height) DetailTextureSize(int sourceWidth, int sourceHeight)
    {
        if (sourceWidth <= 0 || sourceHeight <= 0) return (480, 272);
        float w = sourceWidth * 0.5f;
        float h = sourceHeight * 0.5f;
        float capScale = MathF.Min(1f, MathF.Min(1280f / MathF.Max(1f, w), 720f / MathF.Max(1f, h)));
        w *= capScale;
        h *= capScale;
        int iw = Math.Clamp(((int)MathF.Round(w) + 2) / 4 * 4, Math.Min(320, sourceWidth), 1280);
        int ih = Math.Clamp(((int)MathF.Round(h) + 2) / 4 * 4, Math.Min(240, sourceHeight), 720);
        return (Math.Max(64, iw), Math.Max(64, ih));
    }

    internal static bool IsEffectivelyInsideFacility(
        bool flagInsideFactory,
        bool inHangarShipRoom,
        bool insideDungeonTile,
        float posY,
        bool hasDungeon)
    {
        if (inHangarShipRoom) return false;
        if (flagInsideFactory) return true;
        if (insideDungeonTile) return true;
        return hasDungeon && float.IsFinite(posY) && posY < -80f;
    }

    internal static string FormatKeyName(string name)
    {
        if(string.IsNullOrWhiteSpace(name) || name=="None")return "-";
        if(name.StartsWith("Digit",StringComparison.Ordinal) && name.Length==6)return name.Substring(5);
        if(name.StartsWith("Numpad",StringComparison.Ordinal) && name.Length==7)return "Num"+name.Substring(6);
        return name switch {
            "LeftArrow" => "←",
            "RightArrow" => "→",
            "UpArrow" => "↑",
            "DownArrow" => "↓",
            "LeftBracket" => "[",
            "RightBracket" => "]",
            "Comma" => ",",
            "Period" => ".",
            "Slash" => "/",
            "Backslash" => "\\",
            "Semicolon" => ";",
            "Quote" => "'",
            "Minus" => "-",
            "Equals" => "=",
            "Backquote" => "`",
            "Escape" => "Esc",
            "Backspace" => "Bksp",
            "NumpadEnter" => "Enter",
            "LeftShift" => "LShift",
            "RightShift" => "RShift",
            "LeftCtrl" => "LCtrl",
            "RightCtrl" => "RCtrl",
            "LeftAlt" => "LAlt",
            "RightAlt" => "RAlt",
            _ => name
        };
    }

    // Player-local rails, in metres. One lap takes 24 seconds.
    internal static (float x,float y,float z) Rail(int index,float seconds)
    {
        float t=seconds*(MathF.PI/12), a=MathF.Sin(t), b=MathF.Cos(t);
        return index switch {
            0 => (3.2f*a,1.8f+.6f*a,-3.2f*b),
            1 => (2.7f,1.25f+.2f*b,2*a),
            2 => (-2.7f,1.55f-.3f*b,-2*a),
            3 => (.48f,1.65f,-1.85f),
            4 => (.75f*a,1.45f,3.3f+.5f*b),
            5 => (1.2f*a,3.9f+2.4f*b,-3.7f),
            6 => (3.8f*b,4.5f,3.8f*a),
            7 => (a*1.8f,.42f,-2.2f-.7f*b),
            8 => (-.55f,1.36f,2.6f+1.35f*b),
            9 => (3.1f*a,1.7f+a,-2.2f-Math.Abs(b)),
            10 => (0,1.28f,-4.4f),
            _ => (0,1.55f,-2.6f)
        };
    }
}
