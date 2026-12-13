using System;
using System.Collections.Generic;
class FurnishingClearanceChecks {
 static void Check(bool value,string why){if(!value)throw new Exception(why);}
 static bool Axis(float a,float d,float min,float max,ref float lo,ref float hi){
 if(Math.Abs(d)<.000001f)return a>min+.00001f&&a<max-.00001f;
 float x=(min-a)/d,y=(max-a)/d;if(x>y){float t=x;x=y;y=t;}lo=Math.Max(lo,x);hi=Math.Min(hi,y);return lo<hi-.00001f;}
 static bool Hits(NavalWalkPoint a,NavalWalkPoint b,NavalFurnishingBox box,float scale){
 float lo=0,hi=1,r=.45f/scale,h=2.6f/scale;
 return Axis(a.X,b.X-a.X,box.X-box.Width*.5f-r,box.X+box.Width*.5f+r,ref lo,ref hi)&&
 Axis(a.Y,b.Y-a.Y,box.Y-box.Height*.5f-h,box.Y+box.Height*.5f,ref lo,ref hi)&&
 Axis(a.Z,b.Z-a.Z,box.Z-box.Depth*.5f-r,box.Z+box.Depth*.5f+r,ref lo,ref hi);
 }
 static void Main(){try{Run();}catch(Exception e){Console.WriteLine(e.Message);Environment.ExitCode=1;}}
 static void CheckBismarck(){
 var ship=NavalShipDefinition.Battleship;
 var boxes=NavalFurnishingLayout.Build(ship);
 int workshop=0,provisions=0,feet=0;
 foreach(var box in boxes){
  if(box.Item=="Workshop shelf"||box.Item=="Provision shelf"){
   if(box.Item=="Workshop shelf")workshop++;else provisions++;
   Check(box.Palette==0,"Shelf boards use the contrasting wood finish");
  }
  if(box.Item=="Shelf foot"){
   feet++;
   float floor=box.Y<ship.MaintenanceFloor(1)?ship.HoldFloor:ship.MaintenanceFloor(1);
   Check(Math.Abs(box.Y-box.Height*.5f-floor)<.001f,"Shelf frames stand on the deck");
  }
  float inner=Math.Abs(box.X)-box.Width*.5f,outer=Math.Abs(box.X)+box.Width*.5f;
  Check(outer<=ship.HullHalfWidth(box.Z)+.01f,"Bismarck furnishing stays inside the hull: "+box.Item);
  if(box.Y<ship.MaintenanceFloor(1)){
   const float crewRadius=.8f;
   Check(inner>NavalBismarckLayout.HoldLane+crewRadius/ship.Scale,
       "Lower fittings leave the service aisle clear: "+box.Item);
   for(int row=0;row<NavalBismarckLayout.FloodRows;row++){
    if(!NavalBismarckLayout.WingPassage(row))continue;
    float gate=(row+.5f-NavalBismarckLayout.FloodRows*.5f)*ship.HullLength/(NavalBismarckLayout.FloodRows*ship.Scale);
    Check(Math.Abs(box.Z-gate)-box.Depth*.5f>(NavalBismarckLayout.WingDoorWidth*.5f+crewRadius)/ship.Scale,
        "Workshop furniture leaves access to each wing door: "+box.Item);
   }
  }
  else Check(inner>1.8f+.8f/ship.Scale,"Middle-deck fittings clear the main aisle and stairs: "+box.Item);
 }
 Check(workshop>=12&&provisions>=12&&feet*3==(workshop+provisions)*2&&boxes.Count<420,
     "Every shelf unit has two deck-mounted feet within the decoration budget");
 Console.WriteLine("PASS: Bismarck workshop and provision shelves clear the aisles and wing gates ("+boxes.Count+" parts).");
 }

 static void Run(){CheckBismarck();int routes=0;var profiles=new List<NavalShipDefinition>(NavalShipDefinition.Choices);profiles.AddRange(NavalShipDefinition.SteamChoices);foreach(var ship in profiles){
 if(ship.Destroyer)continue; // NovikChecks covers the separate centreline layout with actual work posts.
 var boxes=NavalFurnishingLayout.Build(ship);int cells=0;
 foreach(var box in boxes){
 Check(box.Width>0&&box.Height>0&&box.Depth>0&&box.Palette>=0&&box.Palette<6,"Valid destructible box");
 cells+=(int)Math.Ceiling(box.Width/.25f)*(int)Math.Ceiling(box.Height/.25f)*(int)Math.Ceiling(box.Depth/.25f);
 Check(Math.Abs(box.X)+box.Width*.5f<=ship.HullHalfWidth(box.Z)+.01f,"Furniture stays inside hull outline");
 Check(Math.Abs(box.X)-box.Width*.5f>2.5f,"Central walking and working area remains free");
 }
 Check(cells<700,"Bounded decorative voxel budget");
 Console.WriteLine(ship.Name+": "+boxes.Count+" furniture pieces, at most "+cells+" voxel cells");
 var posts=new List<NavalWalkPoint>();posts.Add(new NavalWalkPoint(0,ship.HelmDeck,NavalShipDefinition.HelmZ(ship)));
 for(int gun=0;gun<ship.GunCount;gun++)posts.Add(new NavalWalkPoint(NavalShipDefinition.GunSide(gun)*ship.GunPostX,ship.GunDeck,NavalShipDefinition.GunZ(ship,gun)));
 for(int level=0;level<ship.MaintenanceDeckCount;level++){
 float floor=ship.MaintenanceFloor(level);
 posts.Add(new NavalWalkPoint(0,floor,-4.8f));posts.Add(new NavalWalkPoint(0,floor,NavalPlankSupplyLayout.PickupZ(ship.Scale)));posts.Add(new NavalWalkPoint(0,floor,NavalCannonSupplyLayout.PickupZ(ship.Scale)));
 for(int sailor=0;sailor<ship.CrewCount;sailor++)posts.Add(new NavalWalkPoint(NavalShipDefinition.StandbyX(ship,sailor),floor,NavalShipDefinition.StandbyZ(ship,sailor)));
 float[] workX=ship.SteamPowered?new float[]{-.68f,.68f}:new float[]{-2.35f,2.35f};
 foreach(float x in workX)foreach(float z in new float[]{-4.8f,-1.4f,1.4f,4.8f})posts.Add(new NavalWalkPoint(x,NavalBallastLayout.Surface(x,z,floor,ship),z));
 }
 posts.Add(ship.SteamPowered?new NavalWalkPoint(ship.PropulsionPost.x,ship.PropulsionPost.y,ship.PropulsionPost.z):new NavalWalkPoint(NavalSailWorkLayout.PostX,ship.WeatherDeck,NavalSailWorkLayout.PostZ));
 for(int side=-1;side<=1;side+=2){float bow=ship.SteamPowered?ship.HullHalfWidth(4.8f)-.3f:1.35f,ladder=ship.HullHalfWidth(ship.LadderZ)-.35f;posts.Add(new NavalWalkPoint(side*bow,ship.WeatherDeck,4.8f));posts.Add(new NavalWalkPoint(side*ladder,ship.WeatherDeck,ship.LadderZ));}
 foreach(var start in posts)foreach(var goal in posts){var previous=start;
 foreach(var point in NavalSupplyRoutes.Plan(start,goal,ship)){
 foreach(var box in boxes)Check(!Hits(previous,point,box,ship.Scale),ship.Name+": "+box.Item+" obstructs full-size crew path");previous=point;
 }routes++;}
 }
 Console.WriteLine("PASS: "+routes+" full-body swept routes clear destructible furnishings, steam stores, holds, supplies, stairs, pump, guns, propulsion and repair stations; bounded cell budgets.");
 }
}
