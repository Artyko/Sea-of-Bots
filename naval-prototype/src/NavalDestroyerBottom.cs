using System;
using System.Collections.Generic;
using UnityEngine;

internal enum NavalBottomLayer { None, Inner, Outer }

// Model the two skins as openings in series within each watertight bay.
// The occupied hold can exchange water only when the sea has an open path
// through the casing and through the walking floor in that same bay.
internal sealed class NavalDestroyerBottom
{
    private readonly NavalHull hull;
    private readonly List<NavalHullVoxel> outerHoles=new List<NavalHullVoxel>();
    private readonly float[] innerArea,wetOuterArea,seaLevel,innerScale;
    private int revision=-1,innerHoles;

    internal NavalDestroyerBottom(NavalHull owner)
    {
        hull=owner;
        int bays=NavalDestroyerAccess.BulkheadRows.Length+1;
        innerArea=new float[bays];wetOuterArea=new float[bays];
        seaLevel=new float[bays];innerScale=new float[bays];
    }

    internal static int Bay(float zMetres)
    {
        int bay=0;
        foreach(int row in NavalDestroyerAccess.BulkheadRows)
        {
            if(zMetres<NavalDestroyerAccess.BulkheadZ(row))break;
            bay++;
        }
        return bay;
    }

    internal static float EffectiveArea(float inner,float outer)
    {
        if(inner<=0f||outer<=0f)return 0f;
        return (float)(inner*outer/Math.Sqrt(inner*inner+outer*outer));
    }

    internal static float BayShare(float z,float length,int bay,out float entryZ)
    {
        float low=z-length*.5f,high=z+length*.5f;
        var rows=NavalDestroyerAccess.BulkheadRows;
        if(bay>0)low=Math.Max(low,NavalDestroyerAccess.BulkheadZ(rows[bay-1]));
        if(bay<rows.Length)high=Math.Min(high,NavalDestroyerAccess.BulkheadZ(rows[bay]));
        entryZ=(low+high)*.5f;
        return Math.Max(0f,high-low)/length;
    }

    private float PanelLength(NavalHullVoxel cell)
    {return cell.transform.localScale.z*hull.WorldScale;}

    internal void Sample(List<NavalHullVoxel> damaged,Transform boat,NavalWater ocean)
    {
        if(revision!=hull.Revision)
        {
            revision=hull.Revision;
            Array.Clear(innerArea,0,innerArea.Length);
            outerHoles.Clear();innerHoles=0;
            foreach(var cell in damaged)
            {
                if(cell.BottomLayer==NavalBottomLayer.None||!cell.Missing||cell.Detached||
                    hull.Flood.RowDetached(hull.Flood.RowAt(cell.LocalCenter.z)))continue;
                if(cell.BottomLayer==NavalBottomLayer.Outer)outerHoles.Add(cell);
                else
                {
                    innerHoles++;
                    float z=cell.LocalCenter.z*hull.WorldScale,length=PanelLength(cell);
                    for(int bay=Bay(z-length*.5f),last=Bay(z+length*.5f);bay<=last;bay++)
                    {
                        float unused;
                        innerArea[bay]+=cell.OpeningArea*hull.AreaScale*BayShare(z,length,bay,out unused);
                    }
                }
            }
        }

        Array.Clear(wetOuterArea,0,wetOuterArea.Length);
        Array.Clear(seaLevel,0,seaLevel.Length);
        Array.Clear(innerScale,0,innerScale.Length);
        if(innerHoles==0||outerHoles.Count==0)return;
        Matrix4x4 pose=boat.localToWorldMatrix;
        foreach(var cell in outerHoles)
        {
            float z=cell.LocalCenter.z*hull.WorldScale,length=PanelLength(cell);
            int first=Bay(z-length*.5f),last=Bay(z+length*.5f);
            if(first==last&&innerArea[first]<=0f)continue;
            Vector3 point=pose.MultiplyPoint3x4(cell.LocalCenter);
            Vector3 size=cell.transform.localScale;
            float height=Mathf.Abs(pose.m10*size.x)+Mathf.Abs(pose.m11*size.y)+Mathf.Abs(pose.m12*size.z);
            float sea=ocean.Height(point.x,point.z);
            float wet=Mathf.Clamp01((sea-point.y+height*.5f)/Mathf.Max(.001f,height));
            float area=cell.OpeningArea*hull.AreaScale*wet;
            for(int bay=first;bay<=last;bay++)
            {
                if(innerArea[bay]<=0f)continue;
                float unused;
                float portion=area*BayShare(z,length,bay,out unused);
                wetOuterArea[bay]+=portion;seaLevel[bay]+=portion*sea;
            }
        }
        for(int bay=0;bay<innerArea.Length;bay++)
        {
            if(wetOuterArea[bay]<=0f)continue;
            seaLevel[bay]/=wetOuterArea[bay];
            innerScale[bay]=EffectiveArea(innerArea[bay],wetOuterArea[bay])/innerArea[bay];
        }
    }

    internal bool TrySupply(NavalHullVoxel inner,out float sea,out float area,out float entryZ)
    {
        float z=inner.LocalCenter.z*hull.WorldScale,length=PanelLength(inner);
        float strongest=0f;
        sea=area=0f;entryZ=inner.LocalCenter.z;
        for(int bay=Bay(z-length*.5f),last=Bay(z+length*.5f);bay<=last;bay++)
        {
            if(innerScale[bay]<=0f)continue;
            float sectionZ;
            float portion=inner.OpeningArea*hull.AreaScale*innerScale[bay]*BayShare(z,length,bay,out sectionZ);
            area+=portion;sea+=portion*seaLevel[bay];
            if(portion<=strongest)continue;
            strongest=portion;entryZ=sectionZ/hull.WorldScale;
        }
        if(area>0f)sea/=area;
        return area>0f;
    }

    internal bool HasConnectedBays
    {
        get {foreach(float value in innerScale)if(value>0f)return true;return false;}
    }

    internal string Diagnostics
    {
        get
        {
            int connected=0;
            for(int bay=0;bay<innerArea.Length;bay++)if(wetOuterArea[bay]>0f&&innerArea[bay]>0f)connected++;
            return " inner_openings="+innerHoles+" outer_openings="+outerHoles.Count+" connected_bays="+connected;
        }
    }
}
