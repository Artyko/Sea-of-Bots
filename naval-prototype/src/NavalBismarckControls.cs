using UnityEngine;

public partial class NavalStations
{
    private NavalRepairableMechanism[] bismarckRudders;
    private NavalRepairableMechanism[] bismarckDirectors;
    private NavalRepairableMechanism[] bismarckRadar;
    private readonly Transform[] bismarckOpticalHeads=new Transform[2],bismarckAerials=new Transform[2];
    private readonly float[] bismarckDirectorYaw=new float[2];
    private float bismarckScanAngle;
    private readonly Vector3[] bismarckRadarPosts=new Vector3[2];
    private readonly float[] bismarckRudderAngles=new float[2];
    internal Vector3 BismarckObserverPost {get{var post=NavalBismarckDirectorDeck.Post(hull.Definition);return new Vector3(post.X,post.Y,post.Z);}}
    internal bool BismarckObserverReady;
    internal bool BismarckObserverAvailable
    {
        get{return bismarckDirectors!=null&&bismarckDirectors[0].Functional&&!hull.DeckGapAt(BismarckObserverPost,.75f);}
    }
    internal bool BismarckOpticsManned {get{return BismarckObserverReady&&BismarckObserverAvailable;}}

    private void BuildBismarckControls(Material metal,Material accent,Material dark)
    {
        bismarckRudders=new NavalRepairableMechanism[2];
        bismarckDirectors=new NavalRepairableMechanism[2];
        bismarckRadar=new NavalRepairableMechanism[2];
        for(int i=0;i<2;i++)
        {
            float side=i==0?-1f:1f;
            Vector3 steering=new Vector3(side*.62f,hull.Floor,-112f/hull.WorldScale);
            int first=hull.Voxels.Count;
            ArmoredDecoration(boat,metal,steering+new Vector3(0,-.52f,-.45f),new Vector3(.16f,1.02f,.53f),true);
            ArmoredDecoration(boat,metal,steering+new Vector3(0,.12f,0),new Vector3(.37f,.24f,.37f),true);
            var mechanism=new NavalRepairableMechanism(hull,hull.Voxels.GetRange(first,hull.Voxels.Count-first),
                false,false,"Рулевой привод "+(i+1));
            mechanism.RepairPoint=steering+new Vector3(side*.35f,0,.40f);
            bismarckRudders[i]=mechanism;
            first=hull.Voxels.Count;
            float z=i==0?NavalBismarckDirectorDeck.Z+.06f:NavalBismarckLayout.BridgeZ+.27f;
            float y=i==0?NavalBismarckDirectorDeck.Floor(hull.Definition)+.32f:NavalRaisedBridge.Top(hull.Definition)+.30f;
            var head=new Vector3(i==0?0f:-.46f,y,z);
            float halfInstrument=i==0?.44f:.19f;
            ArmoredDecoration(boat,metal,head+Vector3.down*.16f,new Vector3(.18f,.32f,.18f),true);
            var opticalAnchor=hull.Voxels[hull.Voxels.Count-1];
            ArmoredDecoration(boat,accent,head+Vector3.down*.28f,new Vector3(.32f,.08f,.30f),true);
            Transform optical=Root("Optical director head",head);bismarckOpticalHeads[i]=optical;
            int rotatingStart=hull.Voxels.Count;
            ArmoredDecoration(optical,metal,Vector3.zero,new Vector3(halfInstrument*2,.115f,.135f),false);
            for(int sideSign=-1;sideSign<=1;sideSign+=2)
            {
                Vector3 lens=new Vector3(sideSign*(halfInstrument-.07f),.015f,.092f);
                ArmoredDecoration(optical,accent,lens,new Vector3(.18f,.16f,.12f),false);
                var glass=hull.AddVoxel(optical,dark,lens+Vector3.forward*.067f,new Vector3(.104f,.105f,.014f),false,false);
                glass.Metallic=true;glass.SetNonPhysicalDecoration(true);
            }
            AnchorRotatingEquipment(rotatingStart,opticalAnchor);
            if(i==0)
            {
                ArmoredDecoration(boat,accent,head+new Vector3(-.10f,-.13f,-.10f),new Vector3(.06f,.06f,.10f),false);
                ArmoredDecoration(boat,metal,head+new Vector3(.13f,-.16f,-.10f),new Vector3(.15f,.08f,.13f),false);
            }
            bismarckDirectors[i]=new NavalRepairableMechanism(hull,hull.Voxels.GetRange(first,hull.Voxels.Count-first),
                false,false,"Командно-дальномерный пост "+(i+1),false,false,false);
            first=hull.Voxels.Count;
            Vector3 dish=new Vector3(0,i==0?NavalBismarckDirectorDeck.RoofTop(hull.Definition)+.17f:NavalRaisedBridge.Top(hull.Definition)+1.40f,
                i==0?NavalBismarckDirectorDeck.Z:NavalBismarckLayout.BridgeZ);
            bismarckRadarPosts[i]=dish+Vector3.up*.22f;
            ArmoredDecoration(boat,metal,dish,new Vector3(.06f,.34f,.06f),true);
            var radarAnchor=hull.Voxels[hull.Voxels.Count-1];
            Transform aerial=Root("Radar aerial",dish+Vector3.up*.19f);bismarckAerials[i]=aerial;
            rotatingStart=hull.Voxels.Count;
            ArmoredDecoration(aerial,accent,Vector3.zero,new Vector3(.54f,.24f,.06f),false);
            AnchorRotatingEquipment(rotatingStart,radarAnchor);
            bismarckRadar[i]=new NavalRepairableMechanism(hull,hull.Voxels.GetRange(first,hull.Voxels.Count-first),
                false,false,"Радиолокационный пост "+(i+1),false,false,false);
        }
    }

    private void AnchorRotatingEquipment(int first,NavalHullVoxel anchor)
    {
        for(int i=first;i<hull.Voxels.Count;i++)
        {
            hull.Voxels[i].MovableEquipment=true;
            hull.Voxels[i].EquipmentAnchor=anchor;
        }
    }

    private void TickBismarckDirectors(Transform target,float dt)
    {
        if(bismarckDirectors==null)return;
        bool radarPowered=SteamPlant!=null&&SteamPlant.BismarckElectricSupply>.30f;
        if(radarPowered)bismarckScanAngle=Mathf.Repeat(bismarckScanAngle+dt*34f,360f);
        for(int i=0;i<2;i++)
        {
            if(radarPowered&&bismarckRadar[i].Functional)bismarckAerials[i].localRotation=Quaternion.Euler(0f,bismarckScanAngle+i*180f,0f);
            if(!bismarckDirectors[i].Functional||(i==0&&!BismarckObserverReady)||(i==1&&hull.CrewController!=null&&!hull.CrewController.HasHelmsman))continue;
            float bearing=0f;
            if(target!=null)
            {
                Vector3 local=boat.InverseTransformDirection(target.position-bismarckOpticalHeads[i].position);
                bearing=Mathf.Atan2(local.x,local.z)*Mathf.Rad2Deg;
            }
            bismarckDirectorYaw[i]=Mathf.MoveTowardsAngle(bismarckDirectorYaw[i],bearing,dt*30f);
            bismarckOpticalHeads[i].localRotation=Quaternion.Euler(0f,bismarckDirectorYaw[i],0f);
        }
    }

    public float AppliedRudder(float requested)
    {
        if(bismarckRudders==null)return requested;
        float total=0f;
        for(int i=0;i<bismarckRudders.Length;i++)
        {
            if(bismarckRudders[i].Functional)bismarckRudderAngles[i]=requested;
            total+=bismarckRudderAngles[i]*(bismarckRudders[i].Destroyed?.25f:1f);
        }
        float assisted=SteamPlant!=null&&(!bismarckRudders[0].Functional||!bismarckRudders[1].Functional)?
            SteamPlant.BismarckDifferentialRudder*requested:0f;
        return Mathf.Clamp(total*.5f+assisted,-1f,1f);
    }

    private float DirectorDispersion
    {
        get
        {
            if(bismarckDirectors==null)return 1f;
            if(SteamPlant!=null&&SteamPlant.BismarckElectricSupply<=.30f)return 1.8f;
            return bismarckDirectors[0].Functional||bismarckDirectors[1].Functional?1f:1.8f;
        }
    }

    private bool BismarckRadarContact(Transform target)
    {
        if(target==null||bismarckRadar==null||SteamPlant==null||SteamPlant.BismarckElectricSupply<=.30f)return false;
        Vector3 point=target.position+Vector3.up*6f;
        for(int i=0;i<bismarckRadar.Length;i++)
        {
            if(!bismarckRadar[i].Functional)continue;
            Vector3 source=boat.TransformPoint(bismarckRadarPosts[i]);
            Vector3 delta=point-source;
            float distance=delta.magnitude;
            if(distance>3600f||distance<1f)continue;
            RaycastHit hit;
            if(!Physics.Raycast(source,delta/distance,out hit,distance,PhysicsManager.GetEnvironmentLayerMask(),
                QueryTriggerInteraction.Ignore)||hit.collider.transform.IsChildOf(target))return true;
        }
        return false;
    }
}

public partial class NavalCrewController
{
    private const int BismarckObserverRole=450;

    private void AssignBismarckObserver(bool emergency)
    {
        if(!hull.Definition.Bismarck||emergency||!stations.BismarckObserverAvailable)return;
        int selected=-1;
        float best=float.PositiveInfinity;
        Vector3 post=stations.BismarckObserverPost;
        for(int i=0;i<workers.Length;i++)
        {
            if(assigned[i]>=0||!Free(i))continue;
            if(roles[i]==BismarckObserverRole){selected=i;break;}
            float distance=(workers[i].CarriedPosition-post).sqrMagnitude;
            if(distance<best){selected=i;best=distance;}
        }
        if(selected>=0)assigned[selected]=BismarckObserverRole;
    }

    private bool TickBismarckObserver(int i,float dt)
    {
        if(assigned[i]!=BismarckObserverRole)return false;
        if(!stations.BismarckObserverAvailable){assigned[i]=-1;return false;}
        var worker=workers[i];
        Vector3 post=stations.BismarckObserverPost;
        roles[i]=BismarckObserverRole;
        worker.SpareMaintenance=false;
        worker.AssignFreeCombatPost(post);
        worker.SetPost(post);
        worker.Tick(dt,false);
        if(!worker.Busy&&worker.AtStation(post))
        {
            worker.AnchorAtPost(post);
            crew[i].transform.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(hull.Root.forward,Vector3.up));
            stations.BismarckObserverReady=true;
        }
        return true;
    }
}
