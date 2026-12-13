using UnityEngine;

public sealed partial class NavalWatertightBulkheads
{
    private struct TorpedoWall
    {
        public NavalHullVoxel Aft,Forward;
        public Door Gate;
    }
    private TorpedoWall[,] torpedoWalls;

    private void BuildBismarckBulkheads(Material steel)
    {
        var grid=hull.Flood;
        float bottom=hull.Floor,top=hull.Definition.MaintenanceFloor(1),height=top-bottom;
        float center=(top+bottom)*.5f,q=hull.WorldScale;
        torpedoWalls=new TorpedoWall[2,grid.Rows];
        for(int row=0;row<grid.Rows;row++)
        {
            int offset=row*grid.Columns;
            float z=grid.Z(offset);
            if(NavalBismarckLayout.ProtectedWingRow(row))
            for(int side=-1;side<=1;side+=2)
            {
                int bank=side<0?0:1;
                int col=side<0?1:grid.Columns-3;
                float x=(grid.X(col)+grid.X(col+1))*.5f;
                if(NavalBismarckLayout.WingPassage(row))
                {
                    float opening=NavalBismarckLayout.WingDoorWidth/q;
                    float segment=(grid.CellLength-opening)*.5f;
                    float flank=(opening+segment)*.5f;
                    Vector3 size=new Vector3(.20f/q,height,segment);
                    var aft=BismarckPanel(steel,new Vector3(x,center,z-flank),size,true);
                    var forward=BismarckPanel(steel,new Vector3(x,center,z+flank),size,true);
                    var gate=BismarckDoor(steel,new Vector3(x,bottom,z),height,opening,side*90f,-side);
                    gate.WingCell=offset+(side<0?col:col+1);
                    gate.InboardCell=offset+(side<0?col+1:col);
                    torpedoWalls[bank,row]=new TorpedoWall{Aft=aft,Forward=forward,Gate=gate};
                    edges.Add(new Edge{Index=offset+col,Right=true,Door=gate});
                    continue;
                }
                var panel=BismarckPanel(steel,new Vector3(x,center,z),new Vector3(.20f/q,height,grid.CellLength),true);
                torpedoWalls[bank,row]=new TorpedoWall{Aft=panel,Forward=panel};
                edges.Add(new Edge{Index=offset+col,Right=true,Panel=panel});
            }
            if(!NavalBismarckLayout.TransverseBulkhead(row)||row==grid.Rows-1)continue;
            float division=(z+grid.Z(offset+grid.Columns))*.5f;
            var pair=new[]{BismarckDoor(steel,-1,division,height),BismarckDoor(steel,1,division,height)};
            for(int col=0;col<grid.Columns;col++)
            {
                if(!grid.IsActive(offset+col)||!grid.IsActive(offset+grid.Columns+col))continue;
                float x=grid.X(col), half=grid.CellWidth*.5f;
                float left=x-half,right=x+half;
                Door door=pair[x<0?0:1];
                float openingLeft=door.Post.x-NavalBismarckLayout.BulkheadDoorHalf,openingRight=door.Post.x+NavalBismarckLayout.BulkheadDoorHalf;
                NavalHullVoxel panel=null;
                if(right<=openingLeft||left>=openingRight)
                {
                    if(Mathf.Abs(x)+half<hull.Definition.HullHalfWidth(division)+.10f)
                        panel=BismarckPanel(steel,new Vector3(x,center,division),new Vector3(right-left,height,.16f/q),false);
                    door=null;
                }
                else
                {
                    BuildBismarckWallSegment(steel,left,Mathf.Min(right,openingLeft),center,division,height);
                    BuildBismarckWallSegment(steel,Mathf.Max(left,openingRight),right,center,division,height);
                }
                edges.Add(new Edge{Index=offset+col,Panel=panel,Door=door,Sealed=NavalBismarckLayout.WingTransverseSeal(row,x),Top=new Vector3(x,top,division)});
            }
        }
    }

    private void BuildBismarckWallSegment(Material steel,float left,float right,float y,float z,float height)
    {
        if(right-left>.001f)
            BismarckPanel(steel,new Vector3((left+right)*.5f,y,z),new Vector3(right-left,height,.16f/hull.WorldScale),false);
    }

    private NavalHullVoxel BismarckPanel(Material steel,Vector3 position,Vector3 size,bool armored)
    {
        var panel=hull.AddVoxel(hull.Root,steel,position,size,false,true);
        panel.Metallic=true;panel.InternalBarrier=true;panel.Armored=armored;
        return panel;
    }

    private Door BismarckDoor(Material steel,int side,float z,float height)
    {return BismarckDoor(steel,new Vector3(side*NavalBismarckLayout.HoldLane,hull.Floor,z),height,2f*NavalBismarckLayout.BulkheadDoorHalf,0f,side);}

    private Door BismarckDoor(Material steel,Vector3 position,float height,float width,float closedYaw,int swing)
    {
        Quaternion closed=Quaternion.Euler(0,closedYaw,0);
        var door=new Door{Post=position,Angle=90f,ClosedYaw=closedYaw,Swing=swing};
        door.Leaf=new GameObject("Bismarck watertight door").transform;
        door.Leaf.SetParent(transform,false);
        door.Leaf.localPosition=door.Post+closed*Vector3.right*(swing*width*.5f);
        door.Leaf.localRotation=Quaternion.Euler(0,closedYaw+swing*90f,0);
        var leaf=hull.AddVoxel(door.Leaf,steel,new Vector3(-swing*width*.5f,height*.5f,0),
            new Vector3(width,height,.16f/hull.WorldScale),false,true);
        leaf.Metallic=true;leaf.MovableEquipment=true;leaf.InternalBarrier=true;
        door.Cells.Add(leaf);doors.Add(door);
        new NavalRepairableMechanism(hull,door.Cells,false,false,"Водонепроницаемая дверь");
        return door;
    }

    private NavalHullVoxel ShieldPlate(int bank,int row,float z)
    {
        var wall=torpedoWalls[bank,row];
        if(wall.Gate==null)return wall.Aft;
        float delta=z-wall.Gate.Post.z,opening=1.8f/hull.WorldScale;
        if(delta< -opening)return wall.Aft;
        if(delta>opening)return wall.Forward;
        return wall.Gate.Angle<=5f?wall.Gate.Cells[0]:null;
    }

    internal string BismarckFloodDiagnostics()
    {
        var grid=hull.Flood;
        float port=0f,starboard=0f,inboard=0f,ends=0f;
        for(int i=0;i<grid.Water.Length;i++)
        {
            float x=grid.X(i),volume=grid.Water[i];
            if(!NavalBismarckLayout.ProtectedWingRow(i/grid.Columns))ends+=volume;
            else if(Mathf.Abs(x)>NavalBismarckLayout.InnerSide)
            {if(x<0f)port+=volume;else starboard+=volume;}
            else inboard+=volume;
        }
        int gatesOpen=0,gatesDamaged=0;
        foreach(var gate in doors)if(gate.WingCell>=0)
        {if(gate.Angle>5f)gatesOpen++;if(Broken(gate))gatesDamaged++;}
        return "wing_port_m3="+port.ToString("F1")+" wing_starboard_m3="+starboard.ToString("F1")+" inboard_m3="+inboard.ToString("F1")+" unprotected_ends_m3="+ends.ToString("F1")+
            " wing_gates_open="+gatesOpen+" wing_gates_damaged="+gatesDamaged+" shell_inflow_m3s="+Mathf.Max(0f,hull.Inflow-hull.OpeningInflow).ToString("F2");
    }

    internal int BismarckTorpedoDamage(Vector3 point,NavalHullVoxel direct)
    {
        float side=Mathf.Sign(point.x);
        int row=hull.Flood.RowAt(point.z);
        int bank=side<0?0:1;
        var plate=torpedoWalls==null?null:ShieldPlate(bank,row,point.z);
        bool screened=plate!=null&&!plate.Missing&&!plate.Detached&&direct.HydraulicShell&&
            point.x*side>NavalBismarckLayout.InnerSide&&point.y<hull.Definition.DesignWaterline;
        if(!screened)
        {
            int exposed=hull.Damage(point,NavalTorpedoMath.BlastRadius,true,direct,NavalTorpedoMath.BlastPower,NavalTorpedoMath.BlastArmorPower,true);
            Debug.Log("[NavalPrototype] Bismarck torpedo protection: row="+row+" side="+side+" screened=False removed="+exposed+" point="+point);
            return exposed;
        }

        int removed=hull.Damage(point,NavalTorpedoMath.BlastRadius,true,direct,
            NavalTorpedoMath.BlastPower,NavalTorpedoMath.BlastArmorPower,true,
            delegate(NavalHullVoxel voxel)
            {
                Vector3 local=hull.Root.InverseTransformPoint(voxel.transform.position);
                int candidate=hull.Flood.RowAt(local.z);
                var inner=ShieldPlate(bank,candidate,local.z);
                return inner!=null&&!inner.Missing&&!inner.Detached&&local.x*side<=NavalBismarckLayout.InnerSide+.015f;
            });
        removed+=hull.Damage(plate.LocalCenter,0f,true,plate,.65f,.70f);
        Debug.Log("[NavalPrototype] Bismarck torpedo protection: row="+row+" side="+side+" screened=True inner_breach="+(plate.Missing||plate.Detached)+" removed="+removed+" point="+point);
        return removed;
    }
}
