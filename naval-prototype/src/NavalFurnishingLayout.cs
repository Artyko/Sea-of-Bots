using System;
using System.Collections.Generic;
public struct NavalFurnishingBox
{
 public string Item;public int Palette;
 public float X,Y,Z,Width,Height,Depth;
}
// Fixed-world-size, shallow wall fittings preserve the repair and walking corridors.
public static class NavalFurnishingLayout
{
 private static void Box(List<NavalFurnishingBox> boxes,string item,int palette,float x,float y,float z,float width,float height,float depth,float scale)
 {boxes.Add(new NavalFurnishingBox{Item=item,Palette=palette,X=x,Y=y,Z=z,Width=width/scale,Height=height/scale,Depth=depth/scale});}
 private static void Wall(List<NavalFurnishingBox> boxes,string item,int palette,int side,float floor,float z,float y,float depth,float height,float length,float scale)
 {Box(boxes,item,palette,side*(2.875f-depth*.5f/scale),floor+y/scale,z,depth,height,length,scale);}
 public static List<NavalFurnishingBox> Build(NavalShipDefinition ship)
 {
  var boxes=new List<NavalFurnishingBox>();float s=ship.Scale;
  if(ship.Bismarck)
  {
   BuildBismarck(boxes,ship);
   return boxes;
  }
  // The large robot capsule and the steam stores need an uncluttered interior.
  // Deck machinery and the conning tower already provide the steam-era detail.
  if(ship.SteamPowered)return boxes;
  for(int level=0;level<ship.MaintenanceDeckCount;level++){
   float floor=ship.MaintenanceFloor(level);
   for(int side=-1;side<=1;side+=2){
    // Small provision casks are lashed on the outer edge of the existing ballast chests.
    foreach(float z in new float[]{-3.5f,3.5f}){
     float x=side*(2.875f-.25f/s),baseY=NavalBallastLayout.Surface(x,z,floor,s);
     for(int row=0;row<3;row++){float width=row==1?.5f:.42f;Box(boxes,"Provision cask",0,x,baseY+(.15f+row*.28f)/s,z,width,.28f,width,s);}
     for(int ring=0;ring<2;ring++)Box(boxes,"Cask hoop",2,x,baseY+(.20f+ring*.45f)/s,z,.52f,.045f,.52f,s);
    }
    float crateX=side*(2.875f-.225f/s),crateZ=-4.7f,crateBase=NavalBallastLayout.Surface(crateX,crateZ,floor,s);
    Box(boxes,"Lashed cargo crate",0,crateX,crateBase+.3f/s,crateZ,.45f,.6f,.8f,s);
    for(int end=-1;end<=1;end+=2){
     Box(boxes,"Cargo crate corner",1,crateX,crateBase+.3f/s,crateZ+end*.35f/s,.47f,.64f,.09f,s);
     Box(boxes,"Cargo crate rope",3,crateX,crateBase+(.30f+end*.20f)/s,crateZ,.48f,.045f,.83f,s);
    }
    // Rolled rope hung flat against the frames.
    for(int segment=0;segment<8;segment++){
     double angle=segment*Math.PI/4;float y=2.25f+(float)Math.Sin(angle)*.32f,z=-1.4f+(float)Math.Cos(angle)*.32f/s;
     Wall(boxes,"Hanging rope coil",3,side,floor,z,y,.13f,.20f,.22f,s);
    }
    // Canvas berth folds: three shallow panels form a sagging hammock along the wall.
    for(int panel=-1;panel<=1;panel++)Wall(boxes,"Canvas hammock",4,side,floor,panel*.55f/s,1.82f+Math.Abs(panel)*.16f,.32f,.08f,.6f,s);
    for(int end=-1;end<=1;end+=2){
     Wall(boxes,"Hammock rope",3,side,floor,end*.85f/s,2.15f,.16f,.45f,.06f,s);
     Wall(boxes,"Hammock wall bracket",1,side,floor,end*.85f/s,2.4f,.22f,.13f,.18f,s);
    }
    // Shallow galley shelf with wooden bowls. Above heads, with no real-time light cost.
    Wall(boxes,"Galley shelf",1,side,floor,2.1f,3.1f,.25f,.12f,1.2f,s);
    for(int bowl=-1;bowl<=1;bowl++)Wall(boxes,"Wooden bowl",0,side,floor,2.1f+bowl*.32f/s,3.23f,.20f,.16f,.24f,s);
    Wall(boxes,"Navigation chart backing",0,side,floor,.3f,3.3f,.1f,.8f,1.1f,s);
    Wall(boxes,"Navigation chart parchment",4,side,floor,.3f,3.3f,.12f,.65f,.95f,s);
    foreach(float z in new float[]{-4.7f,-1.4f,1.4f,4.7f})Lantern(boxes,side,floor,z,3.25f,s);
   }
  }
  // Foredeck ropes and stern lanterns sit against the bulwark, clear of guns and ladders.
  for(int side=-1;side<=1;side+=2){
   for(int segment=0;segment<8;segment++){
    double angle=segment*Math.PI/4;
    Wall(boxes,"Foredeck rope",3,side,ship.WeatherDeck,5.05f+(float)Math.Cos(angle)*.28f/s,.65f+(float)Math.Sin(angle)*.28f,.12f,.18f,.20f,s);
   }
   Lantern(boxes,side,ship.WeatherDeck,-5.1f,1.05f,s);
  }
  return boxes;
 }

 private static void BuildBismarck(List<NavalFurnishingBox> boxes,NavalShipDefinition ship)
 {
  float scale=ship.Scale,hold=ship.HoldFloor,middle=ship.MaintenanceFloor(1);
  for(int side=-1;side<=1;side+=2)
  {
   // Lower fittings are mounted on the inboard face of the armored
   // longitudinal bulkhead, away from the torpedo-defense gate openings.
   float bulkhead=(NavalBismarckLayout.InnerSide-.10f/scale)*scale;
   foreach(float z in new[]{-55f,-22f,4.5f,26f,53f,72f})
   {
    if(z==-55f||z==4.5f||z==53f)
     BismarckShelf(boxes,side,hold,bulkhead,z,scale,true);
    else
    {
     Fitting(boxes,"Service cabinet",2,side,hold,bulkhead,z,.32f,.92f,.62f,1.84f,1.20f,scale);
     Fitting(boxes,"Cabinet door inset",1,side,hold,bulkhead,z,.64f,1.02f,.06f,1.50f,.99f,scale);
     Fitting(boxes,"Cabinet latch",3,side,hold,bulkhead,z+.30f,.69f,.98f,.09f,.18f,.18f,scale);
     Fitting(boxes,"Service line",3,side,hold,bulkhead,z, .08f,2.06f,.18f,.14f,2.40f,scale);
     Fitting(boxes,"Service flange",2,side,hold,bulkhead,z-.70f,.10f,2.06f,.23f,.27f,.16f,scale);
    }
    BismarckLamp(boxes,side,hold,bulkhead,z,scale);
   }

   // Shallow provision shelves, lockers and fold-down bunks run along the
   // upper hold's shell. The centre, stair wells and cargo stations stay open.
   foreach(float z in new[]{-96f,-81f,-62f,-23f,6f,37f,59f,91f})
   {
    float wall=NavalBismarckLayout.InsideShellX(z/scale)*scale;
    if(z==-81f||z==-23f||z==37f||z==91f)
     BismarckShelf(boxes,side,middle,wall,z,scale,false);
    else if(z==-96f||z==59f)
    {
     Fitting(boxes,"Folded steel berth",2,side,middle,wall,z,.23f,.91f,.46f,.18f,2.10f,scale);
     Fitting(boxes,"Berth mattress",4,side,middle,wall,z,.23f,1.08f,.42f,.17f,1.98f,scale);
     Fitting(boxes,"Folded blanket",1,side,middle,wall,z+.25f,.24f,1.22f,.33f,.14f,1.37f,scale);
     Fitting(boxes,"Berth pillow",4,side,middle,wall,z-.72f,.22f,1.22f,.43f,.15f,.44f,scale);
     Fitting(boxes,"Berth mounting rail",2,side,middle,wall,z,.02f,1.33f,.18f,1.10f,2.18f,scale);
    }
    else
    {
     for(int locker=-1;locker<=1;locker+=2)
     {
      float slot=z+locker*.53f;
      Fitting(boxes,"Crew locker",2,side,middle,wall,slot,.25f,.91f,.50f,1.82f,1.03f,scale);
      Fitting(boxes,"Locker door panel",1,side,middle,wall,slot,.51f,1.04f,.05f,1.45f,.86f,scale);
      Fitting(boxes,"Locker latch",3,side,middle,wall,slot+.24f,.55f,.96f,.08f,.14f,.14f,scale);
     }
    }
    BismarckLamp(boxes,side,middle,wall,z,scale);
   }
  }
 }

 private static void BismarckShelf(List<NavalFurnishingBox> boxes,int side,float floor,float wall,float z,float scale,bool workshop)
 {
  Fitting(boxes,"Shelf backing",2,side,floor,wall,z,.01f,1.25f,.20f,2.08f,2.35f,scale);
  foreach(float height in new[]{.60f,1.23f,1.86f})
  {
   Fitting(boxes,workshop?"Workshop shelf":"Provision shelf",workshop?2:1,side,floor,wall,z,.28f,height,.56f,.09f,2.30f,scale);
   Fitting(boxes,"Shelf retaining rail",2,side,floor,wall,z,.55f,height+.14f,.05f,.05f,2.30f,scale);
   for(int end=-1;end<=1;end+=2)
    Fitting(boxes,"Shelf bracket",2,side,floor,wall,z+end*.96f,.21f,height-.12f,.36f,.20f,.08f,scale);
  }
  Fitting(boxes,workshop?"Tool case":"Tin of provisions",workshop?3:2,side,floor,wall,z-.63f,.27f,.81f,.42f,.33f,.78f,scale);
  Fitting(boxes,workshop?"Tool case handle":"Provision tin lid",workshop?2:1,side,floor,wall,z-.63f,.27f,1.00f,.16f,.08f,.42f,scale);
  Fitting(boxes,workshop?"Oil can":"Stack of enamel dishes",workshop?1:4,side,floor,wall,z+.54f,.27f,1.39f,.39f,.26f,.58f,scale);
  Fitting(boxes,workshop?"Oil can cap":"Rolled linen",workshop?2:4,side,floor,wall,z+.54f,.18f,workshop?1.56f:2.08f,
      workshop?.12f:.31f,workshop?.09f:.35f,workshop?.16f:.55f,scale);
 }

 private static void BismarckLamp(List<NavalFurnishingBox> boxes,int side,float floor,float wall,float z,float scale)
 {
  Fitting(boxes,"Bulkhead lamp housing",2,side,floor,wall,z,.09f,2.57f,.23f,.28f,.61f,scale);
  Fitting(boxes,"Bulkhead lamp diffuser",5,side,floor,wall,z,.22f,2.56f,.08f,.17f,.49f,scale);
 }

 private static void Fitting(List<NavalFurnishingBox> boxes,string item,int palette,int side,float floor,float wall,float z,
     float inset,float height,float width,float heightSize,float depth,float scale)
 {
  Box(boxes,item,palette,side*(wall-inset)/scale,floor+height/scale,z/scale,width,heightSize,depth,scale);
 }

 private static void Lantern(List<NavalFurnishingBox> boxes,int side,float floor,float z,float y,float scale)
 {
  Wall(boxes,"Lantern back",2,side,floor,z,y,.10f,.55f,.32f,scale);
  Wall(boxes,"Warm lantern pane",5,side,floor,z,y,.16f,.36f,.24f,scale);
  for(int sign=-1;sign<=1;sign+=2){
   Wall(boxes,"Lantern cap",2,side,floor,z,y+sign*.25f,.20f,.07f,.37f,scale);
   Wall(boxes,"Lantern frame",2,side,floor,z+sign*.15f/scale,y,.19f,.50f,.04f,scale);
  }
 }
}
