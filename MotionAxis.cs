// SPDX-License-Identifier: GPL-3.0-only
using System;
namespace AlanTeam.Watch;

// Bound each stage before integration so a distant target cannot wind up the servo.
// Integrate on a short clock so frame rate changes do not alter the braking curve.
internal struct MotionAxis
{
    internal float Velocity, Acceleration;
    internal float Travel(float error, float dt, float frequency, float maxJerk)
    {
        if (dt <= 0) return 0;
        int count = Math.Max(1, (int)MathF.Ceiling(dt * 240));
        float h = dt / count, x = 0;
        for (int i = 0; i < count; i++)
        {
            float topSpeed = .006f * maxJerk;
            float thrust = .028f * maxJerk;
            float request = Math.Clamp((error - x) * frequency / 3, -topSpeed, topSpeed);
            float desired = Math.Clamp(frequency * (request - Velocity), -thrust, thrust);
            float jerk = 3 * frequency * (desired - Acceleration);
            jerk = Math.Clamp(jerk, -maxJerk, maxJerk);
            x += h * (Velocity + h * (Acceleration * .5f + h * jerk / 6));
            Velocity += h * (Acceleration + .5f * h * jerk);
            Acceleration += h * jerk;
        }
        return x;
    }

    internal static float Outside(float error, float band) =>
        error > band ? error - band : error < -band ? error + band : 0;
}

// World-space temporary mouse look for F1 tracking with micro-jitter rejection and fast recenter.
// Never feeds manual rotation back into route planning, and never stacks stale relative offsets
// onto a turning auto-camera. When the user releases the mouse, smoothly steers directly back
// onto the live automatic aim pointing at the watched player.
internal struct RouteLook
{
    internal const float IdleSeconds = 0.75f;
    internal const float UrgentIdleSeconds = 0.35f;
    internal const float Sensitivity = 0.12f;
    internal const float JitterThresholdDeg = 0.45f;
    internal const float JitterDrainPerSec = 2.0f;

    private bool active, returning;
    private float worldYaw, worldPitch;
    private float idle, turnBucket;

    internal bool IsActive => active;
    internal bool IsReturning => active && returning;

    internal void Reset()
    {
        active = false;
        returning = false;
        idle = 0f;
        turnBucket = 0f;
    }

    // Legacy compatibility helpers (preserved cleanly for external callers/tests).
    internal void Turn(float dx, float dy) => Input(dx, dy, worldYaw, worldPitch, 0f);
    internal void Tick(float dt) => Evaluate(0f, 0f, dt, 1f);
    internal (float yaw, float pitch) Offset => active ? (DeltaAngle(0f, worldYaw), worldPitch) : (0f, 0f);

    internal void Input(float dx, float dy, float currentRenderedYaw, float currentRenderedPitch, float dt)
    {
        float dYaw = dx * Sensitivity;
        float dPitch = -dy * Sensitivity;
        float mag = MathF.Sqrt(dYaw * dYaw + dPitch * dPitch);
        if (mag <= 1e-4f) return;

        turnBucket = MathF.Min(JitterThresholdDeg * 1.5f, turnBucket + mag);
        // Active manual panning responds immediately; idle / returning state rejects resting-hand tremor.
        bool deliberate = (active && !returning)
            ? (mag > 0.08f || turnBucket > JitterThresholdDeg)
            : (mag > 0.35f || turnBucket > JitterThresholdDeg);
        if (!deliberate) return;

        if (!active)
        {
            worldYaw = WrapYaw(currentRenderedYaw);
            worldPitch = Math.Clamp(currentRenderedPitch, -82f, 82f);
            active = true;
        }
        returning = false;
        idle = 0f;
        turnBucket = 0f;
        worldYaw = WrapYaw(worldYaw + dYaw);
        worldPitch = Math.Clamp(worldPitch + dPitch, -82f, 82f);
    }

    internal (float yaw, float pitch) Evaluate(float autoYaw, float autoPitch, float dt, float responseScale = 1f)
    {
        float safeAutoYaw = WrapYaw(autoYaw);
        float safeAutoPitch = Math.Clamp(autoPitch, -82f, 82f);
        float safeDt = Math.Clamp(dt, 0f, 0.1f);
        if (safeDt > 0f)
            turnBucket = MathF.Max(0f, turnBucket - safeDt * JitterDrainPerSec);
        if (!active) return (safeAutoYaw, safeAutoPitch);

        if (safeDt > 0f)
            idle += safeDt;

        float errY = DeltaAngle(worldYaw, safeAutoYaw);
        float errP = safeAutoPitch - worldPitch;
        float errMag = MathF.Sqrt(errY * errY + errP * errP);
        if (errMag <= 0.15f && returning)
        {
            Reset();
            return (safeAutoYaw, safeAutoPitch);
        }

        // Return even sooner if the watched teammate moved far off-axis while the viewer glanced away.
        float wait = errMag > 42f ? UrgentIdleSeconds : IdleSeconds;
        if (idle >= wait && safeDt > 0f)
        {
            returning = true;
            float ramp = SmoothStep(0f, 0.24f, idle - wait);
            float resp = MathF.Sqrt(Math.Max(0.35f, responseScale));
            float tau = 0.18f / resp;
            float alpha = 1f - MathF.Exp(-safeDt * MathF.Max(0.10f, ramp) / tau);
            // Guarantee finite-time closure even when autoYaw is moving with a running teammate.
            float minClose = 45f * ramp * resp * safeDt;
            float moveMag = MathF.Min(errMag, MathF.Max(errMag * alpha, minClose));
            moveMag = MathF.Min(moveMag, 340f * resp * safeDt);
            if (errMag > 1e-5f)
            {
                float s = moveMag / errMag;
                worldYaw = WrapYaw(worldYaw + errY * s);
                worldPitch = Math.Clamp(worldPitch + errP * s, -82f, 82f);
            }

            float remY = DeltaAngle(worldYaw, safeAutoYaw);
            float remP = safeAutoPitch - worldPitch;
            if (remY * remY + remP * remP <= 0.04f)
            {
                Reset();
                return (safeAutoYaw, safeAutoPitch);
            }
        }
        return (worldYaw, worldPitch);
    }

    private static float WrapYaw(float y) => ((y % 360f) + 360f) % 360f;
    private static float DeltaAngle(float cur, float target) => ((target - cur + 540f) % 360f) - 180f;
    private static float SmoothStep(float e0, float e1, float x)
    {
        if (MathF.Abs(e1 - e0) < 1e-6f) return x < e0 ? 0f : 1f;
        float t = Math.Clamp((x - e0) / (e1 - e0), 0f, 1f);
        return t * t * (3f - 2f * t);
    }
}

// Standard Cinemachine-style Composer gimbal (calibrated after Enhanced-Spectator's MonitorAgentCameraRig):
// - Zero velocity lookahead (eliminates stop/reversal overshoot).
// - Persistent deadzone-clamped aim goal (2.5% H / 3.8% V half-screen) so deadzone entry never causes
//   velocity carry-over or bounce.
// - Strictly monotonic no-overshoot critically-damped pan/tilt (0.14s yaw / 0.20s pitch) with
//   C1-smooth acceleration and mathematically 0.000 deg overshoot at 15/30/60/144 Hz.
// - Autonomous idle recentering eases cleanly into dead-center without timing out off-center.
internal struct SoftZoneGimbal
{
    private const float Rad2Deg = 57.2957795f;
    private const float Deg2Rad = 0.0174532925f;

    internal float Yaw, Pitch, YawRate, PitchRate;
    private float goalYaw, goalPitch;
    private bool initialized, settled;

    internal void Reset()
    {
        initialized = false;
        settled = false;
        YawRate = 0f;
        PitchRate = 0f;
    }

    internal void Reset(float yaw, float pitch, float trendX, float trendY, float trendZ)
    {
        Yaw = goalYaw = WrapYaw(yaw);
        Pitch = goalPitch = Math.Clamp(pitch, -76f, 76f);
        YawRate = 0f;
        PitchRate = 0f;
        settled = false;
        initialized = true;
    }

    internal (float yaw, float pitch) Step(
        float camX, float camY, float camZ,
        float chestX, float chestY, float chestZ,
        float leadX, float leadY, float leadZ,
        float aimX, float aimY, float aimZ,
        float stillTime, float fovDeg, float aspect, float dt, float responseScale,
        float subjectSpeed = float.PositiveInfinity)
    {
        dt = Math.Clamp(dt, 1e-4f, 0.09f);
        float resp = MathF.Sqrt(Math.Max(0.25f, responseScale));
        float dx = chestX - camX, dy = chestY - camY, dz = chestZ - camZ;
        if (!initialized)
        {
            LookAngles(dx, dy, dz, 0f, 0f, out float y0, out float p0);
            Reset(y0, p0, dx, dy, dz);
        }

        if (stillTime < 0.20f) settled = false;

        float tanV = MathF.Tan(fovDeg * 0.5f * Deg2Rad);
        float tanH = tanV * MathF.Max(0.5f, aspect);

        // Shrink deadzone smoothly once the subject pauses so framing always settles cleanly to center.
        float recenterT = SmoothStep(0.45f, 1.15f, stillTime);
        float deadFracH = Lerp(0.025f, 0.008f, recenterT);
        float deadFracV = Lerp(0.038f, 0.010f, recenterT);

        // Evaluate deadzone relative to persistent (goalYaw, goalPitch) — exact zero-lookahead
        // Cinemachine Composer semantics so goalYaw/goalPitch stays monotonic and never snaps
        // back to current Yaw when entering the deadzone.
        Basis(goalYaw, goalPitch, out float grx, out float gry, out float grz,
              out float gux, out float guy, out float guz,
              out float gfx, out float gfy, out float gfz);

        ComputeError(dx, dy, dz, goalYaw, goalPitch,
            grx, gry, grz, gux, guy, guz, gfx, gfy, gfz,
            tanH, tanV, deadFracH, deadFracV,
            out float goalStepYaw, out float goalStepPitch, out float rawAngX, out float rawAngY,
            out float horizW, out float gcz, out bool extremeAngle);

        goalYaw = WrapYaw(goalYaw + goalStepYaw);
        goalPitch = Math.Clamp(goalPitch + goalStepPitch, -76f, 76f);

        float remGoalYaw = DeltaAngle(Yaw, goalYaw);
        float remGoalPitch = goalPitch - Pitch;

        // If settled near dead-center while still, lock strictly to 0.00 deg/s to avoid micro-creep.
        if (stillTime >= 0.90f && !extremeAngle
            && MathF.Abs(goalStepYaw) < 0.04f && MathF.Abs(goalStepPitch) < 0.04f
            && MathF.Abs(remGoalYaw) < 0.05f && MathF.Abs(remGoalPitch) < 0.05f)
        {
            settled = true;
        }
        else if (MathF.Abs(goalStepYaw) > 0.16f || MathF.Abs(goalStepPitch) > 0.16f
            || MathF.Abs(remGoalYaw) > 0.18f || MathF.Abs(remGoalPitch) > 0.18f || extremeAngle)
        {
            settled = false;
        }

        if (settled)
        {
            YawRate = 0f;
            PitchRate = 0f;
            return (Yaw, Pitch);
        }

        // Critically-damped monotonic pan/tilt with mathematically 0.000 deg overshoot.
        float smoothYaw = (stillTime >= 0.45f && MathF.Abs(rawAngX) < 10f ? 0.24f : 0.14f) / resp;
        float smoothPitch = (stillTime >= 0.45f && MathF.Abs(rawAngY) < 8f ? 0.28f : 0.20f) / resp;
        float maxYawSpeed = (extremeAngle ? 290f : 240f) * resp;
        float maxPitchSpeed = (extremeAngle ? 200f : 170f) * resp;

        float candYaw = DampAngleNoOvershoot(Yaw, goalYaw, ref YawRate, smoothYaw, maxYawSpeed, dt);
        float candPitch = DampLinearNoOvershoot(Pitch, goalPitch, ref PitchRate, smoothPitch, maxPitchSpeed, dt);

        // Soft outer framing guard folded BEFORE the unified per-frame step cap so fast sprints stay
        // centered without ever overshooting past goalYaw/goalPitch or stacking uncapped jumps.
        if (!extremeAngle && gcz > 0.4f)
        {
            Basis(candYaw, candPitch, out float rx, out float ry, out float rz,
                  out float ux, out float uy, out float uz,
                  out float fx, out float fy, out float fz);
            float cx = dx * rx + dy * ry + dz * rz;
            float cy = dx * ux + dy * uy + dz * uz;
            float cz2 = dx * fx + dy * fy + dz * fz;
            if (cz2 > 0.25f)
            {
                float postX = MathF.Atan2(cx, cz2) * Rad2Deg;
                float postY = -MathF.Atan2(cy, cz2) * Rad2Deg;
                float maxOffH = MathF.Min(16f, MathF.Atan(0.52f * tanH) * Rad2Deg);
                float maxOffV = MathF.Min(13f, MathF.Atan(0.46f * tanV) * Rad2Deg);
                float guardX = MotionAxis.Outside(postX, maxOffH) * horizW;
                float guardY = MotionAxis.Outside(postY, maxOffV);
                if (MathF.Abs(guardX) > 0.01f)
                {
                    float toGoalX = DeltaAngle(candYaw, goalYaw);
                    if (toGoalX * guardX > 0f)
                    {
                        float nudgeX = Math.Clamp(guardX, -MathF.Abs(toGoalX), MathF.Abs(toGoalX));
                        candYaw = WrapYaw(candYaw + Math.Clamp(nudgeX, -3.2f, 3.2f));
                    }
                }
                if (MathF.Abs(guardY) > 0.01f)
                {
                    float toGoalY = goalPitch - candPitch;
                    if (toGoalY * guardY > 0f)
                    {
                        float nudgeY = Math.Clamp(guardY, -MathF.Abs(toGoalY), MathF.Abs(toGoalY));
                        candPitch = Math.Clamp(candPitch + Math.Clamp(nudgeY, -2.6f, 2.6f), -76f, 76f);
                    }
                }
            }
        }

        // Single unified per-frame bounded step (prevents 30Hz hitch spikes > 7 deg/frame) with anti-windup.
        float dYaw = DeltaAngle(Yaw, candYaw);
        float dPitch = candPitch - Pitch;
        float bigErr = MathF.Max(MathF.Abs(remGoalYaw), MathF.Abs(remGoalPitch));
        float recovery = SmoothStep(12f, 34f, bigErr);
        float maxStep = MathF.Min(5.2f + 1.6f * recovery, (195f + 85f * recovery) * resp * dt);
        float stepMag = MathF.Sqrt(dYaw * dYaw + dPitch * dPitch);
        if (stepMag > maxStep && stepMag > 1e-5f)
        {
            float s = maxStep / stepMag;
            dYaw *= s;
            dPitch *= s;
            YawRate = dYaw / dt;
            PitchRate = dPitch / dt;
        }

        Yaw = WrapYaw(Yaw + dYaw);
        Pitch = Math.Clamp(Pitch + dPitch, -76f, 76f);
        return (Yaw, Pitch);
    }

    // Strictly monotonic critically-damped angular follower:
    // Clamping velocity inside the critical braking envelope [0, omega * diff] guarantees
    // smooth C1 acceleration/deceleration AND mathematically 0.000 deg overshoot even when
    // the target stops abruptly, enters a deadzone, or reverses direction.
    internal static float DampAngleNoOvershoot(
        float current, float target, ref float velocity,
        float smoothTime, float maxSpeed, float dt)
    {
        dt = Math.Clamp(dt, 0f, 0.1f);
        if (dt <= 0f) return WrapYaw(current);
        float diff = DeltaAngle(current, target);
        if (MathF.Abs(diff) <= 1e-4f)
        {
            velocity = 0f;
            return WrapYaw(target);
        }

        float omega = 2f / MathF.Max(0.02f, smoothTime);
        float vMax = MathF.Min(maxSpeed, omega * MathF.Abs(diff));
        velocity = diff > 0f ? Math.Clamp(velocity, 0f, vMax) : Math.Clamp(velocity, -vMax, 0f);

        float e0 = -diff;
        float temp = (velocity + omega * e0) * dt;
        float exp = MathF.Exp(-omega * dt);
        velocity = (velocity - omega * temp) * exp;
        float nextOffset = (e0 + temp) * exp;
        if (e0 * nextOffset <= 0f)
        {
            velocity = 0f;
            return WrapYaw(target);
        }
        return WrapYaw(target + nextOffset);
    }

    internal static float DampLinearNoOvershoot(
        float current, float target, ref float velocity,
        float smoothTime, float maxSpeed, float dt)
    {
        dt = Math.Clamp(dt, 0f, 0.1f);
        if (dt <= 0f) return current;
        float diff = target - current;
        if (MathF.Abs(diff) <= 1e-4f)
        {
            velocity = 0f;
            return target;
        }

        float omega = 2f / MathF.Max(0.02f, smoothTime);
        float vMax = MathF.Min(maxSpeed, omega * MathF.Abs(diff));
        velocity = diff > 0f ? Math.Clamp(velocity, 0f, vMax) : Math.Clamp(velocity, -vMax, 0f);

        float e0 = -diff;
        float temp = (velocity + omega * e0) * dt;
        float exp = MathF.Exp(-omega * dt);
        velocity = (velocity - omega * temp) * exp;
        float nextOffset = (e0 + temp) * exp;
        if (e0 * nextOffset <= 0f)
        {
            velocity = 0f;
            return target;
        }
        return target + nextOffset;
    }

    private static void ComputeError(
        float dx, float dy, float dz, float refYaw, float refPitch,
        float rx, float ry, float rz,
        float ux, float uy, float uz,
        float fx, float fy, float fz,
        float tanH, float tanV, float deadFracH, float deadFracV,
        out float errYaw, out float errPitch, out float angX, out float angY,
        out float horizW, out float cz, out bool extremeAngle)
    {
        float flatD = MathF.Sqrt(dx * dx + dz * dz);
        horizW = SmoothStep(0.28f, 1.10f, flatD);
        float cx = dx * rx + dy * ry + dz * rz;
        float cy = dx * ux + dy * uy + dz * uz;
        cz = dx * fx + dy * fy + dz * fz;

        LookAngles(dx, dy, dz, refYaw, refPitch, out float ty, out float tp);
        float trueYawDiff = DeltaAngle(refYaw, ty);

        // Behind camera or crossed overhead past 75 deg off-azimuth: steer directly in world angles
        // so pitch never pins over zenith and steep descending spirals never lose the player off bottom.
        if (cz <= 0.25f || MathF.Abs(trueYawDiff) > 75f)
        {
            extremeAngle = true;
            float yawW = MathF.Abs(trueYawDiff) > 95f ? MathF.Max(horizW, 0.45f) : horizW;
            errYaw = trueYawDiff * yawW;
            if (MathF.Abs(trueYawDiff) > 85f && refPitch > 35f && tp > 0f)
                errPitch = MathF.Max(0f, tp - refPitch);
            else
                errPitch = tp - refPitch;
            angX = errYaw;
            angY = errPitch;
            return;
        }

        extremeAngle = false;
        angX = MathF.Atan2(cx, cz) * Rad2Deg;
        angY = -MathF.Atan2(cy, cz) * Rad2Deg;
        float deadAngH = MathF.Atan(deadFracH * tanH) * Rad2Deg;
        float deadAngV = MathF.Atan(deadFracV * tanV) * Rad2Deg;
        errYaw = MotionAxis.Outside(angX, deadAngH) * horizW;
        errPitch = MotionAxis.Outside(angY, deadAngV);
    }

    private static void Basis(float yawDeg, float pitchDeg,
        out float rx, out float ry, out float rz,
        out float ux, out float uy, out float uz,
        out float fx, out float fy, out float fz)
    {
        float y = yawDeg * Deg2Rad, p = pitchDeg * Deg2Rad;
        float sy = MathF.Sin(y), cy = MathF.Cos(y);
        float sp = MathF.Sin(p), cp = MathF.Cos(p);
        fx = sy * cp; fy = -sp; fz = cy * cp;
        rx = cy; ry = 0f; rz = -sy;
        ux = sy * sp; uy = cp; uz = cy * sp;
    }

    private static void LookAngles(float dx, float dy, float dz, float fallbackYaw, float fallbackPitch,
        out float yaw, out float pitch)
    {
        float n = MathF.Sqrt(dx * dx + dy * dy + dz * dz);
        if (n < 1e-5f) { yaw = fallbackYaw; pitch = fallbackPitch; return; }
        float nx = dx / n, ny = dy / n, nz = dz / n;
        float flat = MathF.Sqrt(nx * nx + nz * nz);
        yaw = flat > 1e-4f ? WrapYaw(MathF.Atan2(nx, nz) * Rad2Deg) : fallbackYaw;
        pitch = Math.Clamp(-MathF.Atan2(ny, flat) * Rad2Deg, -76f, 76f);
    }

    private static float Lerp(float a, float b, float t) => a + (b - a) * Math.Clamp(t, 0f, 1f);
    private static float WrapYaw(float y) => ((y % 360f) + 360f) % 360f;
    private static float DeltaAngle(float cur, float target) => ((target - cur + 540f) % 360f) - 180f;
    private static float MoveTowards(float cur, float target, float maxDelta) =>
        MathF.Abs(target - cur) <= maxDelta ? target : (target >= cur ? cur + maxDelta : cur - maxDelta);
    private static float SmoothStep(float e0, float e1, float x)
    {
        if (MathF.Abs(e1 - e0) < 1e-6f) return x < e0 ? 0f : 1f;
        float t = Math.Clamp((x - e0) / (e1 - e0), 0f, 1f);
        return t * t * (3f - 2f * t);
    }
}

// Pure-C# trail-pursuit kinematic helpers (shared by IndoorSpaceTracker and multi-framerate unit tests).
internal static class TrailPursuitMath
{
    internal const float EmergencyBrake = 75f;
    internal const float EnvelopeBraking = 7.5f;

    internal static float Approach(float error, float gain, float arrival) =>
        error <= 0f ? gain * error : MathF.Min(gain * error, MathF.Sqrt(2f * arrival * error));

    internal static float BendSpeed(float angleDeg, float lateralAcc, float lookAhead)
    {
        if (angleDeg <= 3f) return 240f;
        if (angleDeg > 150f) return 1.5f;
        float denom = 2f * MathF.Sin(0.5f * angleDeg * (MathF.PI / 180f));
        return denom > 1e-4f ? MathF.Sqrt(lateralAcc * MathF.Max(0.4f, lookAhead) / denom) : 240f;
    }

    // Jerk-limited speed controller (frame-rate independent via sub-stepping on coarse frames).
    internal static float StepSpeed(
        float speed, ref float accel, float target, float ceiling,
        float maxAccel, float maxBrake, float maxJerk, float dt)
    {
        if (dt <= 0f) return speed;
        int steps = Math.Max(1, (int)MathF.Ceiling(dt * 120f));
        float h = dt / steps;
        for (int i = 0; i < steps; i++)
        {
            float wanted = Math.Clamp((target - speed) / 0.22f, -maxBrake, maxAccel);
            float da = maxJerk * h;
            accel = MathF.Abs(wanted - accel) <= da ? wanted : (wanted >= accel ? accel + da : accel - da);
            float next = speed + accel * h;
            if ((accel > 0f && speed <= target && next > target) || (accel < 0f && speed >= target && next < target))
                next = target;
            if (next > ceiling)
            {
                next = MathF.Min(next, MathF.Max(ceiling, speed - EmergencyBrake * h));
                accel = MathF.Min(accel, 0f);
            }
            if (next <= 0f)
            {
                next = 0f;
                accel = MathF.Max(accel, 0f);
            }
            speed = next;
        }
        return speed;
    }

    internal static float StoreyBlend(float subjectY, float cameraBaseY)
    {
        float diff = MathF.Abs(subjectY - cameraBaseY);
        return Math.Clamp((diff - 1.25f) / (2.60f - 1.25f), 0f, 1f);
    }
}
