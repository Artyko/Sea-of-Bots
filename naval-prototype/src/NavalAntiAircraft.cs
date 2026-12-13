using UnityEngine;

public partial class NavalStations
{
    internal NavalAntiAircraft AirDefense {get;private set;}
    internal void BuildAirDefense(Material metal,Material accent)
    {
        if(!hull.Definition.SteamPowered)return;
        AirDefense=boat.gameObject.AddComponent<NavalAntiAircraft>();
        AirDefense.Initialize(hull,this,metal,accent);
    }
}

[DefaultExecutionOrder(700)]
public sealed class NavalAntiAircraft : MonoBehaviour
{
    private sealed class Mount
    {
        public int Calibre,NextTube,Shots;
        public Vector3 Post;
        public Transform Pivot,Barrel;
        public NavalRepairableMechanism Mechanism;
        public float BaseYaw,Yaw,Pitch,NextShot,ReviewAt,AimRange;
        public float FiringSince=-1f,LastTrigger;
        public int CrewId;public bool Manned;
        public Vector3 Aim;
        public bool HasAim,Detached;
        public System.Collections.Generic.List<NavalHullVoxel> Cells,Anchors,DeckSupports;
    }
    private Mount[] mounts;
    private NavalHull hull;
    private NavalStations controls;
    private int playerMount=-1,nearbyMount=-1;
    private float warmup=.5f,bulletInterval=.06f;
    internal static float RangeFor(int calibre)
    {return calibre==105?1450f:calibre==37?680f:calibre==20?460f:540f;}
    public string Diagnostics
    {
        get
        {
            var result=new System.Text.StringBuilder();
            for(int i=0;i<mounts.Length;i++)
            {
                var m=mounts[i];
                result.Append(" mount=").Append(i+1).Append(" functional=").Append(m.Mechanism.Functional)
                    .Append(" assigned=").Append(m.CrewId).Append(" manned=").Append(m.Manned).Append(" shots=").Append(m.Shots);
            }
            return result.ToString();
        }
    }
    public void ResetCrewStatus(){foreach(var m in mounts){m.CrewId=0;m.Manned=false;}}
    public int Count {get{return mounts.Length;}}
    public bool PlayerOperating {get{return playerMount>=0;}}
    public Vector3 Post(int index){return mounts[index].Post;}
    public bool Available(int index){return index!=playerMount&&!mounts[index].Detached&&mounts[index].Mechanism.Functional;}
    public void Initialize(NavalHull owner,NavalStations stations,Material metal,Material accent)
    {
        hull=owner;controls=stations;
        foreach(var spider in Resources.FindObjectsOfTypeAll<MortarWalker>())
        {
            if(!spider.UseMindSpaceGrenade)continue;
            warmup=Mathf.Max(0f,spider.MachineGunWarmupTime);
            bulletInterval=Mathf.Max(.015f,spider.WaitBetweenMachineGunBullets);
            Debug.Log("[NavalPrototype] Mindspace AA profile: warmup="+warmup+" interval="+bulletInterval);
            break;
        }
        mounts=new Mount[hull.Definition.Bismarck?16:hull.Definition.CapitalShip?4:hull.Definition.Destroyer?2:3];
        float scale=hull.WorldScale;
        for(int i=0;i<mounts.Length;i++)
        {
            float side=i%2==0?-1f:1f;
            // Separate inboard mounts from the outboard casemate line and the
            // centre stair opening. Novik keeps both side stair lanes clear.
            float z=hull.Definition.Destroyer?(i==0?26f:-26f)/scale:
                hull.Definition.CapitalShip?(i<2?-2.22f:.63f):(i<2?-2.02f:1.65f);
            float x=side*(hull.Definition.Destroyer?2.05f/scale:1.33f);
            Vector3 basePoint=new Vector3(x,hull.Definition.WeatherDeck,z);
            float approach=hull.Definition.Destroyer?(z>0?-1f:1f):1f;
            var mount=new Mount{Post=basePoint+new Vector3(0f,0f,approach*1.18f)/scale,BaseYaw=side*90f,Yaw=side*90f,Pitch=20f};
            if(hull.Definition.Bismarck)
            {
                mount.Calibre=i<8?105:i<12?37:20;
                basePoint=NavalBismarckLayout.AA(i,hull.Definition);
                mount.Post=NavalBismarckLayout.AAPost(i,hull.Definition);
            }
            else if(hull.Definition.CapitalShip)
            {
                basePoint=new Vector3(side*1.32f,i<2?NavalRaisedBridge.Top(hull.Definition):NavalCapitalAADeck.Top(hull.Definition),
                    i<2?NavalRaisedBridge.Center(hull.Definition):NavalCapitalAADeck.Z);
                mount.Post=basePoint+Vector3.forward*(1.0f/scale);
            }
            int start=hull.Voxels.Count;
            if(hull.Definition.Bismarck)BuildBismarckMount(mount,basePoint,metal,accent);
            else
            {
                const float lift=.32f;
                hull.AddDecorationBox(transform,metal,basePoint+Vector3.up*.12f/scale,new Vector3(.66f,.40f,.64f)/scale,true);
                hull.AddDecorationBox(transform,metal,basePoint+Vector3.up*(.55f+lift*.5f)/scale,new Vector3(.21f,.94f+lift,.22f)/scale,true);
                for(int leg=-1;leg<=1;leg+=2)
                    hull.AddDecorationBox(transform,metal,basePoint+new Vector3(leg*.27f,.13f,-.10f)/scale,new Vector3(.33f,.23f,.26f)/scale,false);
                mount.Pivot=new GameObject(mount.Calibre>0?mount.Calibre+" mm AA":"AA machine gun").transform;
                mount.Pivot.SetParent(transform,false);mount.Pivot.localPosition=basePoint+Vector3.up*(1.12f+lift)/scale;
                mount.Barrel=new GameObject("AA barrel pivot").transform;mount.Barrel.SetParent(mount.Pivot,false);
                hull.AddDecorationBox(mount.Barrel,metal,new Vector3(0,0,-.05f)/scale,new Vector3(.26f,.24f,.61f)/scale,false);
                hull.AddDecorationBox(mount.Barrel,metal,new Vector3(0,.015f,.63f)/scale,new Vector3(.105f,.105f,.88f)/scale,false);
                hull.AddDecorationBox(mount.Barrel,metal,new Vector3(0,.015f,1.09f)/scale,new Vector3(.15f,.15f,.13f)/scale,false);
                hull.AddDecorationBox(mount.Barrel,accent,new Vector3(.24f,-.055f,-.04f)/scale,new Vector3(.29f,.24f,.38f)/scale,false);
                hull.AddDecorationBox(mount.Barrel,accent,new Vector3(0,-.035f,-.42f)/scale,new Vector3(.15f,.15f,.27f)/scale,false);
            }
            var cells=hull.Voxels.GetRange(start,hull.Voxels.Count-start);
            foreach(var cell in cells){cell.Metallic=true;if(cell.transform.parent!=transform)cell.MovableEquipment=true;}
            mount.Cells=cells;mount.Anchors=new System.Collections.Generic.List<NavalHullVoxel>();
            foreach(var cell in cells)if(!cell.MovableEquipment&&Vector3.Distance(cell.transform.position,transform.TransformPoint(basePoint))<.5f)mount.Anchors.Add(cell);
            mount.DeckSupports=new System.Collections.Generic.List<NavalHullVoxel>();
            Vector3 foot=hull.Root.InverseTransformPoint(transform.TransformPoint(basePoint));
            for(int support=0;support<start;support++){
                var cell=hull.Voxels[support];if(cell.MovableEquipment||cell.RepairableEquipment||cell.NonPhysicalDecoration)continue;
                Vector3 size=cell.transform.localScale,p=cell.LocalCenter;
                if(Mathf.Abs(p.x-foot.x)*scale<=Mathf.Abs(size.x)*scale*.5f+.08f&&Mathf.Abs(p.z-foot.z)*scale<=Mathf.Abs(size.z)*scale*.5f+.08f&&
                   Mathf.Abs((p.y+Mathf.Abs(size.y)*.5f-foot.y)*scale)<.35f)mount.DeckSupports.Add(cell);
            }
            mount.Mechanism=new NavalRepairableMechanism(hull,cells,false,false,"\u0417\u0435\u043d\u0438\u0442\u043d\u044b\u0439 \u043f\u0443\u043b\u0435\u043c\u0451\u0442");
            mounts[i]=mount;Pose(mount);
            Debug.Log("[NavalPrototype] AA installed: ship="+hull.Root.name+" mount="+(i+1)+" post="+mount.Post+" cells="+cells.Count+" anchors="+mount.Anchors.Count+" deck_supports="+mount.DeckSupports.Count);
        }
    }
    private void BuildBismarckMount(Mount mount,Vector3 station,Material armor,Material trim)
    {
        float q=hull.WorldScale;
        bool heavy=mount.Calibre==105;
        bool medium=mount.Calibre==37;
        float lift=heavy?1.52f:medium?1.19f:1.20f;
        Vector3 footprint=heavy?new Vector3(2.6f,.24f,2.4f):new Vector3(1.12f,.18f,1.08f);
        hull.AddVoxel(transform,armor,station+Vector3.up*(footprint.y*.5f/q),footprint/q,false,true);
        Vector3 baseSize=heavy?new Vector3(1.05f,1.19f,1.05f):new Vector3(.35f,.86f,.36f);
        hull.AddVoxel(transform,armor,station+Vector3.up*((footprint.y+baseSize.y*.5f)/q),baseSize/q,false,true);
        mount.Pivot=new GameObject(mount.Calibre+" mm AA").transform;
        mount.Pivot.SetParent(transform,false);
        mount.Pivot.localPosition=station+Vector3.up*(lift/q);
        mount.Barrel=new GameObject("AA cradle").transform;
        mount.Barrel.SetParent(mount.Pivot,false);
        AADetail(mount.Pivot,armor,new Vector3(0,-.24f,-.35f),heavy?new Vector3(2.55f,.52f,1.75f):new Vector3(1.05f,.24f,.83f));
        AADetail(mount.Pivot,trim,new Vector3(0,.14f,-.80f),heavy?new Vector3(2.35f,1.22f,.24f):new Vector3(.80f,.58f,.12f));
        for(int side=-1;side<=1;side+=2)
        {
            AADetail(mount.Pivot,armor,new Vector3(side*(heavy?1.06f:.38f),.18f,-.16f),
                heavy?new Vector3(.22f,1.27f,1.56f):new Vector3(.12f,.38f,.62f));
            AADetail(mount.Pivot,trim,new Vector3(side*(heavy?1.16f:.49f),-.29f,-.41f),
                heavy?new Vector3(.38f,.16f,.66f):new Vector3(.28f,.14f,.38f));
        }
        int tubes=heavy||medium?2:1;
        float centreSpacing=heavy?.51f:medium?.26f:0f;
        float length=heavy?3.5f:medium?1.98f:1.38f;
        float diameter=heavy?.22f:medium?.12f:.09f;
        for(int tube=0;tube<tubes;tube++)
        {
            float x=tubes==1?0f:(tube==0?-centreSpacing:centreSpacing);
            AADetail(mount.Barrel,trim,new Vector3(x,0f,-.34f),new Vector3(diameter*2.35f,diameter*1.95f,.56f));
            AADetail(mount.Barrel,armor,new Vector3(x,0f,length*.18f),new Vector3(diameter*1.55f,diameter*1.55f,length*.44f));
            AADetail(mount.Barrel,armor,new Vector3(x,0f,length*.69f),new Vector3(diameter,diameter,length*.62f));
            AADetail(mount.Barrel,trim,new Vector3(x,0f,length*.96f),new Vector3(diameter*1.35f,diameter*1.35f,.115f));
        }
    }

    private void AADetail(Transform parent,Material surface,Vector3 metres,Vector3 size)
    {hull.AddVoxel(parent,surface,metres/hull.WorldScale,size/hull.WorldScale,false,false);}

    private static void Pose(Mount mount)
    {
        mount.Pivot.localRotation=Quaternion.Euler(0,mount.Yaw,0);
        mount.Barrel.localRotation=Quaternion.Euler(-mount.Pitch,0,0);
    }
    public void SetOperator(int index,Character sailor,bool manned)
    {mounts[index].CrewId=sailor.GetInstanceID();mounts[index].Manned=manned;}
    public void TickOperator(int index,NavalAirRaid raid,float dt)
    {
        if(!Available(index)||!raid.HasAircraft)return;
        using(NavalPerformance.Measure(NavalPerfArea.AirDefense))
        {
            var m=mounts[index];
            if(Time.time>=m.ReviewAt)
            {
                m.ReviewAt=Time.time+.10f;
                m.HasAim=raid.AimAtAircraft(transform,m.Pivot.position,m.BaseYaw,out m.Aim,out m.AimRange,RangeFor(m.Calibre),
                    m.Calibre==105?1f:m.Calibre>0?.05f:1f);
            }
            if(!m.HasAim)return;
            Vector3 local=transform.InverseTransformDirection(m.Aim-m.Pivot.position);
            float yaw=Mathf.Atan2(local.x,local.z)*Mathf.Rad2Deg;
            float pitch=Mathf.Atan2(local.y,new Vector2(local.x,local.z).magnitude)*Mathf.Rad2Deg;
            if(Mathf.Abs(Mathf.DeltaAngle(m.BaseYaw,yaw))>115f||pitch< -8f||pitch>85f)return;
            m.Yaw=Mathf.MoveTowardsAngle(m.Yaw,yaw,150f*dt);
            m.Pitch=Mathf.MoveTowards(m.Pitch,pitch,110f*dt);Pose(m);
            if(Mathf.Abs(Mathf.DeltaAngle(m.Yaw,yaw))<3f&&Mathf.Abs(m.Pitch-pitch)<3f)Fire(m,raid,m.AimRange);
        }
    }
    private void Fire(Mount m,NavalAirRaid raid,float range)
    {
        if(raid==null)return;
        if(m.FiringSince<0f||Time.time-m.LastTrigger>.15f)m.FiringSince=Time.time;
        m.LastTrigger=Time.time;
        if(Time.time<m.NextShot)return;
        m.NextShot=Time.time+(m.Calibre==105?.92f:m.Calibre==37?bulletInterval*1.45f:bulletInterval);
        m.Shots++;
        float portion=Mathf.InverseLerp(100f,RangeFor(m.Calibre),range);
        float spread=m.Calibre==105?Mathf.Lerp(.6f,1.55f,portion):m.Calibre>0?Mathf.Lerp(1.25f,3.8f,portion):Mathf.Lerp(1.8f,4.8f,portion);
        Vector2 jitter=new Vector2(Random.Range(-1f,1f),Random.Range(-1f,1f))*spread;
        Vector3 direction=Quaternion.Euler(jitter.x,jitter.y,0f)*m.Barrel.forward;
        float muzzleLength=m.Calibre==105?3.55f:m.Calibre==37?2.02f:m.Calibre==20?1.42f:1.19f;
        float muzzleSide=(m.NextTube++%2==0?-1f:1f)*(m.Calibre==105?.51f:m.Calibre==37?.26f:0f);
        Vector3 muzzle=m.Barrel.position+m.Barrel.forward*muzzleLength+m.Barrel.right*muzzleSide;
        NavalAudio.Play(NavalSound.Flak, muzzle);
        if(m.Calibre==105)raid.FireHeavyAA(muzzle,direction,Mathf.Clamp(range,35f,RangeFor(m.Calibre)));
        else raid.FireAA(muzzle,direction,RangeFor(m.Calibre));
    }
    public bool TickPlayer(FirstPersonMover player,NavalAirRaid raid,bool allowed)
    {
        controlledPlayer=player;nearbyMount=-1;
        if(playerMount>=0)
        {
            var m=mounts[playerMount];
            if(!allowed||!m.Mechanism.Functional||Input.GetKeyDown(KeyCode.E))
            {playerMount=-1;return true;}
            float yaw=Mathf.DeltaAngle(m.BaseYaw,m.Yaw)+Input.GetAxis("Mouse X")*3.5f;
            m.Yaw=m.BaseYaw+Mathf.Clamp(yaw,-115f,115f);
            m.Pitch=Mathf.Clamp(m.Pitch+Input.GetAxis("Mouse Y")*3.5f,-8f,85f);
            Pose(m);if(Input.GetMouseButton(0))Fire(m,raid,300f);return true;
        }
        if(!allowed||controls.Operating)return false;
        int nearest=-1;float best=2.1f*2.1f;
        for(int i=0;i<Count;i++)
        {
            float distance=(player.transform.position-transform.TransformPoint(mounts[i].Post)).sqrMagnitude;
            if(distance<best&&Available(i)){nearest=i;best=distance;}
        }
        nearbyMount=nearest;
        if(nearest<0||!Input.GetKeyDown(KeyCode.E))return false;
        playerMount=nearest;return true;
    }
    private int supportRevision=-1;
    private void ReviewSupport(){
        if(hull==null||mounts==null||supportRevision==hull.Revision)return;supportRevision=hull.Revision;
        var structure=GetComponent<NavalStructure>();if(structure==null)return;
        foreach(var mount in mounts){
            if(mount.Detached){bool restored=true;foreach(var cell in mount.Cells)if(cell!=null&&(cell.Missing||cell.Detached)){restored=false;break;}if(restored)mount.Detached=false;else continue;}

            bool attached=false;foreach(var cell in mount.Anchors)if(cell!=null&&!cell.Missing&&!cell.Detached){attached=true;break;}
            bool deckAttached=false;foreach(var cell in mount.DeckSupports)if(cell!=null&&!cell.Missing&&!cell.Detached){deckAttached=true;break;}
            if(attached&&deckAttached)continue;
            mount.Detached=true;mount.Manned=false;mount.HasAim=false;
            var world=NavalTestWorld.Active;Vector3 velocity=world!=null?world.ConvoyShipVelocity(hull):Vector3.zero;
            structure.DropEquipment(mount.Cells,velocity);
            Debug.Log("[NavalPrototype] AA detached: ship="+hull.Root.name+" post="+mount.Post+" reason=lost pedestal or supporting deck");
        }
    }
    private FirstPersonMover controlledPlayer;
    private readonly System.Collections.Generic.Dictionary<Renderer,bool> hiddenPlayer=new System.Collections.Generic.Dictionary<Renderer,bool>();
    private void HideOperator(){
        if(controlledPlayer==null)return;
        if(hiddenPlayer.Count==0)foreach(var renderer in controlledPlayer.GetComponentsInChildren<Renderer>(true))hiddenPlayer[renderer]=renderer.forceRenderingOff;
        foreach(var item in hiddenPlayer)if(item.Key!=null)item.Key.forceRenderingOff=true;
    }
    private void RestoreOperator(){foreach(var item in hiddenPlayer)if(item.Key!=null)item.Key.forceRenderingOff=item.Value;hiddenPlayer.Clear();}
    private Camera sightCamera;
    private Transform sightCameraParent;
    private Vector3 savedCameraPosition;
    private Quaternion savedCameraRotation;
    private float savedNearClip;

    private void LateUpdate()
    {
        ReviewSupport();
        if(PlayerOperating&&mounts[playerMount].Detached)playerMount=-1;
        var world=NavalTestWorld.Active;
        if(!PlayerOperating||world!=null&&world.PhotoModeActive){RestoreSightCamera();return;}
        HideOperator();
        Camera camera=world!=null?world.ViewCamera:null;
        if(camera==null)return;
        if(sightCamera!=camera)
        {
            RestoreSightCamera();sightCamera=camera;
            sightCameraParent=camera.transform.parent;
            savedCameraPosition=camera.transform.localPosition;
            savedCameraRotation=camera.transform.localRotation;
            savedNearClip=camera.nearClipPlane;
        }
        var mount=mounts[playerMount];
        Vector3 position=mount.Barrel.position-mount.Barrel.forward*.75f+mount.Barrel.up*.20f;
        Vector3 aim=mount.Barrel.position+mount.Barrel.forward*540f;
        camera.transform.SetPositionAndRotation(position,Quaternion.LookRotation(aim-position,mount.Pivot.up));
        camera.nearClipPlane=.05f;
    }
    private void RestoreSightCamera()
    {
        RestoreOperator();
        if(sightCamera==null)return;
        if(sightCamera.transform.parent==sightCameraParent)
        {
            sightCamera.transform.localPosition=savedCameraPosition;
            sightCamera.transform.localRotation=savedCameraRotation;
        }
        sightCamera.nearClipPlane=savedNearClip;
        sightCamera=null;
        sightCameraParent=null;
    }
    private void OnDisable(){RestoreSightCamera();}
    private void OnDestroy(){RestoreSightCamera();}
    private void OnGUI()
    {
        var world=NavalTestWorld.Active;
        if(world==null||world.AirRaid==null||Event.current.type!=EventType.Repaint||hull.Sunk)return;
        if(PlayerOperating)
        {
            float x=Screen.width*.5f,y=Screen.height*.5f;
            GUI.Label(new Rect(x-8f,y-12f,24f,24f),"+");
        }
        if(PlayerOperating)GUI.Box(new Rect(Screen.width*.5f-185,Screen.height-90,370,40),
            "\u0417\u0435\u043d\u0438\u0442\u043d\u044b\u0439 \u043f\u0443\u043b\u0435\u043c\u0451\u0442 \u00b7 \u043c\u044b\u0448\u044c \u2014 \u043d\u0430\u0432\u043e\u0434\u043a\u0430 \u00b7 \u041b\u041a\u041c \u2014 \u043e\u0433\u043e\u043d\u044c \u00b7 E \u2014 \u0432\u044b\u0439\u0442\u0438");
        else if(nearbyMount>=0)GUI.Box(new Rect(Screen.width*.5f-140,Screen.height-90,280,34),
            "E — \u0437\u0430\u043d\u044f\u0442\u044c \u0437\u0435\u043d\u0438\u0442\u043d\u044b\u0439 \u043f\u0443\u043b\u0435\u043c\u0451\u0442");
    }
}

public partial class NavalCrewController
{
    private readonly int[] bismarckAirGroups=new int[8];
    private void AssignAirDefense(bool emergency)
    {
        var world=NavalTestWorld.Active;
        var battery=stations.AirDefense;
        if(battery==null)return;
        battery.ResetCrewStatus();
        if(world==null||!world.DefendsAgainstRaid(hull)||world.AirRaid==null||!world.AirRaid.HasAircraft)return;
        bool grouped=hull.Definition.Bismarck;
        int occupied=0,limit=NavalStandbyWaterPolicy.AALimit(emergency,grouped?8:battery.Count);
        if(grouped)
        {
            int free=0;
            for(int i=0;i<crew.Length;i++)if(assigned[i]<0&&Free(i))free++;
            limit=Mathf.Min(emergency?4:8,Mathf.Max(0,free-(hull.HasRepairDemand?(emergency?4:2):0)));
            int count=0;
            for(int group=0;group<8&&count<limit;group++)
            {
                int mount=NavalBismarckLayout.AAGroupMount(group);
                if(!battery.Available(mount))mount^=2;
                if(battery.Available(mount))bismarckAirGroups[count++]=mount;
            }
            for(int group=0;group<count;group++)for(int i=0;i<crew.Length;i++)
                if(assigned[i]<0&&roles[i]==400+bismarckAirGroups[group]&&Free(i))
                {assigned[i]=roles[i];bismarckAirGroups[group]=-1;break;}
            for(int group=0;group<count;group++)
            {
                int mount=bismarckAirGroups[group];if(mount<0)continue;
                int index=NearestAirDefenseHand(battery.Post(mount),mount,true);
                if(index>=0)assigned[index]=400+mount;
            }
            return;
        }
        for(int mount=0;mount<battery.Count&&occupied<limit;mount++)
        {
            if(!battery.Available(mount))continue;
            int selected=NearestAirDefenseHand(battery.Post(mount),mount,false);
            if(selected>=0){assigned[selected]=400+mount;occupied++;}
        }
    }

    private int NearestAirDefenseHand(Vector3 localPost,int mount,bool preferDeck)
    {
        int selected=-1;float best=float.PositiveInfinity;
        Vector3 post=hull.Root.TransformPoint(localPost);
        for(int i=0;i<crew.Length;i++)
        {
            if(assigned[i]>=0||!Free(i))continue;
            if(roles[i]==400+mount)return i;
            float distance=(crew[i].transform.position-post).sqrMagnitude;
            if(preferDeck&&workers[i].CarriedPosition.y<hull.Definition.WeatherDeck-.10f)distance+=900f;
            if(distance<best){best=distance;selected=i;}
        }
        return selected;
    }
    private bool TickAirDefenseHand(int index,float dt)
    {
        int role=assigned[index];
        if(role<400||stations.AirDefense==null||role>=400+stations.AirDefense.Count)return false;
        var battery=stations.AirDefense;
        Vector3 post=battery.Post(role-400);
        var worker=workers[index];
        roles[index]=role;worker.SpareMaintenance=false;worker.StationDutyProtected=true;
        worker.AssignFreeCombatPost(post);worker.SetPost(post);worker.Tick(dt,false);
        bool manned=!worker.Busy&&worker.AtStation(post);
        battery.SetOperator(role-400,crew[index],manned);
        if(manned)
        {
            worker.AnchorAtPost(post);
            battery.TickOperator(role-400,NavalTestWorld.Active.AirRaid,dt);
            if(hull.Definition.Bismarck)
            {
                int paired=(role-400)^2;
                if(battery.Available(paired))
                {
                    battery.SetOperator(paired,crew[index],true);
                    battery.TickOperator(paired,NavalTestWorld.Active.AirRaid,dt);
                }
            }
        }
        return true;
    }
}
