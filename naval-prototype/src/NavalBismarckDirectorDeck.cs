using System;
using System.Collections.Generic;

internal static class NavalBismarckDirectorDeck
{
    public const float Z=-5.70f, HalfWidth=.75f, HalfDepth=.59f, DoorHalf=.33f;
    public const float Rise=3.2f, RoofHeight=3.75f, StairWidth=2.6f, Run=7.8f;
    internal const float RoofWidth=2f*HalfWidth+.13f,RoofDepth=2f*HalfDepth+.20f,RoofThickness=.06f;
    internal const float FloorThickness=.08f,LandingDepth=.34f;
    public const int Steps=24;
    private static float CrestZ(NavalShipDefinition ship){return Z-HalfDepth-.30f;}
    private static float FootZ(NavalShipDefinition ship){return CrestZ(ship)-Run/ship.Scale;}
    public static float Floor(NavalShipDefinition ship){return ship.WeatherDeck+Rise/ship.Scale;}
    internal static float RoofTop(NavalShipDefinition ship){return Floor(ship)+RoofHeight/ship.Scale+RoofThickness*.5f;}
    internal static int FloorPlateCount(float span){return 2*(int)Math.Ceiling(span/(2f*NavalHull.Cell));}
    public static NavalWalkPoint Post(NavalShipDefinition ship){return new NavalWalkPoint(0f,Floor(ship),Z-.31f);}

    public static NavalWalkPoint Tread(NavalShipDefinition ship,int index)
    {
        return new NavalWalkPoint(0f,ship.WeatherDeck+Rise*(index+1f)/Steps/ship.Scale,
            FootZ(ship)+(index+.5f)*Run/Steps/ship.Scale);
    }

    public static bool Upper(NavalWalkPoint point,NavalShipDefinition ship)
    {
        return ship.Bismarck&&point.Y>=Floor(ship)-.20f/ship.Scale&&point.Y<=Floor(ship)+RoofHeight/ship.Scale&&
            Math.Abs(point.X)<=HalfWidth&&point.Z>=CrestZ(ship)-.10f&&point.Z<=Z+HalfDepth;
    }

    public static bool Flight(NavalWalkPoint point,NavalShipDefinition ship)
    {
        if(!ship.Bismarck||Math.Abs(point.X)*ship.Scale>StairWidth*.5f+.31f)return false;
        float progress=(point.Z-FootZ(ship))*ship.Scale/Run;
        if(progress<-.05f||progress>1.10f)return false;
        float height=ship.WeatherDeck+Rise*Math.Max(0f,Math.Min(1f,progress))/ship.Scale;
        return Math.Abs(point.Y-height)*ship.Scale<.70f;
    }

    private static List<NavalWalkPoint> Ascent(NavalShipDefinition ship)
    {
        var points=new List<NavalWalkPoint>{new NavalWalkPoint(0f,ship.WeatherDeck,FootZ(ship)-.22f)};
        for(int i=0;i<Steps;i++)points.Add(Tread(ship,i));
        points.Add(new NavalWalkPoint(0f,Floor(ship),CrestZ(ship)));
        points.Add(new NavalWalkPoint(0f,Floor(ship),Z-HalfDepth+.18f));
        return points;
    }

    public static bool TryRoute(NavalWalkPoint start,NavalWalkPoint goal,NavalShipDefinition ship,out List<NavalWalkPoint> route)
    {
        route=null;
        bool fromUpper=Upper(start,ship),fromFlight=Flight(start,ship),toUpper=Upper(goal,ship);
        if(!fromUpper&&!fromFlight&&!toUpper)return false;
        route=new List<NavalWalkPoint>();
        if(fromUpper&&toUpper){route.Add(goal);return true;}
        var ascent=Ascent(ship);
        var entry=ascent[0];
        int nearest=0;
        if(fromUpper)nearest=ascent.Count-1;
        else if(fromFlight)
        {
            float best=float.PositiveInfinity;
            for(int i=0;i<ascent.Count;i++)
            {
                float dy=start.Y-ascent[i].Y,dz=start.Z-ascent[i].Z,distance=dy*dy+dz*dz;
                if(distance<best){best=distance;nearest=i;}
            }
        }
        if(toUpper)
        {
            if(!fromFlight)route.AddRange(NavalSupplyRoutes.Plan(start,entry,ship));
            for(int i=fromFlight?nearest:1;i<ascent.Count;i++)route.Add(ascent[i]);
            route.Add(goal);
        }
        else
        {
            for(int i=nearest;i>=0;i--)route.Add(ascent[i]);
            route.AddRange(NavalSupplyRoutes.Plan(entry,goal,ship));
        }
        return true;
    }
}
