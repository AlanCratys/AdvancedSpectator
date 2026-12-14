// SPDX-License-Identifier: GPL-3.0-only
using System;
namespace AlanTeam.Watch;

internal static class Shots
{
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
