using System;
// Convex end taper shared by shell geometry, water clipping and active flood cells.
public static class NavalHullOutline
{
    private const float SteamBowTaperStart=3.30f,SteamSternTaperStart=4.70f;
    public static bool InFlatSteamSide(float z){return z>=-SteamSternTaperStart&&z<=SteamBowTaperStart;}
    public static float HalfWidth(float z,bool tapered,bool ironclad=false)
    {
        if(!tapered)return BoatDimensions.HalfWidth;
        if(ironclad)
        {
            // The steam corvette is appreciably finer than the sailing hulls:
            // a long entrance forward, a rounded run aft and no rectangular
            // 24 m beam carried all the way to either end.
            const float beam=2.35f;
            float start=z>=0?SteamBowTaperStart:SteamSternTaperStart,span=z>=0?2.70f:1.30f;
            float u=Math.Max(0,Math.Min(1,(Math.Abs(z)-start)/span));
            float smooth=u*u*(3-2*u);
            return beam-smooth*(z>=0?2.00f:.85f);
        }
        float t=Math.Max(0,Math.Min(1,(Math.Abs(z)-5.2f)/.8f));
        return BoatDimensions.HalfWidth-t*(z>=0?1.5f:.75f);
    }
    public static bool ClipEndCell(float x,float half,float unit,out float centre,out float width)
    {
        float left=Math.Max(-half,x-unit*.5f),right=Math.Min(half,x+unit*.5f);
        width=Math.Max(0,right-left);centre=(left+right)*.5f;return width>.001f;
    }
    public static float EndPlane(float x,float z,int plane)
    {
        if(plane<2)return (plane==0?x:-x)+1.875f*(z-5.2f)-3;
        return (plane==2?x:-x)+.9375f*(-z-5.2f)-3;
    }
}
