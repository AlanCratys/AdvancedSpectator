using AlanTeam.Watch;
using System;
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
