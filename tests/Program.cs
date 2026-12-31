using AlanTeam.Watch;
using System;
foreach (int hz in new[] {15, 30, 60, 144})
{
    float speed = 0;
    for (int tick = 0; tick < hz; tick++) speed = Shots.RouteSpeed(speed, 6, 1f / hz);
    if (Math.Abs(speed - 5.95957f) > .001f || Shots.RouteSpeed(0, 7, 1f/hz) > 2f)
        throw new Exception("route speed response");
    bool Pick(float d, float hidden, float bad, float age, bool moving = false) =>
        Shots.NeedsStation(d, 8f, hidden, bad, age, true, moving);
    for (int i = 0; i < hz * 12; ++i)
    {
        float flicker = i % hz / (float)hz;
        if (Pick(6f, flicker < .4f ? flicker : 0, 0, i / (float)hz) ||
            Pick(9f, 0, flicker < .4f ? flicker : 0, i / (float)hz))
            throw new Exception("transient doorway or range jitter");
    }
    if (Pick(9f,0,.6f,3.4f) || !Pick(9f,0,.6f,3.6f) ||
        !Pick(4,.55f,0,1) || Pick(4,.6f,0,4,true) || !Pick(12,0,0,0,true))
        throw new Exception("station hold and emergency recovery");
}
if (Shots.PanCap(false,0) >= Shots.PanCap(false,1) || Shots.StationSeconds(6) <= Shots.StationSeconds(1))
    throw new Exception("gentle station motion");
if (MathF.Abs(Shots.SmoothAngleDelta(0, 180, 1f / 60f, 2.6f)) > 8f)
    throw new Exception("soft heading response");
var quiet = Shots.UprightLookAngles(0, 0, 0, .01f, .01f, 1, 1f / 60f, .09f, 280);
if (quiet != (0f, 0f, 0f)) throw new Exception("framing deadzone");
if (!Shots.Slender(.16f,5f,.16f) || !Shots.Slender(4f,.32f,.32f)
    || Shots.Slender(.08f,2.1f,.85f) || Shots.Slender(5f,.12f,3f)
    || Shots.Slender(.5f,4f,.5f)) throw new Exception("pipe / wall classification");
foreach (int fps in new[] { 15, 30, 60, 144 })
{
    float angle = 0f;
    for (int frame = 0; frame < 2*fps; frame++)
    {
        float step = Shots.BoomTurn(180f - angle, 2f, 1f/fps);
        if (step < 0 || step * fps > 112.01f) throw new Exception("boom reversal rate");
        angle += step;
    }
    if (Math.Abs(angle - 180f) > .01f || Shots.BoomTurn(-180, 9, 1f/fps) * fps < -170.01f)
        throw new Exception("boom reversal settle");
}
if (Shots.IndoorBlendSeconds(.32f, 12, 8) < 1f) throw new Exception("long station move");
foreach (int hz in new[] { 15, 30, 60, 144 })
{
    float prior = Shots.ArrivalWeight(0);
    if (prior != 1f) throw new Exception("arrival start");
    for (int step = 1; step <= 2 * hz; step++)
    {
        float weight = Shots.ArrivalWeight((float)step / hz);
        if (weight < 0 || weight > prior + .00001f || prior - weight > 1.23f / hz)
            throw new Exception("arrival curve");
        prior = weight;
    }
    if (prior != 0) throw new Exception("arrival end");
}
if (Shots.FollowPanRate(10, 0) >= Shots.FollowPanRate(3, 0) ||
    Shots.FollowPanRate(10, 1) != Shots.FollowPanRate(3, 1))
    throw new Exception("sprint pan response");
foreach (float degrees in new[] { 0f, 30f, 140f, 180f })
{
    float duration = Shots.IndoorBlendSeconds(.32f, degrees);
    if (duration < .32f) throw new Exception("shortened indoor blend");
    float elapsed = 0;
    // Include the 59.6 ms frame recorded during a sprint out of the power room.
    while (elapsed < duration)
    {
        foreach (float dt in new[] { .033335f, .059574f, .033341f, .050095f })
        {
            float delta = Shots.StationTravel((elapsed + dt) / duration) - Shots.StationTravel(elapsed / duration);
            if (delta * degrees > 150.01f * dt) throw new Exception("indoor blend angular speed");
            elapsed += dt;
        }
    }
}
for(int i=0;i<1000;i++)
{
    float t=i/1000f;
    float dx=Shots.StationTravel(t+.001f)-Shots.StationTravel(t);
    if(dx<0 || dx>.001251f || Math.Abs(Shots.StationTravel(t)+Shots.StationTravel(1-t)-1)>1e-5)
        throw new Exception("station trajectory");
}
foreach (int fps in new[]{15,30,60,144})
{
    var axis = new MotionAxis();
    float angleForTest=0;
    for (int k=0;k<4*fps;k++)
    {
        float dx=axis.Travel(180f-angleForTest,1f/fps,32,34000);
        angleForTest+=dx;
        if(!float.IsFinite(angleForTest) || Math.Abs(angleForTest)>190) throw new Exception("unstable turn");
    }
    if(Math.Abs(angleForTest-180)>.01f)throw new Exception("turn settle");
    axis=default;
    float angle = 0;
    for(int frame=0;frame<4*fps;frame++)
    {
        float before=axis.Acceleration;
        angle+=axis.Travel((frame<fps/2?60f:-45f)-angle,1f/fps,15f,34000);
        if(Math.Abs(axis.Acceleration-before)*fps>34001f)throw new Exception("jerk");
    }
    if(Math.Abs(angle+45)>.01f || Math.Abs(axis.Velocity)>.01f)throw new Exception("settle");
}
if(MotionAxis.Outside(-2,3)!=0 || MotionAxis.Outside(7,3)!=4 || MotionAxis.Outside(-7,3)!=-4)throw new Exception("dead zone");
for(int i=0;i<12;i++){
 if(Shots.Cycle(Shots.Cycle(i,-1,12),1,12)!=i)throw new Exception("cycle");
 for(int j=0;j<360;j++){
 var (x,y,z)=Shots.Rail(i,j/15f);
 if(!float.IsFinite(x+y+z)||y<.2f||x*x+z*z<1)throw new Exception("invalid rail");
 }}
for(int n=1;n<=32;n++)if(Math.Ceiling(n/(float)Shots.Columns(n))>8)throw new Exception("grid");
if(Shots.GradeTime(6.8f)!=0 || Shots.GradeTime(7.25f)!=1)throw new Exception("stamp");
if(Shots.FormatKeyName("F1")!="F1" || Shots.FormatKeyName("LeftArrow")!="←" || Shots.FormatKeyName("Digit5")!="5" || Shots.FormatKeyName("None")!="-" || Shots.FormatKeyName("Tab")!="Tab" || Shots.FormatKeyName("Z")!="Z")throw new Exception("key label");
// Plan A camera math checks
if(Shots.ClampZoom(1f,120f)!=0.9f || Shots.ClampZoom(1f,-120f)!=1.1f || Shots.ClampZoom(0.7f,120f)!=0.7f || Shots.ClampZoom(1.8f,-120f)!=1.8f || Shots.ClampZoom(1.2f,0f)!=1.2f)throw new Exception("zoom clamp");
if(Shots.AsymmetricAlpha(3f,1f,0.05f)<=Shots.AsymmetricAlpha(1f,3f,0.05f))throw new Exception("asymmetric damping");
if(Math.Abs(Shots.SmoothAngleDelta(350f,10f,0.05f,10f)-350f)>=20f)throw new Exception("angle wrap");
if(Shots.ContextScale(true,false,false)!=1f || Shots.ContextScale(false,true,false)>=1f || Shots.ContextScale(false,false,false)<=1f || Shots.ContextScale(false,false,true)<=1.35f)throw new Exception("context scale");
if(Math.Abs(Shots.ClampPitchJump(10f,80f,25f)-35f)>0.01f || Math.Abs(Shots.ClampPitchJump(355f,5f,25f)-365f)>0.01f)throw new Exception("pitch clamp");
if(Shots.SmootherStep(0f)!=0f || Shots.SmootherStep(1f)!=1f || Math.Abs(Shots.SmootherStep(0.5f)-0.5f)>0.001f || !(Shots.SmootherStep(0.25f)<Shots.SmootherStep(0.5f) && Shots.SmootherStep(0.5f)<Shots.SmootherStep(0.75f)))throw new Exception("smoother step");
if(Shots.TrailBlendWeight(0.5f)!=0f || Shots.TrailBlendWeight(1.6f)!=1f || !(Shots.TrailBlendWeight(0.9f)<Shots.TrailBlendWeight(1.1f) && Shots.TrailBlendWeight(1.1f)<Shots.TrailBlendWeight(1.3f)))throw new Exception("trail blend weight");
// Cinematography upgrade math checks (spring damp, posture framing, response tier, upright gimbal aim)
float sv=0f,sx=0f;
for(int i=0;i<60;i++)sx=Shots.SpringDamp(sx,10f,ref sv,1f/60f,0.18f);
if(Math.Abs(sx-10f)>0.15f)throw new Exception("spring damp");
var (sd,sh)=Shots.PostureFramingScale(true,false);
var (cd,ch)=Shots.PostureFramingScale(false,true);
if(sd<=1f || sh<=0f || cd>=1f || ch>=0f)throw new Exception("posture framing");
if(Shots.ResponseMultiplier(0)>=Shots.ResponseMultiplier(1) || Shots.ResponseMultiplier(1)>=Shots.ResponseMultiplier(2))throw new Exception("response tier");
var (uy,up,ur)=Shots.UprightLookAngles(0f,75f,15f,0.01f,-10f,0.01f,0.05f,0.12f,360f);
if(Math.Abs(up)>84.1f || Math.Abs(ur)>=15f)throw new Exception("upright gimbal overhead");
// Enhanced-Spectator v5 wire compatibility checks
if(ChatProtocol.MessageName!="EnhancedSpectator.Social.V1" || ChatProtocol.Version!=5)throw new Exception("chat proto");
if((byte)ChatProtocol.Kind.Hello!=0 || (byte)ChatProtocol.Kind.Welcome!=1 || (byte)ChatProtocol.Kind.EmoteRequest!=2 || (byte)ChatProtocol.Kind.Emote!=3 || (byte)ChatProtocol.Kind.Settings!=8 || (byte)ChatProtocol.Kind.ChatRequest!=9 || (byte)ChatProtocol.Kind.Chat!=10)throw new Exception("chat kind");
if(ChatProtocol.SanitizeLine("  hello  ")!="hello" || ChatProtocol.SanitizeLine("   ")!="" || ChatProtocol.SanitizeLine(new string('a',250)).Length!=ChatProtocol.ChatMaxLength)throw new Exception("chat sanitize");
if(ChatProtocol.NoMarkup("a</noparse>b")!="<noparse>a</ noparse>b</noparse>")throw new Exception("chat noparse");
if(!ChatProtocol.FormatSender("Alan",true).Contains("[观战] ") || !ChatProtocol.FormatSender("Alan",false).Contains("[Spectators] "))throw new Exception("chat sender");
if(!ChatProtocol.IsSlashCommand(" /help") || ChatProtocol.IsSlashCommand("hi"))throw new Exception("chat slash");
Console.WriteLine("PASS 4320 rail positions, reverse selection, 32 layouts, grade timing, key labels, and Enhanced-Spectator v5 chat protocol");

// RouteLook tests at 15/30/60/144 Hz: world-space manual look, micro-jitter rejection, fast recenter, interrupt, urgent return
foreach (int hz in new[] { 15, 30, 60, 144 })
{
    float dt = 1f / hz;
    var view = new RouteLook();

    // 1. Deliberate mouse turn holds briefly (~0.75s) then fast-recenters straight onto moving auto-aim within ~2.2s
    view.Input(250f, -100f, 10f, 5f, dt); // +30 deg yaw -> 40, +12 deg pitch -> 17
    if (!view.IsActive) throw new Exception($"RouteLook did not activate at {hz}Hz");
    var (y0, p0) = view.Evaluate(10f, 5f, 0f, 1f);
    if (MathF.Abs(y0 - 40f) > 0.05f || MathF.Abs(p0 - 17f) > 0.05f)
        throw new Exception($"RouteLook initial world angle mismatch at {hz}Hz: {y0}, {p0}");

    // During idle (< 0.75s), stays steady even if auto-aim turns (world-space stability, no additive runaway!)
    for (int i = 0; i < (int)(0.50f * hz); i++)
    {
        var (y, p) = view.Evaluate(25f, 0f, dt, 1f);
        if (MathF.Abs(y - 40f) > 0.05f || MathF.Abs(p - 17f) > 0.05f)
            throw new Exception($"RouteLook drifted during short hold at {hz}Hz: {y}, {p}");
    }

    // Resting-hand micro-jitter (< 0.12 deg/frame, < 1.5 deg/s) must NOT reset idle or cancel recenter!
    for (int i = 0; i < (int)(2.2f * hz); i++)
    {
        float jitterPx = (i % 6 == 0) ? 0.5f : 0f; // 0.06 deg every 6 frames
        view.Input(jitterPx, 0f, 40f, 17f, dt);
        view.Evaluate(25f, -4f, dt, 1f);
    }
    if (view.IsActive)
        throw new Exception($"RouteLook failed fast recenter under resting-hand micro-jitter at {hz}Hz");

    // 2. Urgent recenter: when player runs >45 deg off-axis, recenter begins by ~0.35s and finishes cleanly
    view.Reset();
    view.Input(600f, 0f, 0f, 0f, dt); // +72 deg yaw
    bool beganByHalfSec = false;
    for (int i = 0; i < (int)(0.65f * hz); i++)
    {
        var (y, _) = view.Evaluate(0f, 0f, dt, 1f);
        if (y < 70f) beganByHalfSec = true;
    }
    if (!beganByHalfSec) throw new Exception($"RouteLook urgent return too slow at {hz}Hz");
    // Interrupt mid-return: must resume smoothly from current rendered angle with zero snap
    var (beforeIntY, beforeIntP) = view.Evaluate(0f, 0f, 0f, 1f);
    view.Input(-40f, 0f, beforeIntY, beforeIntP, dt); // -4.8 deg
    var (afterIntY, _) = view.Evaluate(0f, 0f, 0f, 1f);
    float intDelta = ((afterIntY - beforeIntY + 540f) % 360f) - 180f;
    if (MathF.Abs(intDelta + 4.8f) > 0.25f)
        throw new Exception($"RouteLook interrupt snapped at {hz}Hz: delta={intDelta}");
    for (int i = 0; i < (int)(2.5f * hz); i++) view.Evaluate(0f, 0f, dt, 1f);
    if (view.IsActive) throw new Exception($"RouteLook did not finish recentering after interrupt at {hz}Hz");

    // 3. Pitch limits respected
    view.Reset();
    view.Input(-5000f, 5000f, 0f, 0f, dt);
    var (_, clampedP) = view.Evaluate(0f, 0f, 0f, 1f);
    if (MathF.Abs(clampedP + 82f) > 0.1f) throw new Exception($"RouteLook pitch clamp failed: {clampedP}");
}
Console.WriteLine("PASS RouteLook world-space manual look, micro-jitter rejection, urgent/fast recenter, and interrupt at 15/30/60/144 Hz");

// SoftZoneGimbal tests at 15/30/60/144 Hz: compact calm deadzone, continuous centering, autonomous idle recenter, sprint guard, overhead/spiral poles
foreach (int hz in new[] { 15, 30, 60, 144 })
{
    float dt = 1f / hz;
    var g = new SoftZoneGimbal();

    // 1. Subtle idle sway within compact deadzone (~2% H / ~3% V): camera stays rock-calm without micro-jitter
    g.Reset(0f, 0f, 0f, 0f, 1f);
    float maxYawDrift = 0f, maxPitchDrift = 0f;
    for (int i = 0; i < 2 * hz; i++)
    {
        float t = i * dt;
        float x = 0.08f * MathF.Sin(t * 3.0f);
        float y = 1.55f + 0.07f * MathF.Sin(t * 4.5f);
        g.Step(0f, 1.55f, -5.0f, x, y, 0f, x, y, 0f, x, y, 0f, 0f, 66f, 16f / 9f, dt, 1f, 0.4f);
        maxYawDrift = MathF.Max(maxYawDrift, MathF.Abs(((g.Yaw + 180f) % 360f) - 180f));
        maxPitchDrift = MathF.Max(maxPitchDrift, MathF.Abs(g.Pitch));
    }
    if (maxYawDrift > 0.15f || maxPitchDrift > 0.15f)
        throw new Exception($"gimbal jitter during minor sway at {hz}Hz yaw={maxYawDrift} pitch={maxPitchDrift}");

    // 2. Continuous centering + post-stop autonomous recenter across aspect ratios:
    // Subject walks to 30% horizontal offset -> camera MUST actively center (never leave player pinned near edge!)
    foreach (float aspect in new[] { 4f / 3f, 16f / 9f, 21f / 9f })
    {
        g.Reset(0f, 0f, 0f, 0f, 1f);
        float tanH = MathF.Tan(33f * 0.0174532925f) * aspect;
        float offsetX = 0.30f * 4.0f * tanH;
        // Walk for 0.8s: gimbal smoothly tracks subject near center instead of leaving them at 30% edge
        for (int i = 0; i < (int)(0.8f * hz); i++)
            g.Step(0f, 1.1f, -4.0f, offsetX, 1.1f, 0f, offsetX, 1.1f, 0f, offsetX, 1.1f, 0f, 0f, 66f, aspect, dt, 1f, 2.2f);
        float targetYaw = MathF.Atan2(offsetX, 4.0f) * 57.2957795f;
        float walkRemErr = MathF.Abs(((targetYaw - g.Yaw + 540f) % 360f) - 180f);
        float walkScreenRem = MathF.Tan(walkRemErr * 0.0174532925f) / tanH;
        if (walkScreenRem > 0.09f)
            throw new Exception($"gimbal failed to center during walk at {hz}Hz aspect={aspect:F2} screenRem={walkScreenRem:F3}");

        // Stop for 1.6s: autonomous recenter brings subject cleanly into dead-center comfort zone, then strictly locks 0 deg/s
        for (int i = 0; i < (int)(1.6f * hz); i++)
        {
            float st = (i + 1) * dt;
            g.Step(0f, 1.1f, -4.0f, offsetX, 1.1f, 0f, offsetX, 1.1f, 0f, offsetX, 1.1f, 0f, st, 66f, aspect, dt, 1f, 0f);
        }
        float stopRemErr = MathF.Abs(((targetYaw - g.Yaw + 540f) % 360f) - 180f);
        float stopScreenRem = MathF.Tan(stopRemErr * 0.0174532925f) / tanH;
        if (stopScreenRem > 0.03f)
            throw new Exception($"gimbal idle recenter left subject off-center at {hz}Hz screenRem={stopScreenRem:F3}");

        float lockedYaw = g.Yaw, lockedPitch = g.Pitch;
        for (int i = 0; i < hz; i++)
        {
            float st = 1.6f + (i + 1) * dt;
            g.Step(0f, 1.1f, -4.0f, offsetX, 1.1f, 0f, offsetX, 1.1f, 0f, offsetX, 1.1f, 0f, st, 66f, aspect, dt, 1f, 0f);
            if (MathF.Abs(g.Yaw - lockedYaw) > 0.03f || MathF.Abs(g.Pitch - lockedPitch) > 0.03f)
                throw new Exception($"gimbal stationary drift after settle at {hz}Hz");
        }
    }

    // 3. Rapid lateral sprint: keeps chest cleanly inside central framing cone (never near screen edge)
    g.Reset(0f, 0f, 0f, 0f, 1f);
    for (int i = 0; i < 2 * hz; i++)
    {
        float t = i * dt;
        float x = t * 6.0f;
        float lx = x + 6.0f * 0.06f;
        g.Step(0f, 1.6f, -4.5f, x, 1.1f, 0f, lx, 1.1f, 0f, x, 1.1f, 0f, 0f, 66f, 16f / 9f, dt, 1f, 6.0f);
        float yr = g.Yaw * 0.0174532925f;
        float fx = MathF.Sin(yr), fz = MathF.Cos(yr);
        float rx = MathF.Cos(yr), rz = -MathF.Sin(yr);
        float dx = x, dz = 4.5f;
        float cz = dx * fx + dz * fz;
        float cx = dx * rx + dz * rz;
        float tanH = MathF.Tan(33f * 0.0174532925f) * (16f / 9f);
        float u = 0.5f + 0.5f * (cx / (cz * tanH));
        if (cz <= 0.1f || u < 0.20f || u > 0.80f)
            throw new Exception($"gimbal sprint framing drifted too far from center at {hz}Hz u={u:F3}");
    }

    // 4. Overhead stair crossing: un-pitches cleanly without pinning over zenith
    g.Reset(80f, -66f, 0.4f, 0.9f, 0.07f);
    for (int i = 0; i < (int)(1.8f * hz); i++)
        g.Step(0f, 0f, 0f, -4.0f, 2.5f, -0.7f, -4.0f, 2.5f, -0.7f, -4.0f, 2.5f, -0.7f, 0f, 66f, 16f / 9f, dt, 1f, 4f);
    float remYaw = MathF.Abs(((260f - g.Yaw + 540f) % 360f) - 180f);
    if (g.Pitch < -45f || remYaw > 20f)
        throw new Exception($"gimbal overhead pitch-pinned at {hz}Hz yaw={g.Yaw} pitch={g.Pitch}");

    // 5. Steep spiral shaft (~85 deg downward): tracks smoothly down to 76 deg clamp
    g.Reset(0f, 55f, 0f, -0.82f, 0.57f);
    for (int i = 0; i < hz; i++)
        g.Step(0f, 4.0f, 0f, 0.2f, -1.0f, 0.4f, 0.2f, -1.0f, 0.4f, 0.2f, -1.0f, 0.4f, 0f, 66f, 16f / 9f, dt, 1f, 8f);
    if (g.Pitch < 70f) throw new Exception($"gimbal steep pitch locked at {hz}Hz pitch={g.Pitch}");

    // 6. Steep descending opposite-azimuth guard: do not un-pitch upward before yaw turns around
    g.Reset(0f, 71f, 0f, -0.94f, 0.32f);
    for (int i = 0; i < (int)(0.30f * hz); i++)
    {
        g.Step(0f, 4.5f, 0f, 0.5f, 0f, -2.5f, 0.5f, 0f, -2.5f, 0.5f, 0f, -2.5f, 0f, 66f, 16f / 9f, dt, 1f, 7f);
        if (g.Pitch < 68f) throw new Exception($"gimbal nadir un-pitched too early at {hz}Hz pitch={g.Pitch}");
    }

    // 7. TrailPursuitMath frame-rate independence: continuous speed convergence & storey blend
    float spd = 0f, acc = 0f;
    for (int i = 0; i < 2 * hz; i++)
        spd = TrailPursuitMath.StepSpeed(spd, ref acc, 6.5f, 12f, 10f, 12f, 60f, dt);
    if (MathF.Abs(spd - 6.5f) > 0.05f)
        throw new Exception($"TrailPursuitMath speed did not converge at {hz}Hz: {spd}");
    for (int i = 0; i < 2 * hz; i++)
        spd = TrailPursuitMath.StepSpeed(spd, ref acc, 0f, 12f, 10f, 12f, 60f, dt);
    if (spd > 0.02f)
        throw new Exception($"TrailPursuitMath did not brake cleanly to rest at {hz}Hz: {spd}");
    if (TrailPursuitMath.BendSpeed(90f, 13f, 2f) >= TrailPursuitMath.BendSpeed(20f, 13f, 2f))
        throw new Exception("TrailPursuitMath bend speed monotonicity failed");
    if (TrailPursuitMath.StoreyBlend(0f, 0.5f) != 0f || TrailPursuitMath.StoreyBlend(3.5f, 0.5f) != 1f)
        throw new Exception("TrailPursuitMath storey blend bounds failed");
}
Console.WriteLine("PASS SoftZoneGimbal (2.5%/3.8% deadzone, centered tracking, idle recenter, poles) & TrailPursuitMath at 15/30/60/144 Hz");

// Offline multi-phase trajectory simulation (corridor -> 90 deg doorway turn -> lateral dash -> stair climb -> stop
// + manual mouse glance with resting-hand jitter -> fast world-space recenter onto moving teammate)
foreach (int hz in new[] { 15, 30, 60, 144 })
{
    float dt = 1f / hz;
    var gimbal = new SoftZoneGimbal();
    var look = new RouteLook();
    float camX = 0f, camY = 1.7f, camZ = -3.6f;
    float camSpeed = 0f, camAcc = 0f;
    float subX = 0f, subY = 1.15f, subZ = 0f;
    float prevSx = subX, prevSy = subY, prevSz = subZ;
    gimbal.Reset(0f, -8f, 0f, -0.55f, 3.6f);

    float maxUDev = 0f, maxVDev = 0f;
    int offScreenFrames = 0;
    float tanV = MathF.Tan(33f * 0.0174532925f);
    float tanH = tanV * (16f / 9f);

    int totalFrames = 14 * hz;
    for (int f = 0; f < totalFrames; f++)
    {
        float t = f * dt;
        // Phase 1 (0..3s): straight corridor walk; Phase 2 (3..6s): 90 deg right doorway turn;
        // Phase 3 (6..9s): 3.5m stair climb; Phase 4 (9..11s): lateral sprint; Phase 5 (11..14s): stop
        if (t < 3f) { subZ += 4.2f * dt; }
        else if (t < 6f) { subX += 4.6f * dt; }
        else if (t < 9f) { subX += 3.2f * dt; subY += 1.25f * dt; }
        else if (t < 11f) { subZ -= 5.8f * dt; }

        float vx = (subX - prevSx) / dt, vy = (subY - prevSy) / dt, vz = (subZ - prevSz) / dt;
        float subjSpd = MathF.Sqrt(vx * vx + vy * vy + vz * vz);
        float still = subjSpd < 0.2f ? MathF.Max(0f, t - 11f) : 0f;
        prevSx = subX; prevSy = subY; prevSz = subZ;

        // Pure-pursuit kinematic camera chase maintaining ~3.6m spacing behind subject path
        float dx = subX - camX, dy = (subY + 0.55f) - camY, dz = subZ - camZ;
        float dist = MathF.Sqrt(dx * dx + dy * dy + dz * dz);
        float err = dist - (3.55f + 0.28f * subjSpd);
        float wantSpd = Math.Clamp(subjSpd + TrailPursuitMath.Approach(err, 2.0f, 5.0f), 0f, 14f);
        camSpeed = TrailPursuitMath.StepSpeed(camSpeed, ref camAcc, wantSpd, 14f, 10f, 14f, 65f, dt);
        if (dist > 0.2f)
        {
            camX += (dx / dist) * camSpeed * dt;
            camY += (dy / dist) * camSpeed * dt;
            camZ += (dz / dist) * camSpeed * dt;
        }

        var (ay, ap) = gimbal.Step(camX, camY, camZ, subX, subY, subZ,
            subX + vx * 0.06f, subY + vy * 0.06f, subZ + vz * 0.06f,
            subX, subY, subZ, still, 66f, 16f / 9f, dt, 1f, subjSpd);

        // At t = 4.0s, simulate user glancing +55 deg right and -25 deg down at ground loot, then letting go with hand jitter
        bool glancing = t >= 4.0f && t < 4.15f;
        if (glancing)
            look.Input(55f / (0.15f * hz * RouteLook.Sensitivity), 25f / (0.15f * hz * RouteLook.Sensitivity), ay, ap, dt);
        else if (t >= 4.2f && t < 6.0f && (f % 5 == 0))
            look.Input(0.4f, -0.3f, ay, ap, dt); // resting-hand micro tremor

        var (ry, rp) = look.Evaluate(ay, ap, dt, 1f);
        // After glance finishes recentering (t >= 6.0s), RouteLook must be inactive and subject tightly framed!
        if (t >= 6.0f && look.IsActive)
            throw new Exception($"Trajectory sim: RouteLook failed to recenter by t={t:F2}s at {hz}Hz ay={ay:F2} ap={ap:F2} ry={ry:F2} rp={rp:F2} ret={look.IsReturning}");

        if (t < 3.9f || t >= 6.0f)
        {
            float yr = ry * 0.0174532925f, pr = rp * 0.0174532925f;
            float fx = MathF.Sin(yr) * MathF.Cos(pr), fy = -MathF.Sin(pr), fz = MathF.Cos(yr) * MathF.Cos(pr);
            float rx = MathF.Cos(yr), rz = -MathF.Sin(yr);
            float camUx = MathF.Sin(yr) * MathF.Sin(pr), camUy = MathF.Cos(pr), camUz = MathF.Cos(yr) * MathF.Sin(pr);
            float rdx = subX - camX, rdy = subY - camY, rdz = subZ - camZ;
            float cz = rdx * fx + rdy * fy + rdz * fz;
            float cx = rdx * rx + rdz * rz;
            float cy = rdx * camUx + rdy * camUy + rdz * camUz;
            float u = 0.5f + 0.5f * (cx / MathF.Max(1e-3f, cz * tanH));
            float v = 0.5f + 0.5f * (cy / MathF.Max(1e-3f, cz * tanV));
            if (cz <= 0.1f || u < 0f || u > 1f || v < 0f || v > 1f) offScreenFrames++;
            maxUDev = MathF.Max(maxUDev, MathF.Abs(u - 0.5f));
            maxVDev = MathF.Max(maxVDev, MathF.Abs(v - 0.5f));
        }
    }
    if (offScreenFrames > 0 || maxUDev > 0.25f || maxVDev > 0.25f)
        throw new Exception($"Trajectory sim framing failed at {hz}Hz off={offScreenFrames} maxU={maxUDev:F3} maxV={maxVDev:F3}");
}
Console.WriteLine("PASS Offline 14s multi-phase trajectory simulation (turn/stairs/sprint/stop/mouse-glance recenter) at 15/30/60/144 Hz");

// UiCompat checks: AntiCheat host one-vote / third-party vote text, SpectateEnemies labels & hints, top-left clock avoidance
{
    var acCn = UiCompat.ParseVoteInfo("(0/3 Votes)\n你是房主，投票直接起飞！", 0, 3);
    if (!acCn.HasParsedRatio || acCn.Votes != 0 || acCn.Required != 3 || acCn.ExtraNote != "你是房主，投票直接起飞！")
        throw new Exception($"AntiCheat zh vote parse failed: {acCn.Votes}/{acCn.Required} '{acCn.ExtraNote}'");

    var acEn = UiCompat.ParseVoteInfo("(1/2 Votes)\r\n<color=#FFAA00>You are the host, your vote can force the autopilot.</color>", 1, 3);
    if (!acEn.HasParsedRatio || acEn.Required != 2 || acEn.ExtraNote != "You are the host, your vote can force the autopilot.")
        throw new Exception($"AntiCheat en/modded-req vote parse failed: {acEn.Votes}/{acEn.Required} '{acEn.ExtraNote}'");

    var vanillaVote = UiCompat.ParseVoteInfo("(0/2 票)", 0, 2);
    if (!vanillaVote.HasParsedRatio || vanillaVote.ExtraNote.Length != 0)
        throw new Exception($"vanilla vote extra should be empty: '{vanillaVote.ExtraNote}'");

    var emptyVote = UiCompat.ParseVoteInfo("", 1, 4);
    if (emptyVote.HasParsedRatio || emptyVote.Votes != 1 || emptyVote.Required != 4 || emptyVote.ExtraNote.Length != 0)
        throw new Exception("empty vote fallback failed");

    var bracken = UiCompat.ParseExternalTarget("(Spectating: Bracken) [1.5x]");
    if (!bracken.Valid || bracken.Name != "Bracken" || bracken.Zoom != "1.5x" || bracken.Secondary.Length != 0)
        throw new Exception($"SpectateEnemies bracken parse failed: {bracken.Name} | {bracken.Zoom}");

    var girl = UiCompat.ParseExternalTarget("(Spectating: DressGirl) [2.0x]\n(Targeting: Alice)");
    if (!girl.Valid || girl.Name != "DressGirl" || girl.Zoom != "2.0x" || girl.Secondary != "Targeting: Alice")
        throw new Exception($"SpectateEnemies girl parse failed: {girl.Name} | {girl.Zoom} | {girl.Secondary}");

    if (UiCompat.ParseExternalTarget("(Spectating: )").Valid || UiCompat.ParseExternalTarget("").Valid)
        throw new Exception("blank external target must be invalid");

    string hintCn = UiCompat.ExtractExternalControlHint(
        "Tell autopilot ship to leave early : [RMB] (Hold)\n\n\n\n\nSpectate Players: [E]\nFlashlight : [RMB]\nConfig Menu : [Insert]", true);
    if (!hintCn.Contains("[E] 切回队友") || !hintCn.Contains("[RMB] 手电"))
        throw new Exception($"SpectateEnemies zh hint failed: '{hintCn}'");

    string hintEn = UiCompat.ExtractExternalControlHint(
        "Tell autopilot ship to leave early : [RMB] (Hold)\n\n\nSpectate Enemies: [E]\nFlashlight : [RMB]", false);
    if (!hintEn.Contains("[E] Spectate Enemies"))
        throw new Exception($"SpectateEnemies en hint failed: '{hintEn}'");

    if (UiCompat.ComputeTargetPlateTopY(32f, false, 120f, 1080f, 106f) != 32f)
        throw new Exception("clock hidden should keep default topY");
    float shifted = UiCompat.ComputeTargetPlateTopY(32f, true, 118f, 1080f, 106f, 10f);
    if (MathF.Abs(shifted - 128f) > 0.01f)
        throw new Exception($"clock avoidance mismatch: {shifted}");
    float clamped = UiCompat.ComputeTargetPlateTopY(32f, true, 2000f, 1080f, 106f, 10f);
    if (clamped > 1080f - 106f - 160f + 0.01f)
        throw new Exception($"clock avoidance exceeded safe clamp: {clamped}");
}
Console.WriteLine("PASS UiCompat AntiCheat/QuickerVote, SpectateEnemies, and top-left clock avoidance checks");

// Predictive fixed-monitor deployment checks:
// 1. Ahead-of-travel diagonal & downstream next-room vantages dominate trailing chase stations.
// 2. Dead-ahead overhead close positions are penalized.
// 3. Approaching subjects never trigger premature distance repicks; receding / occluded subjects do.
// 4. PredictiveGlideSpeed keeps angular pan rate (v / r) safely under 165 deg/s at all distances.
{
    float forwardCorner = Shots.ScorePredictiveStation(
        dist: 8.5f, minDist: 1.85f, maxDist: 14.5f, idealDist: 8.2f,
        along: 7.8f, lateral: 2.6f, heightDelta: 1.9f,
        speed: 4.5f, visNow: 1.0f, futureRunwayScore: 5.2f,
        hasWallRoom: true, hasCeilingRoom: true, isRoomCorner: true, isNextRoom: false);

    float nextRoomCorner = Shots.ScorePredictiveStation(
        dist: 10.2f, minDist: 1.85f, maxDist: 14.5f, idealDist: 8.2f,
        along: 9.6f, lateral: 2.8f, heightDelta: 1.9f,
        speed: 4.5f, visNow: 1.0f, futureRunwayScore: 5.2f,
        hasWallRoom: true, hasCeilingRoom: true, isRoomCorner: true, isNextRoom: true);

    float trailingBehind = Shots.ScorePredictiveStation(
        dist: 4.3f, minDist: 1.85f, maxDist: 14.5f, idealDist: 8.2f,
        along: -4.0f, lateral: 1.2f, heightDelta: 1.7f,
        speed: 4.5f, visNow: 1.0f, futureRunwayScore: 1.0f,
        hasWallRoom: true, hasCeilingRoom: true, isRoomCorner: false, isNextRoom: false);

    float deadAheadLow = Shots.ScorePredictiveStation(
        dist: 2.8f, minDist: 1.85f, maxDist: 14.5f, idealDist: 8.2f,
        along: 2.4f, lateral: 0.3f, heightDelta: 1.4f,
        speed: 4.5f, visNow: 1.0f, futureRunwayScore: 2.4f,
        hasWallRoom: true, hasCeilingRoom: true, isRoomCorner: false, isNextRoom: false);

    if (forwardCorner <= trailingBehind + 4.0f)
        throw new Exception($"Predictive forward corner should dominate trailing behind: fwd={forwardCorner:F2} trail={trailingBehind:F2}");
    if (nextRoomCorner <= forwardCorner)
        throw new Exception($"Downstream next-room predictive corner should beat current-room equal visibility: next={nextRoomCorner:F2} cur={forwardCorner:F2}");
    if (forwardCorner <= deadAheadLow + 3.0f)
        throw new Exception($"Diagonal forward vantage should dominate dead-ahead low overhead: fwd={forwardCorner:F2} low={deadAheadLow:F2}");
    float shallowAhead = Shots.ScorePredictiveStation(
        dist: 3.4f, minDist: 1.95f, maxDist: 17.5f, idealDist: 9.8f,
        along: 3.0f, lateral: 1.6f, heightDelta: 1.8f,
        speed: 4.5f, visNow: 1.0f, futureRunwayScore: 3.5f,
        hasWallRoom: true, hasCeilingRoom: true, isRoomCorner: true, isNextRoom: false);
    if (forwardCorner <= shallowAhead + 1.5f)
        throw new Exception($"Deep arrival-compensated forward station should beat shallow 3m ahead when sprinting: deep={forwardCorner:F2} shallow={shallowAhead:F2}");
    if (!float.IsNegativeInfinity(Shots.ScorePredictiveStation(1.0f, 1.85f, 14.5f, 8.2f, 1f, 0.2f, 1f, 4f, 1f, 2f, true, true, false, false)))
        throw new Exception("Too-close predictive candidate must be rejected");

    // Approaching a far predictive station (16m away, running toward it at -4.5 m/s) must NOT repick!
    if (Shots.NeedsStation(16.0f, 14.5f, 0f, 1.0f, 5.0f, true, false, radialSpeed: -4.5f))
        throw new Exception("Approaching subject triggered premature repick on predictive station");
    // Receding past range (16m away, walking away at +3.5 m/s) MUST repick!
    if (!Shots.NeedsStation(16.0f, 14.5f, 0f, 1.0f, 5.0f, true, false, radialSpeed: 3.5f))
        throw new Exception("Receding subject beyond hold range failed to repick");
    // Genuine occlusion (>= 0.48s) MUST repick even when approaching!
    if (!Shots.NeedsStation(8.0f, 14.5f, 0.55f, 0f, 1.2f, true, false, radialSpeed: -2.0f))
        throw new Exception("Occluded station failed to repick");

    foreach (float dist in new[] { 3.5f, 6.0f, 10.0f })
    {
        float v = Shots.PredictiveGlideSpeed(8.0f, dist, 12.0f, transverseSin: 1.0f);
        float omegaDeg = (v / dist) * 57.2957795f;
        if (omegaDeg > 170f)
            throw new Exception($"PredictiveGlideSpeed perpendicular angular rate too high at r={dist}: v={v:F2} omega={omegaDeg:F1} deg/s");
    }
    // Hallway overtake (collinear sinTheta=0.25 at r=1.5m) must overtake sprinting players (>= 8.5 m/s) while keeping omega <= 175 deg/s
    float overtakeV = Shots.PredictiveGlideSpeed(10.0f, 1.5f, 16.0f, transverseSin: 0.25f, aimLagDeg: 4f);
    if (overtakeV < 12.0f)
        throw new Exception($"PredictiveGlideSpeed hallway overtake too slow: v={overtakeV:F2}");
    float throttledV = Shots.PredictiveGlideSpeed(10.0f, 1.5f, 16.0f, transverseSin: 0.25f, aimLagDeg: 24f);
    if (throttledV > overtakeV * 0.25f)
        throw new Exception($"PredictiveGlideSpeed failed to throttle under high aim lag: fast={overtakeV:F2} throttled={throttledV:F2}");
    if (Shots.PredictiveGlideSpeed(0.01f, 4.0f, 10.0f) != 0f)
        throw new Exception("PredictiveGlideSpeed must stop at arrival");
}
Console.WriteLine("PASS Predictive fixed-monitor scoring, approach-grace hold policy, and angular-safe glide speed");

// Strict zero-overshoot angular follow verification at 15/30/60/144 Hz:
// 1. High incoming velocity entering a nearby target or zero-error deadzone must NEVER cross target.
// 2. Hard sprint-to-stop in SoftZoneGimbal must NEVER overshoot past resting subject azimuth.
// 3. Instant lateral reversal must never coast in the old direction once target flips sign.
foreach (int hz in new[] { 15, 30, 60, 144 })
{
    float dt = 1f / hz;
    // Direct DampAngleNoOvershoot stress: +240 deg/s incoming velocity with only +2.5 deg remaining!
    float yaw = 10f, vel = 240f;
    for (int i = 0; i < hz; i++)
    {
        float next = SoftZoneGimbal.DampAngleNoOvershoot(yaw, 12.5f, ref vel, 0.14f, 240f, dt);
        float over = ((next - 12.5f + 540f) % 360f) - 180f;
        if (over > 0.001f)
            throw new Exception($"DampAngleNoOvershoot overshot target at {hz}Hz: next={next:F4} over={over:F4}");
        yaw = next;
    }
    if (MathF.Abs(((12.5f - yaw + 540f) % 360f) - 180f) > 0.05f)
        throw new Exception($"DampAngleNoOvershoot did not converge at {hz}Hz: yaw={yaw:F3}");

    // Zero-error deadzone entry with residual +180 deg/s velocity must stop at 0.000 deg overshoot!
    float deadVel = 180f;
    float deadOut = SoftZoneGimbal.DampAngleNoOvershoot(45f, 45f, ref deadVel, 0.14f, 240f, dt);
    if (MathF.Abs(deadOut - 45f) > 1e-4f || MathF.Abs(deadVel) > 1e-4f)
        throw new Exception($"Zero-error deadzone coasted at {hz}Hz: out={deadOut:F4} vel={deadVel:F4}");

    // Full SoftZoneGimbal sprint-to-hard-stop zero-overshoot test:
    var g = new SoftZoneGimbal();
    g.Reset(0f, 0f, 0f, 0f, 1f);
    float subX = 0f;
    for (int i = 0; i < (int)(0.75f * hz); i++)
    {
        subX += 6.0f * dt;
        g.Step(0f, 1.4f, -4.5f, subX, 1.1f, 0f, subX, 1.1f, 0f, subX, 1.1f, 0f, 0f, 66f, 16f / 9f, dt, 1f, 6.0f);
    }
    float restYaw = MathF.Atan2(subX, 4.5f) * 57.2957795f;
    float maxYawSeen = g.Yaw;
    for (int i = 0; i < (int)(1.8f * hz); i++)
    {
        float st = (i + 1) * dt;
        g.Step(0f, 1.4f, -4.5f, subX, 1.1f, 0f, subX, 1.1f, 0f, subX, 1.1f, 0f, st, 66f, 16f / 9f, dt, 1f, 0f);
        float over = ((g.Yaw - restYaw + 540f) % 360f) - 180f;
        if (over > 0.05f)
            throw new Exception($"SoftZoneGimbal overshot resting subject on hard stop at {hz}Hz: yaw={g.Yaw:F3} rest={restYaw:F3} over={over:F3}");
        if (g.Yaw > maxYawSeen) maxYawSeen = g.Yaw;
    }
}
Console.WriteLine("PASS Strict zero-overshoot angular damping & hard-stop tests at 15/30/60/144 Hz");

// Vanilla V81 stale disconnectedMidGame slot-reuse guard (alive controlled player must never be hidden)
if (!UiCompat.IsDisconnectedSlot(disconnectedMidGame: true, isPlayerControlled: false))
    throw new Exception("Uncontrolled mid-game disconnected slot should be skipped");
if (UiCompat.IsDisconnectedSlot(disconnectedMidGame: true, isPlayerControlled: true))
    throw new Exception("Reused active slot with stale disconnectedMidGame must remain visible");
if (UiCompat.IsDisconnectedSlot(disconnectedMidGame: false, isPlayerControlled: false))
    throw new Exception("Normal dead/uncontrolled slot must not be treated as disconnected");
if (UiCompat.IsDisconnectedSlot(disconnectedMidGame: false, isPlayerControlled: true))
    throw new Exception("Normal living controlled slot must remain visible");
Console.WriteLine("PASS Stale disconnectedMidGame reused-slot visibility guard");

// Ship takeoff vanilla-camera yield & zero-sawtooth vertical focus tracking (Titan drops / flying Cruisers)
{
    if (!Shots.AllowCustomSpectateCamera(deadHud: true, overrideSpectate: false, shipIsLeaving: false, externalSpectate: false, hasSpectateCam: true, activeIsSpectate: true))
        throw new Exception("Normal spectate must allow custom camera");
    if (Shots.AllowCustomSpectateCamera(deadHud: true, overrideSpectate: false, shipIsLeaving: true, externalSpectate: false, hasSpectateCam: true, activeIsSpectate: true))
        throw new Exception("Ship takeoff (shipIsLeaving=true) must immediately yield back to vanilla camera");
    if (Shots.AllowCustomSpectateCamera(deadHud: true, overrideSpectate: true, shipIsLeaving: false, externalSpectate: false, hasSpectateCam: true, activeIsSpectate: true))
        throw new Exception("overrideSpectateCamera must yield to vanilla");
    if (Shots.AllowCustomSpectateCamera(deadHud: true, overrideSpectate: false, shipIsLeaving: false, externalSpectate: true, hasSpectateCam: true, activeIsSpectate: true))
        throw new Exception("External spectator mod takeover must yield");

    // Multi-framerate Titan 22 m/s fast descent (-20m over 1.0s) & Cruiser parabolic jump (+18m/s -> -20m/s):
    // Must NEVER produce sawtooth hard snaps or upward bounce reversals during monotonic descent.
    foreach (int hz in new[] { 15, 30, 60, 144 })
    {
        float dt = 1f / hz;
        float targetY = 22f, smoothY = 22f, vel = 0f;
        float prevStep = 0f;
        int reversals = 0;
        float maxLag = 0f;
        for (int i = 0; i < hz; i++)
        {
            float vy = -20f;
            targetY += vy * dt;
            float nextY = Shots.SmoothFocusY(smoothY, targetY, ref vel, vy, dt, fastMode: false);
            float step = nextY - smoothY;
            if (step > 0.002f)
                throw new Exception($"Titan fast drop bounced upward at {hz}Hz step {i}: step={step:F4}");
            float maxExpected = MathF.Abs(vy) * dt * 1.45f + 0.12f;
            if (MathF.Abs(step) > maxExpected)
                throw new Exception($"Titan fast drop sawtooth snap at {hz}Hz step {i}: step={step:F4} > {maxExpected:F4}");
            if (prevStep < -0.005f && step > 0.005f) reversals++;
            prevStep = step;
            smoothY = nextY;
            maxLag = MathF.Max(maxLag, MathF.Abs(smoothY - targetY));
        }
        if (reversals > 0 || maxLag > 1.05f)
            throw new Exception($"Titan fast drop jitter/lag failed at {hz}Hz: rev={reversals} maxLag={maxLag:F3}");

        // Settle smoothly on landing without overshoot bounce
        for (int i = 0; i < hz; i++)
            smoothY = Shots.SmoothFocusY(smoothY, targetY, ref vel, 0f, dt, fastMode: false);
        if (MathF.Abs(smoothY - targetY) > 0.02f)
            throw new Exception($"Titan landing failed to settle at {hz}Hz: err={smoothY - targetY:F4}");

        // Flying Cruiser parabolic arc (fastMode=true): +18 m/s launch -> -20 m/s fall
        float cTarget = 0f, cSmooth = 0f, cVel = 0f, cVy = 18f, cMaxLag = 0f;
        for (int i = 0; i < (int)(1.9f * hz); i++)
        {
            cVy -= 20f * dt;
            cTarget += cVy * dt;
            float nextY = Shots.SmoothFocusY(cSmooth, cTarget, ref cVel, cVy, dt, fastMode: true);
            float step = MathF.Abs(nextY - cSmooth);
            float bound = MathF.Max(MathF.Abs(cVy), 4f) * dt * 1.55f + 0.12f;
            if (step > bound)
                throw new Exception($"Cruiser parabolic arc snap at {hz}Hz step {i}: step={step:F4} > {bound:F4}");
            cSmooth = nextY;
            cMaxLag = MathF.Max(cMaxLag, MathF.Abs(cSmooth - cTarget));
        }
        if (cMaxLag > 0.72f)
            throw new Exception($"Cruiser parabolic arc vertical lag too high at {hz}Hz: maxLag={cMaxLag:F3}");

        // Genuine >8m teleport snaps immediately with zero residual velocity
        float tpVel = -15f;
        float tpOut = Shots.SmoothFocusY(2f, 220f, ref tpVel, 0f, dt, fastMode: false);
        if (MathF.Abs(tpOut - 220f) > 1e-4f || tpVel != 0f)
            throw new Exception($"Teleport snap failed at {hz}Hz: out={tpOut} vel={tpVel}");
    }
}
Console.WriteLine("PASS Ship takeoff vanilla-camera yield & zero-sawtooth vertical focus tracking at 15/30/60/144 Hz");

// Perspective polish tests (beta.4):
// 1. AdvanceArcYaw: static target matches exact SmootherStep arc; spinning/zenith target NEVER winds up 360 deg or spikes.
// 2. EmergencyConeRate: zero below 0.45m or inside 38 deg cone, smooth distance ramp (no 0.60m step discontinuity).
// 3. ZenithPenaltyFactor: penalizes steeply overhead stair spots while preserving normal angles.
// 4. SelectElevatorCorner: picks farthest upper cabin corner with 0.45m hysteresis and prevents corner-trapping.
// 5. SmoothFirstPersonYaw: filters remote network yaw steps with low latency and snaps >95 deg teleports.
// 6. Outdoor aerial ScorePredictiveStation: favors diagonal lateral offset over dead-ahead centerline.
foreach (int hz in new[] { 15, 30, 60, 144 })
{
    float dt = 1f / hz;

    // 1A. Static target (0 deg -> +140 deg over 1.2s): reaches exact +140 deg smoothly with no overshoot.
    float curYaw = 0f, prevP = 0f;
    bool hasYaw = false;
    int steps = (int)(1.2f * hz);
    for (int i = 1; i <= steps; i++)
    {
        float p = Shots.SmootherStep((float)i / steps);
        float prev = curYaw;
        float y = Shots.AdvanceArcYaw(ref curYaw, ref hasYaw, ref prevP, 0f, 140f, 3.0f, p, dt, 260f);
        if (MathF.Abs(y - prev) > 260f * dt + 0.05f)
            throw new Exception($"AdvanceArcYaw static exceeded rate cap at {hz}Hz: step={y - prev:F2}");
    }
    if (MathF.Abs(((140f - curYaw + 540f) % 360f) - 180f) > 1.5f)
        throw new Exception($"AdvanceArcYaw static failed to converge at {hz}Hz: yaw={curYaw:F2}");

    // 1B. Continuously spinning target (720 deg/s rotation + zenith jitter) during 1.0s blend:
    // Must NEVER wind up multi-revolution or exceed maxDegPerSec * dt per frame!
    curYaw = 0f; prevP = 0f; hasYaw = false;
    float totalAbsTurn = 0f;
    for (int i = 1; i <= hz; i++)
    {
        float p = Shots.SmootherStep((float)i / hz);
        float prev = curYaw;
        float spinTarget = (i * dt * 720f) % 360f;
        float horizR = (i % 4 == 0) ? 0.12f : 1.5f; // periodic zenith singularity
        float y = Shots.AdvanceArcYaw(ref curYaw, ref hasYaw, ref prevP, 0f, spinTarget, horizR, p, dt, 260f);
        float frameStep = MathF.Abs(y - prev);
        if (frameStep > 260f * dt + 0.05f)
            throw new Exception($"AdvanceArcYaw spinning spiked at {hz}Hz: frameStep={frameStep:F2}");
        totalAbsTurn += frameStep;
    }
    if (totalAbsTurn > 265f)
        throw new Exception($"AdvanceArcYaw wound up excessively at {hz}Hz: total={totalAbsTurn:F1}");

    // BoundedArcDelta always stays within [-180, 180]
    if (MathF.Abs(Shots.BoundedArcDelta(350f, 10f) - 20f) > 0.01f
        || MathF.Abs(Shots.BoundedArcDelta(10f, 350f) + 20f) > 0.01f)
        throw new Exception("BoundedArcDelta wrap failed");

    // 2. SmoothFirstPersonYaw: 10Hz remote stepping filtered smoothly; >95 deg snaps immediately
    float fpYaw = 0f;
    float maxStep = 0f;
    for (int i = 0; i < hz; i++)
    {
        float target = (i / Math.Max(1, hz / 10)) * 12f; // 12 deg steps at 10Hz
        float next = Shots.SmoothFirstPersonYaw(fpYaw, target, dt, 28f);
        maxStep = MathF.Max(maxStep, MathF.Abs(next - fpYaw));
        fpYaw = next;
    }
    if (hz >= 60 && maxStep >= 10f)
        throw new Exception($"SmoothFirstPersonYaw failed to soften 12-deg network step at {hz}Hz: maxStep={maxStep:F2}");
    if (MathF.Abs(Shots.SmoothFirstPersonYaw(10f, 175f, dt, 28f) - 175f) > 0.01f)
        throw new Exception("SmoothFirstPersonYaw >95 deg teleport did not snap");
}

// EmergencyConeRate continuity (zero below 0.45m or <= 38 deg; monotonic ramp across 0.45..0.90m)
if (Shots.EmergencyConeRate(90f, 0.40f) != 0f || Shots.EmergencyConeRate(37.5f, 2.0f) != 0f)
    throw new Exception("EmergencyConeRate gate failed");
float r60 = Shots.EmergencyConeRate(80f, 0.60f, 38f, 420f);
float r61 = Shots.EmergencyConeRate(80f, 0.61f, 38f, 420f);
float r95 = Shots.EmergencyConeRate(80f, 0.95f, 38f, 420f);
if (!(r60 > 0f && MathF.Abs(r61 - r60) < 15f && r95 >= 419f))
    throw new Exception($"EmergencyConeRate smooth ramp failed: r60={r60:F1} r61={r61:F1} r95={r95:F1}");

// ZenithPenaltyFactor: overhead stair singularity strongly penalized, normal 30-deg chase untouched
if (Shots.ZenithPenaltyFactor(3.0f, 1.2f) < 0.99f || Shots.ZenithPenaltyFactor(0.20f, 1.2f) > 0.30f)
    throw new Exception("ZenithPenaltyFactor failed");

// SelectElevatorCorner: player in (+0.8, -0.8) corner -> picks opposite (-0.95, +0.95) corner 3, with hysteresis
int cOpp = Shots.SelectElevatorCorner(-1, 0.8f, -0.8f);
if (cOpp != 3) throw new Exception($"Elevator corner should pick opposite corner 3, got {cOpp}");
// Small shift near center must hold current corner (hysteresis prevents flicker)
int cHold = Shots.SelectElevatorCorner(3, 0.05f, -0.05f);
if (cHold != 3) throw new Exception($"Elevator corner hysteresis failed, switched to {cHold}");
// Moving right into corner 3 must switch away to opposite corner 0
int cEvade = Shots.SelectElevatorCorner(3, -0.85f, 0.85f);
if (cEvade != 0) throw new Exception($"Elevator corner close-evade failed, got {cEvade}");

// Outdoor aerial lateral offset preference over dead-ahead centerline
float aerialDiag = Shots.ScorePredictiveStation(
    dist: 10.0f, minDist: 2.6f, maxDist: 20.0f, idealDist: 10.5f,
    along: 8.8f, lateral: 4.5f, heightDelta: 3.5f,
    speed: 6.5f, visNow: 1.0f, futureRunwayScore: 3.7f,
    hasWallRoom: true, hasCeilingRoom: true, isRoomCorner: false, isNextRoom: false,
    outdoorAerial: true);
float aerialCenterline = Shots.ScorePredictiveStation(
    dist: 10.0f, minDist: 2.6f, maxDist: 20.0f, idealDist: 10.5f,
    along: 9.8f, lateral: 0.4f, heightDelta: 3.5f,
    speed: 6.5f, visNow: 1.0f, futureRunwayScore: 3.7f,
    hasWallRoom: true, hasCeilingRoom: true, isRoomCorner: false, isNextRoom: false,
    outdoorAerial: true);
if (aerialDiag <= aerialCenterline + 3.0f)
    throw new Exception($"Outdoor aerial should strongly prefer diagonal lateral mount over sprint centerline: diag={aerialDiag:F2} center={aerialCenterline:F2}");

// BlendCenterWeight continuity across close rebound (0.65..1.50m, zero 0->0.99 step jump!)
if (Shots.BlendCenterWeight(0.5f, 0.60f) != 0f)
    throw new Exception("BlendCenterWeight must be 0 below 0.65m");
float bc74 = Shots.BlendCenterWeight(0.5f, 0.74f);
float bc76 = Shots.BlendCenterWeight(0.5f, 0.76f);
float bc160 = Shots.BlendCenterWeight(0.5f, 1.60f);
if (!(bc74 > 0f && MathF.Abs(bc76 - bc74) < 0.03f && MathF.Abs(bc160 - 1.0f) < 1e-4f))
    throw new Exception($"BlendCenterWeight continuity failed: w74={bc74:F3} w76={bc76:F3} w160={bc160:F3}");

// ShouldClassifyAsVehicle: facility/ship override stale vehicle flags; remote seated driver binds without inVehicleAnim
if (Shots.ShouldClassifyAsVehicle(insideFactory: true, inShip: false, inVehicleAnim: true, hasNearbyVehicle: true, isSeatedInVehicle: true, vehicleSpeedSq: 100f))
    throw new Exception("Inside facility must never classify as Vehicle even with stale driver flags");
if (Shots.ShouldClassifyAsVehicle(insideFactory: false, inShip: true, inVehicleAnim: true, hasNearbyVehicle: true, isSeatedInVehicle: true, vehicleSpeedSq: 100f))
    throw new Exception("Inside ship must never classify as Vehicle even with stale driver flags");
if (!Shots.ShouldClassifyAsVehicle(insideFactory: false, inShip: false, inVehicleAnim: false, hasNearbyVehicle: true, isSeatedInVehicle: true, vehicleSpeedSq: 0f))
    throw new Exception("Remote seated driver (inVehicleAnim=false on V81 client) must classify as Vehicle");
if (Shots.ShouldClassifyAsVehicle(insideFactory: false, inShip: false, inVehicleAnim: false, hasNearbyVehicle: false, isSeatedInVehicle: true, vehicleSpeedSq: 50f))
    throw new Exception("Distant stale vehicle (>8m) must not classify as Vehicle");

// Cross-mod polish checks (HostRandomSize scale normalization + adaptive LocalReveal detail texture)
if (Shots.SubjectHeightScale(1f) != 1f || Shots.SubjectHeightScale(float.NaN) != 1f || Shots.SubjectHeightScale(0f) != 1f)
    throw new Exception("SubjectHeightScale baseline/guard failed");
if (MathF.Abs(Shots.SubjectHeightScale(0.35f) - 0.35f) > 1e-4f || MathF.Abs(Shots.SubjectHeightScale(3.5f) - 2.2f) > 1e-4f)
    throw new Exception("SubjectHeightScale clamp failed");
if (MathF.Abs(Shots.SubjectWidthScale(0.5f, 1.4f) - 1.4f) > 1e-4f || Shots.SubjectWidthScale(float.NaN, -0.01f) != 1f)
    throw new Exception("SubjectWidthScale failed");
if (MathF.Abs(Shots.ScaleFollowDistance(2.45f, 1f) - 2.45f) > 1e-4f || Shots.ScaleFollowDistance(2.45f, 0.35f) >= 1.65f || Shots.ScaleFollowDistance(2.45f, 1.4f) <= 2.95f)
    throw new Exception("ScaleFollowDistance failed");
if (MathF.Abs(Shots.ScaleFollowHeight(1.15f, 1f) - 1.15f) > 1e-4f || Shots.ScaleFollowHeight(1.15f, 0.35f) >= 0.70f || Shots.ScaleFollowHeight(1.15f, 1.4f) <= 1.40f)
    throw new Exception("ScaleFollowHeight failed");
if (MathF.Abs(Shots.ScaleHideRadius(0.58f, 1f, 1f) - 0.58f) > 1e-4f || Shots.ScaleHideRadius(0.58f, 0.35f, 0.35f) >= 0.35f || Shots.ScaleHideRadius(1.05f, 1.4f, 1.4f) <= 1.30f)
    throw new Exception("ScaleHideRadius failed");
var detLow = Shots.DetailTextureSize(860, 520);
var det1080 = Shots.DetailTextureSize(1920, 1080);
var det1440 = Shots.DetailTextureSize(2560, 1440);
var det4k = Shots.DetailTextureSize(3840, 2160);
var detUltra = Shots.DetailTextureSize(3440, 1440);
if (detLow != (432, 260) || det1080 != (960, 540) || det1440 != (1280, 720) || det4k != (1280, 720)
    || detUltra.width != 1280 || detUltra.height < 520 || detUltra.height > 544
    || det1080.width % 4 != 0 || det1080.height % 4 != 0)
    throw new Exception($"DetailTextureSize unexpected: low={detLow} 1080={det1080} 1440={det1440} 4k={det4k} ultra={detUltra}");
if (!UiCompat.IsFailureLatchedForHost(true, true)
    || UiCompat.IsFailureLatchedForHost(true, false)
    || UiCompat.IsFailureLatchedForHost(false, true)
    || UiCompat.IsFailureLatchedForHost(false, false))
    throw new Exception("IsFailureLatchedForHost must only suppress the exact faulting HUDManager instance");

// ClientPlayerList-aware disconnected slot check: dead player in reused slot (stale disconnectedMidGame=true,
// isPlayerControlled=false, still in ClientPlayerList) MUST remain visible in dead spectator bar & round report,
// while truly disconnected slots (removed from ClientPlayerList) MUST be excluded.
if (UiCompat.IsDisconnectedSlot(disconnectedMidGame: true, isPlayerControlled: false, hasClientPlayerList: true, inClientPlayerList: true))
    throw new Exception("Dead player in reused slot present in ClientPlayerList must NOT be treated as disconnected");
if (!UiCompat.IsDisconnectedSlot(disconnectedMidGame: true, isPlayerControlled: false, hasClientPlayerList: true, inClientPlayerList: false))
    throw new Exception("Player absent from ClientPlayerList with isPlayerControlled=false must be treated as disconnected");
if (!UiCompat.IsDisconnectedSlot(disconnectedMidGame: false, isPlayerControlled: false, hasClientPlayerList: true, inClientPlayerList: false))
    throw new Exception("Ghost dead/empty slot absent from ClientPlayerList must be treated as disconnected");
if (UiCompat.IsDisconnectedSlot(disconnectedMidGame: true, isPlayerControlled: true, hasClientPlayerList: true, inClientPlayerList: false))
    throw new Exception("Actively controlled player must never be treated as disconnected");

// IsEffectivelyInsideFacility: desynced remote isInsideFactory=false rescued by dungeon tile or underground Y
if (Shots.IsEffectivelyInsideFacility(false, true, true, -224f, true))
    throw new Exception("Player in ship must never classify as inside facility");
if (!Shots.IsEffectivelyInsideFacility(true, false, false, 10f, false))
    throw new Exception("Synced isInsideFactory=true must classify as inside facility");
if (!Shots.IsEffectivelyInsideFacility(false, false, true, -10f, true))
    throw new Exception("Player inside dungeon tile with desynced flag must classify as inside facility");
if (!Shots.IsEffectivelyInsideFacility(false, false, false, -224.78f, true))
    throw new Exception("Player underground at y=-224 with active dungeon and desynced flag must classify as inside facility");
if (Shots.IsEffectivelyInsideFacility(false, false, false, -224f, false))
    throw new Exception("Void fall on moon without dungeon must not classify as inside facility");
if (Shots.IsEffectivelyInsideFacility(false, false, false, 12f, true))
    throw new Exception("Normal outdoor player must not classify as inside facility");

// Hold-Tab target picker column layout & short-tap vs hold state machine across 15/30/60/144 Hz
if (UiCompat.PickerColumns(1) != 1 || UiCompat.PickerColumns(3) != 1
    || UiCompat.PickerColumns(4) != 2 || UiCompat.PickerColumns(8) != 2
    || UiCompat.PickerColumns(12) != 3 || UiCompat.PickerColumns(21) != 3
    || UiCompat.PickerColumns(22) != 4 || UiCompat.PickerColumns(32) != 4)
    throw new Exception("PickerColumns layout breakpoints unexpected");
foreach (int hz in new[] { 15, 30, 60, 144 })
{
    float dt = 1f / hz;
    UiCompat.HoldToggleState hs = default;
    // Short tap (< 0.18s) -> triggers ShortTap on release without opening picker
    var o0 = UiCompat.StepHoldToggle(ref hs, true, true, false, true, dt);
    if (o0.ShortTap || o0.HoldActive) throw new Exception("Immediate press must not open picker or tap");
    var o1 = UiCompat.StepHoldToggle(ref hs, false, false, true, true, dt);
    if (!o1.ShortTap || o1.HoldActive) throw new Exception("Quick release must emit ShortTap");

    // Hold (>= 0.18s) -> opens picker, release closes WITHOUT emitting ShortTap
    hs = default;
    UiCompat.StepHoldToggle(ref hs, true, true, false, true, dt);
    bool opened = false;
    for (int f = 0; f < hz; f++)
    {
        var step = UiCompat.StepHoldToggle(ref hs, false, true, false, true, dt);
        if (step.ShortTap) throw new Exception("Holding must never emit ShortTap");
        if (step.HoldActive) { opened = true; break; }
    }
    if (!opened) throw new Exception($"Hold >= 0.18s failed to open picker at {hz} Hz");
    var rel = UiCompat.StepHoldToggle(ref hs, false, false, true, true, dt);
    if (rel.ShortTap || rel.HoldActive) throw new Exception("Releasing after hold must close picker without ShortTap");

    // Interruption (menu/ESC) while picker open -> cancels cleanly and later release does not emit ShortTap
    hs = default;
    UiCompat.StepHoldToggle(ref hs, true, true, false, true, 0.25f);
    var cancel = UiCompat.StepHoldToggle(ref hs, false, true, false, false, dt);
    if (cancel.HoldActive || cancel.ShortTap) throw new Exception("Interruption must close picker cleanly");
    var afterCancel = UiCompat.StepHoldToggle(ref hs, false, false, true, false, dt);
    if (afterCancel.ShortTap || afterCancel.HoldActive) throw new Exception("Release after interruption must not emit ShortTap");
}

// Predictive Fixed-Monitor v2 checks: proactive handover, close-range retreat, heading turn-intent blend,
// smart CCTV cut vs same-room glide, hysteresis, aperture/truss/lateral-clearance scoring, and multi-Hz simulation.
if (!Shots.NeedsStation(0.70f, 16.5f, 0f, 0f, 1.0f, true, false, 0f, tooCloseFor: 0.26f))
    throw new Exception("NeedsStation must evict close-range (0.6-1.1m) face/backpack stall after 0.25s");
if (Shots.NeedsStation(6.0f, 16.5f, 0f, 0f, 2.5f, true, false, -2.5f, 0f, predictedBlocked: false, predictedOutOfRange: false, speed: 5.0f))
    throw new Exception("NeedsStation must hold steady while approaching clear station");
if (!Shots.NeedsStation(9.0f, 16.5f, 0f, 0f, 2.2f, true, false, 3.0f, 0f, predictedBlocked: true, predictedOutOfRange: false, speed: 4.5f))
    throw new Exception("NeedsStation must trigger proactive handover before predicted wall occlusion");
if (Shots.NeedsStation(9.0f, 16.5f, 0f, 0f, 0.9f, true, false, 3.0f, 0f, predictedBlocked: true, predictedOutOfRange: false, speed: 4.5f))
    throw new Exception("NeedsStation proactive handover must respect minimum indoor dwell age");

var (hbStraightX, hbStraightZ) = Shots.PredictHeadingBlend(0f, 6.0f, 6.0f, 0f, 1f);
var (hbTurnX, hbTurnZ) = Shots.PredictHeadingBlend(0f, 5.0f, 5.0f, 1f, 0f);
if (hbStraightZ < 0.99f || hbTurnX < 0.45f)
    throw new Exception($"PredictHeadingBlend failed: straight=({hbStraightX:F2},{hbStraightZ:F2}) turn=({hbTurnX:F2},{hbTurnZ:F2})");

if (Shots.ShouldCutMonitorTransition(6.5f, directClear: true, wasBlocked: false, subjectSpeed: 4.0f, routeWaypoints: 2, indoor: true))
    throw new Exception("Short direct same-room indoor transition should glide smoothly");
if (!Shots.ShouldCutMonitorTransition(18.0f, directClear: false, wasBlocked: false, subjectSpeed: 6.0f, routeWaypoints: 4, indoor: true))
    throw new Exception("Long multi-room indoor transition should use crisp CCTV cut instead of 2.5s chase flight");
if (!Shots.ShouldCutMonitorTransition(6.0f, directClear: false, wasBlocked: true, subjectSpeed: 3.5f, routeWaypoints: 3, indoor: true))
    throw new Exception("Occluded recovery transition should cut directly to clear forward vantage");
if (Shots.ShouldCommitProactiveStation(emergency: false, travelMeters: 2.0f, candidateScore: 12f, currentScore: 5f, currentPredBlocked: true))
    throw new Exception("Proactive switch should reject micro-hops < 3.0m");
if (Shots.ShouldCommitProactiveStation(emergency: false, travelMeters: 8.0f, candidateScore: 6.5f, currentScore: 6.0f, currentPredBlocked: false))
    throw new Exception("Proactive non-blocked switch must require clear score hysteresis");
if (!Shots.ShouldCommitProactiveStation(emergency: false, travelMeters: 8.0f, candidateScore: 6.8f, currentScore: 6.0f, currentPredBlocked: true))
    throw new Exception("Proactive predicted-blocked switch should commit when new vantage beats current");

float cleanJunction = Shots.ScorePredictiveStation(
    8.5f, 2.0f, 17.5f, 9.6f, 7.6f, 3.8f, 1.9f, 5.5f, 1.0f, 4.5f, true, true, true, false,
    outdoorAerial: false, sightClarity: 1.0f, apertureClear: 1.0f, minPathClearance: 2.6f, isJunctionCorner: true);
float keyholeBeam = Shots.ScorePredictiveStation(
    8.5f, 2.0f, 17.5f, 9.6f, 7.6f, 3.8f, 1.9f, 5.5f, 1.0f, 4.5f, true, true, true, false,
    outdoorAerial: false, sightClarity: 0.25f, apertureClear: 0.25f, minPathClearance: 2.6f, isJunctionCorner: false);
float overheadPath = Shots.ScorePredictiveStation(
    8.5f, 2.0f, 17.5f, 9.6f, 7.6f, 0.3f, 1.9f, 5.5f, 1.0f, 4.5f, true, true, true, false,
    outdoorAerial: false, sightClarity: 1.0f, apertureClear: 1.0f, minPathClearance: 0.3f, isJunctionCorner: false);
if (cleanJunction <= keyholeBeam + 4.0f || cleanJunction <= overheadPath + 3.5f)
    throw new Exception($"Predictive v2 scoring failed: clean={cleanJunction:F2} keyhole={keyholeBeam:F2} overhead={overheadPath:F2}");

// Large-lobby (1..48 players) settlement layout, inclusion, and note cleaning checks
for (int n = 1; n <= 48; n++)
{
    int cols = Shots.Columns(n);
    int lines = (n + cols - 1) / cols;
    if (cols < 1 || cols > 5 || lines > 10)
        throw new Exception($"Columns grid out of bounds for n={n}: cols={cols} lines={lines}");
}
if (!UiCompat.ShouldIncludeInRoundReport(true, false, true, true, true)
    || !UiCompat.ShouldIncludeInRoundReport(false, true, false, true, true)
    || UiCompat.ShouldIncludeInRoundReport(false, true, true, true, false)
    || UiCompat.ShouldIncludeInRoundReport(false, false, false, true, false)
    || !UiCompat.ShouldIncludeInRoundReport(false, true, true, false, true))
    throw new Exception("ShouldIncludeInRoundReport classification failed");

if (UiCompat.CleanReportNotes("Notes: \n") != string.Empty
    || UiCompat.CleanReportNotes("评语:\n") != string.Empty
    || UiCompat.CleanReportNotes("评语：\n  ") != string.Empty
    || UiCompat.CleanReportNotes("死因:\n* 被打死了\n") != "被打死了"
    || UiCompat.CleanReportNotes("评语:\n* 最疑神疑鬼的员工。\n* 受伤次数最多。\n") != "最疑神疑鬼的员工。 · 受伤次数最多。"
    || UiCompat.CleanReportNotes("Notes: * Most profitable") != "Most profitable")
    throw new Exception("CleanReportNotes normalization failed");

// Steam lobby fallback chat wire codec checks
string encLobby = ChatProtocol.EncodeLobbyChat(7, "  前面有狗: 快跑!  ");
if (encLobby != "7:前面有狗: 快跑!")
    throw new Exception($"EncodeLobbyChat mismatch: {encLobby}");
if (!ChatProtocol.TryDecodeLobbyChat(encLobby, out int dSeq, out string dText) || dSeq != 7 || dText != "前面有狗: 快跑!")
    throw new Exception($"TryDecodeLobbyChat mismatch: seq={dSeq} text={dText}");
if (ChatProtocol.TryDecodeLobbyChat("0:bad", out _, out _)
    || ChatProtocol.TryDecodeLobbyChat("-1:bad", out _, out _)
    || ChatProtocol.TryDecodeLobbyChat("abc:bad", out _, out _)
    || ChatProtocol.TryDecodeLobbyChat("5:   ", out _, out _)
    || ChatProtocol.EncodeLobbyChat(0, "hi") != string.Empty)
    throw new Exception("Lobby chat codec rejected invalid input check failed");

// Multi-framerate fixed-monitor v2 proactive handover simulation (L-corridor sprint + close approach)
foreach (int mHz in new[] { 15, 30, 60, 144 })
{
    float mDt = 1f / mHz;
    float mCamX = 2.6f, mCamZ = 10.0f;
    float mAge = 0f, mCloseT = 0f, mMoveT = 0f;
    int mRepicks = 0;
    for (int mF = 0; mF < 10 * mHz; mF++)
    {
        float mT = mF * mDt;
        // 0..4s sprint north along x=0 (0 -> 24m), 4..10s turn east along z=24 (0 -> 30m)
        float mSubX = mT < 4f ? 0f : (mT - 4f) * 5.0f;
        float mSubZ = mT < 4f ? mT * 6.0f : 24f;
        float mVelX = mT < 4f ? 0f : 5.0f, mVelZ = mT < 4f ? 6.0f : 0f;
        float mSpd = MathF.Sqrt(mVelX * mVelX + mVelZ * mVelZ);
        float mDist = MathF.Sqrt((mSubX - mCamX) * (mSubX - mCamX) + (mSubZ - mCamZ) * (mSubZ - mCamZ));
        float mRad = mDist > 0.05f ? ((mSubX - mCamX) * mVelX + (mSubZ - mCamZ) * mVelZ) / mDist : 0f;
        mCloseT = mDist < 1.18f && mRad < 1.25f ? mCloseT + mDt : 0f;
        mAge += mDt;

        // Predict 0.9s ahead along current corridor; wall corner blocks sight once player turns >1m past corner
        float mPredX = mSubX + mVelX * 0.9f, mPredZ = mSubZ + mVelZ * 0.9f;
        bool mPredBlocked = mT >= 3.4f && mCamZ < 22f && mPredX > 1.0f;
        bool mPredOut = MathF.Sqrt((mPredX - mCamX) * (mPredX - mCamX) + (mPredZ - mCamZ) * (mPredZ - mCamZ)) > 15.5f;
        if (Shots.NeedsStation(mDist, 16.5f, 0f, 0f, mAge, true, false, mRad, mCloseT, mPredBlocked, mPredOut, mSpd))
        {
            float mNextX = mT < 3.4f ? 2.6f : mPredX + 8.0f;
            float mNextZ = mT < 3.4f ? mPredZ + 8.5f : 26.6f;
            float mTravel = MathF.Sqrt((mNextX - mCamX) * (mNextX - mCamX) + (mNextZ - mCamZ) * (mNextZ - mCamZ));
            bool mCut = Shots.ShouldCutMonitorTransition(mTravel, mTravel < 9.5f, mPredBlocked, mSpd, mTravel < 9.5f ? 2 : 4, true);
            if (!mCut) mMoveT += 0.65f;
            mCamX = mNextX; mCamZ = mNextZ;
            mAge = 0f; mCloseT = 0f;
            mRepicks++;
        }
    }
    float mStill = 1f - mMoveT / 10f;
    if (mRepicks < 2 || mRepicks > 5 || mStill < 0.85f)
        throw new Exception($"Monitor v2 sim regression at {mHz}Hz: repicks={mRepicks} still={mStill:P1}");
}
Console.WriteLine("PASS Perspective, Monitor v2 proactive handover, large-lobby settlement, & Steam lobby chat fallback at 15/30/60/144 Hz");

// Native CN/EN language auto-detection & pure single-language config description checks
if (!UiCompat.DetectChineseDefault(true, "en-US", false)
    || !UiCompat.DetectChineseDefault(false, "zh-CN", false)
    || !UiCompat.DetectChineseDefault(false, "zh-TW", false)
    || !UiCompat.DetectChineseDefault(false, "zh-Hans", false)
    || !UiCompat.DetectChineseDefault(false, "en-US", true)
    || UiCompat.DetectChineseDefault(false, "en-US", false)
    || UiCompat.DetectChineseDefault(false, "ja-JP", false))
    throw new Exception("DetectChineseDefault matrix failed");

if (UiCompat.ConfigKeys.Length != 22)
    throw new Exception($"Expected 22 config keys, got {UiCompat.ConfigKeys.Length}");

foreach (string key in UiCompat.ConfigKeys)
{
    string zhDesc = UiCompat.GetConfigDescription(key, true);
    string enDesc = UiCompat.GetConfigDescription(key, false);
    if (string.IsNullOrWhiteSpace(zhDesc) || zhDesc.Length > 160 || zhDesc.Contains("[中文]"))
        throw new Exception($"Invalid CN config description for {key} (len={zhDesc.Length}): {zhDesc}");
    if (string.IsNullOrWhiteSpace(enDesc) || enDesc.Length > 160 || enDesc.Contains("[中文]"))
        throw new Exception($"Invalid EN config description for {key} (len={enDesc.Length}): {enDesc}");
    foreach (char descCh in enDesc)
        if (descCh >= '\u4e00' && descCh <= '\u9fff')
            throw new Exception($"CJK leak in EN description for {key}: {enDesc}");
}
Console.WriteLine("PASS Native CN/EN auto-detection & 22 pure single-language config descriptions (<=160 chars)");
