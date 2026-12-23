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

foreach (int hz in new[] {15, 30, 60, 144})
{
    var view = new RouteLook();
    view.Turn(250f, -100f);
    for (int i = 0; i < 3 * hz; i++) view.Tick(1f / hz);
    if (Math.Abs(view.Offset.yaw - 30f) > .001f || Math.Abs(view.Offset.pitch - 12f) > .001f)
        throw new Exception("manual hold");
    view.Tick(.42f);
    var before = view.Offset;
    if (before.yaw <= 0 || before.yaw >= 30) throw new Exception("missing blend");
    view.Turn(-10f, 0);
    if (Math.Abs(view.Offset.yaw - before.yaw + 1.2f) > .001f) throw new Exception("resume snap");
    view.Turn(-5000, 5000);
    if (view.Offset != (-160f, -75f)) throw new Exception("limits");
    for (int i = 0; i < 7 * hz; i++) view.Tick(1f / hz);
    if (view.Offset != (0f,0f)) throw new Exception("did not recenter");
}
Console.WriteLine("PASS manual hold, ease, interrupt, limits and recenter at 15/30/60/144 Hz");

// SoftZoneGimbal tests at 15/30/60/144 Hz: wide calm deadzone, gentle idle recenter, soft-to-hard sprint guard, overhead/spiral poles
foreach (int hz in new[] { 15, 30, 60, 144 })
{
    float dt = 1f / hz;
    var g = new SoftZoneGimbal();

    // 1. Wide central breathing / micro-pacing: subject paces and bobs within central ~34% of FOV -> camera stays completely calm
    g.Reset(0f, 0f, 0f, 0f, 1f);
    float maxYawDrift = 0f, maxPitchDrift = 0f;
    for (int i = 0; i < 3 * hz; i++)
    {
        float t = i * dt;
        float x = 1.15f * MathF.Sin(t * 2.2f);
        float y = 1.10f + 0.20f * MathF.Sin(t * 4.5f);
        g.Step(0f, 1.55f, -5.0f, x, y, 0f, x, y, 0f, x, y, 0f, 0f, 66f, 16f / 9f, dt, 1f, 1.0f);
        maxYawDrift = MathF.Max(maxYawDrift, MathF.Abs(((g.Yaw + 180f) % 360f) - 180f));
        maxPitchDrift = MathF.Max(maxPitchDrift, MathF.Abs(g.Pitch));
    }
    if (maxYawDrift > 0.25f || maxPitchDrift > 0.25f)
        throw new Exception($"softzone rigid jitter during central pacing at {hz}Hz yaw={maxYawDrift} pitch={maxPitchDrift}");

    // 2. Post-stop gentle slow recenter (1.1s-2.6s) then strict zero-drift lock:
    // Subject walks to ~30% horizontal offset and stops.
    foreach (float aspect in new[] { 4f / 3f, 16f / 9f, 21f / 9f })
    {
        g.Reset(0f, 0f, 0f, 0f, 1f);
        float tanH = MathF.Tan(33f * 0.0174532925f) * aspect;
        float offsetX = 0.30f * 4.0f * tanH;
        // Brief real walk to arm recenter
        for (int i = 0; i < (int)(0.4f * hz); i++)
            g.Step(0f, 1.4f, -4.0f, offsetX, 1.1f, 0f, offsetX, 1.1f, 0f, offsetX, 1.1f, 0f, 0f, 66f, aspect, dt, 1f, 2.2f);
        float yawAtStop = g.Yaw;
        float maxRecenterRate = 0f;
        // 0..1.0s stopped: must remain completely calm (no eager snap)
        for (int i = 0; i < hz; i++)
        {
            float st = (i + 1) * dt;
            g.Step(0f, 1.4f, -4.0f, offsetX, 1.1f, 0f, offsetX, 1.1f, 0f, offsetX, 1.1f, 0f, st, 66f, aspect, dt, 1f, 0f);
            if (MathF.Abs(((g.Yaw - yawAtStop + 540f) % 360f) - 180f) > 0.2f)
                throw new Exception($"recentered too early at {hz}Hz t={st}");
        }
        // 1.0..2.8s stopped: gentle slow recenter toward inner comfort band
        for (int i = 0; i < (int)(1.8f * hz); i++)
        {
            float st = 1.0f + (i + 1) * dt;
            float beforeY = g.Yaw;
            g.Step(0f, 1.4f, -4.0f, offsetX, 1.1f, 0f, offsetX, 1.1f, 0f, offsetX, 1.1f, 0f, st, 66f, aspect, dt, 1f, 0f);
            float rate = MathF.Abs(((g.Yaw - beforeY + 540f) % 360f) - 180f) / dt;
            maxRecenterRate = MathF.Max(maxRecenterRate, rate);
        }
        float targetYaw = MathF.Atan2(offsetX, 4.0f) * 57.2957795f;
        float remErr = MathF.Abs(((targetYaw - g.Yaw + 540f) % 360f) - 180f);
        float screenRem = MathF.Tan(remErr * 0.0174532925f) / tanH;
        if (maxRecenterRate > 16.5f)
            throw new Exception($"idle recenter too snappy at {hz}Hz rate={maxRecenterRate}");
        if (screenRem > 0.17f)
            throw new Exception($"idle recenter did not ease into comfort band at {hz}Hz screenRem={screenRem} remDeg={remErr}");
        // 2.8..4.0s stopped: strictly zero drift
        float lockedYaw = g.Yaw, lockedPitch = g.Pitch;
        for (int i = 0; i < (int)(1.2f * hz); i++)
        {
            float st = 2.8f + (i + 1) * dt;
            g.Step(0f, 1.4f, -4.0f, offsetX, 1.1f, 0f, offsetX, 1.1f, 0f, offsetX, 1.1f, 0f, st, 66f, aspect, dt, 1f, 0f);
            if (MathF.Abs(g.Yaw - lockedYaw) > 0.02f || MathF.Abs(g.Pitch - lockedPitch) > 0.02f)
                throw new Exception($"softzone stationary drift after recenter at {hz}Hz");
        }
    }

    // 3. Rapid lateral sprint: progressive soft-to-hard edge keeps chest inside screen bounds and step <= 4.6 deg
    g.Reset(0f, 0f, 0f, 0f, 1f);
    float prevYaw = g.Yaw;
    for (int i = 0; i < 2 * hz; i++)
    {
        float t = i * dt;
        float x = t * 6.0f;
        float lx = x + 6.0f * 0.07f;
        g.Step(0f, 1.6f, -4.5f, x, 1.1f, 0f, lx, 1.1f, 0f, x * 0.7f, 1.1f, 0f, 0f, 66f, 16f / 9f, dt, 1f, 6.0f);
        float step = MathF.Abs(((g.Yaw - prevYaw + 540f) % 360f) - 180f);
        if (step > 4.7f) throw new Exception($"softzone sprint step exceeded 4.7 deg: {step}");
        prevYaw = g.Yaw;
        float yr = g.Yaw * 0.0174532925f;
        float fx = MathF.Sin(yr), fz = MathF.Cos(yr);
        float rx = MathF.Cos(yr), rz = -MathF.Sin(yr);
        float dx = x, dz = 4.5f;
        float cz = dx * fx + dz * fz;
        float cx = dx * rx + dz * rz;
        float tanH = MathF.Tan(33f * 0.0174532925f) * (16f / 9f);
        float u = 0.5f + 0.5f * (cx / (cz * tanH));
        if (cz <= 0.1f || u < 0f || u > 1f) throw new Exception($"softzone off-screen at {hz}Hz u={u}");
    }

    // 4. Overhead stair crossing: camera pitched up at yaw=80, pitch=-66 while subject crosses behind to yaw=260, pitch=-32
    g.Reset(80f, -66f, 0.4f, 0.9f, 0.07f);
    prevYaw = g.Yaw;
    float prevPitch = g.Pitch;
    for (int i = 0; i < (int)(1.8f * hz); i++)
    {
        g.Step(0f, 0f, 0f, -4.0f, 2.5f, -0.7f, -4.0f, 2.5f, -0.7f, -4.0f, 2.5f, -0.7f, 0f, 66f, 16f / 9f, dt, 1f, 4f);
        float dy = ((g.Yaw - prevYaw + 540f) % 360f) - 180f;
        float dp = g.Pitch - prevPitch;
        if (MathF.Sqrt(dy * dy + dp * dp) > 6.5f) throw new Exception("softzone overhead step exceeded 6.5 deg");
        prevYaw = g.Yaw;
        prevPitch = g.Pitch;
    }
    float remYaw = MathF.Abs(((260f - g.Yaw + 540f) % 360f) - 180f);
    if (g.Pitch < -45f || remYaw > 48f)
        throw new Exception($"softzone overhead pitch-pinned at {hz}Hz yaw={g.Yaw} pitch={g.Pitch}");

    // 5. Steep spiral shaft (~85 deg downward): tracks past legacy 68 deg clamp without lockout
    g.Reset(0f, 55f, 0f, -0.82f, 0.57f);
    prevYaw = g.Yaw; prevPitch = g.Pitch;
    for (int i = 0; i < hz; i++)
    {
        g.Step(0f, 4.0f, 0f, 0.2f, -1.0f, 0.4f, 0.2f, -1.0f, 0.4f, 0.2f, -1.0f, 0.4f, 0f, 66f, 16f / 9f, dt, 1f, 8f);
        float dy = ((g.Yaw - prevYaw + 540f) % 360f) - 180f;
        float dp = g.Pitch - prevPitch;
        if (MathF.Sqrt(dy * dy + dp * dp) > 6.5f) throw new Exception("softzone steep step exceeded 6.5 deg");
        prevYaw = g.Yaw; prevPitch = g.Pitch;
    }
    if (g.Pitch < 70f) throw new Exception($"softzone steep pitch locked at {hz}Hz pitch={g.Pitch}");

    // 6. Steep descending opposite-azimuth guard: do not un-pitch upward before yaw turns around
    g.Reset(0f, 71f, 0f, -0.94f, 0.32f);
    for (int i = 0; i < (int)(0.35f * hz); i++)
    {
        g.Step(0f, 4.5f, 0f, 0.5f, 0f, -2.5f, 0.5f, 0f, -2.5f, 0.5f, 0f, -2.5f, 0f, 66f, 16f / 9f, dt, 1f, 7f);
        if (g.Pitch < 68f) throw new Exception($"softzone nadir un-pitched too early at {hz}Hz pitch={g.Pitch}");
    }
}
Console.WriteLine("PASS SoftZoneGimbal wide deadzone calm, gentle idle recenter, sprint guard, overhead/spiral poles, and zero-drift lock at 15/30/60/144 Hz");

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
