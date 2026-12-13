using System.Collections.Generic;
using System.Reflection;
using ModLibrary;
using UnityEngine;

public class NavalEnemyShip : MonoBehaviour
{
    public Transform Boat { get; private set; }
    public NavalHull Hull { get; private set; }
    public NavalStations Controls {get{return stations;}}
    public float SailPower {get{return rig!=null?rig.PowerFactor:0f;}}
    public int LivingCrew {get{int n=0;if(crew!=null)foreach(Character sailor in crew)if(sailor!=null&&sailor.IsAlive())n++;return n;}}
    public float SpeedThroughWater {get;private set;}
    public Vector3 ShipVelocity { get { return Boat!=null?motionVelocity:Vector3.zero; } }
    private readonly NavalCrewController crewRoles=new NavalCrewController();
    private NavalRamDamage ram;
    private Transform target;
    private FirstPersonMover player;
    private NavalWater ocean;
    private NavalStations stations;
    private NavalShipVisuals rig;
    private NavalStructure structure;
    private Character[] crew;
    private bool[] recruited;
    private NavalRepairSailor[] repairers;
    private readonly List<Material> materials=new List<Material>();
    private float heading,speed,verticalSpeed,footOffset,retryCrew,rudder;
    private Vector3 motionVelocity;
    private readonly NavalHelmNavigator helmNavigator=new NavalHelmNavigator();
    private readonly NavalHelmDecision helmDecision=new NavalHelmDecision();
    private readonly NavalRetreatState retreat=new NavalRetreatState();
    public bool Reversing {get{return helmNavigator.Reversing;}}
    public bool Retreating {get{return retreat.Active||stations!=null&&stations.CrewRepairRetreat;}}
    private bool helmUseful=true;
    public bool Allied {get;private set;}
    public bool InConvoy {get;private set;}
    private static readonly FieldInfo Velocity=typeof(FirstPersonMover).GetField("_velocity",BindingFlags.Instance|BindingFlags.NonPublic);
    public void Initialize(FirstPersonMover observer,Transform opponent,NavalWater sea,float feet,NavalShipDefinition profile=null,bool allied=false,Vector3? position=null,Vector3? direction=null,bool inConvoy=false)
    {
        Allied=allied;InConvoy=inConvoy;
        profile=profile??NavalSessionSettings.EnemyShip;
        player=observer;target=opponent;ocean=sea;footOffset=feet;
        Boat=new GameObject(profile.SteamPowered?(allied?"Ally":"Enemy")+profile.Name.Replace(" ",""):"EnemyWoodenShip").transform;Boat.SetParent(transform,false);
        Boat.localScale=Vector3.one*profile.Scale;
        Vector3 facing=target.forward;facing.y=0f;facing.Normalize();
        Boat.position=position??(target.position+facing*NavalSessionSettings.EnemySpawnDistance);
        Boat.rotation=Quaternion.LookRotation(direction??-facing);heading=Boat.eulerAngles.y;
        Material wood=Mat(new Color(0.30f,0.19f,0.115f)),trim=Mat(new Color(0.66f,0.51f,0.32f));
        Material deck=Mat(new Color(0.47f,0.375f,0.255f)),plank=Mat(new Color(0.515f,0.415f,0.285f));
        Material iron=Mat(new Color(0.025f,0.025f,0.03f));
        Material armorIron=Mat(new Color(.36f,.42f,.43f)),darkIron=Mat(new Color(.10f,.13f,.14f));
        Material armorAccent=Mat(new Color(.52f,.39f,.16f)),redOxide=Mat(new Color(.29f,.075f,.055f));
        Hull=new NavalHull(profile);
        crew=new Character[Hull.Definition.CrewCount];repairers=new NavalRepairSailor[crew.Length];recruited=new bool[crew.Length];
        Hull.Build(Boat,Hull.Definition.SteamPowered?armorIron:wood,ocean.InteriorMaterial,deck,wood);
        rig=Boat.gameObject.AddComponent<NavalShipVisuals>();
        rig.Initialize(Hull,wood,trim,Hull.Definition.SteamPowered?armorIron:iron,Mat(new Color(.48f,.15f,.12f)),
            Hull.Definition.SteamPowered?darkIron:Mat(new Color(.12f,.085f,.05f)),deck,plank,
            Hull.Definition.SteamPowered?redOxide:null,Hull.Definition.SteamPowered?armorAccent:null);
        stations=gameObject.AddComponent<NavalStations>();stations.EnemyControlled=true;stations.AlliedAI=allied;
        stations.Initialize(Boat,Hull,player,ocean,wood,Hull.Definition.SteamPowered?armorAccent:trim,Hull.Definition.SteamPowered?armorIron:iron);
        Boat.gameObject.AddComponent<NavalSeaLadder>().Initialize(Hull,Hull.Definition.SteamPowered?armorAccent:trim);
        if(Hull.Definition.Compartments)Boat.gameObject.AddComponent<NavalBilgeSystem>().Initialize(Hull,player,wood,trim,iron);
        Boat.gameObject.AddComponent<NavalCargo>().Initialize(Hull,player,stations,true,wood,trim,iron);
        Boat.gameObject.AddComponent<NavalFurnishings>().Initialize(Hull,wood,trim,iron);
        Boat.gameObject.AddComponent<NavalFireSystem>().Initialize(Hull);
        stations.BuildAirDefense(armorIron,armorAccent);
        structure=Boat.gameObject.AddComponent<NavalStructure>();structure.Initialize(Hull);
        ram=Boat.gameObject.AddComponent<NavalRamDamage>();ram.Initialize(Hull);
        Boat.gameObject.AddComponent<NavalVoxelBatch>().Initialize(Hull);
        Hull.PhysicsBody.FinishConstruction();
        crewRoles.Initialize(Hull,stations,crew,repairers);
        Boat.gameObject.AddComponent<NavalFloodAppearance>().Initialize(ocean,Hull);
        if(!inConvoy&&position==null)ocean.AdditionalHull=Boat;
        RecruitCrew();
    }
    private Material Mat(Color color)
    {
        Shader shader=Shader.Find("Unlit/Color");if(shader==null)shader=Shader.Find("Standard");
        Material material=new Material(shader);material.color=color;materials.Add(material);return material;
    }
    private void RecruitCrew()
    {
        EnemyFactory factory=Singleton<EnemyFactory>.Instance;if(factory==null)return;
        for(int i=0;i<Hull.Definition.CrewCount;i++)if(!recruited[i])
        {
            Vector3 initialPost;
            if(Hull.Definition.SteamPowered)
                initialPost=i>=Hull.Definition.CrewCount-Hull.Definition.HeavyCrewCount?stations.MainBatteryCrewPost(i-(Hull.Definition.CrewCount-Hull.Definition.HeavyCrewCount)):
                    i==0?stations.Post(0):NavalShipDefinition.StandbyPost(Hull.Definition,i);
            else initialPost=i<=Hull.Definition.GunCount?stations.Post(i):NavalShipDefinition.StandbyPost(Hull.Definition,i);
            Vector3 position=Boat.TransformPoint(initialPost)+Vector3.up*footOffset;
            Transform spawned=factory.SpawnEnemy(i==0?EnemyType.Spear2:EnemyType.Hammer1,position,position+Boat.forward,null);
            if(spawned==null)continue;
            Character sailor=spawned.GetComponent<Character>();
            if(sailor==null){Destroy(spawned.gameObject);continue;}
            spawned.SetParent(transform,true);spawned.localScale=Vector3.one;
            sailor.IsPlayerTeam=Allied;sailor.SetIgnoreForVictoryCount(true);sailor.DisableAI();
            crew[i]=sailor;recruited[i]=true;
            repairers[i]=spawned.gameObject.AddComponent<NavalRepairSailor>();
            repairers[i].Initialize(sailor,Hull,structure,initialPost,footOffset);
            spawned.gameObject.AddComponent<NavalSailorRescue>().Initialize(sailor,repairers[i],Hull);
        }
    }
    private bool Alive(int i){return crew[i]!=null&&crew[i].IsAlive();}
    private float wreckDescent=-1f;

    private void TickConvoyWreck(float dt,NavalTestWorld world)
    {
        if(Hull.SimulationRetired)return;
        if(wreckDescent<0f)
        {
            wreckDescent=Mathf.Max(0f,NavalFloodAppearance.Clearance(Boat,ocean)+3f);
            Hull.HasActiveLeaks=false;
            Hull.HasRepairDemand=false;
        }
        if(wreckDescent>0f)
        {
            Vector3 descent=Vector3.down*Mathf.Min(wreckDescent,1.5f*dt);
            bool rider=!world.Spectating&&player!=null&&!world.IsBoarding&&world.PlayerSupportedBy(Boat);
            Hull.PhysicsBody.SetPose(Boat.position+descent,Boat.rotation);
            if(rider)
            {
                var body=player.GetComponentInChildren<CharacterController>();
                bool enabled=body!=null&&body.enabled;
                if(enabled)body.enabled=false;
                player.transform.position+=descent;
                if(enabled)body.enabled=true;
            }
            motionVelocity=descent/Mathf.Max(dt,.001f);
            wreckDescent-=descent.magnitude;
            NavalPerformance.SyncTransforms();
        }
        if(Hull.Definition.CapitalShip&&LivingCrew>0)crewRoles.Tick(dt,null,Vector3.zero,false,footOffset);
        if(wreckDescent>.001f)return;
        motionVelocity=Vector3.zero;
        Hull.SimulationRetired=true;
        Debug.Log("[NavalPrototype] Wreck simulation retired: ship="+Boat.name);
    }

    public bool ReceiveSurvivor(NavalHull origin,Character sailor,NavalRepairSailor worker)
    {
        return crewRoles.ReceiveSurvivor(origin,sailor,worker,transform,out crew,out repairers);
    }
    private bool CanHelm(){return helmUseful&&crewRoles.HasHelmsman;}
    private void LateUpdate()
    {
        using(NavalPerformance.Measure(NavalPerfArea.EnemyLateTick)) TickLate();
    }
    private void TickLate()
    {
        NavalTestWorld world=NavalTestWorld.Active;
        if(world==null||!world.SimulationActive)return;
        if(world.FleetBattle&&Hull.Sunk)
        {
            TickConvoyWreck(Mathf.Min(Time.deltaTime,.05f),world);
            return;
        }
        using(NavalPerformance.Measure(NavalPerfArea.FleetTarget))
        if(world.FleetBattle)target=world.ConvoyTarget(Boat,Allied);
        if(target==null&&!world.FleetBattle)return;
        Vector3 targetVelocity=world.FleetBattle?world.FleetVelocity(target):world.ShipVelocity;
        float dt=Mathf.Min(Time.deltaTime,0.05f);
        float motionDt=NavalMotionClock.Elapsed(Time.deltaTime);
        bool rider=!world.Spectating&&player!=null&&!world.IsBoarding&&world.PlayerSupportedBy(Boat);
        Vector3 riderFoot=!world.Spectating&&player!=null?world.PlayerFootPoint:Vector3.zero;
        Vector3 riderOffset=!world.Spectating&&player!=null?player.transform.position-riderFoot:Vector3.zero;
        Vector3 riderLocal=Boat.InverseTransformPoint(riderFoot);
        using(NavalPerformance.Measure(NavalPerfArea.CrewRecruit))
        if(Time.time>=retryCrew){retryCrew=Time.time+2f;RecruitCrew();}
        structure.Refresh(Boat.forward*speed+Vector3.up*verticalSpeed);
        Hull.Step(Boat,ocean,dt,false);rig.RefreshRig();
        helmUseful=NavalCrewRoles.HelmUseful(rig.PowerFactor,speed);
        retreat.Step(dt,crewRoles.NeedsRetreat,NavalCrewPriorities.ShouldWithdraw(Hull.RepairRetreat,stations.AllGunsBroken,Hull.HasActiveLeaks||Hull.Bilge!=null&&(Hull.Bilge.WantsOperator||!Hull.Bilge.Functional)),target!=null&&!Hull.Sunk);
        float throttle=0f,turn=0f;
        using(NavalPerformance.Measure(NavalPerfArea.FleetHelm))
        if(!Hull.Sunk&&CanHelm()&&stations.IsFunctional(0))
        {
            Vector3 desired;
            if(helmNavigator.Reversing){helmDecision.Reset();desired=Boat.forward;throttle=1;}
            else if(target!=null)desired=helmDecision.Course(Boat,Hull,stations,target,targetVelocity,speed,dt,retreat.Active,world.Retreating,ram,ref throttle,
                InConvoy?world.ConvoyCourse(Boat):Vector3.zero);
            else {desired=InConvoy?world.ConvoyCourse(Boat):Boat.forward;throttle=InConvoy?.75f:0f;}
            helmNavigator.Steer(NavalWorldMap.Active,Boat,desired,speed,rig.PowerFactor,dt,ref throttle,out turn,!stations.MustBoard);
        }
        else {helmNavigator.Reset(Boat.position);helmDecision.Reset();}
        if(stations.RescueStop){throttle=0f;turn=0f;helmNavigator.Reset(Boat.position);helmDecision.Reset();}
        stations.ReverseManeuver=helmNavigator.Recovering&&!stations.RescueStop;
        throttle=stations.StepPropulsion(dt,throttle,!Hull.Sunk&&CanHelm()&&stations.IsFunctional(0));
        ram.StepMomentum(dt,ref speed);
        speed=NavalRigMath.StepSpeed(speed,throttle,rig.PowerFactor,dt,Hull.Definition.MaxSailingSpeed);
        float depth=Hull.Volume/(BoatDimensions.HoldArea*Hull.AreaScale*Mathf.Max(.01f,Hull.Flood.AttachedFraction));
        float floodMotion=Hull.Definition.SteamPowered?NavalFloodDragMath.SpeedRetention(Hull.Stability.DryDisplacement,Hull.Volume,Hull.Flood.AttachedFraction):1f/(1f+depth);
        rudder=stations.IsFunctional(0)?NavalRigMath.StepRudder(rudder,turn,dt):0f;
        heading+=NavalRigMath.RudderRate(speed,stations.AppliedRudder(rudder),Hull.Definition.SteeringRateScale)*stations.SteeringFactor*dt/(1f+depth);
        Quaternion flat=Quaternion.Euler(0f,heading,0f);Vector3 forward=flat*Vector3.forward,right=flat*Vector3.right;
        Vector3 p=Boat.position;
        float bow=ocean.Height(p.x+forward.x*9f,p.z+forward.z*9f),stern=ocean.Height(p.x-forward.x*9f,p.z-forward.z*9f);
        float starboard=ocean.Height(p.x+right.x*5.4f,p.z+right.z*5.4f),port=ocean.Height(p.x-right.x*5.4f,p.z-right.z*5.4f);
        float floodTrim=Hull.Definition.Bismarck?NavalBismarckLayout.FloodTrimDegrees(Hull.WaterLongitudinalMoment,Hull.Flood.AttachedFraction):
            Mathf.Clamp(Hull.WaterLongitudinalMoment/(BoatDimensions.HalfHoldArea*Hull.VolumeScale)*15f,-15f,15f);
        float pitch=-Mathf.Atan2(bow-stern,18f)*Mathf.Rad2Deg+floodTrim;
        float roll=Hull.Stability.Step(dt,NavalHullStability.Roll(Boat),Mathf.Atan2(starboard-port,10.8f)*Mathf.Rad2Deg);
        float height=(bow+stern+starboard+port)*0.25f-Hull.Stability.Waterline-Hull.SinkDepth;
        verticalSpeed+=((height-p.y)*10f-verticalSpeed*5f)*dt;
        Vector3 next=Boat.position+(forward*speed*floodMotion+ram.Drift)*motionDt*(Hull.Sunk?0f:1f);
        next+=Vector3.up*verticalSpeed*dt;
        Quaternion smoothed=Quaternion.Slerp(Boat.rotation,Quaternion.Euler(pitch,heading,Boat.eulerAngles.z),1f-Mathf.Exp(-4f*dt));
        Quaternion nextRotation=Quaternion.Euler(smoothed.eulerAngles.x,smoothed.eulerAngles.y,roll);
        ram.Velocity=(next-Boat.position)/Mathf.Max(motionDt,0.001f);ram.AngularRate=Mathf.DeltaAngle(Boat.eulerAngles.y,nextRotation.eulerAngles.y)/Mathf.Max(motionDt,0.001f);
        float rigRetention;
        using(NavalPerformance.Measure(NavalPerfArea.FleetContact))
        if(world.FleetBattle)
        {
            if(world.ResolveFleetContact(ram,Boat.position,Boat.rotation,ref next,ref nextRotation,out rigRetention))
            {helmNavigator.ShipBlocked();rudder*=.7f;heading=nextRotation.eulerAngles.y;}
        }
        else
        {
        if(NavalShipContact.Constrain(Boat.position,Boat.rotation,ref next,ref nextRotation,target,Boat))
        {NavalRamDamage other=target!=null?target.GetComponent<NavalRamDamage>():null;ram.Contact(other);ram.PushContact(other);helmNavigator.ShipBlocked();rudder*=.7f;heading=nextRotation.eulerAngles.y;}
        rigRetention=NavalRigContact.Resolve(ram,Boat.position,Boat.rotation,ref next,ref nextRotation,target!=null?target.GetComponent<NavalRamDamage>():null);
        }
        if(rigRetention<1f){speed*=rigRetention;heading=nextRotation.eulerAngles.y;}
        if(NavalWorldMap.Active!=null&&NavalWorldMap.Active.ConstrainShore(Boat,ref next,ref nextRotation))
        {if(new Vector2(next.x-Boat.position.x,next.z-Boat.position.z).sqrMagnitude<.00000001f){speed=0f;ram.StopMomentum();}heading=nextRotation.eulerAngles.y;rudder=0f;helmNavigator.LandBlocked();}
        SpeedThroughWater=NavalShipSpeedMath.Measure(next.x-Boat.position.x,next.z-Boat.position.z,motionDt);
        motionVelocity=(next-Boat.position)/Mathf.Max(motionDt,.001f);
        Hull.PhysicsBody.SetPose(next,nextRotation);
        if(rider)
        {
            CharacterController body=player.GetComponentInChildren<CharacterController>();
            bool enabled=body!=null&&body.enabled;if(enabled)body.enabled=false;
            player.transform.position=NavalRiderCarry.Position(Boat,riderLocal,riderOffset);
            if(enabled)body.enabled=true;
        }
        NavalPerformance.SyncTransforms();
        crewRoles.Tick(dt,target,targetVelocity,helmUseful,footOffset);
        using(NavalPerformance.Measure(NavalPerfArea.GunRecoil))stations.UpdateRecoil();
    }
    private void OnGUI()
    {
        if(Event.current.type!=EventType.Repaint||Boat==null||Hull.SimulationRetired)return;
        Camera camera=NavalTestWorld.Active!=null?NavalTestWorld.Active.ViewCamera:null;
        if(camera!=null&&(camera.transform.position-Boat.position).sqrMagnitude<40000f)for(int i=0;i<crew.Length;i++)if(Alive(i))
        {
            Vector3 screen=camera.WorldToScreenPoint(crew[i].transform.position+Vector3.up*2.2f);
            if(screen.z>0f&&screen.x>-190f&&screen.x<Screen.width+190f&&screen.y>-30f&&screen.y<Screen.height+30f)
                GUI.Label(new Rect(screen.x-85f,Screen.height-screen.y-20f,190f,25f),crewRoles.Role(i));
        }
    }
    private void OnDestroy()
    {
        if(ocean!=null&&ocean.AdditionalHull==Boat)ocean.AdditionalHull=null;
        if(crew!=null)foreach(Character sailor in crew)if(sailor!=null)Destroy(sailor.gameObject);
        foreach(Material material in materials)if(material!=null)Destroy(material);
    }
}
