using AlanTeam.Watch;
using System;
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
// Enhanced-Spectator v5 wire compatibility checks
if(ChatProtocol.MessageName!="EnhancedSpectator.Social.V1" || ChatProtocol.Version!=5)throw new Exception("chat proto");
if((byte)ChatProtocol.Kind.Hello!=0 || (byte)ChatProtocol.Kind.Welcome!=1 || (byte)ChatProtocol.Kind.EmoteRequest!=2 || (byte)ChatProtocol.Kind.Emote!=3 || (byte)ChatProtocol.Kind.Settings!=8 || (byte)ChatProtocol.Kind.ChatRequest!=9 || (byte)ChatProtocol.Kind.Chat!=10)throw new Exception("chat kind");
if(ChatProtocol.SanitizeLine("  hello  ")!="hello" || ChatProtocol.SanitizeLine("   ")!="" || ChatProtocol.SanitizeLine(new string('a',250)).Length!=ChatProtocol.ChatMaxLength)throw new Exception("chat sanitize");
if(ChatProtocol.NoMarkup("a</noparse>b")!="<noparse>a</ noparse>b</noparse>")throw new Exception("chat noparse");
if(!ChatProtocol.FormatSender("Alan",true).Contains("[观战] ") || !ChatProtocol.FormatSender("Alan",false).Contains("[Spectators] "))throw new Exception("chat sender");
if(!ChatProtocol.IsSlashCommand(" /help") || ChatProtocol.IsSlashCommand("hi"))throw new Exception("chat slash");
Console.WriteLine("PASS 4320 rail positions, reverse selection, 32 layouts, grade timing, key labels, and Enhanced-Spectator v5 chat protocol");
