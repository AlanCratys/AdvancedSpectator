// SPDX-License-Identifier: GPL-3.0-only
using System;
namespace AlanTeam.Watch;

internal static class Shots
{
    internal static int Cycle(int value,int delta,int count) => ((value+delta)%count+count)%count;
    internal static int Columns(int n) => n<=6 ? 1 : n<=14 ? 2 : n<=21 ? 3 : 4;
    internal static float Unit(float t) => Math.Max(0,Math.Min(1,t));
    internal static float Pop(float t) => 1-MathF.Pow(1-Unit(t),3);
    internal static float GradeTime(float seconds) => Unit((seconds-6.92f)/.32f);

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
