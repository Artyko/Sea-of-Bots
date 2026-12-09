using System.Collections.Generic;
using UnityEngine;

public static class NavalMainMagazineLayout
{
    public const float Z=4.05f,Width=3.2f,Depth=3.6f,HitRadius=1.8f;
    public const float RouteClearance=.55f;
    // Full-size crew capsules must route around the armoured trunk, not merely
    // around its thin wall voxels. Values are returned in ship-local units.
    public static float RouteHalfWidth(NavalShipDefinition ship){return (Width*.5f+RouteClearance)/ship.Scale;}
    public static float RouteHalfDepth(NavalShipDefinition ship){return (Depth*.5f+RouteClearance)/ship.Scale;}
    public static float RouteAft(NavalShipDefinition ship){return Z-RouteHalfDepth(ship);}
    public static float RouteForward(NavalShipDefinition ship){return Z+RouteHalfDepth(ship);}
}

public static class NavalMainMagazineBlastMath
{
    public const float HullRadius=15f,RobotRadius=12f,Power=7.5f;
    public static bool HitsRobot(float squaredDistance){return squaredDistance<=RobotRadius*RobotRadius;}
}

public sealed partial class NavalFireSystem
{
    private NavalFireTarget mainBatteryMagazine;
    private readonly List<NavalFireTarget> heavyMagazines=new List<NavalFireTarget>();
    private int magazineRevision=-1;private bool[] magazineReady;
    public bool MainBatteryMagazineFunctionalAt(int slot){
        if(magazineRevision!=hull.Revision||magazineReady==null||magazineReady.Length!=heavyMagazines.Count){
            magazineRevision=hull.Revision;magazineReady=new bool[heavyMagazines.Count];
            for(int i=0;i<magazineReady.Length;i++)magazineReady[i]=MagazineFunctional(heavyMagazines[i]);
        }
        if(slot<0||slot>=heavyMagazines.Count)return false;
        var magazine=heavyMagazines[slot];
        return !magazine.Powder.Spent&&(!hull.Definition.Bismarck||!magazine.Powder.Wet)&&!magazine.Collapsed&&magazineReady[slot];
    }
    private bool MagazineFunctional(NavalFireTarget target){if(target==null||target.Powder.Spent||target.Collapsed)return false;int count=0;foreach(var cell in target.PowderCells)if(cell!=null&&!cell.Missing&&!cell.Detached)count++;return count*2>=target.PowderCells.Count;}
    public bool MainBatteryMagazineFunctional
    {
        get
        {
            for(int slot=0;slot<heavyMagazines.Count;slot++)if(MainBatteryMagazineFunctionalAt(slot))return true;
            return false;
        }
    }
    private void ReviewBismarckMagazineFlood(NavalTestWorld world,NavalFireTarget target)
    {
        if(!target.Powder.Lit)return;
        Vector3 valve=target.PowderPoint+new Vector3(3.2f/hull.WorldScale,0f,0f);
        valve.y=hull.Definition.MaintenanceFloor(1);
        Vector3 point=hull.Root.TransformPoint(valve);
        bool playerAtValve=world.PlayerHull==hull&&!world.Spectating&&
            (world.PlayerFootPoint-point).sqrMagnitude<9f;
        bool operated=playerAtValve&&Input.GetKey(KeyCode.M);
        if(!operated&&target.Powder.Fuse<8f)
            foreach(var sailor in hull.RepairWorkers)
            {
                if(sailor==null||sailor.Stranded)continue;
                if((hull.Root.TransformPoint(sailor.CarriedPosition)-point).sqrMagnitude<9f){operated=true;break;}
            }
        if(!operated)return;
        target.Powder.Douse();
        Debug.Log("[NavalPrototype] Bismarck magazine isolated and flooded: slot="+target.MainSlot);
    }
    private void BuildMainBatteryMagazine()
    {
        if(!hull.Definition.SteamPowered||hull.Definition.Destroyer)return;
        for(int slot=0;slot<(hull.Definition.CapitalShip?hull.Definition.CapitalTurretCount:1);slot++)BuildHeavyMagazine(slot);
    }
    private void BuildHeavyMagazine(int slot)
    {
        Material armor=magazineMaterials[0],edge=magazineMaterials[1],brass=magazineMaterials[2];
        float scale=hull.WorldScale,w=NavalMainMagazineLayout.Width/scale,d=NavalMainMagazineLayout.Depth/scale;
        float floor=hull.Definition.HoldFloor,top=hull.Definition.WeatherDeck-.04f/scale,h=top-floor,t=.14f/scale;
        Vector3 mount=hull.Definition.CapitalShip?NavalCapitalLayout.Mount(hull.Definition,slot):new Vector3(0,0,NavalMainMagazineLayout.Z);
        Vector3 centre=new Vector3(mount.x,floor+h*.5f,mount.z);
        int first=hull.Voxels.Count;
        // Continuous armoured hoist trunk: the magazine is visibly and
        // physically joined to the turret above instead of being a loose box.
        MagazineBox(armor,centre+new Vector3(-w*.5f+t*.5f,0,0),new Vector3(t,h,d));
        MagazineBox(armor,centre+new Vector3(w*.5f-t*.5f,0,0),new Vector3(t,h,d));
        MagazineBox(armor,centre+new Vector3(0,0,-d*.5f+t*.5f),new Vector3(w,h,t));
        MagazineBox(armor,centre+new Vector3(0,0,d*.5f-t*.5f),new Vector3(w,h,t));
        MagazineBox(edge,new Vector3(mount.x,floor+t*.5f,mount.z),new Vector3(w,t,d));
        MagazineBox(edge,new Vector3(mount.x,top-t*.5f,mount.z),new Vector3(w,t,d));
        for(int level=0;level<3;level++)for(int side=-1;side<=1;side+=2)
            ReadyAmmoBox(brass,new Vector3(mount.x+side*w*.22f,floor+(level+.65f)*h/3f,mount.z),new Vector3(.16f/scale,.55f/scale,.65f/scale),false,false);
        Vector3 point=centre;
        GameObject warning=new GameObject("Main battery magazine fuse sound");warning.transform.SetParent(transform,false);warning.transform.localPosition=point;
        AudioSource audio=warning.AddComponent<AudioSource>();audio.clip=hiss;audio.loop=true;audio.playOnAwake=false;audio.spatialBlend=1;audio.minDistance=3;audio.maxDistance=55;audio.volume=.48f;
        mainBatteryMagazine=new NavalFireTarget{Cell=hull.Voxels[first],Powder=new NavalMagazineState(),PowderPoint=point,FuseSound=audio,
            ExplosiveHeight=h*scale,ExplosiveRadius=NavalMainMagazineLayout.HitRadius,PowderCells=hull.Voxels.GetRange(first,hull.Voxels.Count-first),MainMagazine=true,MainSlot=slot};
        powder.Add(mainBatteryMagazine);heavyMagazines.Add(mainBatteryMagazine);
    }
}
