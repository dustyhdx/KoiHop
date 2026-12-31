using System; using System.Reflection; using System.Globalization; using System.IO; using UnityEngine; using JungleMomentum.Physics; using JungleMomentum.Data;
static class P { static float F(string s){return float.Parse(s,CultureInfo.InvariantCulture);}
 static void Main(string[] a){ // profiles.txt arena.txt inputs.txt
  var arena=new ArenaGeometry{BoundsHalfSize=500,HasFloorPlane=true,WallRunnableBounds=false};
  foreach(var l in File.ReadAllLines(a[1])){var t=l.Split(' '); if(t[0]=="b")arena.Boxes.Add(new ArenaBox{Id="b",MinX=F(t[1]),MaxX=F(t[2]),MinY=F(t[3]),MaxY=F(t[4]),MinZ=F(t[5]),MaxZ=F(t[6]),WallRunnable=t[7]=="1",YawDeg=F(t[8])});
   if(t[0]=="r")arena.Ramps.Add(new ArenaRamp{Id="r",MinX=F(t[1]),MaxX=F(t[2]),MinZ=F(t[3]),MaxZ=F(t[4]),BaseY=F(t[5]),TopY=F(t[6]),RiseDir=(RampRiseDir)Array.IndexOf(new[]{"x+","x-","z+","z-"},t[7]),YawDeg=F(t[8]),BankAngleDeg=F(t[9])});
   if(t[0]=="p")arena.Poles.Add(new SpeedPole{Id=t[1],X=F(t[2]),Y=F(t[3]),Z=F(t[4]),Height=F(t[5]),Radius=.4f});}
  var inp=File.ReadAllLines(a[2]);
  foreach(var l in File.ReadAllLines(a[0])){var t=l.Split(' ');var p=new CharacterPhysicsProfile();for(int i=1;i<t.Length;i++){var kv=t[i].Split('=');typeof(CharacterPhysicsProfile).GetField(kv[0]).SetValue(p,F(kv[1]));}
   var st=KinetaPhysics.CreateInitialPlayerState(new Vector3(0,0,-40),0);var dm=new DualMassSystem();var s=p.ToDualMassSettings();var m=p.ComputeModifiers();dm.Reset(Vector3.zero,true,s);int n=0;
   foreach(var q in inp){var c=q.Split(' ');st.Yaw=F(c[0]);st.Pitch=F(c[1]);var i=new MovementInput{Forward=F(c[2]),Right=F(c[3]),JumpJustPressed=c[4]=="1",CrouchHeld=c[5]=="1",SprintHeld=c[6]=="1",InteractJustPressed=c[7]=="1"};
    var e=KinetaPhysics.Step(ref st,in i,arena,1f/120f,in m);var d=dm.Step(ref st,in i,in e,in s,1f/120f);
    if(++n%6==0)Console.WriteLine(string.Format(CultureInfo.InvariantCulture,"{0} {1:F4} {2:F4} {3:F4} {4:F4} {5:F4} {6:F4} {7}",t[0],st.Position.x,st.Position.y,st.Position.z,st.Velocity.x,st.Velocity.y,st.Velocity.z,(st.Grounded?1:0)+(st.IsSliding?2:0)+(st.IsWallRunning?4:0)));}}}}
