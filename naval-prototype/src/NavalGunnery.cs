using UnityEngine;
using System.Collections.Generic;

public partial class NavalStations
{
    private static readonly NavalShipRegistry<Transform,NavalStations> ships=new NavalShipRegistry<Transform,NavalStations>();
    public static NavalStations ForShip(Transform ship)
    {NavalStations controls;return ship!=null&&ships.TryGet(ship,out controls)?controls:null;}
    private void RegisterShip(){ships.Register(boat,this);}
    private void UnregisterShip(){if(!object.ReferenceEquals(boat,null))ships.Remove(boat,this);}
    private static readonly string[] targetNames={"hull/deck","cannon","mast","wheel"};
    private Transform[] aimShip;
    private Vector2[] shotError;
    private int[] aimKind,lastKind;
    private bool[] aimBelowWaterline;
    private float[] aimRetry,visibilityAt;
    private float[] leadAt;
    private Vector3[] leadCache;
    private bool[] leadValid;
    private bool[] visibilityCache;
    private NavalHullVoxel[] aimCell;
    private readonly bool[] featureAvailable=new bool[4];
    private readonly NavalHullVoxel[] featureCells=new NavalHullVoxel[4];
    private readonly List<NavalHullVoxel> deckTargets=new List<NavalHullVoxel>();
    private readonly List<NavalHullVoxel> shellTargets=new List<NavalHullVoxel>(),mastTargets=new List<NavalHullVoxel>();
    private int targetIndexCount=-1;
    private readonly List<NavalHullVoxel> rigTargets=new List<NavalHullVoxel>();
    private readonly NavalHullVoxel[] hullProbes=new NavalHullVoxel[8];
    private readonly float[] hullProbeScores=new float[8];
    private static RaycastHit[] sightHits=new RaycastHit[64];
    private struct FeatureCandidate {public NavalHullVoxel Cell;public int Station;public float Score;}
    private sealed class CandidateOrder:IComparer<FeatureCandidate>
    {public int Compare(FeatureCandidate a,FeatureCandidate b){return a.Score.CompareTo(b.Score);}}
    private static readonly CandidateOrder candidateOrder=new CandidateOrder();
    private readonly List<FeatureCandidate> featureCandidates=new List<FeatureCandidate>();
    private void PrepareTargetIndex()
    {
        if(targetIndexCount==hull.Voxels.Count)return;
        targetIndexCount=hull.Voxels.Count;deckTargets.Clear();shellTargets.Clear();mastTargets.Clear();rigTargets.Clear();
        foreach(NavalHullVoxel cell in hull.Voxels)
        {
            cell.AimRootCell=cell.transform.parent==boat&&!cell.MovableEquipment&&!cell.ManagedRig;
            if(cell.HydraulicShell)
            {
                shellTargets.Add(cell);
                float z=cell.LocalCenter.z;
                cell.AimWidthSlope=(hull.Definition.HullHalfWidth(z+.04f)-hull.Definition.HullHalfWidth(z-.04f))/.08f;
            }
            if(!cell.ManagedRig&&!cell.RepairableEquipment&&!cell.MovableEquipment&&cell.transform.parent==boat&&
                Mathf.Abs(cell.LocalCenter.y-hull.Definition.WeatherDeck)<.2f)deckTargets.Add(cell);
            if(cell.ManagedRig)rigTargets.Add(cell);
            Vector3 p=cell.LocalCenter;
            if(cell.ManagedRig&&!cell.RigFabric&&Mathf.Abs(p.x)<=.3f&&NearMast(p.z)&&p.y>=1.1f)mastTargets.Add(cell);
        }
    }
    private void InitializeGunnery(int count)
    {
        aimShip=new Transform[count];shotError=new Vector2[count];
        visibilityAt=new float[count];visibilityCache=new bool[count];
        leadAt=new float[count];leadCache=new Vector3[count];leadValid=new bool[count];
        aimKind=new int[count];lastKind=new int[count];aimRetry=new float[count];aimCell=new NavalHullVoxel[count];aimBelowWaterline=new bool[count];
        for(int i=0;i<count;i++){aimKind[i]=lastKind[i]=-1;}
    }
    private bool TryAimSolution(int gun,Vector3 target,out float wantedYaw,out float angle)
    {
        wantedYaw=angle=0f;
        Vector3 muzzle=barrels[gun].TransformPoint(new Vector3(0f,0f,hull.Definition.GunMuzzleZ));
        Vector3 delta=target-muzzle,flat=delta;flat.y=0f;float elevation;
        if(flat.magnitude>hull.Definition.GunRange)return false;
        if(!NavalBattleMath.FiringAngle(flat.magnitude,delta.y,hull.Definition.ProjectileSpeed,out elevation))return false;
        // Gravity is world vertical even when this ship rolls or pitches.
        Vector3 launch=flat.normalized*Mathf.Cos(elevation*Mathf.Deg2Rad)+Vector3.up*Mathf.Sin(elevation*Mathf.Deg2Rad);
        Vector3 local=boat.InverseTransformDirection(launch);
        wantedYaw=Mathf.DeltaAngle(hull.Definition.GunBaseYaw(gun),Mathf.Atan2(local.x,local.z)*Mathf.Rad2Deg);
        angle=Mathf.Atan2(local.y,new Vector2(local.x,local.z).magnitude)*Mathf.Rad2Deg;
        return Mathf.Abs(wantedYaw)<=hull.Definition.GunTraverse&&angle>=NavalGunneryMath.MinimumPitch&&angle<=NavalGunneryMath.MaximumPitch;
    }
    // Range feasibility only; yaw acquisition is the helmsman's separate responsibility.
    public bool CanReachRange(Vector3 point)
    {
        if(hull.Definition.CapitalShip&&MainBatteryCombatAvailable){Vector3 d=point-boat.position;float flat=new Vector2(d.x,d.z).magnitude;if(flat<=CapitalRange&&NavalEngagementRange.BallisticReach(flat,d.y,CapitalSpeed))return true;}
        for(int gun=0;gun<GunCount;gun++)if(Functional(gun+1))
        {
            Vector3 delta=point-barrels[gun].TransformPoint(new Vector3(0f,0f,hull.Definition.GunMuzzleZ));
            if(new Vector2(delta.x,delta.z).magnitude<=hull.Definition.GunRange&&NavalEngagementRange.BallisticReach(new Vector2(delta.x,delta.z).magnitude,delta.y,hull.Definition.ProjectileSpeed))return true;
        }
        return false;
    }
    public bool CanReachShipRange(Transform target)
    {
        if(target==null)return false;
        NavalStations other=ForShip(target);
        Vector3 deck=other!=null?target.TransformPoint(new Vector3(0,other.hull.Definition.WeatherDeck+.3f/other.hull.WorldScale,0)):target.position;
        return CanReachRange(deck)||CanReachRange(target.position);
    }
    private Vector3 Lead(int gun,Vector3 point,Vector3 velocity)
    {
        Vector3 muzzle=barrels[gun].TransformPoint(new Vector3(0f,0f,hull.Definition.GunMuzzleZ));
        // A shell keeps the vessel's velocity at the instant it leaves the
        // muzzle.  Lead is therefore based on relative, not world, velocity.
        velocity-=FiringPlatformVelocity();
        Vector3 predicted=point;
        for(int i=0;i<3;i++)
        {
            Vector3 delta=predicted-muzzle;float horizontal=new Vector2(delta.x,delta.z).magnitude,angle;
            if(!NavalBattleMath.FiringAngle(horizontal,delta.y,hull.Definition.ProjectileSpeed,out angle))break;
            predicted=point+velocity*NavalGunneryMath.FlightTime(horizontal,angle,hull.Definition.ProjectileSpeed);
        }
        return predicted;
    }
    private Vector3 FiringPlatformVelocity()
    {
        NavalTestWorld world=NavalTestWorld.Active;
        return world==null?Vector3.zero:(world.FleetBattle?world.FleetVelocity(boat):EnemyControlled?world.EnemyVelocity:world.ShipVelocity);
    }
    private bool ReachableLead(int gun,Vector3 point,Vector3 velocity,out Vector3 predicted)
    {
        predicted=Lead(gun,point,velocity);float y,p;
        if(TryAimSolution(gun,predicted,out y,out p))return true;
        // Near maximum range, exact interception may be impossible while the
        // ship itself is in range. Use the greatest reachable lead instead.
        Vector3 full=predicted;predicted=point;
        if(!TryAimSolution(gun,point,out y,out p))return false;
        float low=0f,high=1f;
        for(int i=0;i<10;i++)
        {
            float t=(low+high)*.5f;Vector3 probe=Vector3.Lerp(point,full,t);
            if(TryAimSolution(gun,probe,out y,out p)){low=t;predicted=probe;}else high=t;
        }
        return true;
    }
    private Vector3 ShotDirection(int gun,Vector3 direction)
    {
        if(firingRobot==null)return direction;
        Vector3 right=Vector3.Cross(Vector3.up,direction).normalized;
        return Quaternion.AngleAxis(shotError[gun].x,Vector3.up)*Quaternion.AngleAxis(shotError[gun].y,right)*direction;
    }
    private NavalHullVoxel FirstVisibleCell(int gun,NavalHullVoxel target,bool rigTriggers=false)
    {
        Vector3 muzzle=barrels[gun].TransformPoint(new Vector3(0f,0f,hull.Definition.GunMuzzleZ)),delta=target.transform.position-muzzle;
        int count;
        while(true)
        {
            count=Physics.RaycastNonAlloc(muzzle,delta.normalized,sightHits,delta.magnitude+.08f,PhysicsManager.GetEnvironmentLayerMask(),rigTriggers?QueryTriggerInteraction.Collide:QueryTriggerInteraction.Ignore);
            if(count<sightHits.Length)break;System.Array.Resize(ref sightHits,sightHits.Length*2);
        }
        int nearest=-1;float distance=float.PositiveInfinity;
        for(int i=0;i<count;i++)if(sightHits[i].collider!=null&&!sightHits[i].collider.transform.IsChildOf(boat)&&sightHits[i].distance<distance)
        {nearest=i;distance=sightHits[i].distance;}
        NavalHullVoxel first=nearest>=0?NavalVoxelHit.Resolve(sightHits[nearest].collider,sightHits[nearest].point):null;
        System.Array.Clear(sightHits,0,count);return first;
    }
    private bool AboveWater(NavalHullVoxel cell)
    {Vector3 p=cell.transform.position;return p.y>=ocean.Height(p.x,p.z)+.03f;}
    private bool HullVisible(int gun,NavalStations victim)
    {
        victim.PrepareTargetIndex();
        for(int i=0;i<8;i++){hullProbes[i]=null;hullProbeScores[i]=float.PositiveInfinity;}
        Vector3 muzzle=barrels[gun].TransformPoint(new Vector3(0f,0f,hull.Definition.GunMuzzleZ));
        Matrix4x4 hullMatrix=victim.boat.localToWorldMatrix;
        foreach(NavalHullVoxel cell in victim.shellTargets)
        {
            if(cell==null||cell.Missing||cell.Detached)continue;
            int bin=(cell.LocalCenter.x<0?0:4)+Mathf.Clamp((int)((cell.LocalCenter.z+6f)/3f),0,3);
            Vector3 world=hullMatrix.MultiplyPoint3x4(cell.LocalCenter);
            float score=-world.y*1000f+(world-muzzle).sqrMagnitude*.001f;
            if(score<hullProbeScores[bin]){hullProbeScores[bin]=score;hullProbes[bin]=cell;}
        }
        for(int i=0;i<8;i++)if(hullProbes[i]!=null&&AboveWater(hullProbes[i]))
        {
            NavalHullVoxel first=FirstVisibleCell(gun,hullProbes[i]);
            if(first!=null&&first.Owner==victim.hull&&!first.ManagedRig&&AboveWater(first))return true;
        }
        return false;
    }
    private bool OnlyRigVisible(int gun,NavalStations victim)
    {
        if(HullVisible(gun,victim))return false;
        NavalHullVoxel unused;
        return !Feature(gun,victim,1,out unused)&&!Feature(gun,victim,3,out unused);
    }
    private bool RigFeature(int gun,NavalStations victim,Vector3 velocity,out NavalHullVoxel selected)
    {
        selected=null;float best=float.PositiveInfinity;
        for(int i=0;i<8;i++){hullProbes[i]=null;hullProbeScores[i]=float.PositiveInfinity;}
        foreach(NavalHullVoxel cell in victim.rigTargets)
        {
            if(cell==null||cell.Missing||cell.Detached)continue;
            Vector3 world=cell.transform.position;
            int bin=(cell.RigFabric?4:0)+(cell.LocalCenter.z<0?2:0)+(cell.LocalCenter.y>4?1:0);
            float score=-world.y*1000f+(world-boat.position).sqrMagnitude*.001f;
            if(score<hullProbeScores[bin]){hullProbes[bin]=cell;hullProbeScores[bin]=score;}
        }
        for(int i=0;i<8;i++)
        {
            NavalHullVoxel cell=hullProbes[i];if(cell==null||!AboveWater(cell))continue;
            float score=(cell.transform.position-boat.position).sqrMagnitude;if(score>=best)continue;
            Vector3 predicted;if(!ReachableLead(gun,cell.transform.position,velocity,out predicted))continue;
            NavalHullVoxel first=FirstVisibleCell(gun,cell,true);
            if(first==null||first.Owner!=victim.hull||!first.ManagedRig||!AboveWater(first))continue;
            selected=cell;best=score;
        }
        return selected!=null;
    }
    private bool VisibleMechanism(int gun,NavalStations victim,int station,NavalHullVoxel cell)
    {
        if(!AboveWater(cell))return false;
        Vector3 muzzle=barrels[gun].TransformPoint(new Vector3(0f,0f,hull.Definition.GunMuzzleZ));
        Vector3 view=victim.boat.InverseTransformPoint(muzzle);
        if(!victim.hull.Definition.Destroyer&&!NavalTargetVisibility.Broadside(view.x,view.z))return false;
        Vector3 offset=cell.transform.position-muzzle;
        int count;
        while(true)
        {
            count=Physics.RaycastNonAlloc(muzzle,offset.normalized,sightHits,offset.magnitude+.05f,
                PhysicsManager.GetEnvironmentLayerMask(),QueryTriggerInteraction.Ignore);
            if(count<sightHits.Length)break;
            sightHits=new RaycastHit[sightHits.Length*2];
        }
        int nearest=-1;float distance=float.PositiveInfinity;
        for(int i=0;i<count;i++)
        {
            RaycastHit hit=sightHits[i];
            if(hit.collider.transform.IsChildOf(boat)||hit.distance>=distance)continue;
            distance=hit.distance;nearest=i;
        }
        if(nearest>=0)
        {
            // Merged boxes contain fixed hull only; moving/repairable mechanisms are excluded.
            // An obstruction from this set cannot be the selected cannon or helm.
            if(sightHits[nearest].collider.GetComponent<NavalMergedCollider>()!=null)return false;
            NavalHullVoxel first=NavalVoxelHit.Resolve(sightHits[nearest].collider,sightHits[nearest].point);
            return first!=null&&victim.mechanisms[station].Contains(first)&&!first.Missing&&!first.Detached;
        }
        return false;
    }
    private bool LockedTargetVisible(int gun,Transform target)
    {
        // Native ray casts over two voxel ships were repeated every rendered
        // frame once a gun was ready. 12.5 Hz is above the mount response rate
        // and still validates line of sight immediately before firing.
        if(Time.time<visibilityAt[gun])return visibilityCache[gun];
        visibilityCache[gun]=ComputeLockedTargetVisible(gun,target);
        visibilityAt[gun]=Time.time+(Time.time<readyAt[gun]?.24f:.08f);
        return visibilityCache[gun];
    }
    private bool ComputeLockedTargetVisible(int gun,Transform target)
    {
        NavalStations victim;if(!ships.TryGet(target,out victim)||victim==null||aimCell[gun]==null)return false;
        if(aimKind[gun]==0){
            Vector3 point=aimCell[gun].transform.position;float depth=point.y-ocean.Height(point.x,point.z);
            if(depth<(aimBelowWaterline[gun]?-.95f:-.08f))return false;
            if(aimCell[gun].HydraulicShell&&victim.ArmorAimIncidence(aimCell[gun],barrels[gun].position,false)<.34f)return false;
            return HullPointVisible(gun,victim,aimCell[gun]);
        }
        if(aimKind[gun]!=1&&aimKind[gun]!=3&&aimKind[gun]!=2)return true;
        if(aimKind[gun]==2)
        {
            NavalHullVoxel first=FirstVisibleCell(gun,aimCell[gun],true);
            return first!=null&&first.Owner==victim.hull&&first.ManagedRig&&AboveWater(first)&&OnlyRigVisible(gun,victim);
        }
        int station=0;
        if(aimKind[gun]==1)for(int i=1;i<=victim.GunCount;i++)if(victim.mechanisms[i].Contains(aimCell[gun])){station=i;break;}
        return victim.Functional(station)&&victim.mechanisms[station].Contains(aimCell[gun])&&VisibleMechanism(gun,victim,station,aimCell[gun]);
    }
    private bool NearMast(float z)
    {foreach(float mast in hull.Definition.MastZ)if(Mathf.Abs(z-mast)<.35f)return true;return false;}
    private bool Feature(int gun,NavalStations victim,int kind,out NavalHullVoxel selected)
    {
        selected=null;float best=float.MaxValue;victim.PrepareTargetIndex();
        if(kind==0)return HullZone(gun,victim,Vector3.zero,false,false,out selected);
        if(kind==1||kind==3)
        {
            int targetSide=victim.TargetSide(boat.position),preferred=targetSide+(victim.GunCount>2&&Random.value>.5f?2:0);
            int first=kind==3?0:victim.hull.Definition.Destroyer?1:targetSide,last=kind==3?0:victim.GunCount;
            featureCandidates.Clear();
            for(int station=first;station<=last;station+=victim.hull.Definition.Destroyer?1:2)
            {
                if(!victim.Functional(station))continue;
                foreach(NavalHullVoxel cell in victim.mechanisms[station])
                    if(cell!=null&&!cell.Missing&&!cell.Detached)
                    {
                        float distance=(cell.transform.position-boat.position).sqrMagnitude*(station==preferred?.7f:1f);
                        featureCandidates.Add(new FeatureCandidate{Cell=cell,Station=station,Score=distance});
                    }
            }
            featureCandidates.Sort(candidateOrder);
            foreach(FeatureCandidate candidate in featureCandidates)
                if(VisibleMechanism(gun,victim,candidate.Station,candidate.Cell)){selected=candidate.Cell;return true;}
            return false;
        }
        float along=Random.Range(-4.8f,4.8f),height=Random.Range(1.5f,6.5f);
        float side=victim.boat.InverseTransformPoint(boat.position).x<0f?-1f:1f;
        foreach(NavalHullVoxel cell in kind==0?victim.shellTargets:victim.mastTargets)
        {
            if(cell==null||cell.Missing||cell.Detached)continue;
            Vector3 p=cell.LocalCenter;float score;
            if(kind==0)
            {
                if(!cell.HydraulicShell||p.x*side<BoatDimensions.HalfWidth-.3f)continue;
                Vector3 world=cell.transform.position;
                float water=ocean.Height(world.x,world.z)+.12f;
                score=Mathf.Abs(world.y-water)*5f+Mathf.Abs(p.z-along);
            }
            else
            {
                if(!cell.ManagedRig||cell.RigFabric||Mathf.Abs(p.x)>.3f||!victim.NearMast(p.z)||p.y<1.1f)continue;
                score=Mathf.Abs(p.y-height);
            }
            if(score<best){best=score;selected=cell;}
        }
        return selected!=null;
    }
    private bool TargetInsideSearchRange(Transform target,Vector3 targetVelocity,float range)
    {
        var victim=ForShip(target);
        if(victim==null)return true;
        Vector3 delta=target.position-boat.position;
        delta.y=0;
        // The margin covers both hulls, fittings and relative movement
        // during a shell's entire lifetime.
        float margin=hull.Definition.HullLength+victim.hull.Definition.HullLength+30f;
        margin+=(targetVelocity-FiringPlatformVelocity()).magnitude*18f;
        float bound=range+margin;
        return delta.sqrMagnitude<=bound*bound;
    }

    private sealed class AimRequest
    {
        public int LastFrame;
        public bool Queued;
    }
    private readonly AimRequest[] aimRequests=new AimRequest[32];
    private static readonly System.Collections.Generic.Queue<AimRequest> aimSearchQueue=
        new System.Collections.Generic.Queue<AimRequest>();
    private static NavalTestWorld aimSearchWorld;
    private static int aimSearchFrame=-1,aimSearchCount;
    private static long aimSearchTicks;
    private static readonly long aimSearchBudget=System.Diagnostics.Stopwatch.Frequency*2/1000;

    private bool AdmitAimSearch(int gun)
    {
        var world=NavalTestWorld.Active;
        if(world==null||!world.FleetBattle)return true;
        if(!object.ReferenceEquals(aimSearchWorld,world))
        {
            while(aimSearchQueue.Count>0)aimSearchQueue.Dequeue().Queued=false;
            aimSearchWorld=world;
            aimSearchFrame=-1;
        }
        int frame=Time.frameCount;
        if(aimSearchFrame!=frame){aimSearchFrame=frame;aimSearchCount=0;aimSearchTicks=0;}
        var request=aimRequests[gun];
        if(request==null)aimRequests[gun]=request=new AimRequest();
        request.LastFrame=frame;
        if(!request.Queued){request.Queued=true;aimSearchQueue.Enqueue(request);}
        // Dead operators and abandoned targets must not block other ships.
        while(aimSearchQueue.Peek().LastFrame<frame-1)aimSearchQueue.Dequeue().Queued=false;
        if(aimSearchQueue.Peek()!=request||aimSearchCount>=4||
            aimSearchCount>0&&aimSearchTicks>=aimSearchBudget)return false;
        aimSearchQueue.Dequeue().Queued=false;
        aimSearchCount++;
        return true;
    }

    private bool SelectAim(int gun,Transform target,Vector3 velocity)
    {
        NavalStations victim;if(!ships.TryGet(target,out victim)||victim==null)return false;
        bool[] available=featureAvailable;NavalHullVoxel[] cells=featureCells;
        System.Array.Clear(available,0,available.Length);System.Array.Clear(cells,0,cells.Length);
        bool hullVisible=HullVisible(gun,victim);
        bool belowWaterline=NavalGunneryMath.AimBelowWaterline(Random.value,hull.Definition.RifledWeapons);
        bool exposedMechanism=false;
        for(int kind=0;kind<4;kind++)
        {
            if(kind==2||kind==0&&!hullVisible)continue;
            if(kind==0?!HullZone(gun,victim,velocity,false,belowWaterline,out cells[kind]):!Feature(gun,victim,kind,out cells[kind]))continue;
            if(kind==1||kind==3)exposedMechanism=true;
            Vector3 predicted;
            available[kind]=ReachableLead(gun,cells[kind].transform.position,velocity,out predicted);
        }
        int chosen=NavalGunneryMath.Choose(Random.value,lastKind[gun],available);
        if(chosen<0&&HullZone(gun,victim,velocity,true,false,out cells[0])){chosen=0;belowWaterline=false;}
        if(chosen<0&&!hullVisible&&!exposedMechanism&&RigFeature(gun,victim,velocity,out cells[2]))chosen=2;
        if(chosen<0)return false;
        aimKind[gun]=chosen;aimBelowWaterline[gun]=chosen==0&&belowWaterline;aimCell[gun]=cells[chosen];aimShip[gun]=target;visibilityAt[gun]=0f;leadAt[gun]=0f;leadValid[gun]=false;
        // Draw once per shot, so aiming stays stable while the cannon reloads.
        RefreshShotError(gun,target);
        return true;
    }
    private void RefreshShotError(int gun,Transform target)
    {
        float distance=Vector3.Distance(boat.position,target.position);
        shotError[gun]=Random.insideUnitCircle*(Mathf.Atan2(NavalGunneryMath.Spread(distance),Mathf.Max(1f,distance))*Mathf.Rad2Deg);
    }
    private readonly string[] gunStatus=new string[32];
    private uint gunsWithOperators;
    internal void ClearGunOperatorDiagnostics(){gunsWithOperators=0;}
    public string GunAttackDiagnostics
    {
        get
        {
            var report=new System.Text.StringBuilder();
            for(int i=0;i<GunCount;i++)
            {
                string status=PlayerStation==i+1?"player control":(gunsWithOperators&(1u<<i))==0?
                    "no operator at post":gunStatus[i]??"operator present";
                report.Append(" gun=").Append(i+1).Append(" status=").Append(status).Append(" yaw=")
                    .Append(yaw[i].ToString("F1")).Append(" pitch=").Append(pitch[i].ToString("F1"));
            }
            return report.ToString();
        }
    }
    public bool AimAtShipAndFire(int gun,Transform target,Vector3 velocity,float dt,Character sailor)
    {
        using(NavalPerformance.Measure(NavalPerfArea.Gunnery))
        {
        gunsWithOperators|=1u<<gun;
        if(!Functional(gun+1)||PlayerStation==gun+1){gunStatus[gun]="disabled or player controlled";return false;}
        target=SelectWeaponTarget(gun,-1,target,ref velocity);
        if(target==null){gunStatus[gun]="no target in range and firing sector";return false;}
        if(aimShip[gun]!=target||aimCell[gun]==null||aimCell[gun].Missing||aimCell[gun].Detached||!LockedTargetVisible(gun,target))
        {
            aimShip[gun]=null;
            if(Time.time<aimRetry[gun])return false;
            if(!TargetInsideSearchRange(target,velocity,hull.Definition.GunRange))
            {
                gunStatus[gun]="target outside search range";
                aimRetry[gun]=Time.time+.35f;
                return false;
            }
            if(!AdmitAimSearch(gun)){gunStatus[gun]="waiting for aim search";return false;}
            long started=System.Diagnostics.Stopwatch.GetTimestamp();
            bool found;
            using(NavalPerformance.Measure(NavalPerfArea.GunTargetSearch))found=SelectAim(gun,target,velocity);
            aimSearchTicks+=System.Diagnostics.Stopwatch.GetTimestamp()-started;
            if(!found)
            {
                gunStatus[gun]="no visible reachable target";
                aimRetry[gun]=Time.time+.35f;
                return false;
            }
        }
        Vector3 point;
        if(Time.time>=leadAt[gun]||!leadValid[gun])
        {
            leadValid[gun]=ReachableLead(gun,aimCell[gun].transform.position,velocity,out leadCache[gun]);
            leadAt[gun]=Time.time+(Time.time<readyAt[gun]?.16f:.08f);
        }
        point=leadCache[gun];
        if(!leadValid[gun])
        {
            // A target can move out of the gun arc. Reconsider reachable parts.
            gunStatus[gun]="target lead outside firing sector";
            aimShip[gun]=null;aimRetry[gun]=Time.time+.18f;leadAt[gun]=0f;return false;
        }
        gunStatus[gun]=Time.time<readyAt[gun]?"reloading":"training on target";
        if(!AimAndFire(gun,point,dt,sailor))return false;
        gunStatus[gun]="fired";
        lastKind[gun]=aimKind[gun];RefreshShotError(gun,target);
        Debug.Log("[NavalPrototype] AI target: "+(lastKind[gun]==0&&aimBelowWaterline[gun]?"below waterline":targetNames[lastKind[gun]]));
        return true;
            }
    }
}
