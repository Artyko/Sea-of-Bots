using System;
using System.Collections.Generic;
using UnityEngine;

// Coordinates in metres, relative to midships and the design waterline.
internal static class NavalBismarckLayout
{
    public const float Length=251f, Beam=36f, Draft=9.3f, Scale=6f, Waterline=.825f;
    public const float BridgeZ=44f/Scale, FunnelZ=10f/Scale, ProtectedEnd=78f/Scale;
    public const float FunnelHeight=14.76f;
    public const float InnerSide=12f/Scale;
    internal static float DamagePitch {get{return NavalHull.Cell*NavalShipDefinition.Dreadnought.Scale;}}
    internal static int DamageCells(float metres){return Mathf.Max(1,Mathf.CeilToInt(metres/DamagePitch));}
    internal const float HoldLane=1.72f;
    internal const int FloodRows=32;
    private static readonly int[] wingPassages={6,10,14,17,21,24,25};
    internal static bool WingPassage(int row){return Array.IndexOf(wingPassages,row)>=0;}
    internal static float WingPassageZ(float z)
    {
        float best=0f,distance=float.PositiveInfinity;
        foreach(int row in wingPassages)
        {
            float candidate=(row+.5f-FloodRows*.5f)*Length/(FloodRows*Scale),difference=Mathf.Abs(candidate-z);
            if(difference<distance){best=candidate;distance=difference;}
        }
        return best;
    }
    internal const float TurretHouseScale=1.65f;
    internal const float MainBatteryPower=17f,MainBatteryBurstRadius=2.85f;
    internal const int SecondaryCalibre=150;
    internal const float SecondarySpeed=95f;
    private const float BowShoulder=.54f,SternShoulder=.61f;
    private const int WaterTaperSegments=7;
    private static readonly Vector2[] waterFaces=BuildWaterFaces();
    internal static int WaterSidePlanes {get{return waterFaces.Length*2;}}
    private const float StairX=6f, StairWidth=3.6f, StairRun=10f;
    private static readonly float[] mainZ={82f,60f,-62f,-88f};
    private static readonly float[] secondaryZ={50f,20f,-28f};
    private static readonly float[] aaZ={39f,24f,-7f,-43f,59f,5f,-18f,-55f};
    private static readonly int[] aaGroupMounts={0,1,8,9,4,5,12,13};
    private static readonly string[] names={"Anton","Bruno","Caesar","Dora"};
    public static Vector3 Point(float x,float y,float z){return new Vector3(x/Scale,Waterline+y/Scale,z/Scale);}
    public static float HalfWidth(float z)
    {
        float u=Mathf.Abs(z)*Scale/(Length*.5f);
        float shoulder=z>=0f?BowShoulder:SternShoulder;
        if(u>=1f)return .25f/Scale;
        float taper=Mathf.Clamp01((u-shoulder)/(1f-shoulder));
        return Mathf.Lerp(Beam*.5f,.25f,taper*taper)/Scale;
    }

    // Sample the shell taper as a convex set of affine faces. A coarse water
    // triangle can cross the bow even when every vertex is outside the curve.
    private static Vector2[] BuildWaterFaces()
    {
        var faces=new Vector2[1+2*WaterTaperSegments];
        faces[0]=new Vector2(0f,(Beam*.5f-.175f)/Scale);
        int next=1;
        foreach(int side in new[]{-1,1})
        {
            float shoulder=side<0?SternShoulder:BowShoulder;
            float a=side*shoulder*Length*.5f/Scale;
            for(int part=1;part<=WaterTaperSegments;part++)
            {
                float b=side*Mathf.Lerp(shoulder,1f,part/(float)WaterTaperSegments)*Length*.5f/Scale;
                float wa=HalfWidth(a),wb=part==WaterTaperSegments?.25f/Scale:HalfWidth(b);
                float slope=(wb-wa)/(b-a);
                faces[next++]=new Vector2(slope,wa-slope*a-.175f/Scale);
                a=b;
            }
        }
        return faces;
    }

    internal static float WaterSideDistance(float x,float z,int plane)
    {
        Vector2 face=waterFaces[plane/2];
        return (plane%2==0?x:-x)-(face.x*z+face.y);
    }

    internal static Vector3 PropellerCentre(int branch)
    {return Point((branch-1)*7.1f,-7.65f,branch==1?-128.4f:-124.3f);}

    internal static Vector3 FunnelOutlet(NavalShipDefinition ship)
    {return new Vector3(0f,ship.WeatherDeck+(FunnelHeight+.28f)/Scale,FunnelZ);}
    public static Vector3 MainMount(int slot){return Point(0f,0f,mainZ[slot]);}
    public static float MainRise(int slot){return slot==1||slot==2?4f/Scale:0f;}
    public static string MainName(int slot){return names[slot];}
    public static float SecondaryZ(int gun){return secondaryZ[gun/2]/Scale;}
    public static Vector3 AA(int slot,NavalShipDefinition ship)
    {
        return new Vector3((slot%2==0?-1f:1f)*(slot<8?9f:13f)/Scale,ship.WeatherDeck,aaZ[slot/2]/Scale);
    }
    internal static Vector3 AAPost(int slot,NavalShipDefinition ship)
    {return AA(slot,ship)+Vector3.forward*((slot<8?2.45f:1.55f)/Scale);}

    internal static int AAGroupMount(int watch){return aaGroupMounts[watch];}

    internal static Vector3 AirWatch(int watch,NavalShipDefinition ship)
    {
        Vector3 post=AAPost(AAGroupMount(watch),ship);
        post.x=Mathf.Sign(post.x)*2.56f;
        return post;
    }

    public static void BuildHull(NavalHull hull,Material armor)
    {
        int rows=DamageCells(Length);
        float dz=Length/rows/Scale;
        float keel=Waterline-Draft/Scale;
        int bands=DamageCells((hull.Definition.RimY-keel)*Scale);
        for(int row=0;row<rows;row++)
        {
            float z=-Length*.5f/Scale+(row+.5f)*dz;
            float half=HalfWidth(z), adjacent=HalfWidth(z+dz*.5f)-HalfWidth(z-dz*.5f);
            float wallWidth=.35f/Scale+Mathf.Abs(adjacent);
            float bottomWidth=half*2f;
            int strips=DamageCells(bottomWidth*Scale);
            for(int col=0;col<strips;col++)
            {
                float x=(col+.5f-strips*.5f)*bottomWidth/strips;
                var cell=hull.AddVoxel(hull.Root,armor,new Vector3(x,keel-.30f/Scale,z),
                    new Vector3(bottomWidth/strips,.60f/Scale,dz),true,true);
                cell.OpeningArea=bottomWidth/strips*dz;
                cell.Armored=false;cell.Metallic=true;
            }
            float height=(hull.Definition.RimY-keel)/bands;
            for(int band=0;band<bands;band++)
            for(int side=-1;side<=1;side+=2)
            {
                float y=keel+(band+.5f)*height;
                var cell=hull.AddVoxel(hull.Root,armor,new Vector3(side*(half-wallWidth*.5f),y,z),
                    new Vector3(wallWidth,height,dz),true,true);
                cell.OpeningArea=height*dz;
                cell.Armored=Mathf.Abs(z)<ProtectedEnd&&Mathf.Abs(y-Waterline)<3f/Scale;
                cell.Metallic=true;
            }
        }
        for(int side=-1;side<=1;side+=2)
        {
            float z=side*(Length*.5f/Scale-.01f);
            int strips=DamageCells(HalfWidth(z)*2*Scale);
            float width=HalfWidth(z)*2/strips,height=(hull.Definition.RimY-keel)/bands;
            for(int band=0;band<bands;band++)for(int col=0;col<strips;col++)
            {
                var cell=hull.AddVoxel(hull.Root,armor,new Vector3((col+.5f-strips*.5f)*width,keel+(band+.5f)*height,z),
                    new Vector3(width,height,.12f/Scale),true,true);
                cell.Metallic=true;cell.OpeningArea=width*height;
            }
        }
    }

    private static float Deck(NavalShipDefinition ship,int index){return index==0?ship.HoldFloor:index==1?Waterline:ship.WeatherDeck;}
    private static float StairZ(int lower){return lower==0?-43f:73f;}
    public static NavalWalkPoint HoldEscapeLanding(NavalWalkPoint start,NavalShipDefinition ship)
    {return new NavalWalkPoint((start.X<0f?-1f:1f)*StairX/Scale,ship.WeatherDeck,(StairZ(1)+StairRun*.5f+2.25f)/Scale);}
    private static int Level(float y,NavalShipDefinition ship)
    {return y>=ship.WeatherDeck-.12f?2:y>=Waterline-.12f?1:0;}

    public static void BuildDecks(NavalHull hull,Material armor,Material lowerDeck,Material wood,Material alternate)
    {
        var ship=hull.Definition;
        int rows=DamageCells(Length);
        float dz=Length/rows/Scale;
        for(int level=0;level<3;level++)
        {
            float y=Deck(ship,level), thickness=(level==2?.38f:.28f)/Scale;
            for(int row=0;row<rows;row++)
            {
                float z=-Length*.5f/Scale+(row+.5f)*dz;
                float half=Mathf.Max(.035f,HalfWidth(z)-.20f/Scale);
                int strips=DamageCells(2*half*Scale);
                float dx=2*half/strips;
                for(int col=0;col<strips;col++)
                {
                    Material surface=level==2?((col+row/12)%3==0?alternate:wood):level==0||col==1||col==strips-2?lowerDeck:armor;
                    float x0=-half+col*dx,x1=x0+dx,z0=z-dz*.5f,z1=z+dz*.5f;
                    if(level==0)AddDeckPlate(hull,surface,level,y,thickness,x0,x1,z0,z1);
                    else
                    {
                        float stair=StairZ(level-1)/Scale,openingHalf=StairRun*.5f/Scale;
                        AddDeckPlate(hull,surface,level,y,thickness,x0,x1,z0,Mathf.Min(z1,stair-openingHalf));
                        AddDeckPlate(hull,surface,level,y,thickness,x0,x1,Mathf.Max(z0,stair+openingHalf),z1);
                        float start=Mathf.Max(z0,stair-openingHalf),end=Mathf.Min(z1,stair+openingHalf);
                        if(end<=start)continue;
                        float outer=(StairX+StairWidth*.5f)/Scale,inner=(StairX-StairWidth*.5f)/Scale;
                        AddDeckPlate(hull,surface,level,y,thickness,x0,Mathf.Min(x1,-outer),start,end);
                        AddDeckPlate(hull,surface,level,y,thickness,Mathf.Max(x0,-inner),Mathf.Min(x1,inner),start,end);
                        AddDeckPlate(hull,surface,level,y,thickness,Mathf.Max(x0,outer),x1,start,end);
                    }
                }
            }
        }
        for(int lower=0;lower<2;lower++)
        for(int side=-1;side<=1;side+=2)
        {
            const int steps=36;
            float low=Deck(ship,lower),high=Deck(ship,lower+1);
            for(int step=0;step<steps;step++)
            {
                float height=Mathf.Lerp(low,high,(step+1f)/steps);
                hull.AddVoxel(hull.Root,armor,new Vector3(side*StairX/Scale,height-.09f/Scale,
                    (StairZ(lower)-StairRun*.5f+StairRun*(step+.5f)/steps)/Scale),
                    new Vector3(StairWidth/Scale,.18f/Scale,StairRun/steps/Scale),false,true).Metallic=true;
            }
        }
    }

    private static void AddDeckPlate(NavalHull hull,Material surface,int level,float y,float thickness,
        float left,float right,float stern,float bow)
    {
        if(right-left<.00001f||bow-stern<.00001f)return;
        float z=(stern+bow)*.5f;
        var cell=hull.AddVoxel(hull.Root,surface,new Vector3((left+right)*.5f,y-thickness*.5f,z),
            new Vector3(right-left,thickness,bow-stern),false,true);
        cell.InternalBarrier=true;cell.Metallic=level!=2;
        cell.Armored=level==1&&Mathf.Abs(z)<ProtectedEnd;
    }

    public static int StairPassage(NavalWalkPoint point,NavalShipDefinition ship)
    {
        float x=point.X*Scale,z=point.Z*Scale;
        if(Mathf.Abs(Mathf.Abs(x)-StairX)>StairWidth*.5f+.35f)return -1;
        for(int lower=0;lower<2;lower++)
        {
            float t=(z-StairZ(lower)+StairRun*.5f)/StairRun;
            if(t<-.08f||t>1.16f)continue;
            float y=Mathf.Lerp(Deck(ship,lower),Deck(ship,lower+1),Mathf.Clamp01(t));
            if(Mathf.Abs(point.Y-y)*Scale<.70f)return lower*2+(x<0f?0:1);
        }
        return -1;
    }

    public static List<NavalWalkPoint> Route(NavalWalkPoint start,NavalWalkPoint goal,NavalShipDefinition ship)
    {
        var result=new List<NavalWalkPoint>();
        int from=Level(start.Y,ship),to=Level(goal.Y,ship);
        float side=start.X<0f?-1f:1f;
        if(Mathf.Abs(start.X)<.3f&&goal.X<0f)side=-1f;
        int passage=StairPassage(start,ship);
        if(passage>=0)
        {
            int lower=passage/2;
            bool up=to>lower;
            float first=Mathf.Clamp01((start.Z*Scale-StairZ(lower)+StairRun*.5f)/StairRun);
            side=passage%2==0?-1f:1f;
            AddStair(result,ship,lower,side,up,first);
            start=result[result.Count-1];from=up?lower+1:lower;
        }
        while(from!=to)
        {
            bool up=from<to;int lower=up?from:from-1;
            float z=StairZ(lower),x=side*StairX/Scale;
            var foot=new NavalWalkPoint(x,Deck(ship,lower),(z-StairRun*.5f-.8f)/Scale);
            var head=new NavalWalkPoint(x,Deck(ship,lower+1),(z+StairRun*.5f+1.6f)/Scale);
            WalkAlong(result,start,up?foot:head,ship,from,side);
            AddStair(result,ship,lower,side,up,up?0f:1f);
            start=result[result.Count-1];from+=up?1:-1;
        }
        WalkAlong(result,start,goal,ship,to,side);
        return result;
    }

    private static void AddStair(List<NavalWalkPoint> result,NavalShipDefinition ship,int lower,float side,bool up,float first)
    {
        float x=side*StairX/Scale,z=StairZ(lower);
        for(int i=1;i<=12;i++)
        {
            float t=Mathf.Lerp(first,up?1f:0f,i/12f);
            result.Add(new NavalWalkPoint(x,Mathf.Lerp(Deck(ship,lower),Deck(ship,lower+1),t),(z-StairRun*.5f+StairRun*t)/Scale));
        }
        result.Add(new NavalWalkPoint(x,Deck(ship,up?lower+1:lower),(up?z+StairRun*.5f+1.6f:z-StairRun*.5f-.8f)/Scale));
    }

    private static void WalkAlong(List<NavalWalkPoint> result,NavalWalkPoint start,NavalWalkPoint goal,
        NavalShipDefinition ship,int level,float side)
    {
        float y=Deck(ship,level);
        float startSide=Mathf.Abs(start.X)<.14f?side:Mathf.Sign(start.X);
        float endSide=Mathf.Abs(goal.X)<.14f?startSide:Mathf.Sign(goal.X);
        float axial=level==0?HoldLane:level==1?1.80f:1.98f;
        float a=startSide*Mathf.Clamp(HalfWidth(start.Z)-.27f,0f,axial);
        float b=endSide*Mathf.Clamp(HalfWidth(goal.Z)-.27f,0f,axial);
        if(level==0&&OuterWing(start))
        {
            float gate=WingPassageZ(start.Z);
            result.Add(new NavalWalkPoint(startSide*2.35f,y,start.Z));
            result.Add(new NavalWalkPoint(startSide*2.35f,y,gate));
            result.Add(new NavalWalkPoint(startSide*HoldLane,y,gate));
            start=new NavalWalkPoint(startSide*HoldLane,y,gate);
            a=start.X;
        }
        bool wingGoal=level==0&&OuterWing(goal);
        float destinationZ=wingGoal?WingPassageZ(goal.Z):goal.Z;
        if(startSide!=endSide)
        {
            float cross=Crossing(start.Z,destinationZ,level);
            result.Add(new NavalWalkPoint(a,y,start.Z));
            result.Add(new NavalWalkPoint(startSide*axial,y,cross));
            result.Add(new NavalWalkPoint(endSide*axial,y,cross));
            start=new NavalWalkPoint(endSide*axial,y,cross);
        }
        else if(Mathf.Abs(start.Z-destinationZ)>.50f)result.Add(new NavalWalkPoint(a,y,start.Z));
        if(wingGoal)
        {
            result.Add(new NavalWalkPoint(endSide*HoldLane,y,destinationZ));
            result.Add(new NavalWalkPoint(endSide*2.35f,y,destinationZ));
            result.Add(new NavalWalkPoint(endSide*Mathf.Min(2.35f,HalfWidth(goal.Z)-.24f),y,goal.Z));
        }
        else if(Mathf.Abs(start.Z-destinationZ)>.50f)result.Add(new NavalWalkPoint(b,y,goal.Z));
        result.Add(goal);
    }

    private static bool OuterWing(NavalWalkPoint point)
    {return Mathf.Abs(point.X)>InnerSide&&Mathf.Abs(point.Z)<ProtectedEnd+.66f;}

    private static readonly float[] crossPassages={-99f,-67f,-29f,-10f,16f,38f,68f,95f};
    private static float Crossing(float from,float to,int level)
    {
        float best=0f,cost=float.PositiveInfinity;
        foreach(float metres in crossPassages)
        {
            if(level==2&&(metres==-67f||metres==68f))continue;
            if(level==0&&(metres==-29f||metres==16f))continue;
            float z=metres/Scale, next=Mathf.Abs(from-z)+Mathf.Abs(to-z)+.10f*Mathf.Abs(from-z);
            if(next<cost){best=z;cost=next;}
        }
        return best;
    }
}
