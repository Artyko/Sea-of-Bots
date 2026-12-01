using System;
using UnityEngine;
class CrashAndRepairV432Checks{
 static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
 static void Main(){
  foreach(var direction in new[]{new Vector3(1,0,0),new Vector3(.01f,-1,0),new Vector3(0,-1,0)}){
   var v=NavalAircraftCrashMath.FlightVelocity(direction,new Vector3(1,0,0),62);
   Check(v.x*v.x+v.z*v.z>35f*35f,"A biplane retains forward motion even in its steepest dive");
   Check(Math.Abs(v.x*v.x+v.y*v.y+v.z*v.z-62f*62f)<.1f,"Flight velocity must preserve airspeed");
  }
  foreach(NavalAircraftType type in Enum.GetValues(typeof(NavalAircraftType))){
   var aircraft=NavalAviationLoadouts.Aircraft(type);
   var level=NavalAircraftCrashMath.FlightVelocity(new Vector3(1,0,1),new Vector3(0,0,1),aircraft.Speed);
   var coast=NavalAircraftCrashMath.StartCrash(level,new Vector3(0,-1,0),new Vector3(0,0,1),aircraft.Speed);
   Check(coast.x==level.x&&coast.y==level.y&&coast.z==level.z,"Shot aircraft inherit the complete flight velocity");
   float distanceX=0,distanceY=0,distanceZ=0,previousDrop=0;
   for(int step=0;step<40;step++){
    Vector3 delta=NavalAircraftCrashMath.CrashStep(ref coast,.05f);
    Check(delta.x>0&&delta.z>0&&delta.y<previousDrop,"A crash must keep coasting while gradually steepening");
    previousDrop=delta.y;distanceX+=delta.x;distanceY+=delta.y;distanceZ+=delta.z;
   }
   Vector3 coarse=NavalAircraftCrashMath.CrashStep(ref level,2f);
   Check(Math.Abs(coarse.x-distanceX)<.01f&&Math.Abs(coarse.y-distanceY)<.01f&&Math.Abs(coarse.z-distanceZ)<.01f,
    "The crash arc is consistent across frame sizes");
   var fallback=NavalAircraftCrashMath.StartCrash(new Vector3(0,-60,0),new Vector3(0,-1,0),new Vector3(0,0,1),aircraft.Speed);
   Check(fallback.z>aircraft.Speed*.5f,"Missing flight history falls back to forward motion");
  }
  var ship=NavalShipDefinition.Ironclad;bool tankLane=false;
  for(int i=0;i<NavalRepairWorkSites.CorridorCountFor(ship);i++)if(Math.Abs(NavalRepairWorkSites.Corridor(ship,i)-1.7f)<.001f)tankLane=true;
  Check(tankLane,"Repair search must include tank centre service lane");
  float floor=ship.HoldFloor,y=NavalBallastLayout.Surface(1.7f,3.88f,floor,ship);Check(y>floor,"Logged side-hole work site must use tank lid height");
  Console.WriteLine("PASS: diagonal crash velocity, preserved airspeed and tank-lid repair candidates.");
 }
}
