using System;
class DestroyerRepairAccessChecks{
 static void Check(bool ok,string reason){if(!ok)throw new Exception(reason);}
 static void Main(){var s=NavalShipDefinition.Novik;float q=s.Scale;
  foreach(float deck in new[]{s.HoldFloor,s.WeatherDeck,NavalDestroyerLayout.Foredeck(s)}){
   float hole=deck-.1f/q;
   Check(Math.Abs(s.RepairAimY(hole,deck)-(deck+.03f/q))*q<.001f,"Repair on exposed slab face");
   if(deck>s.HoldFloor)Check(Math.Abs(s.RepairAimY(hole,s.HoldFloor)-(deck-.23f/q))*q<.001f,"Ceiling accessible from below");
  }
  float side=s.WeatherDeck-1.2f/q;Check(Math.Abs(s.RepairAimY(side,s.HoldFloor)-side)*q<.001f,"Side holes must not be shifted by legacy thick deck");
  foreach(int sign in new[]{-1,1}){
   var feet=new NavalWalkPoint(sign*3.6f/q,s.HoldFloor+.3f/q,20.5f/q);
   var goal=new NavalWalkPoint(sign*5.6f/q,s.WeatherDeck,30f/q);
   var path=NavalStairRecovery.Exit(feet,goal,s,s.HoldFloor,sign,.8f);
   Check(path[0].Y==s.HoldFloor,"Underflight exit cannot retain an unsupported elevated waypoint");
   Check(Math.Abs(path[0].X)*q>4.5f,"Exit clears side stair footprint");
  }
  Check(NavalDestroyerBottom.EffectiveArea(1f,0f)==0f,"An inner-floor hole cannot flood through intact outer plating");
  Check(NavalDestroyerBottom.EffectiveArea(0f,1f)==0f,"Outer plating alone cannot flood the occupied hold");
  foreach(int row in NavalDestroyerAccess.BulkheadRows){
   float boundary=NavalDestroyerAccess.BulkheadZ(row);
   Check(NavalDestroyerBottom.Bay(boundary-.1f)!=NavalDestroyerBottom.Bay(boundary+.1f),
       "Separate watertight bays cannot connect the two holes");
   int left=NavalDestroyerBottom.Bay(boundary-.1f),right=left+1;
   float entry,other;
   float leftShare=NavalDestroyerBottom.BayShare(boundary+.2f,1f,left,out entry);
   float rightShare=NavalDestroyerBottom.BayShare(boundary+.2f,1f,right,out other);
   Check(leftShare>.29f&&Math.Abs(leftShare+rightShare-1f)<.001f&&entry<boundary&&other>boundary,
       "A hole overlapping the boundary must supply both actual fractions without counting its area twice");
   Check(NavalDestroyerBottom.BayShare(boundary+1f,1f,left,out entry)==0f,
       "A panel fully across the boundary does not bypass the watertight bay");
  }
  float restricted=NavalDestroyerBottom.EffectiveArea(3f,.2f);
  Check(restricted>.19f&&restricted<.2f,"A small exterior hole must throttle a larger opening in the floor");
  float section=NavalDestroyerBottom.EffectiveArea(1f,1f),wetArea;
  Check(FloodMath.OpeningFlow(section,1f,0f,0f,.1f,out wetArea)>0f,"Two wet openings form a path into the hold");
  Check(FloodMath.OpeningFlow(section,-.2f,0f,0f,.1f,out wetArea)<=0f&&wetArea==0f,
      "Sea below the inner skin cannot feed the hold, even if the opening can drain outward");
  Console.WriteLine("PASS: Novik slab access, underflight exits, and two-skin flooding with isolated bays.");
 }
}
