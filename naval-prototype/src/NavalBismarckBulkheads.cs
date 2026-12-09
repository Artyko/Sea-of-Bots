using UnityEngine;

public sealed partial class NavalWatertightBulkheads
{
    private NavalHullVoxel[,] torpedoWalls;

    private void BuildBismarckBulkheads(Material steel)
    {
        var grid=hull.Flood;
        float bottom=hull.Floor,top=hull.Definition.MaintenanceFloor(1),height=top-bottom;
        float center=(top+bottom)*.5f,q=hull.WorldScale;
        torpedoWalls=new NavalHullVoxel[2,grid.Rows];
        for(int row=0;row<grid.Rows;row++)
        {
            int offset=row*grid.Columns;
            float z=grid.Z(offset);
            if(Mathf.Abs(z)<NavalBismarckLayout.ProtectedEnd)
            for(int side=-1;side<=1;side+=2)
            {
                int col=side<0?1:grid.Columns-3;
                float x=(grid.X(col)+grid.X(col+1))*.5f;
                if(NavalBismarckLayout.WingPassage(row))
                {
                    float opening=3.6f/q;
                    float segment=(grid.CellLength-opening)*.5f;
                    foreach(int edgeSide in new[]{-1,1})BismarckPanel(steel,
                        new Vector3(x,center,z+edgeSide*(opening+segment)*.5f),new Vector3(.20f/q,height,segment),true);
                    var gate=BismarckDoor(steel,new Vector3(x,bottom,z),height,opening,side*90f,-side);
                    torpedoWalls[side<0?0:1,row]=gate.Cells[0];
                    edges.Add(new Edge{Index=offset+col,Right=true,Door=gate});
                    continue;
                }
                var panel=BismarckPanel(steel,new Vector3(x,center,z),new Vector3(.20f/q,height,grid.CellLength),true);
                torpedoWalls[side<0?0:1,row]=panel;
                edges.Add(new Edge{Index=offset+col,Right=true,Panel=panel});
            }
            if(row%4!=3||row==grid.Rows-1)continue;
            float division=(z+grid.Z(offset+grid.Columns))*.5f;
            var pair=new[]{BismarckDoor(steel,-1,division,height),BismarckDoor(steel,1,division,height)};
            for(int col=0;col<grid.Columns;col++)
            {
                if(!grid.IsActive(offset+col)||!grid.IsActive(offset+grid.Columns+col))continue;
                float x=grid.X(col), half=grid.CellWidth*.5f;
                float left=x-half,right=x+half;
                Door door=pair[x<0?0:1];
                float openingLeft=door.Post.x-.32f,openingRight=door.Post.x+.32f;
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
                edges.Add(new Edge{Index=offset+col,Panel=panel,Door=door,Top=new Vector3(x,top,division)});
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
    {return BismarckDoor(steel,new Vector3(side*NavalBismarckLayout.HoldLane,hull.Floor,z),height,.64f,0f,side);}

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

    internal int BismarckTorpedoDamage(Vector3 point,NavalHullVoxel direct)
    {
        float side=Mathf.Sign(point.x);
        int row=hull.Flood.RowAt(point.z);
        var plate=torpedoWalls==null?null:torpedoWalls[side<0?0:1,row];
        bool screened=plate!=null&&!plate.Missing&&!plate.Detached&&direct.HydraulicShell&&
            point.x*side>NavalBismarckLayout.InnerSide&&point.y<hull.Definition.DesignWaterline;
        if(!screened)return hull.Damage(point,NavalTorpedoMath.BlastRadius,true,direct,
            NavalTorpedoMath.BlastPower,NavalTorpedoMath.BlastArmorPower,true);

        int removed=hull.Damage(point,NavalTorpedoMath.BlastRadius,true,direct,
            NavalTorpedoMath.BlastPower,NavalTorpedoMath.BlastArmorPower,true,
            delegate(NavalHullVoxel voxel)
            {
                Vector3 local=hull.Root.InverseTransformPoint(voxel.transform.position);
                int candidate=hull.Flood.RowAt(local.z);
                var inner=torpedoWalls[side<0?0:1,candidate];
                return inner!=null&&local.x*side<=NavalBismarckLayout.InnerSide+.015f;
            });
        removed+=hull.Damage(plate.LocalCenter,0f,true,plate,.65f,.70f);
        Debug.Log("[NavalPrototype] Bismarck torpedo protection: row="+row+" inner_breach="+plate.Missing+" removed="+removed);
        return removed;
    }
}
