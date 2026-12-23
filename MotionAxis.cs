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
            float request = Math.Clamp((error-x) * frequency / 3, -topSpeed, topSpeed);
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

// A local view offset. Never feed manual rotation back into path planning.
internal struct RouteLook
{
    private float yaw, pitch, age;
    internal (float yaw, float pitch) Offset
    {
        get
        {
            float duration = Math.Max(.85f, Math.Max(Math.Abs(yaw), Math.Abs(pitch)) / 55f);
            float t = Math.Clamp((age - 3f) / duration, 0f, 1f);
            float weight = 1f - t * t * (3f - 2f * t);
            return (yaw * weight, pitch * weight);
        }
    }

    internal void Turn(float dx, float dy)
    {
        if (dx * dx + dy * dy < .04f) return;
        var now = Offset;
        yaw = Math.Clamp(now.yaw + dx * .12f, -160f, 160f);
        pitch = Math.Clamp(now.pitch - dy * .12f, -75f, 75f);
        age = 0;
    }

    internal void Tick(float dt) => age = Math.Min(7f, age + dt);
}

// Relaxed Cinemachine 3-zone gimbal:
// - Wide quiet central deadzone (~38% H / ~28-34% V) lets the subject breathe, pace, turn, and loot without camera jitter.
// - Smooth progressive softzone ramps gently from low speed/accel just outside the deadzone instead of snapping rigidly.
// - High-authority outer edge guard (bounded <= 6.2 deg/frame with anti-windup) keeps sprints, stairs, and crossings in-frame.
// - One gentle, slow framing recenter after 1.1-2.6s of stopping, then locks strictly to 0.00 deg/s.
internal struct SoftZoneGimbal
{
    private const float Rad2Deg = 57.2957795f;
    private const float Deg2Rad = 0.0174532925f;

    internal float Yaw, Pitch, YawRate, PitchRate;
    private bool initialized, recenterDone, movedSinceRecenter;

    internal void Reset()
    {
        initialized = false;
        recenterDone = false;
        movedSinceRecenter = false;
    }

    internal void Reset(float yaw, float pitch, float trendX, float trendY, float trendZ)
    {
        Yaw = WrapYaw(yaw);
        Pitch = Math.Clamp(pitch, -78f, 78f);
        YawRate = 0f;
        PitchRate = 0f;
        recenterDone = false;
        movedSinceRecenter = false;
        initialized = true;
    }

    private static float DampedRate(float err, float gain, float limit, float acc)
    {
        float absErr = MathF.Abs(err);
        if (absErr < 1e-5f || limit <= 1e-5f) return 0f;
        float brake = MathF.Sqrt(1.50f * MathF.Max(1f, acc) * absErr);
        float mag = MathF.Min(MathF.Min(absErr * gain, limit), brake);
        return err >= 0f ? mag : -mag;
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
        if (!initialized)
        {
            LookAngles(chestX - camX, chestY - camY, chestZ - camZ, 0f, 0f, out float y0, out float p0);
            Reset(y0, p0, chestX - camX, chestY - camY, chestZ - camZ);
        }

        // Only real sustained locomotion re-arms the gentle post-stop recenter.
        if (stillTime < 0.25f && subjectSpeed > 0.75f && !float.IsInfinity(subjectSpeed))
        {
            movedSinceRecenter = true;
            recenterDone = false;
        }

        Basis(Yaw, Pitch, out float rx, out float ry, out float rz,
              out float ux, out float uy, out float uz,
              out float fx, out float fy, out float fz);

        float tanV = MathF.Tan(fovDeg * 0.5f * Deg2Rad);
        float tanH = tanV * MathF.Max(0.5f, aspect);
        float halfHFov = MathF.Atan(tanH) * Rad2Deg;
        float halfVFov = fovDeg * 0.5f;

        EdgeExcess(chestX - camX, chestY - camY, chestZ - camZ,
            rx, ry, rz, ux, uy, uz, fx, fy, fz, tanH, tanV, halfHFov, halfVFov,
            out float exC, out float eyC, out float uxC, out float uyC,
            out float angXC, out float angYC, out float horizWC, out float czC);
        EdgeExcess(leadX - camX, leadY - camY, leadZ - camZ,
            rx, ry, rz, ux, uy, uz, fx, fy, fz, tanH, tanV, halfHFov, halfVFov,
            out float exL, out float eyL, out float uxL, out float uyL,
            out _, out _, out _, out _);

        float edgeYawErr = MathF.Abs(exL) > MathF.Abs(exC) ? exL : exC;
        float edgePitchErr = MathF.Abs(eyL) > MathF.Abs(eyC) ? eyL : eyC;
        float uRatio = MathF.Max(uxC, uxL);
        float vRatio = MathF.Max(uyC, uyL);

        // True progressive 3-zone curve: wide quiet deadzone (36% H) -> gentle softzone ramp -> timely outer guard (60%+).
        float softX = SmoothStep(0.36f, 0.72f, uRatio);
        float softY = SmoothStep(0.28f, 0.68f, vRatio);
        float urgX = SmoothStep(0.60f, 0.84f, uRatio);
        float urgY = SmoothStep(0.54f, 0.80f, vRatio);

        // Proportional braking when re-entering the quiet deadzone prevents fast emergency sweeps
        // from coasting out the opposite side, while slow motions stop gently.
        float wantYr = 0f, accY = MathF.Max(58f, MathF.Abs(YawRate) * 4.8f) * resp;
        float wantPr = 0f, accP = MathF.Max(52f, MathF.Abs(PitchRate) * 4.8f) * resp;

        bool outX = MathF.Abs(edgeYawErr) > 0.08f;
        bool outY = MathF.Abs(edgePitchErr) > 0.08f;

        if (outX)
        {
            float gainY = (1.15f + 3.25f * softX + 6.00f * urgX) * resp;
            float limY = 20f + 75f * softX + 120f * urgX;
            accY = (48f + 190f * softX + 520f * urgX) * resp;
            wantYr = DampedRate(edgeYawErr, gainY, limY, accY);
        }

        if (outY)
        {
            float gainP = (1.05f + 3.05f * softY + 5.70f * urgY) * resp;
            float limP = 18f + 62f * softY + 100f * urgY;
            accP = (42f + 165f * softY + 420f * urgY) * resp;
            wantPr = DampedRate(edgePitchErr, gainP, limP, accP);
        }

        // Gentle, slow framing recenter 1.1-2.7s after stopping, then strictly lock to 0 deg/s.
        if (!outX && !outY && stillTime >= 1.10f)
        {
            if (stillTime > 2.70f)
            {
                recenterDone = true;
            }
            else if (!recenterDone && czC > 0.35f)
            {
                float innerH = MathF.Atan(0.15f * tanH) * Rad2Deg;
                float innerV = MathF.Atan(0.13f * tanV) * Rad2Deg;
                bool withinComfort = MathF.Abs(angXC) <= innerH && MathF.Abs(angYC) <= innerV;
                if (withinComfort || (!movedSinceRecenter && MathF.Abs(angXC) <= MathF.Atan(0.24f * tanH) * Rad2Deg && MathF.Abs(angYC) <= MathF.Atan(0.20f * tanV) * Rad2Deg))
                {
                    recenterDone = true;
                }
                else
                {
                    float env = SmoothStep(1.10f, 1.45f, stillTime) * SmoothStep(2.70f, 2.40f, stillTime);
                    float rcYaw = MotionAxis.Outside(angXC, MathF.Atan(0.06f * tanH) * Rad2Deg) * horizWC;
                    float rcPitch = MotionAxis.Outside(angYC, MathF.Atan(0.05f * tanV) * Rad2Deg);
                    accY = 36f * resp;
                    accP = 30f * resp;
                    wantYr = DampedRate(rcYaw, 1.85f * env * resp, 15.5f * env, accY);
                    wantPr = DampedRate(rcPitch, 1.55f * env * resp, 12.5f * env, accP);
                }
            }
        }

        if (recenterDone && !outX && !outY)
        {
            wantYr = 0f;
            wantPr = 0f;
            accY = 75f * resp;
            accP = 70f * resp;
        }

        YawRate = MoveTowards(YawRate, wantYr, accY * dt);
        PitchRate = MoveTowards(PitchRate, wantPr, accP * dt);
        if (recenterDone && !outX && !outY)
        {
            if (MathF.Abs(YawRate) < 0.25f) YawRate = 0f;
            if (MathF.Abs(PitchRate) < 0.25f) PitchRate = 0f;
        }

        float dYaw = YawRate * dt;
        float dPitch = PitchRate * dt;
        float recovery = SmoothStep(10f, 28f, MathF.Max(MathF.Abs(edgeYawErr), MathF.Abs(edgePitchErr)));
        float maxStep = MathF.Min(4.55f + 1.65f * recovery, (140f + 80f * recovery) * dt);
        float stepMag = MathF.Sqrt(dYaw * dYaw + dPitch * dPitch);
        if (stepMag > maxStep && stepMag > 1e-5f)
        {
            float s = maxStep / stepMag;
            dYaw *= s;
            dPitch *= s;
            // Anti-windup: align stored angular velocity with the clamped step to prevent overshoot at low FPS.
            YawRate = dYaw / dt;
            PitchRate = dPitch / dt;
        }
        Yaw = WrapYaw(Yaw + dYaw);
        Pitch = Math.Clamp(Pitch + dPitch, -78f, 78f);
        return (Yaw, Pitch);
    }

    private void EdgeExcess(
        float dx, float dy, float dz,
        float rx, float ry, float rz,
        float ux, float uy, float uz,
        float fx, float fy, float fz,
        float tanH, float tanV, float halfHFov, float halfVFov,
        out float ex, out float ey, out float uxRatio, out float uyRatio,
        out float angX, out float angY, out float horizW, out float cz)
    {
        float flatD = MathF.Sqrt(dx * dx + dz * dz);
        horizW = SmoothStep(0.32f, 1.25f, flatD);
        float cx = dx * rx + dy * ry + dz * rz;
        float cy = dx * ux + dy * uy + dz * uz;
        cz = dx * fx + dy * fy + dz * fz;
        LookAngles(dx, dy, dz, Yaw, Pitch, out float ty, out float tp);
        float trueYawDiff = DeltaAngle(Yaw, ty);
        // When subject is behind the lens OR crossed overhead past 75 deg off-azimuth,
        // steer directly in world azimuth/elevation so pitch never pins over zenith.
        if (cz <= 0.25f || MathF.Abs(trueYawDiff) > 75f)
        {
            float yawW = MathF.Abs(trueYawDiff) > 95f ? MathF.Max(horizW, 0.42f) : horizW;
            ex = trueYawDiff * yawW;
            // While looking steeply down on the opposite azimuth (>85 deg off-axis, e.g. descending spiral),
            // do not un-pitch upward before yaw swings around (prevents subject dropping off the bottom edge).
            // Overhead crossing (Pitch < 0) always un-pitches immediately to avoid staring at ceiling grating.
            if (MathF.Abs(trueYawDiff) > 85f && Pitch > 35f && tp > 0f)
                ey = MathF.Max(0f, tp - Pitch);
            else
                ey = tp - Pitch;
            angX = ex;
            angY = ey;
            uxRatio = 1f;
            uyRatio = 1f;
            return;
        }
        angX = MathF.Atan2(cx, cz) * Rad2Deg;
        angY = -MathF.Atan2(cy, cz) * Rad2Deg;
        // Aspect-invariant screen-space quiet deadzone (~36% half-width H, ~24-34% half-height V).
        float deadAngH = MathF.Atan(0.36f * tanH) * Rad2Deg;
        ex = MotionAxis.Outside(angX, deadAngH) * horizW;
        float bodyAngle = MathF.Atan2(0.82f, cz) * Rad2Deg;
        float safePitch = Math.Clamp(halfVFov - bodyAngle - 3.5f, MathF.Atan(0.24f * tanV) * Rad2Deg, MathF.Atan(0.34f * tanV) * Rad2Deg);
        ey = MotionAxis.Outside(angY, safePitch);
        uxRatio = MathF.Abs(cx) / MathF.Max(1e-3f, cz * tanH);
        uyRatio = MathF.Abs(cy) / MathF.Max(1e-3f, cz * tanV);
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
        pitch = Math.Clamp(-MathF.Atan2(ny, flat) * Rad2Deg, -78f, 78f);
    }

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
