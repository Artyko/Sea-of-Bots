using UnityEngine;
using System.Collections.Generic;

// One kinematic actor owns the existing voxel shapes. Buoyancy/navigation remain authoritative.
public sealed class NavalShipPhysics : MonoBehaviour
{
    private NavalHull hull;
    private Rigidbody body;
    private NavalHullColliders colliderChunks;
    private float auditAt;
    private int auditRevision=-1,auditCount=-1;
    private string audit="";
    private readonly Dictionary<NavalHullVoxel,int> states=new Dictionary<NavalHullVoxel,int>();
    private readonly HashSet<NavalHullVoxel> pending=new HashSet<NavalHullVoxel>();
    private int attached,loose,staticShapes,invalid;
    private bool fullAudit=true;
    public void MarkDirty(NavalHullVoxel cell){NavalPhysicsQueries.Invalidate();pending.Add(cell);}
    public void RequestAudit(){fullAudit=true;}
    private Matrix4x4 waterToHull;
    private Vector3 waterBoundsCenter,waterBoundsExtent;
    private bool waterBoundsReady;

    public bool TryWaterLocalPoint(Vector3 point,out Vector3 local)
    {
        if(!waterBoundsReady)RefreshWaterBounds();
        Vector3 delta=point-waterBoundsCenter;
        if(Mathf.Abs(delta.x)>waterBoundsExtent.x||Mathf.Abs(delta.y)>waterBoundsExtent.y||
            Mathf.Abs(delta.z)>waterBoundsExtent.z)
        {local=Vector3.zero;return false;}
        local=waterToHull.MultiplyPoint3x4(point);
        return true;
    }
    public float WaterVerticalLocal {get{return waterToHull.m11;}}
    private void RefreshWaterBounds()
    {
        Matrix4x4 pose=transform.localToWorldMatrix;
        waterToHull=transform.worldToLocalMatrix;
        float low=hull.Floor-.3f,high=hull.Definition.RimY;
        // The broad phase encloses the tapered footprint and the complete hold height.
        float width=Mathf.Max(BoatDimensions.HalfWidth,hull.Definition.HullHalfWidth(0f));
        Vector3 x=pose.MultiplyVector(Vector3.right*width);
        Vector3 y=pose.MultiplyVector(Vector3.up*((high-low)*.5f));
        Vector3 z=pose.MultiplyVector(Vector3.forward*hull.Definition.HullHalfLength);
        waterBoundsCenter=pose.MultiplyPoint3x4(Vector3.up*((low+high)*.5f));
        waterBoundsExtent=new Vector3(Mathf.Abs(x.x)+Mathf.Abs(y.x)+Mathf.Abs(z.x),
            Mathf.Abs(x.y)+Mathf.Abs(y.y)+Mathf.Abs(z.y),Mathf.Abs(x.z)+Mathf.Abs(y.z)+Mathf.Abs(z.z))+Vector3.one*.01f;
        waterBoundsReady=true;
    }
    public Rigidbody Body {get{return body;}}
    public void Initialize(NavalHull owner)
    {
        hull=owner;
        // Create before the hull shapes, avoiding an initial static actor per voxel.
        body=gameObject.AddComponent<Rigidbody>();
        body.isKinematic=true;body.useGravity=false;
        body.interpolation=RigidbodyInterpolation.None;
        body.collisionDetectionMode=CollisionDetectionMode.Discrete;
        // Animated cloth, moving guns and damage must not recalculate mass properties.
        body.automaticCenterOfMass=false;body.centerOfMass=Vector3.zero;
        body.automaticInertiaTensor=false;body.inertiaTensor=Vector3.one;body.inertiaTensorRotation=Quaternion.identity;
    }
    public void SetPose(Vector3 position,Quaternion rotation)
    {
        using(NavalPerformance.Measure(NavalPerfArea.HullPose))
        {
            // Move the kinematic actor directly, then explicitly publish its current pose.
            // Rigidbody setters need not update Transform until the next physics step.
            // Rider carry, crew deck carry and local queries must see this frame's pose.
            if(body!=null){
                bool changed=false;
                if(!body.position.Equals(position)){body.position=position;changed=true;}
                if(!body.rotation.Equals(rotation)){body.rotation=rotation;changed=true;}
                if(changed){body.PublishTransform();waterBoundsReady=false;NavalPhysicsQueries.Invalidate();}
            }else {transform.SetPositionAndRotation(position,rotation);waterBoundsReady=false;NavalPhysicsQueries.Invalidate();}
        }
    }
    public void FinishConstruction()
    {
        NavalPhysicsQueries.Register(hull);
        colliderChunks=gameObject.AddComponent<NavalHullColliders>();colliderChunks.Initialize(hull);
        // Construction has no impact-frame latency to protect and diagnostics
        // expect the initial compound to be complete immediately.
        NavalHullColliders.FlushAll();
        NavalPerformance.SyncTransforms();Audit();
        Debug.Log("[NavalPrototype] Exact collider merging: "+colliderChunks.BatchedCount+" source boxes -> "+colliderChunks.ActiveCount+" merged boxes");
        Debug.Log("[NavalPrototype] Kinematic voxel compound: "+hull.Definition.Name+" | "+audit);
    }
    private void OnDestroy(){NavalPhysicsQueries.Unregister(hull);}
    private void AddState(int state,int sign)
    {
        if((state&1)!=0)attached+=sign;if((state&2)!=0)loose+=sign;
        if((state&4)!=0)staticShapes+=sign;if((state&8)!=0)invalid+=sign;
    }
    private void AuditCell(NavalHullVoxel cell)
    {
        int previous;if(states.TryGetValue(cell,out previous))AddState(previous,-1);
        int state=0;
        Collider collider=cell!=null?cell.PhysicsCollider:null;
        if(collider==null)state=8;
        else
        {
            Rigidbody owner=collider.attachedRigidbody;
            if(cell.Missing&&collider.enabled)state|=8;
            if(cell.ColliderBatched)
            {state|=1;if(collider.enabled||cell.Missing||cell.Detached)state|=8;}
            else if(cell.Detached)
            {state|=2;if(owner==body||collider.enabled&&(owner==null||owner.isKinematic))state|=8;}
            else if(owner==body)state|=1;
            else {if(owner==null)state|=4;state|=8;}
        }
        states[cell]=state;AddState(state,1);
    }
    private void Audit()
    {
        if(fullAudit||auditCount!=hull.Voxels.Count)
        {
            states.Clear();attached=loose=staticShapes=invalid=0;
            foreach(NavalHullVoxel cell in hull.Voxels)AuditCell(cell);
        }
        else foreach(NavalHullVoxel cell in pending)AuditCell(cell);
        pending.Clear();fullAudit=false;
        int problems=invalid;
        if(body==null||!body.isKinematic||body.useGravity||body.interpolation!=RigidbodyInterpolation.None)problems++;
        audit="К:"+attached+" | Д:"+loose+" | S:"+staticShapes+" | !:"+problems;
        auditRevision=hull.Revision;auditCount=hull.Voxels.Count;auditAt=Time.unscaledTime+1f;
        if(problems>0)Debug.LogWarning("[NavalPrototype] Hull physics audit: "+audit);
    }
    public string Diagnostics
    {
        get
        {
            if(fullAudit||auditCount<0||Time.unscaledTime>=auditAt&&(pending.Count>0||auditRevision!=hull.Revision||auditCount!=hull.Voxels.Count))Audit();
            return audit+(colliderChunks!=null?" | "+colliderChunks.BatchedCount+">"+colliderChunks.ActiveCount:"");
        }
    }
    public string ShapeDiagnostics
    {
        get
        {
            int enabled=0,triggers=0;
            foreach(NavalHullVoxel cell in hull.Voxels)if(cell!=null&&cell.PhysicsCollider!=null&&cell.PhysicsCollider.enabled)
            {enabled++;if(cell.PhysicsCollider.isTrigger)triggers++;}
            int merged=colliderChunks!=null?colliderChunks.ActiveCount:0,cargo=hull.Cargo!=null?hull.Cargo.ActiveCompactCollisionShapes:0;
            return "voxel_enabled="+enabled+" triggers="+triggers+" merged="+merged+" cargo_proxy="+cargo+" total="+(enabled+merged+cargo);
        }
    }
}
