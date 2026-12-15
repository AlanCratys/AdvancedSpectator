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
