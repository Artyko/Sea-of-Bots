using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public static class NavalAirRaidMath
{
    public const float SupportDeadline=600f;
    public static float SupportDelay(float random){return 60f+180f*Mathf.Clamp01(random); }
    public static Vector3 Approach(int wave,bool support){return support?new Vector3(1f,0,1f).normalized:Quaternion.Euler(0,55f+wave*103f,0)*Vector3.forward;}
    public static Vector3 PairOffset(int index){int pair=index/2,wing=index%2;return new Vector3((pair%2==0?-1f:1f)*pair*90f+wing*28f,pair*18f+wing*4f,pair*280f+wing*85f);}
    public static Vector3 BombingOffset(NavalShipDefinition ship,int wave,int pair,int wing)
    {
        int section=(wave+pair)%3-1;
        float shift=wing==0?-.065f:.065f;
        float z=ship.HullLength*(section*.29f+shift);
        float beam=ship.HullHalfWidth(z/ship.Scale)*ship.Scale;
        return new Vector3((wing==0?-.36f:.36f)*beam,0f,z);
    }
    public static Vector3 LevelBombOffset(Vector3 targetVelocity,Vector3 targetForward,float fallTime,int released,int remaining)
    {
        const float spacing=8f;
        float stickOffset=(released-(released+remaining-1)*.5f)*spacing;
        return Vector3.ProjectOnPlane(targetVelocity*fallTime+targetForward*stickOffset,Vector3.up);
    }
    internal static float BombSize(int massKg){return Mathf.Pow(massKg/50f,1f/3f);}
    internal static float BombBore(float blastRadius){return Mathf.Clamp(blastRadius*.25f,.40f,1.10f);}
    internal static float BombWaterTravel(int massKg){return 5f*BombSize(massKg);}
    internal static float BombWaterTravel(int massKg,float travelAtHoldEntry,bool insideSameHold)
    {return BombWaterTravel(massKg)+(insideSameHold?Mathf.Max(0f,travelAtHoldEntry):0f);}
    internal static float BombWaterDrag(int massKg,float seconds)
    {return NavalProjectileWaterMath.Damping(seconds/BombSize(massKg),2f);}
    internal static float BombWaterPenetration(int massKg,float metres)
    {return .72f*NavalProjectileWaterMath.Damping(Mathf.Max(0f,metres)/(8f*BombSize(massKg)),2f);}
    public const int Waves=3;
    internal static int WavesToLaunch(bool bismarckTrial,int launched,int total)
    {return System.Math.Max(0,System.Math.Min(total-launched,bismarckTrial?NavalTestWorld.BismarckTrialWavesPerAttack:1));}
    public static int SupportWaveCount(int choice){return choice<=0?0:System.Math.Min(6,choice+1);}
    public static int AircraftInWave(int wave,int total){return wave<0||wave>=total?0:wave==0?5:6;}
    public const int BombsPerAircraft=4;
    public static int AircraftInWave(int wave){return wave==0?5:wave>0&&wave<Waves?6:0;}
    public static float FallTime(float height,float verticalSpeed)
    {
        return (verticalSpeed+Mathf.Sqrt(verticalSpeed*verticalSpeed+2f*9.81f*Mathf.Max(1f,height)))/9.81f;
    }
}

public partial class NavalTestWorld
{
    public bool AirRaidMission { get; private set; }
    internal NavalAirRaid AirRaid { get; private set; }

    private void StartAirRaid()
    {
        AirRaid=gameObject.AddComponent<NavalAirRaid>();
        AirRaid.Initialize(this,hull,ocean,BismarckTrial?BismarckTrialWaves:Random.Range(2,7));
    }
}

[DefaultExecutionOrder(200)]
public sealed partial class NavalAirRaid : MonoBehaviour
{
    private sealed class PlanePart
    {
        public Transform Pose;
        public Renderer Renderer;
        public Bounds Bounds;
        public int Health;
        public NavalAircraftPartKind Kind;
    }
    private sealed class PlaneBatch
    {
        public Mesh Mesh;
        public MeshFilter Filter;
        public Material Material;
    }
    private List<PlanePart> buildingParts;
    private Transform buildingRoot;
    private sealed class Aircraft
    {
        public Transform Body;
        public NavalAircraftType Type;
        public NavalAircraftProfile Flight;
        public NavalBombProfile Loadout;
        public readonly List<PlaneEngine> Engines = new List<PlaneEngine>(4);
        public NavalHull Target;
        public Vector3 Course,Exit;
        public int Wave,Pair,Wing;public Vector3 AttackForward;
        public bool SamePair(Aircraft other){return Wave==other.Wave&&Pair==other.Pair;}
        public float Age,DiveAt,ReleaseAt;
        public List<PlanePart> Parts;
        public List<int>[] Links;public int Anchor;
        public readonly List<PlaneBatch> Batches=new List<PlaneBatch>();
        public int LeftDamage, RightDamage;
        public bool PilotAlive = true;
        public bool TailConnected=true,TailplaneIntact=true;
        public int TailFins;
        public bool TailControls {get{return TailConnected&&TailplaneIntact&&TailFins>0;}}
        public int EngineHealth, Bombs, BombsReleased, Health;
        public float ContactRadius;
        public float CruiseSpeed
        {
            get
            {
                float condition = Mathf.Clamp01(EngineHealth/(float)Flight.MaxEngineHealth);
                return (Leaving ? Flight.ExitSpeed : Flight.Speed) * Mathf.Lerp(.65f, 1f, condition);
            }
        }
        public bool Leaving,Crashing,ReleasingStick;
        public Vector3 StickDirection,StickAim;
        public float SmokeAt, CrashAge;
        public Vector3 CrashVelocity,FlightVelocity;
    }
    private struct BombContact
    {
        public NavalHull Ship;
        public Transform TurretRoof;
        public Vector3 Point,Normal;
        public float Travel;
        public bool OuterShell;
    }
    private struct Bomb
    {
        public Transform Body;
        public Vector3 Position,Velocity;
        public NavalBombProfile Profile;
        public float Age,Travel,WaterTravel,WaterTravelAtHoldEntry;
        public bool HitShip,InWater,HasEnteredWater,StoppedInWater;
        public NavalHull LastShip,FirstFloodedHull,StoppedHull;
        public Vector3 StoppedLocalPoint;
        public NavalAirBombFuse Fuse;
        public BombContact FirstMetal,ArmingContact;
        public NavalHullVoxel LastPenetrated;
    }
    private sealed class ImpactOrder : IComparer<RaycastHit>
    {
        public int Compare(RaycastHit first,RaycastHit second){return first.distance.CompareTo(second.distance);}
    }
    private static readonly ImpactOrder impactOrder=new ImpactOrder();
    private sealed class Trace { public float Speed;public Transform Body;public bool MachineGun;public TrailRenderer Trail;public float StartAt,Until,Length;public Vector3 Start,Direction; }
    private struct FlakBurst {public Vector3 Position;public float At;}
    private readonly List<Aircraft> aircraft=new List<Aircraft>(3);
    private readonly List<Bomb> bombs=new List<Bomb>(12);
    private readonly List<Trace> traces=new List<Trace>(32);
    private readonly List<FlakBurst> flakBursts=new List<FlakBurst>(32);
    private readonly List<NavalHull> ships=new List<NavalHull>(4);
    private readonly RaycastHit[] bombHits=new RaycastHit[64];
    private Collider[] aircraftContacts=new Collider[32];
    private int plannedWaves=NavalAirRaidMath.Waves;
    private int usedWaveTypes;
    private NavalTestWorld world;
    private NavalHull flagship;
    private NavalWater ocean;
    private Material canvas,frame,metal,red,splash,marking,flash,smoke,sparkCore;
    private Mesh highExplosiveBombMesh,armorPiercingBombMesh;
    private Material bombOlive,bombBand;
    private Material[] highExplosiveBombMaterials,armorPiercingBombMaterials;
    private Transform nativeSpark,nativeBullet;
    private const float AARange=540f;
    private const float BulletSpeed=560f;
    private float pause=30f;
    private int wave,firstWaveInAttack,downed,dropped,impacts,shots,hits;
    private bool finished,won;
    private string summary;

    public bool Completed {get{return finished;}}
    public bool HasAircraft
    {get{if(finished)return false;foreach(var plane in aircraft)if(!plane.Crashing&&plane.Health>0)return true;return false;}}
    public void Initialize(NavalTestWorld owner,NavalHull lead,NavalWater water,int waveCount=3)
    {
        world=owner;flagship=lead;ocean=water;
        plannedWaves=Mathf.Clamp(waveCount,2,owner.BismarckTrial?NavalTestWorld.BismarckTrialWaves:6);
        foreach(var ship in owner.ConvoyHulls())if(owner.DefendsAgainstRaid(ship))ships.Add(ship);
        if(owner.ConvoyAirSupport)pause=0f;
        canvas=Paint(new Color(.57f,.51f,.32f));frame=Paint(new Color(.26f,.14f,.08f));
        metal=Paint(new Color(.16f,.19f,.18f));
        marking=Paint(new Color(.75f,.18f,.10f));
        flash=new Material(Shader.Find("Unlit/Color")){color=new Color(1f,.57f,.11f)};
        smoke=Paint(new Color(.22f,.23f,.25f));
        red=new Material(Shader.Find("Unlit/Color"));red.color=new Color(2.8f,.12f,.075f);
        sparkCore=new Material(Shader.Find("Unlit/Color")){color=new Color(3.8f,1.1f,.70f)};
        splash=new Material(Shader.Find("Unlit/Color"));splash.color=new Color(.72f,.9f,1f);
    }
    private static Material Paint(Color color){return new Material(Shader.Find("Standard")){color=color};}
    private Transform Part(Transform parent,string name,Vector3 position,Vector3 size,Material material,NavalAircraftPartKind? structuralKind=null)
    {
        var part=GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.name=name;part.transform.SetParent(parent,false);part.transform.localPosition=position;part.transform.localScale=size;
        var shape=part.GetComponent<Collider>();shape.enabled=false;Destroy(shape);
        var renderer=part.GetComponent<Renderer>();renderer.sharedMaterial=material;renderer.shadowCastingMode=ShadowCastingMode.Off;
        if(buildingParts!=null&&parent==buildingRoot)
        {
            NavalAircraftPartKind kind = NavalAircraftPartKind.Structure;
            if(structuralKind.HasValue)kind=structuralKind.Value;
            else if(name=="Engine cowling")kind=NavalAircraftPartKind.Engine;
            else if(name=="Pilot")kind=NavalAircraftPartKind.Pilot;
            else if(name=="Forward fuselage")kind=NavalAircraftPartKind.Core;
            else if(name.IndexOf("wing",System.StringComparison.OrdinalIgnoreCase)>=0)
                kind=position.x<0?NavalAircraftPartKind.LeftWing:NavalAircraftPartKind.RightWing;
            buildingParts.Add(new PlanePart { Pose=part.transform, Renderer=renderer, Kind=kind });
        }
        return part.transform;
    }
    private void SpawnWave()
    {
        int nextUsedTypes;
        NavalAircraftType waveType=NavalAviationLoadouts.PickWave(usedWaveTypes,
            Random.Range(0,NavalAviationLoadouts.AvailableWaveTypes(usedWaveTypes)),out nextUsedTypes);
        usedWaveTypes=nextUsedTypes;
        int count=NavalAviationLoadouts.WaveSize(waveType,wave,plannedWaves);
        wave++;
        var flight=NavalAviationLoadouts.Aircraft(waveType);
        int armorPiercing=0;
        bool bomberWave=waveType==NavalAircraftType.Bomber;
        int firstBomberPayload=-1;
        Vector3 from=NavalAirRaidMath.Approach(wave,world.ConvoyAirSupport);
        Vector3 side=Vector3.Cross(Vector3.up,from);
        Vector3 anchor=flagship.Root.position;
        var pairTargets=new NavalHull[(count+1)/2];
        for(int i=0;i<count;i++)
        {
            if(i%2==0)pairTargets[i/2]=PickTarget(wave,i/2);
            Vector3 offset=NavalAirRaidMath.PairOffset(i);
            int bombKg=flight.BombKg,bombs=flight.BombCount;
            if(bomberWave)
            {
                int available=NavalAviationLoadouts.BomberPayloadVariants-(firstBomberPayload>=0?1:0);
                int choice=NavalAviationLoadouts.BomberPayloadChoice(Random.Range(0,available),firstBomberPayload);
                bombs=NavalAviationLoadouts.BomberPayload(choice,out bombKg);
                if(firstBomberPayload<0)firstBomberPayload=choice;
            }
            NavalBombType bombType=Random.value<.5f?NavalBombType.HighExplosive:NavalBombType.ArmorPiercing;
            if(bombType==NavalBombType.ArmorPiercing)armorPiercing++;
            var body=new GameObject(waveType+" "+wave+"-"+(i+1)).transform;
            body.SetParent(transform,false);
            body.position=anchor+from*(3000f+offset.z)+side*offset.x+Vector3.up*(flight.ApproachHeight+15f+offset.y);
            body.rotation=Quaternion.LookRotation(-from);
            buildingRoot=body;buildingParts=new List<PlanePart>();
            var plane=new Aircraft
            {
                Body=body, Type=waveType, Flight=flight, Parts=buildingParts,
                Loadout=NavalAviationLoadouts.Bomb(bombKg,bombType), Bombs=bombs,
                Wave=wave, Pair=i/2, Wing=i%2, AttackForward=-from, Course=-from,
                Target=pairTargets[i/2], DiveAt=6f+i*1.15f
            };
            if(plane.Type==NavalAircraftType.Biplane)BuildBiplane(plane);else BuildMonoplane(plane);
            buildingParts=null;buildingRoot=null;
            ConnectAircraft(plane);
            BatchAircraft(plane);
            aircraft.Add(plane);
            if(bomberWave)
                Debug.Log("[NavalPrototype] Bomber loadout: aircraft="+body.name+" bombs="+bombs+
                    " bomb_kg="+bombKg+" type="+bombType);
        }
        string payloadSummary=bomberWave?" payloads=per_aircraft":" bombs_each="+flight.BombCount+" bomb_kg="+flight.BombKg;
        Debug.Log("[NavalPrototype] Air raid wave "+wave+"/"+plannedWaves+" type="+waveType+
            " aircraft="+count+" engines_each="+flight.Engines+payloadSummary+
            " HE_aircraft="+(count-armorPiercing)+" AP_aircraft="+armorPiercing+
            " attack="+flight.Attack.Style+" airframe_hp="+flight.Durability.HitPoints+" formation=paired echelon");
    }
    private void BuildBiplane(Aircraft plane)
    {
        Transform body=plane.Body;
        Part(body,"Forward fuselage",new Vector3(0,0,1.15f),new Vector3(1.65f,1.55f,4.3f),frame);
        Part(body,"Tapered tail boom",new Vector3(0,.10f,-2.30f),new Vector3(.85f,.85f,3.6f),frame,NavalAircraftPartKind.TailStructure);
        Part(body,"Pilot",new Vector3(0,1.07f,-.65f),new Vector3(.48f,.62f,.48f),metal);
        Part(body,"Cockpit rim",new Vector3(0,.79f,-.62f),new Vector3(1.08f,.23f,1.16f),metal);
        Part(body,"Windscreen",new Vector3(0,.97f,-.11f),new Vector3(.76f,.34f,.12f),metal);
        Part(body,"Tailplane",new Vector3(0,.24f,-3.79f),new Vector3(4.35f,.2f,1.35f),canvas,NavalAircraftPartKind.Tailplane);
        Part(body,"Tail fin",new Vector3(0,.86f,-3.82f),new Vector3(.24f,1.45f,1.1f),marking,NavalAircraftPartKind.TailFin);
        AddEngine(plane,new Vector3(0,.01f,3.65f),new Vector3(1.55f,1.4f,.95f),3.15f);
        for(int layer=0;layer<2;layer++)
        {
            float y=layer==0?-.78f:1.95f,z=layer==0?.40f:1.02f;
            float span=layer==0?11.4f:13.3f;
            for(int tile=0;tile<14;tile++)for(int chord=0;chord<2;chord++)
                Part(body,"Fabric wing panel",new Vector3(-span*.5f+(tile+.5f)*span/14f,y,z+(chord==0?-.575f:.575f)),
                    new Vector3(span/14f,.30f,1.15f),canvas);
            for(int side=-1;side<=1;side+=2)
            {
                Part(body,"Stepped wingtip",new Vector3(side*(span*.5f+.32f),y,z+.14f),new Vector3(.64f,.24f,1.58f),canvas);
                Part(body,"Wing underside marking",new Vector3(side*span*.34f,y-.16f,z),new Vector3(1.13f,.045f,1.48f),marking);
            }
        }
        for(int side=-1;side<=1;side+=2)
        {
            for(int pair=0;pair<2;pair++)
            {
                Transform strut=Part(body,"Interplane strut",new Vector3(side*4.15f,.58f,.27f+pair*1.23f),new Vector3(.17f,2.86f,.17f),frame);
                strut.localRotation=Quaternion.Euler(12f,0,side*5f);
            }
            Part(body,"Landing gear leg",new Vector3(side*.87f,-1.08f,1.52f),new Vector3(.17f,1.11f,.19f),metal);
            Part(body,"Landing wheel",new Vector3(side*1.05f,-1.61f,1.52f),new Vector3(.37f,.87f,.88f),metal);
        }
    }
    private void BatchAircraft(Aircraft plane)
    {
        foreach(var material in new[]{canvas,frame,metal,marking})
        {
            var parts=new List<CombineInstance>();
            foreach(var part in plane.Parts)
            {
                if(part.Health<=0||part.Renderer.sharedMaterial!=material)continue;
                parts.Add(new CombineInstance{mesh=part.Pose.GetComponent<MeshFilter>().sharedMesh,
                    transform=plane.Body.worldToLocalMatrix*part.Pose.localToWorldMatrix});
                part.Renderer.enabled=false;
            }
            PlaneBatch batch=plane.Batches.Find(entry=>entry.Material==material);
            if(batch==null)
            {
                var obj=new GameObject("Aircraft panel batch");obj.transform.SetParent(plane.Body,false);
                batch=new PlaneBatch{Material=material,Filter=obj.AddComponent<MeshFilter>()};
                obj.AddComponent<MeshRenderer>().sharedMaterial=material;plane.Batches.Add(batch);
            }
            if(batch.Mesh!=null)Destroy(batch.Mesh);
            batch.Mesh=new Mesh();batch.Mesh.CombineMeshes(parts.ToArray(),true,true);batch.Filter.sharedMesh=batch.Mesh;
        }
    }
    private void DestroyAircraft(Aircraft plane)
    {
        foreach(var batch in plane.Batches)if(batch.Mesh!=null)Destroy(batch.Mesh);
        Destroy(plane.Body.gameObject);
    }
    private PlanePart AircraftHit(Aircraft plane,Vector3 origin,Vector3 direction,float max,out float distance)
    {
        Vector3 prediction=AircraftVelocity(plane)*(Vector3.Distance(origin,plane.Body.position)/BulletSpeed);
        Vector3 start=plane.Body.InverseTransformPoint(origin-prediction);
        Vector3 rayDirection=plane.Body.InverseTransformDirection(direction);
        var ray=new Ray(start,rayDirection);
        PlanePart selected=null;distance=max;
        foreach(var part in plane.Parts)
        {
            if(part.Health<=0)continue;
            float contact;
            if(part.Bounds.IntersectRay(ray,out contact)&&contact>0f&&contact<distance)
            {selected=part;distance=contact;}
        }
        return selected;
    }
    private void DamageAircraft(Aircraft plane, PlanePart part)
    {
        plane.Health--;
        part.Health--;
        if (part.Kind == NavalAircraftPartKind.Engine) plane.EngineHealth--;
        if (part.Health == 0)
        {
            LosePart(plane, part);
            Debug.Log("[NavalPrototype] Aircraft section destroyed: aircraft="+plane.Body.name+
                " part="+part.Pose.name+" kind="+part.Kind+" engine="+plane.EngineHealth+
                " airframe="+plane.Health);
            DropDisconnected(plane, part);
            BatchAircraft(plane);
        }

        bool coreIntact = plane.Parts[plane.Anchor].Health > 0;
        if (!plane.Flight.Durability.CanFly(plane.Health, plane.EngineHealth, plane.PilotAlive,
            coreIntact, plane.LeftDamage + plane.RightDamage,plane.TailControls))
            plane.Health = 0;
    }

    private static void LosePart(Aircraft plane, PlanePart part)
    {
        part.Renderer.enabled = false;
        switch (part.Kind)
        {
            case NavalAircraftPartKind.LeftWing: plane.LeftDamage++; break;
            case NavalAircraftPartKind.RightWing: plane.RightDamage++; break;
            case NavalAircraftPartKind.Pilot: plane.PilotAlive = false; break;
            case NavalAircraftPartKind.Engine: StopPropeller(plane, part); break;
            case NavalAircraftPartKind.TailStructure: plane.TailConnected=false; break;
            case NavalAircraftPartKind.Tailplane: plane.TailplaneIntact=false; break;
            case NavalAircraftPartKind.TailFin: plane.TailFins--; break;
        }
    }

    private static void StopPropeller(Aircraft plane,PlanePart affected)
    {
        foreach(var engine in plane.Engines)
            if(engine.Cowling==affected){engine.Propeller.gameObject.SetActive(false);return;}
    }
    private static Vector3 AircraftVelocity(Aircraft plane)
    {
        return plane.FlightVelocity.sqrMagnitude>1f?plane.FlightVelocity:plane.Course*plane.CruiseSpeed;
    }
    private void ConnectAircraft(Aircraft plane)
    {
        int n=plane.Parts.Count;plane.Links=new List<int>[n];
        plane.Health=plane.Flight.Durability.HitPoints;
        for(int i=0;i<n;i++){
            plane.Links[i]=new List<int>();
            PlanePart part=plane.Parts[i];
            part.Health=plane.Flight.Durability.PartHitPoints(part.Kind);
            if(part.Kind==NavalAircraftPartKind.Core)plane.Anchor=i;
            if(part.Kind==NavalAircraftPartKind.Engine)plane.EngineHealth+=part.Health;
            if(part.Kind==NavalAircraftPartKind.TailFin)plane.TailFins++;
            // Include rotated struts in both hit bounds and structural contacts.
            var pose=plane.Parts[i].Pose;Bounds b=new Bounds(plane.Body.InverseTransformPoint(pose.position),Vector3.zero);
            for(int c=0;c<8;c++)b.Encapsulate(plane.Body.InverseTransformPoint(pose.TransformPoint(new Vector3((c&1)==0?-.5f:.5f,(c&2)==0?-.5f:.5f,(c&4)==0?-.5f:.5f))));
            plane.Parts[i].Bounds=b;
            plane.ContactRadius=Mathf.Max(plane.ContactRadius,b.center.magnitude+b.extents.magnitude);
        }
        for(int i=0;i<n;i++)for(int j=0;j<i;j++){
            Bounds b=plane.Parts[i].Bounds;b.Expand(.09f);
            if(!b.Intersects(plane.Parts[j].Bounds))continue;
            plane.Links[i].Add(j);plane.Links[j].Add(i);
        }
    }
    private void DropDisconnected(Aircraft plane,PlanePart destroyed)
    {
        var seen=new bool[plane.Parts.Count];var pending=new Queue<int>();
        if(plane.Parts[plane.Anchor].Health>0){seen[plane.Anchor]=true;pending.Enqueue(plane.Anchor);}
        while(pending.Count>0){int i=pending.Dequeue();foreach(int j in plane.Links[i])
            if(!seen[j]&&plane.Parts[j].Health>0){seen[j]=true;pending.Enqueue(j);}}
        var loose=new List<PlanePart>();loose.Add(destroyed);
        for(int i=0;i<seen.Length;i++)if(!seen[i]&&plane.Parts[i].Health>0){
            var part=plane.Parts[i];
            if(part.Kind==NavalAircraftPartKind.Engine)plane.EngineHealth-=part.Health;
            part.Health=0;loose.Add(part);
            LosePart(plane,part);
        }
        // A single combined debris object per damage event avoids per-panel physics bodies.
        var root=new GameObject("Detached aircraft structure").transform;
        root.SetParent(transform,false);root.SetPositionAndRotation(plane.Body.position,plane.Body.rotation);
        var meshes=new List<Mesh>();
        foreach(var material in new[]{canvas,frame,metal,marking}){
            var combine=new List<CombineInstance>();
            foreach(var part in loose)if(part.Renderer.sharedMaterial==material)
                combine.Add(new CombineInstance{mesh=part.Pose.GetComponent<MeshFilter>().sharedMesh,transform=plane.Body.worldToLocalMatrix*part.Pose.localToWorldMatrix});
            if(combine.Count==0)continue;
            var mesh=new Mesh();mesh.CombineMeshes(combine.ToArray(),true,true);meshes.Add(mesh);
            var obj=new GameObject("Falling aircraft panels");obj.transform.SetParent(root,false);
            obj.AddComponent<MeshFilter>().sharedMesh=mesh;obj.AddComponent<MeshRenderer>().sharedMaterial=material;
        }
        var debris=root.gameObject.AddComponent<NavalAircraftDebris>();
        debris.Initialize(plane.Crashing?plane.CrashVelocity:AircraftVelocity(plane),meshes,ocean);
    }
    private NavalHull PickTarget(int waveNumber,int index)
    {
        if(index%3!=1&&!flagship.Sunk)return flagship;
        for(int i=0;i<ships.Count;i++)
        {
            var ship=ships[(index+waveNumber+i)%ships.Count];
            if(!ship.Sunk&&ship!=flagship)return ship;
        }
        return flagship.Sunk?null:flagship;
    }
    private void BeginExit(Aircraft plane)
    {
        plane.Leaving=true;
        Vector3 flat=Vector3.ProjectOnPlane(plane.Course,Vector3.up).normalized;
        plane.Exit=plane.Body.position+flat*1150f+Vector3.up*100f;
    }
    private void Fly(Aircraft plane,float dt)
    {
        plane.Age+=dt;
        if(!plane.Leaving&&(plane.Age>85f||plane.Bombs==0))BeginExit(plane);
        if(!plane.Leaving&&!plane.ReleasingStick&&(plane.Target==null||plane.Target.Sunk)){
            var target=PickTarget(plane.Wave,plane.Pair);
            foreach(var mate in aircraft)if(plane.SamePair(mate)&&!mate.Leaving)mate.Target=target;
        }
        if(!plane.Leaving&&!plane.ReleasingStick&&plane.Target==null)BeginExit(plane);
        Vector3 pos=plane.Body.position,goal;
        if(plane.Leaving)goal=plane.Exit;
        else if(plane.ReleasingStick)
        {
            goal=pos+plane.StickDirection*100f;
            if(Time.time>=plane.ReleaseAt)
            {
                DropBomb(plane,plane.StickAim,pos.y-plane.StickAim.y);
                plane.ReleaseAt=Time.time+plane.Flight.Attack.ReleaseInterval;
                if(plane.Bombs==0){BeginExit(plane);goal=plane.Exit;}
            }
        }
        else
        {
            Transform target=plane.Target.Root;
            Vector3 targetPos=target.TransformPoint(Vector3.up*plane.Target.Definition.WeatherDeck);
            Vector3 attackForward=plane.AttackForward;
            Vector3 attackSide=Vector3.Cross(Vector3.up,attackForward);
            NavalBombingRun attack=plane.Flight.Attack;
            bool levelBombing=attack.Style==NavalBombingStyle.Level;
            Vector3 aim=OffsetBombAim(plane,target,targetPos);
            if(!levelBombing)aim+=world.FleetVelocity(target)*2.4f;
            float distance=Vector3.ProjectOnPlane(aim-pos,Vector3.up).magnitude;
            float altitude=pos.y-targetPos.y;
            bool onRun=plane.Age>=plane.DiveAt&&distance<attack.StartDistance;
            float approachHeight=plane.Flight.ApproachHeight+plane.Pair*18f+plane.Wing*4f;
            float goalAltitude=onRun?attack.PassAltitude:approachHeight;
            goal=new Vector3(aim.x,targetPos.y+goalAltitude,aim.z);
            if(onRun&&levelBombing)goal.y=pos.y;
            if(!onRun&&distance>500f){
                Aircraft leader=null;foreach(var mate in aircraft)if(plane.SamePair(mate)&&mate.Wing==0&&!mate.Crashing&&!mate.Leaving){leader=mate;break;}
                if(plane.Wing==1&&leader!=null)goal=leader.Body.position-attackForward*85f+attackSide*28f+Vector3.up*4f;
                else goal+=attackSide*((plane.Pair%2==0?-1:1)*plane.Pair*60f)*Mathf.Clamp01((distance-500f)/700f);
            }
            if(onRun&&!levelBombing&&altitude<12f){BeginExit(plane);goal=plane.Exit;}
            if(!plane.Leaving&&onRun&&Time.time>=plane.ReleaseAt&&attack.CanRelease(distance,altitude,plane.Course.y))
            {
                DropBomb(plane,aim,altitude);
                plane.ReleaseAt=Time.time+attack.ReleaseInterval;
                if(plane.Bombs==0){BeginExit(plane);goal=plane.Exit;}
                else if(levelBombing)
                {
                    plane.ReleasingStick=true;plane.StickAim=aim;
                    plane.StickDirection=Vector3.ProjectOnPlane(plane.Course,Vector3.up).normalized;
                    goal=pos+plane.StickDirection*100f;
                }
            }
        }
        Vector3 avoid=Vector3.zero;
        foreach(var other in aircraft){if(other==plane||other.Crashing)continue;Vector3 separation=pos-other.Body.position;float d=separation.sqrMagnitude;
            if(d>1f&&d<30f*30f)avoid+=separation.normalized*(1f-Mathf.Sqrt(d)/30f)*45f;
        }
        Vector3 direction=(goal+avoid-pos).normalized;
        if(direction.sqrMagnitude>.1f)plane.Course=Vector3.RotateTowards(plane.Course,direction,1.5f*dt,0f);
        if(plane.LeftDamage!=plane.RightDamage)
            plane.Course=Quaternion.AngleAxis(Mathf.Clamp(plane.LeftDamage-plane.RightDamage,-10f,10f)*dt*1.8f,Vector3.up)*plane.Course;
        plane.FlightVelocity=NavalAircraftCrashMath.FlightVelocity(plane.Course,plane.AttackForward,plane.CruiseSpeed);
        plane.Course=plane.FlightVelocity.normalized;plane.Body.position=pos+plane.FlightVelocity*dt;
        plane.Body.rotation=Quaternion.LookRotation(plane.Course,Vector3.up);
        foreach(var engine in plane.Engines)
            if(engine.Cowling.Health>0)engine.Propeller.Rotate(0f,0f,1250f*dt,Space.Self);
    }
    private Vector3 OffsetBombAim(Aircraft plane,Transform target,Vector3 deckCenter)
    {
        Vector3 offset=NavalAirRaidMath.BombingOffset(plane.Target.Definition,plane.Wave,plane.Pair,plane.Wing);
        return deckCenter+target.right*offset.x+target.forward*offset.z;
    }

    private void DropBomb(Aircraft plane,Vector3 target,float altitude)
    {
        Vector3 position=plane.Body.position-Vector3.up*.9f;
        NavalBombingRun attack=plane.Flight.Attack;
        bool levelBombing=attack.Style==NavalBombingStyle.Level;
        Transform movingTarget=levelBombing&&plane.Target!=null?plane.Target.Root:null;
        if(movingTarget!=null)
        {
            Vector3 deckCenter=movingTarget.TransformPoint(Vector3.up*plane.Target.Definition.WeatherDeck);
            target=OffsetBombAim(plane,movingTarget,deckCenter);
        }
        float descent=levelBombing?-1.5f:Mathf.Min(-3f,plane.Course.y*35f);
        float time=NavalAirRaidMath.FallTime(Mathf.Max(1f,position.y-target.y),descent);
        if(movingTarget!=null)
            target+=NavalAirRaidMath.LevelBombOffset(world.FleetVelocity(movingTarget),movingTarget.forward,time,
                plane.BombsReleased,plane.Bombs);
        Vector2 spread=Random.insideUnitCircle*attack.Spread;
        Vector3 scatter=new Vector3(spread.x,0f,spread.y);
        Vector3 horizontalDisplacement=Vector3.ProjectOnPlane(target-position,Vector3.up)+scatter;
        Vector3 velocity=Vector3.ClampMagnitude(horizontalDisplacement/Mathf.Max(.25f,time),75f);
        velocity.y=descent;
        var visual=CreateBombVisual(plane.Loadout);
        visual.SetPositionAndRotation(position,Quaternion.LookRotation(velocity));
        bombs.Add(new Bomb{Body=visual,Position=position,Velocity=velocity,Profile=plane.Loadout,LastShip=plane.Target});
        plane.Bombs--;plane.BombsReleased++;dropped++;
        Vector3 aimLocal=plane.Target!=null?NavalAirRaidMath.BombingOffset(plane.Target.Definition,plane.Wave,plane.Pair,plane.Wing):Vector3.zero;
        Debug.Log("[NavalPrototype] Bomb released: aircraft="+plane.Body.name+" attack="+attack.Style+
            " id="+visual.GetInstanceID()+" height="+altitude.ToString("F1")+" mass_kg="+plane.Loadout.MassKg+
            " type="+plane.Loadout.Type+" remaining="+plane.Bombs+" target="+(plane.Target!=null?plane.Target.Root.name:"none")+" aim_z_m="+aimLocal.z.ToString("F1"));
    }

    private Transform CreateBombVisual(NavalBombProfile profile)
    {
        if(bombOlive==null)
        {
            bombOlive=Paint(new Color(.29f,.33f,.21f));
            bombBand=Paint(new Color(.84f,.68f,.27f));
            highExplosiveBombMaterials=new[]{bombOlive,metal,bombBand};
            armorPiercingBombMaterials=new[]{metal,smoke,marking};
        }
        bool armorPiercing=profile.Type==NavalBombType.ArmorPiercing;
        if(armorPiercing&&armorPiercingBombMesh==null)armorPiercingBombMesh=NavalBombVisual.Build(true);
        if(!armorPiercing&&highExplosiveBombMesh==null)highExplosiveBombMesh=NavalBombVisual.Build(false);
        var bomb=new GameObject(profile.MassKg+" kg "+profile.Type+" bomb");
        bomb.transform.SetParent(transform,false);
        bomb.transform.localScale=Vector3.one*NavalAirRaidMath.BombSize(profile.MassKg);
        bomb.AddComponent<MeshFilter>().sharedMesh=armorPiercing?armorPiercingBombMesh:highExplosiveBombMesh;
        var renderer=bomb.AddComponent<MeshRenderer>();
        renderer.sharedMaterials=armorPiercing?armorPiercingBombMaterials:highExplosiveBombMaterials;
        renderer.shadowCastingMode=ShadowCastingMode.Off;
        return bomb.transform;
    }
    private bool StepBomb(ref Bomb bomb,float dt)
    {
        if(bomb.Profile.Type==NavalBombType.ArmorPiercing)return StepArmorPiercingBomb(ref bomb,dt);
        Vector3 step=bomb.Velocity*dt+Vector3.down*(.5f*9.81f*dt*dt);
        bomb.Velocity+=Vector3.down*(9.81f*dt);
        float waterFraction;
        NavalHull waterHull;
        bool waterHit=TryBombWaterEntry(ref bomb,step,out waterFraction,out waterHull);
        if(TryBombImpact(ref bomb,waterHit?step*waterFraction:step))return true;
        if(waterHit)
        {
            Vector3 point=bomb.Position+step*waterFraction;
            if(waterHull==null)point.y=ocean.Height(point.x,point.z);
            DetonateBomb(ref bomb,point,Vector3.up,null,waterHull,true,"water contact");
            return true;
        }
        bomb.Position+=step;
        bomb.Body.position=bomb.Position;
        bomb.Body.rotation=Quaternion.LookRotation(bomb.Velocity);
        bomb.Age+=dt;
        return bomb.Age>12f;
    }

    private bool StepArmorPiercingBomb(ref Bomb bomb,float remaining)
    {
        int mass=bomb.Profile.MassKg;
        while(remaining>.00001f&&!bomb.StoppedInWater&&!bomb.Fuse.Expired(bomb.Age))
        {
            float elapsed=bomb.Fuse.LimitStep(bomb.Age,Mathf.Min(.04f,remaining));
            if(elapsed<=0f)break;
            NavalHull wetHull;
            float clearance=BombWaterClearance(ref bomb,bomb.Position,out wetHull);
            if(clearance<=0f&&!bomb.InWater)EnterBombWater(ref bomb,wetHull,clearance);
            else if(clearance>.015f)bomb.InWater=false;

            bool underwater=bomb.InWater;
            Vector3 initial=bomb.Velocity;
            Vector3 velocity=BombVelocity(initial,mass,elapsed,underwater);
            Vector3 step=(initial+velocity)*(.5f*elapsed);
            bool entersWater=false;
            NavalHull entryHull=null;
            if(!underwater)
            {
                float fraction;
                if(TryBombWaterEntry(ref bomb,step,out fraction,out entryHull))
                {
                    elapsed*=fraction;
                    velocity=BombVelocity(initial,mass,elapsed,false);
                    step*=fraction;
                    entersWater=true;
                }
            }

            if(underwater)step=Vector3.ClampMagnitude(step,Mathf.Max(0f,BombTravelLimit(ref bomb,wetHull)-bomb.WaterTravel));
            bomb.Velocity=velocity;
            if(TryArmorPiercingBombImpact(ref bomb,step,elapsed))return true;
            bomb.Position+=step;
            bomb.Travel+=step.magnitude;
            if(underwater)
            {
                bomb.WaterTravel+=step.magnitude;
                if(bomb.WaterTravel>=BombTravelLimit(ref bomb,wetHull)-.001f||bomb.Velocity.sqrMagnitude<1f)
                {
                    NavalHull stoppedHull;
                    float depth=BombWaterClearance(ref bomb,bomb.Position,out stoppedHull);
                    if(depth>0f)stoppedHull=null;
                    if(bomb.WaterTravel>=BombTravelLimit(ref bomb,stoppedHull)-.001f||bomb.Velocity.sqrMagnitude<1f)
                    {
                        if(!bomb.Fuse.Armed)
                        {
                            ReportSpentBomb(ref bomb,bomb.Position,stoppedHull,"water travel exhausted");
                            return true;
                        }
                        bomb.StoppedInWater=true;
                        bomb.StoppedHull=stoppedHull;
                        if(stoppedHull!=null)bomb.StoppedLocalPoint=stoppedHull.Root.InverseTransformPoint(bomb.Position);
                    }
                }
            }
            if(entersWater)
            {
                float depth=BombWaterClearance(ref bomb,bomb.Position,out entryHull);
                EnterBombWater(ref bomb,entryHull,depth);
            }
            bomb.Age+=elapsed;
            remaining-=elapsed;
        }

        if(bomb.StoppedInWater)
        {
            if(remaining>0f)bomb.Age+=bomb.Fuse.LimitStep(bomb.Age,remaining);
            if(bomb.StoppedHull!=null&&bomb.StoppedHull.Root!=null)
                bomb.Position=bomb.StoppedHull.Root.TransformPoint(bomb.StoppedLocalPoint);
        }
        bomb.Body.position=bomb.Position;
        if(bomb.Velocity.sqrMagnitude>.0001f)bomb.Body.rotation=Quaternion.LookRotation(bomb.Velocity);
        if(bomb.Fuse.Expired(bomb.Age))
        {
            DetonateArmorPiercingBomb(ref bomb,bomb.Position,Vector3.up,null,"two-second fuse");
            return true;
        }
        return !bomb.Fuse.Armed&&bomb.Age>12f;
    }

    private static Vector3 BombVelocity(Vector3 initial,int mass,float elapsed,bool underwater)
    {
        Vector3 velocity=initial+Vector3.down*((underwater?2.5f:9.81f)*elapsed);
        return underwater?velocity*NavalAirRaidMath.BombWaterDrag(mass,elapsed):velocity;
    }

    private float BombWaterClearance(ref Bomb bomb,Vector3 point,out NavalHull containingHull)
    {
        return point.y-world.ProjectileWaterLevelAt(point,bomb.LastShip,out containingHull);
    }

    private bool TryBombWaterEntry(ref Bomb bomb,Vector3 step,out float fraction,out NavalHull containingHull)
    {
        fraction=0f;
        if(BombWaterClearance(ref bomb,bomb.Position,out containingHull)<=0f)return true;
        if(BombWaterClearance(ref bomb,bomb.Position+step,out containingHull)>0f)return false;
        float low=0f,high=1f;
        for(int i=0;i<8;i++)
        {
            NavalHull candidate;
            float middle=(low+high)*.5f;
            if(BombWaterClearance(ref bomb,bomb.Position+step*middle,out candidate)>0f)low=middle;
            else{high=middle;containingHull=candidate;}
        }
        fraction=high;
        return true;
    }

    private float BombTravelLimit(ref Bomb bomb,NavalHull wetHull)
    {
        if(wetHull!=null&&bomb.FirstFloodedHull==null)
        {
            bomb.FirstFloodedHull=wetHull;
            bomb.WaterTravelAtHoldEntry=bomb.WaterTravel;
            Debug.Log("[NavalPrototype] AP bomb reached flooded hold: id="+bomb.Body.GetInstanceID()+
                " ship="+wetHull.Root.name+" previous_water_travel_m="+bomb.WaterTravel.ToString("F2")+
                " armed="+bomb.Fuse.Armed);
        }
        return NavalAirRaidMath.BombWaterTravel(bomb.Profile.MassKg,bomb.WaterTravelAtHoldEntry,
            wetHull!=null&&wetHull==bomb.FirstFloodedHull);
    }

    private void EnterBombWater(ref Bomb bomb,NavalHull wetHull,float clearance)
    {
        bomb.InWater=true;
        bomb.HasEnteredWater=true;
        bomb.Velocity*=NavalProjectileWaterMath.EntrySpeedScale;
        if(wetHull==null)NavalWaterSplash.Create(transform,bomb.Position-Vector3.up*clearance,ocean);
        else NavalShotPuff.Create(transform,bomb.Position,Vector3.up*.9f,splash,.42f,.38f);
        Debug.Log("[NavalPrototype] AP bomb entered water: id="+bomb.Body.GetInstanceID()+" open_sea="+(wetHull==null)+
            " ship="+(wetHull!=null?wetHull.Root.name:"none")+" speed_mps="+bomb.Velocity.magnitude.ToString("F1")+" armed="+bomb.Fuse.Armed);
    }

    private bool AircraftImpact(Aircraft plane,Vector3 position,Vector3 step)
    {
        int mask=PhysicsManager.GetEnvironmentLayerMask();
        if(!Physics.CheckSphere(position,plane.ContactRadius+step.magnitude,mask,QueryTriggerInteraction.Ignore))return false;
        foreach(var part in plane.Parts){
            if(part.Health<=0)continue;
            Vector3 centre=position+plane.Body.rotation*part.Bounds.center;
            // A rotating wing may already overlap the deck before its translation sweep.
            int contacts=NavalOverlapQueries.Box(centre,part.Bounds.extents,plane.Body.rotation,mask,ref aircraftContacts);
            for(int i=0;i<contacts;i++){
                var shape=aircraftContacts[i];if(shape==null)continue;
                Vector3 point=shape.ClosestPoint(centre);
                var cell=NavalVoxelHit.Resolve(shape,point);
                if(cell==null||cell.Owner==null||cell.Owner.SimulationRetired)continue;
                Vector3 normal=centre-point;if(normal.sqrMagnitude<.00001f)normal=Vector3.up;else normal.Normalize();
                CrashImpact(point,normal,cell,plane.Body.GetInstanceID());return true;
            }
            if(TryCrashImpact(centre,step,part.Bounds.extents,plane.Body.rotation,plane.Body.GetInstanceID()))return true;
        }
        return false;
    }
    private static readonly NavalBombProfile CrashBlast=NavalAviationLoadouts.Bomb(50,NavalBombType.HighExplosive);
    private readonly RaycastHit[] fragmentHits=new RaycastHit[48];

    private bool TryCrashImpact(Vector3 position,Vector3 step,Vector3 halfExtents,Quaternion orientation,int attackId)
    {
        RaycastHit hit;
        NavalHullVoxel cell;
        if(!FindImpact(position,step,halfExtents,orientation,out hit,out cell))return false;
        CrashImpact(hit.point,hit.normal,cell,attackId);
        return true;
    }

    private bool FindImpact(Vector3 position,Vector3 step,Vector3 halfExtents,Quaternion orientation,
        out RaycastHit selected,out NavalHullVoxel cell)
    {
        selected=default(RaycastHit);cell=null;
        float length=step.magnitude;
        if(length<.001f)return false;
        Vector3 direction=step/length;
        int count;
        var buffer=CastImpact(position,direction,length,halfExtents,orientation,out count);
        float closest=float.PositiveInfinity;
        for(int i=0;i<count;i++)
        {
            var hit=buffer[i];
            NavalHullVoxel voxel;
            if(hit.distance>=closest||!ResolveImpact(hit,position,out voxel))continue;
            selected=hit;closest=hit.distance;cell=voxel;
        }
        return selected.collider!=null;
    }

    private RaycastHit[] CastImpact(Vector3 position,Vector3 direction,float length,Vector3 halfExtents,
        Quaternion orientation,out int count)
    {
        int mask=PhysicsManager.GetEnvironmentLayerMask();
        bool box=halfExtents.sqrMagnitude>0f;
        count=box?Physics.BoxCastNonAlloc(position,halfExtents,direction,bombHits,orientation,length,mask,QueryTriggerInteraction.Ignore):
            Physics.RaycastNonAlloc(position,direction,bombHits,length,mask,QueryTriggerInteraction.Ignore);
        if(count<bombHits.Length)return bombHits;
        var all=box?Physics.BoxCastAll(position,halfExtents,direction,orientation,length,mask,QueryTriggerInteraction.Ignore):
            Physics.RaycastAll(position,direction,length,mask,QueryTriggerInteraction.Ignore);
        count=all.Length;
        return all;
    }

    private static bool ResolveImpact(RaycastHit hit,Vector3 start,out NavalHullVoxel voxel)
    {
        voxel=null;
        if(hit.collider==null||!hit.collider.enabled)return false;
        voxel=NavalVoxelHit.Resolve(hit.collider,hit.point);
        if(voxel==null)voxel=NavalVoxelHit.Resolve(hit.collider,hit.collider.ClosestPoint(start));
        if(voxel!=null)return !voxel.Missing&&(voxel.Owner==null||!voxel.Owner.SimulationRetired);
        return hit.collider.GetComponent<NavalMergedCollider>()==null&&hit.collider.GetComponent<NavalCargoProxy>()==null&&
            hit.collider.GetComponent<NavalHullVoxel>()==null;
    }

    private bool TryBombImpact(ref Bomb bomb,Vector3 step)
    {
        RaycastHit hit;
        NavalHullVoxel entry;
        if(!FindImpact(bomb.Position,step,Vector3.zero,Quaternion.identity,out hit,out entry))return false;
        NavalHull containingHull;
        bool wet=BombWaterClearance(ref bomb,hit.point,out containingHull)<=0f;
        DetonateBomb(ref bomb,hit.point,hit.normal.sqrMagnitude>.0001f?hit.normal:Vector3.up,entry,containingHull,wet,"obstruction");
        return true;
    }

    private bool TryArmorPiercingBombImpact(ref Bomb bomb,Vector3 step,float elapsed)
    {
        float length=step.magnitude;
        if(length<.001f)return false;
        Vector3 direction=step/length;
        float radius=.13f*NavalAirRaidMath.BombSize(bomb.Profile.MassKg);
        int mask=PhysicsManager.GetEnvironmentLayerMask();
        float offset=0f;
        while(offset<length)
        {
            Vector3 start=bomb.Position+direction*offset;
            int count=Physics.SphereCastNonAlloc(start,radius,direction,bombHits,length-offset,mask,QueryTriggerInteraction.Ignore);
            var hits=bombHits;
            if(count==hits.Length)
            {
                hits=Physics.SphereCastAll(start,radius,direction,length-offset,mask,QueryTriggerInteraction.Ignore);
                count=hits.Length;
            }
            if(count>1)System.Array.Sort(hits,0,count,impactOrder);
            bool recast=false;
            for(int i=0;i<count;i++)
            {
                var hit=hits[i];
                Vector3 center=start+direction*hit.distance;
                if(hit.collider==null||!hit.collider.enabled)continue;
                Vector3 point=hit.distance>.0001f?hit.point:hit.collider.ClosestPoint(center);
                NavalHullVoxel cell=NavalVoxelHit.Resolve(hit.collider,point);
                if(cell==null)
                {
                    point=hit.collider.ClosestPoint(center);
                    cell=NavalVoxelHit.Resolve(hit.collider,point);
                    if(cell==null&&(hit.collider.GetComponent<NavalMergedCollider>()!=null||
                        hit.collider.GetComponent<NavalCargoProxy>()!=null||hit.collider.GetComponent<NavalHullVoxel>()!=null))continue;
                }
                if(cell!=null&&(cell==bomb.LastPenetrated||cell.Owner!=null&&cell.Owner.SimulationRetired))continue;
                Vector3 normal=hit.normal.sqrMagnitude>.0001f?hit.normal:-direction;
                float distance=offset+hit.distance;
                if(ResolveArmorPiercingContact(ref bomb,cell,point,normal,direction,bomb.Travel+distance,
                    bomb.Age+elapsed*(distance/length)))return true;
                // Opening a hole in a merged shape restores its source cells.
                // Requery only the rest of this sweep after that topology change.
                if(!hit.collider.enabled&&cell!=null&&hit.collider!=cell.PhysicsCollider)
                {
                    offset=distance+.005f;
                    recast=true;
                    break;
                }
            }
            if(!recast)break;
        }
        return false;
    }

    private bool ResolveArmorPiercingContact(ref Bomb bomb,NavalHullVoxel cell,Vector3 point,Vector3 normal,
        Vector3 direction,float travel,float age)
    {
        var ship=cell!=null?cell.Owner:null;
        bool outerShell=cell!=null&&cell.HydraulicShell&&!cell.InternalBarrier;
        Transform roof=cell!=null&&cell.CapitalTurretRoof?cell.transform.parent:null;
        bool continuingRoof=false;
        if(bomb.Fuse.Armed)
        {
            var entry=bomb.ArmingContact;
            float planeDistance=Mathf.Abs(Vector3.Dot(point-entry.Point,entry.Normal));
            float sinceEntry=travel-entry.Travel;
            if(ship==entry.Ship&&NavalAirBombFuse.IsEntrySeam(entry.OuterShell,outerShell,planeDistance,sinceEntry))return false;
            continuingRoof=NavalAirBombFuse.IsContinuedRoofPenetration(roof!=null&&roof==entry.TurretRoof,planeDistance,sinceEntry);
            if(!continuingRoof)
            {
                DetonateArmorPiercingBomb(ref bomb,point,normal,cell,"obstruction");
                return true;
            }
            normal=entry.Normal;
        }
        if(ship==null)return true;
        bomb.LastShip=ship;
        if(!bomb.HitShip){impacts++;bomb.HitShip=true;}

        var material=NavalShellFuse.ContactMaterial(cell.Armored,cell.Metallic,cell.RepairableEquipment);
        float cosine=Vector3.Dot(-direction,normal);
        float power=NavalArmorMath.AngledPower(bomb.Profile.ArmorWear,cosine);
        if(bomb.HasEnteredWater)
        {
            float wetDistance=bomb.WaterTravel+(bomb.InWater?Mathf.Max(0f,travel-bomb.Travel):0f);
            power*=NavalAirRaidMath.BombWaterPenetration(bomb.Profile.MassKg,wetDistance);
        }
        if(cell.Armored&&ship.Definition.CapitalShip)power/=1.6f;
        float wear=cell.CannonWear;
        float residual=NavalArmorMath.ResidualAfterWear(power,wear,material);
        bool ricochet=NavalArmorMath.Ricochets(cell.Armored,cosine,power);
        bool perforates=!ricochet&&residual>.05f;
        Vector3 local=ship.Root.InverseTransformPoint(point);
        float bore=perforates?NavalAirRaidMath.BombBore(bomb.Profile.Radius):0f;
        // Aim the narrow entry damage into the impacted cell; the cast's surface
        // contact can be outside the blast radius of adjacent cells' centres.
        Vector3 damagePoint=Vector3.Lerp(point,cell.transform.position,.35f);
        int removed=ship.Damage(ship.Root.InverseTransformPoint(damagePoint),bore,true,cell,
            bomb.Profile.Damage*.45f,ricochet?NavalArmorMath.RicochetWear(power,wear):power);
        int id=bomb.Body.GetInstanceID();
        if(!perforates||!cell.Missing)
        {
            if(continuingRoof)
            {
                DetonateArmorPiercingBomb(ref bomb,point,normal,cell,"turret roof stopped penetration");
                return true;
            }
            Debug.Log("[NavalPrototype] AP bomb stopped unarmed: id="+id+" ship="+ship.Root.name+
                " material="+material+" local="+local+" entry_voxels_removed="+removed+
                " ricochet="+ricochet+" residual="+residual.ToString("F2")+(roof!=null?" turret_roof="+roof.name:""));
            if(bomb.InWater)
            {
                NavalHull wetHull;
                BombWaterClearance(ref bomb,point,out wetHull);
                ReportSpentBomb(ref bomb,point,wetHull,"plate stopped bomb");
            }
            return true;
        }

        NavalAudio.Play(material==NavalPenetrationMaterial.Wood?NavalSound.HullImpact:NavalSound.ArmorImpact,point);
        NavalShotPuff.Create(transform,point,normal*2f,smoke,.4f,Mathf.Max(.4f,bore));
        Debug.Log("[NavalPrototype] AP bomb perforated: id="+id+" ship="+ship.Root.name+" material="+material+
            " local="+local+" entry_voxels_removed="+removed+(roof!=null?" turret_roof="+roof.name:""));
        var contact=new BombContact{Ship=ship,Point=point,Normal=normal,Travel=travel,OuterShell=outerShell,TurretRoof=roof};
        var first=bomb.FirstMetal;
        bool separateMetal=first.Ship!=null&&(first.Ship!=ship||NavalShellFuse.SeparateMetal(
            Mathf.Abs(Vector3.Dot(point-first.Point,first.Normal)),travel-first.Travel,first.OuterShell&&outerShell));
        if(bomb.Fuse.TryArm(material,residual,separateMetal,age))
        {
            bomb.ArmingContact=contact;
            Debug.Log("[NavalPrototype] AP bomb fuse armed: id="+id+" ship="+ship.Root.name+" mass_kg="+bomb.Profile.MassKg+
                " material="+material+" fuse_seconds="+NavalShellFuse.Seconds);
        }
        else if(first.Ship==null&&material!=NavalPenetrationMaterial.Wood)
            bomb.FirstMetal=contact;
        bomb.LastPenetrated=cell;
        bomb.Velocity*=NavalArmorMath.ExitVelocityFactor(power,residual,material);
        return false;
    }

    private void DetonateArmorPiercingBomb(ref Bomb bomb,Vector3 point,Vector3 normal,NavalHullVoxel obstacle,string cause)
    {
        NavalHull containingHull;
        bool wet=BombWaterClearance(ref bomb,point,out containingHull)<=0f;
        DetonateBomb(ref bomb,point,normal,obstacle,containingHull,wet,cause);
    }

    private void DetonateBomb(ref Bomb bomb,Vector3 point,Vector3 normal,NavalHullVoxel obstacle,
        NavalHull containingHull,bool wet,string cause)
    {
        var ship=obstacle!=null&&obstacle.Owner!=null?obstacle.Owner:containingHull;
        bool armorPiercing=bomb.Profile.Type==NavalBombType.ArmorPiercing;
        if(ship==null&&armorPiercing)ship=bomb.ArmingContact.Ship;
        if(ship!=null&&ship.Root==null)ship=null;
        int removed=0;
        if(ship!=null&&!ship.SimulationRetired)
        {
            if(!bomb.HitShip){impacts++;bomb.HitShip=true;}
            NavalHullVoxel direct=obstacle!=null&&obstacle.Owner==ship?obstacle:null;
            removed=ship.Damage(ship.Root.InverseTransformPoint(point),bomb.Profile.Radius,true,direct,
                bomb.Profile.Damage,bomb.Profile.ArmorWear*(armorPiercing?.60f:1f),true);
        }
        bool floodedHold=wet&&containingHull!=null;
        float depth=armorPiercing?Vector3.Distance(point,bomb.ArmingContact.Point):0f;
        Debug.Log("[NavalPrototype] Bomb impact: type="+bomb.Profile.Type+" mass_kg="+bomb.Profile.MassKg+
            " id="+bomb.Body.GetInstanceID()+" ship="+(ship==null?"none":ship.Root.name)+" cause="+cause+
            " medium="+(floodedHold?"flooded_hold":wet?"open_water":"air")+" detonation_depth_m="+depth.ToString("F2")+
            " local="+(ship==null?point:ship.Root.InverseTransformPoint(point))+" internal_voxels_removed="+removed);
        BombEffect(point,wet,bomb.Profile,floodedHold);
        BombFragments(point,normal,bomb.Profile.Fragments,bomb.Body.GetInstanceID());
    }

    private void ReportSpentBomb(ref Bomb bomb,Vector3 point,NavalHull wetHull,string cause)
    {
        if(wetHull!=null)
        {
            NavalAudio.Play(NavalSound.HullImpact,point);
            for(int i=0;i<4;i++)NavalShotPuff.Create(transform,point,Vector3.up+Random.insideUnitSphere*.65f,splash,.42f,.18f);
        }
        Debug.Log("[NavalPrototype] AP bomb inert underwater: id="+bomb.Body.GetInstanceID()+" ship="+
            (wetHull!=null?wetHull.Root.name:"none")+" cause="+cause+" travel_m="+bomb.WaterTravel.ToString("F2"));
    }

    private void CrashImpact(Vector3 point,Vector3 normal,NavalHullVoxel cell,int attackId)
    {
        if(cell!=null&&cell.Owner!=null&&!cell.Owner.SimulationRetired)
        {
            // The wreck can damage exposed fittings. Its collision and debris
            // only mark intact armour, even when the plate is already worn.
            cell.Owner.Damage(cell.Owner.Root.InverseTransformPoint(point),CrashBlast.Radius,true,cell,CrashBlast.Damage,0f);
            Debug.Log("[NavalPrototype] Aircraft crash impact: ship="+cell.Owner.Root.name+" armored_contact="+cell.Armored);
        }
        BombEffect(point,false,CrashBlast);
        BombFragments(point,normal,CrashBlast.Fragments,attackId,damageArmor:false);
    }

    private void BombFragments(Vector3 point,Vector3 surfaceNormal,int count,int attackId,bool damageArmor=true)
    {
        int mask=PhysicsManager.GetEnvironmentLayerMask();
        Vector3 origin=point+surfaceNormal*.12f;
        for(int i=0;i<count;i++)
        {
            Vector3 direction=Random.onUnitSphere;
            if(Vector3.Dot(direction,surfaceNormal)<0f)direction=-direction;
            float distance=Random.Range(12f,32f);
            RaycastHit hit;
            if(Physics.Raycast(origin,direction,out hit,distance,mask,QueryTriggerInteraction.Ignore))
            {
                distance=hit.distance;
                var cell=NavalVoxelHit.Resolve(hit.collider,hit.point);
                if(cell!=null&&cell.Owner!=null&&!cell.Owner.SimulationRetired&&!cell.Missing&&(damageArmor||!cell.Armored))
                    cell.Owner.Damage(cell.Owner.Root.InverseTransformPoint(hit.point),0f,true,cell,.55f,.22f);
            }
            // Find the closest living crew contact without allocating or sorting per fragment.
            var crewHits=fragmentHits;
            int contacts=Physics.RaycastNonAlloc(origin,direction,crewHits,distance,~0,QueryTriggerInteraction.Collide);
            if(contacts==crewHits.Length)
            {
                crewHits=Physics.RaycastAll(origin,direction,distance,~0,QueryTriggerInteraction.Collide);
                contacts=crewHits.Length;
            }
            BaseBodyPart closestBody=null;
            Vector3 contactPoint=Vector3.zero;
            for(int j=0;j<contacts;j++)
            {
                var contact=crewHits[j];
                if(contact.collider==null||contact.distance>distance)continue;
                var body=contact.collider.GetComponentInParent<BaseBodyPart>();
                var actor=body!=null?body.GetOwner():null;
                if(actor==null||!actor.IsAlive()||actor.IsImmuneToDamage()||!body.CanBeDamaged)continue;
                closestBody=body;contactPoint=contact.point;distance=contact.distance;
            }
            if(closestBody!=null)
                closestBody.TryStabVolume(contactPoint-direction*.35f,contactPoint+direction*.25f,
                    attackId,12,null,FireType.None,false,DamageSourceType.None,false);
            EmitTrace(origin,origin+direction*distance,false,160f);
        }
    }

    private void BombEffect(Vector3 point,bool water,NavalBombProfile bomb,bool floodedHold=false)
    {
        NavalAudio.Play(water ? NavalSound.TorpedoImpact : NavalSound.Bomb, point);
        float scale=bomb.EffectSize;
        if(floodedHold)
        {
            NavalShotPuff.Create(transform,point,Vector3.up,flash,.22f,1.8f*scale);
            for(int i=0;i<12;i++)
            {
                Vector3 scatter=Random.insideUnitSphere;
                NavalShotPuff.Create(transform,point+scatter*.35f,scatter*(3.5f*scale)+Vector3.up*2f,
                    splash,.65f,.74f*scale);
            }
            return;
        }
        if(!water)NavalShotPuff.Create(transform,point+Vector3.up*.5f,Vector3.up*3f,flash,.23f,4.6f*scale);
        int count=water?16:12;
        for(int i=0;i<count;i++)
        {
            Vector3 scatter=Random.insideUnitSphere;
            if(water)
            {
                scatter.y=0f;
                NavalShotPuff.Create(transform,point+scatter*(1.65f*scale),scatter*5f+Vector3.up*(Random.Range(6f,16f)*scale),
                    splash,Random.Range(.55f,1.1f),Random.Range(.55f,1.55f)*scale);
            }
            else NavalShotPuff.Create(transform,point+scatter*(1.3f*scale),scatter*3f+Vector3.up*(Random.Range(7f,10f)*scale),
                i<5?flash:smoke,i<5?.35f:6f,(i<5?1.25f:1.5f)*scale);
        }
    }
    internal bool AimAtAircraft(Transform ship,Vector3 muzzle,float baseYaw,out Vector3 aim,out float range,float weaponRange=AARange,float leadFraction=1f)
    {
        aim=Vector3.zero;float best=weaponRange*weaponRange;
        foreach(var plane in aircraft)
        {
            if(plane.Health<=0||plane.Crashing)continue;
            float distance=(plane.Body.position-muzzle).sqrMagnitude;
            if(distance>=best)continue;
            Vector3 speed=AircraftVelocity(plane),predicted=plane.Body.position;
            for(int i=0;i<2;i++)predicted=plane.Body.position+speed*(Vector3.Distance(predicted,muzzle)*leadFraction/BulletSpeed);
            Vector3 local=ship.InverseTransformDirection(predicted-muzzle);
            float yaw=Mathf.Atan2(local.x,local.z)*Mathf.Rad2Deg;
            float pitch=Mathf.Atan2(local.y,new Vector2(local.x,local.z).magnitude)*Mathf.Rad2Deg;
            if(Mathf.Abs(Mathf.DeltaAngle(baseYaw,yaw))>115f||pitch< -8f||pitch>85f)continue;
            best=distance;aim=predicted;
        }
        bool acquired=best<weaponRange*weaponRange;
        range=acquired?Vector3.Distance(aim,muzzle):weaponRange;return acquired;
    }
    internal void FireHeavyAA(Vector3 muzzle,Vector3 direction,float setRange)
    {
        shots++;
        RaycastHit hit;
        if(Physics.Raycast(muzzle,direction,out hit,setRange,PhysicsManager.GetEnvironmentLayerMask(),QueryTriggerInteraction.Ignore))
        {
            EmitTrace(muzzle,hit.point,true);
            return;
        }
        Vector3 burst=muzzle+direction*setRange;
        EmitTrace(muzzle,burst,true);
        flakBursts.Add(new FlakBurst{Position=burst,At=Time.time+setRange/BulletSpeed});
    }

    private void ExplodeFlak(Vector3 burst)
    {
        NavalShotPuff.Create(transform,burst,Vector3.up*1.5f,smoke,1.3f,3.8f);
        const float radius=16f;
        Aircraft victim=null;PlanePart nearest=null;float best=radius*radius;
        foreach(var plane in aircraft)
        {
            if(plane.Health<=0||plane.Crashing||(plane.Body.position-burst).sqrMagnitude>900f)continue;
            foreach(var part in plane.Parts)
            {
                if(part.Health<=0)continue;
                float distance=(part.Pose.position-burst).sqrMagnitude;
                if(distance>=best)continue;
                best=distance;victim=plane;nearest=part;
            }
        }
        if(victim!=null){hits++;DamageAircraft(victim,nearest);}
    }

    internal void FireAA(Vector3 muzzle,Vector3 direction,float range=AARange)
    {
        shots++;
        // Start outside the gun assembly. The ship still blocks fire through its deck or bridge.
        RaycastHit hit;
        if(Physics.Raycast(muzzle,direction,out hit,range,PhysicsManager.GetEnvironmentLayerMask(),QueryTriggerInteraction.Ignore))
            range=hit.distance;
        Aircraft target=null;PlanePart targetPart=null;float nearest=range;
        foreach(var plane in aircraft)
        {
            if(plane.Health<=0||plane.Crashing)continue;
            float distance;
            PlanePart part=AircraftHit(plane,muzzle,direction,nearest,out distance);
            if(part==null)continue;
            target=plane;targetPart=part;nearest=distance;
        }
        if(target!=null){hits++;DamageAircraft(target,targetPart);}
        EmitTrace(muzzle,muzzle+direction*nearest,true);
    }
    private Trace CreateTrace(bool machineGun)
    {
        if(nativeSpark==null)
        {
            var manager=Singleton<ProjectileManager>.Instance;
            var pool=manager!=null?manager.MortarExplosionShrapnelPool:null;
            if(pool!=null)nativeSpark=pool.Prefab!=null?pool.Prefab:
                pool.PooledObjectPrefab!=null?pool.PooledObjectPrefab.transform:null;
        }
        if(machineGun&&nativeBullet==null)
        {
            var manager=Singleton<ProjectileManager>.Instance;
            var pool=manager!=null?manager.SpidertronBulletPool:null;
            if(pool!=null)nativeBullet=pool.Prefab!=null?pool.Prefab:
                pool.PooledObjectPrefab!=null?pool.PooledObjectPrefab.transform:null;
        }
        Transform sourceVisual=machineGun&&nativeBullet!=null?nativeBullet:nativeSpark;
        var root=new GameObject("Spidertron projectile visual").transform;
        root.SetParent(transform,false);
        TrailRenderer trail=null;
        if(sourceVisual!=null)
        {
            foreach(var filter in sourceVisual.GetComponentsInChildren<MeshFilter>(true))
            {
                var renderer=filter.GetComponent<MeshRenderer>();
                if(renderer==null||filter.sharedMesh==null)continue;
                var part=new GameObject("Native shrapnel mesh").transform;
                part.SetParent(root,false);
                part.localPosition=sourceVisual.InverseTransformPoint(filter.transform.position);
                part.localRotation=Quaternion.Inverse(sourceVisual.rotation)*filter.transform.rotation;
                part.localScale=filter.transform.lossyScale;
                part.gameObject.AddComponent<MeshFilter>().sharedMesh=filter.sharedMesh;
                var copy=part.gameObject.AddComponent<MeshRenderer>();
                copy.sharedMaterials=renderer.sharedMaterials;copy.shadowCastingMode=ShadowCastingMode.Off;
            }
            var source=sourceVisual.GetComponentInChildren<TrailRenderer>(true);
            if(source!=null)
            {
                trail=root.gameObject.AddComponent<TrailRenderer>();
                trail.sharedMaterials=source.sharedMaterials;
                trail.colorGradient=source.colorGradient;trail.widthCurve=source.widthCurve;
                trail.widthMultiplier=source.widthMultiplier;
                trail.time=Mathf.Min(source.time,.012f);trail.minVertexDistance=.12f;
                trail.shadowCastingMode=ShadowCastingMode.Off;
            }
        }
        Part(root,"Neon red spark",Vector3.zero,new Vector3(.23f,.23f,.62f),red);
        Part(root,"Hot spark core",new Vector3(0f,0f,.28f),new Vector3(.12f,.12f,.25f),sparkCore);
        root.gameObject.SetActive(false);
        return new Trace{Body=root,Trail=trail,MachineGun=machineGun};
    }
    private void EmitTrace(Vector3 start,Vector3 end,bool machineGun=false,float speed=BulletSpeed)
    {
        Trace trace=null;
        foreach(var entry in traces)if(entry.Until<=Time.time&&entry.MachineGun==machineGun){trace=entry;break;}
        if(trace==null)
        {
            if(traces.Count>=96)return;
            trace=CreateTrace(machineGun);traces.Add(trace);
        }
        Vector3 delta=end-start;
        if(delta.sqrMagnitude<.0001f)return;
        trace.Start=start;trace.Direction=delta.normalized;trace.Length=delta.magnitude;
        trace.Speed=speed;trace.StartAt=Time.time;trace.Until=Time.time+trace.Length/speed+.025f;
        trace.Body.SetPositionAndRotation(start,Quaternion.LookRotation(trace.Direction));
        trace.Body.gameObject.SetActive(true);
        if(trace.Trail!=null)trace.Trail.Clear();
    }

    private bool StepCrash(Aircraft plane,float dt)
    {
        Vector3 position=plane.Body.position;
        Vector3 step=NavalAircraftCrashMath.CrashStep(ref plane.CrashVelocity,dt);
        plane.CrashAge+=dt;
        if(AircraftImpact(plane,position,step))return true;
        position+=step;
        plane.Body.position=position;
        Quaternion nose=Quaternion.LookRotation(plane.CrashVelocity,Vector3.up);
        float roll=plane.CrashAge*85f*Mathf.Clamp01(plane.CrashAge/.8f);
        Quaternion falling=nose*Quaternion.Euler(0f,0f,roll);
        plane.Body.rotation=Quaternion.RotateTowards(plane.Body.rotation,falling,115f*dt);
        if(position.y<=ocean.Height(position.x,position.z)){BombEffect(position,true,CrashBlast);return true;}
        return false;
    }
    private void EmitAircraftSmoke(Aircraft plane)
    {
        if(Time.time<plane.SmokeAt)return;
        bool engineDamage=plane.EngineHealth<plane.Flight.MaxEngineHealth;
        if(!plane.Crashing&&!engineDamage&&plane.Health>plane.Flight.Durability.HitPoints*.45f)return;
        Vector3 origin=plane.Body.position-plane.Body.forward*2.4f;
        if(engineDamage&&!plane.Crashing)
        {
            int intactEngineHealth=plane.Flight.Durability.PartHitPoints(NavalAircraftPartKind.Engine);
            foreach(var engine in plane.Engines)
                if(engine.Cowling.Health<intactEngineHealth){origin=engine.Cowling.Pose.position;break;}
        }
        plane.SmokeAt=Time.time+(plane.Crashing?.08f:.16f);
        NavalShotPuff.Create(transform,origin,Vector3.up*1.1f-plane.Body.forward*2f,
            smoke,1.7f,plane.Crashing?1.9f:1.15f);
    }

    private void LateUpdate()
    {
        if(world==null||!world.SimulationActive)return;
        if(world.ConvoyAirSupport&&world.ConvoyBattleFinished){if(!finished)Finish(!flagship.Sunk);return;}
        using(NavalPerformance.Measure(NavalPerfArea.AirRaid))Tick();
    }
    private void Tick()
    {
        foreach(var trace in traces)
        {
            if(!trace.Body.gameObject.activeSelf)continue;
            if(Time.time>=trace.Until){trace.Body.gameObject.SetActive(false);continue;}
            float travel=(Time.time-trace.StartAt)*trace.Speed;
            trace.Body.position=trace.Start+trace.Direction*Mathf.Min(travel,trace.Length);
        }
        if(finished)return;
        for(int i=flakBursts.Count-1;i>=0;i--)
        {
            var burst=flakBursts[i];if(Time.time<burst.At)continue;
            flakBursts.RemoveAt(i);ExplodeFlak(burst.Position);
        }
        float dt=NavalAircraftDebrisMath.Elapsed(Time.deltaTime);
        for(int i=bombs.Count-1;i>=0;i--)
        {
            Bomb bomb=bombs[i];
            if(StepBomb(ref bomb,dt)){Destroy(bomb.Body.gameObject);bombs.RemoveAt(i);}else bombs[i]=bomb;
        }
        for(int i=aircraft.Count-1;i>=0;i--)
        {
            var plane=aircraft[i];
            if(plane.Health<=0&&!plane.Crashing)
            {
                plane.Crashing=true;downed++;
                plane.CrashVelocity=NavalAircraftCrashMath.StartCrash(plane.FlightVelocity,plane.Course,
                    plane.AttackForward,plane.CruiseSpeed);
                Debug.Log("[NavalPrototype] Aircraft shot down: "+plane.Body.name+" tail_controls="+plane.TailControls+" inherited_velocity="+plane.CrashVelocity);
            }
            EmitAircraftSmoke(plane);
            if(plane.Crashing)
            {
                float remaining=Mathf.Max(0f,Time.deltaTime);bool impacted=false;
                while(remaining>0f){float stepTime=Mathf.Min(.05f,remaining);remaining-=stepTime;
                    if(StepCrash(plane,stepTime)){impacted=true;break;}}
                if(!impacted)continue;
            }
            else
            {
                Vector3 before=plane.Body.position;Fly(plane,dt);
                if(AircraftImpact(plane,before,plane.Body.position-before)){DestroyAircraft(plane);aircraft.RemoveAt(i);continue;}
                if(!plane.Leaving||((plane.Body.position-plane.Exit).sqrMagnitude>45f*45f&&plane.Age<120f))continue;
            }
            DestroyAircraft(plane);aircraft.RemoveAt(i);
        }
        if(flagship.Sunk){Finish(false);return;}
        if(aircraft.Count>0||bombs.Count>0)return;
        if(wave>=plannedWaves){Finish(true);return;}
        pause-=dt;
        if(pause<=0f)
        {
            firstWaveInAttack=wave+1;
            int count=NavalAirRaidMath.WavesToLaunch(world.BismarckTrial,wave,plannedWaves);
            for(int i=0;i<count;i++)SpawnWave();
            pause=20f;
        }
    }
    private void Finish(bool success)
    {
        finished=true;won=success;
        foreach(var plane in aircraft)DestroyAircraft(plane);aircraft.Clear();
        foreach(var bomb in bombs)Destroy(bomb.Body.gameObject);bombs.Clear();
        int lost=0,dead=0;world.AirRaidLosses(out lost,out dead);
        summary="\u0421\u0431\u0438\u0442\u043e "+downed+" \u00b7 \u0411\u043e\u043c\u0431\u044b "+impacts+"/"+dropped+" \u00b7 \u0422\u043e\u0447\u043d\u043e\u0441\u0442\u044c \u041f\u0412\u041e "+(shots>0?(100f*hits/shots).ToString("F1")+"%":"\u2014")+
            "\n\u041f\u043e\u0442\u0435\u0440\u044f\u043d\u043e \u043a\u043e\u0440\u0430\u0431\u043b\u0435\u0439 "+lost+" \u00b7 \u041f\u043e\u0433\u0438\u0431\u043b\u043e \u043c\u0430\u0442\u0440\u043e\u0441\u043e\u0432 "+dead;
        Debug.Log("[NavalPrototype] Air raid result: "+won+" | "+summary.Replace('\n',' '));
    }
    private string FormationContact(Aircraft plane)
    {
        Vector3 delta=plane.Body.position-flagship.Root.position;
        int bearing=Mathf.RoundToInt(Mathf.Repeat(Mathf.Atan2(delta.x,delta.z)*Mathf.Rad2Deg,360f))%360;
        string formation=plane.Type==NavalAircraftType.Bomber?"Бомбардировщики":
            plane.Type==NavalAircraftType.Attacker?"Штурмовики":"Бипланы";
        return formation+" · Азимут "+bearing+"°";
    }

    public void Draw()
    {
        bool paired=world.BismarckTrial;
        string contacts="";
        if(aircraft.Count>0)
        {
            if(paired)
            {
                int reported=0;
                foreach(var plane in aircraft)
                {
                    if(plane.Wave==reported)continue;
                    reported=plane.Wave;
                    contacts+="\nВолна "+plane.Wave+" · "+FormationContact(plane);
                }
            }
            else contacts=" · "+FormationContact(aircraft[0]);
        }
        string progress=paired&&firstWaveInAttack>0&&firstWaveInAttack<wave?
            "Волны "+firstWaveInAttack+"–"+wave:"Волна "+wave;
        string next=paired?" · Следующие через ":" · Следующая через ";
        string status=finished?(paired?(won?"Авианалёт отбит":"Авианалёт завершён"):(won?"Миссия выполнена":"Миссия провалена"))+"\n"+summary:
            progress+"/"+plannedWaves+" · Самолёты в воздухе "+aircraft.Count+contacts+
            (aircraft.Count==0&&bombs.Count==0?next+Mathf.CeilToInt(pause)+" с":"")+(paired?"":"\nЗащитите дредноут · F5 — заново");
        float width=Mathf.Min(620f,Screen.width-24f);
        float height=finished?79f:paired?(aircraft.Count>0?76f:44f):63f;
        GUI.Box(new Rect((Screen.width-width)*.5f,62f,width,height),(paired?"Авианалёт на «Бисмарк»":"Авианалёт на конвой")+"\n"+status);
    }
    private void OnDestroy()
    {
        foreach(var plane in aircraft)foreach(var batch in plane.Batches)if(batch.Mesh!=null)Destroy(batch.Mesh);
        if(highExplosiveBombMesh!=null)Destroy(highExplosiveBombMesh);
        if(armorPiercingBombMesh!=null)Destroy(armorPiercingBombMesh);
        foreach(var material in new[]{canvas,frame,metal,red,splash,marking,flash,smoke,sparkCore,bombOlive,bombBand})
            if(material!=null)Destroy(material);
    }
}
