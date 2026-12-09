using System;
using System.Collections.Generic;
using UnityEngine;

// One physical access description drives shell openings, stairs and crew motion.
public static class NavalTurretAccessLayout
{
    public const float XLadderOut=.95f;
    public const float RootLift=.14f,Floor=.04f,RoofBottom=.54f,RoofTop=.60f;
    public const float BarrelAxis=.32f,MaximumPitch=25f;
    public const float DoorWidth=.36f,DoorHeight=.48f,Wall=.06f;
    public static Vector3 Seat {get{return new Vector3(0,Floor,-.13f);}}
    // A and X: right-side hatch. P/Q: rear hatch. Y: left-side hatch.
    public static int Side(int slot){return slot==0||slot==3?1:slot==4?-1:0;}
    public static int Side(NavalShipDefinition ship,int slot){return ship.Bismarck?1:Side(slot);}
    public static Vector3 Out(NavalShipDefinition ship,int slot){return Side(ship,slot)==0?Vector3.back:new Vector3(Side(ship,slot),0,0);}
    public static Vector3 Door(NavalShipDefinition ship,int slot){return Side(ship,slot)==0?new Vector3(0,Floor,-.36f):new Vector3(Side(ship,slot)*.43f,Floor,0);}
    public static Vector3 Out(int slot){return Side(slot)==0?Vector3.back:new Vector3(Side(slot),0,0);}
    public static Vector3 Door(int slot){return Side(slot)==0?new Vector3(0,Floor,-.36f):new Vector3(Side(slot)*.43f,Floor,0);}
    public static float HouseScale(NavalShipDefinition ship){return ship.Bismarck?NavalBismarckLayout.TurretHouseScale:1f;}
    public static float GroundDistance(NavalShipDefinition ship,int slot)
    {return ship.Bismarck?(NavalBismarckLayout.MainRise(slot)>0f?2.12f:1.32f):GroundDistance(slot);}
    public static float GroundDistance(int slot){return slot==3?.95f:slot==0?.90f:1.05f;}
    public static Vector3 ToShip(NavalShipDefinition ship,int slot,Vector3 p){Vector3 mount=NavalCapitalLayout.Mount(ship,slot);mount.y=ship.WeatherDeck+NavalCapitalLayout.TurretRise(ship,slot)+RootLift;float angle=NavalCapitalLayout.BaseYaw(ship,slot)*(float)Math.PI/180f;float sn=(float)Math.Sin(angle),cs=(float)Math.Cos(angle);return mount+new Vector3(p.x*cs+p.z*sn,p.y,-p.x*sn+p.z*cs);}
    public static Vector3 Approach(NavalShipDefinition ship,int slot){Vector3 p=Out(ship,slot)*(GroundDistance(ship,slot)+.20f);p.y=-NavalCapitalLayout.TurretRise(ship,slot)-RootLift;return ToShip(ship,slot,p);}
    public static List<Vector3> Entry(NavalShipDefinition ship,int slot){
        var points=new List<Vector3>();Vector3 axis=Out(ship,slot),door=Door(ship,slot)*HouseScale(ship);float edge=(Side(ship,slot)==0?.36f:.43f)*HouseScale(ship),outer=GroundDistance(ship,slot);
        float rise=NavalCapitalLayout.TurretRise(ship,slot)+RootLift+Floor*HouseScale(ship);int count=Math.Max(4,(int)Math.Ceiling(rise*ship.Scale/.14f));
        if(slot==3&&!ship.Bismarck){
            Vector3 foot=axis*XLadderOut;foot.y=-NavalCapitalLayout.TurretRise(ship,slot)-RootLift;
            points.Add(ToShip(ship,slot,foot));
            foot.y=(Floor-NavalCapitalLayout.TurretRise(ship,slot)-RootLift)*.5f;points.Add(ToShip(ship,slot,foot));
            foot.y=Floor;points.Add(ToShip(ship,slot,foot));
            points.Add(ToShip(ship,slot,door));points.Add(ToShip(ship,slot,door-axis*.20f));points.Add(ToShip(ship,slot,Seat));return points;
        }
        if(slot==4)points.Add(ToShip(ship,slot,axis*outer+Vector3.down*RootLift));
        for(int i=1;i<=count;i++){float t=(float)i/count;Vector3 p=axis*(outer+(edge-outer)*t);p.y=-NavalCapitalLayout.TurretRise(ship,slot)-RootLift+rise*t;points.Add(ToShip(ship,slot,p));}
        Vector3 inside=door-axis*.20f;points.Add(ToShip(ship,slot,inside));points.Add(ToShip(ship,slot,Seat*HouseScale(ship)));return points;
    }
    public static bool FitsCapsule(float radius,float height,float scale){return DoorWidth*scale>2*radius+.12f&&(RoofBottom-Floor)*scale>height+.15f;}
}
