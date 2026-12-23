// SPDX-License-Identifier: GPL-3.0-only
using System;
namespace AlanTeam.Watch;

internal static class Shots
{
    // A wall or door may be thin along one axis. A pipe is thin along two.
    internal static bool Slender(float x, float y, float z) =>
        (x < .38f ? 1 : 0) + (y < .38f ? 1 : 0) + (z < .38f ? 1 : 0) >= 2;

    // A brief occluder or a single out-of-range sample should not move the camera.
    // Losing the subject for real takes precedence over a comfortable shot length.
    internal static bool NeedsStation(float distance, float range, float blockedFor,
        float framingFor, float age, bool indoor, bool transitioning)
    {
        if (distance > range * 1.45f || distance < .55f) return true;
        if (transitioning) return false;
        if (blockedFor >= .48f && age >= .85f) return true;
        return framingFor >= .45f && age >= (indoor ? 3.5f : 3f);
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
    internal static int Columns(int n) => n<=6 ? 1 : n<=14 ? 2 : n<=21 ? 3 : 4;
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
