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
Console.WriteLine("PASS 4320 rail positions, reverse selection, 32 layouts, grade timing");
