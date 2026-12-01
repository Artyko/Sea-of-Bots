using UnityEngine;
using UnityEngine.Rendering;
// Visual-only sparse annulus: no collision, flooding or hull clipping work.
public sealed class NavalDistantWater:MonoBehaviour {
 private int Edge,Perimeter;
 private float[] radii;
 private float blendStart;
 private static float[] BuildRadii(float innerRadius){
  var result=new System.Collections.Generic.List<float>();float radius=innerRadius,step=3f;
  result.Add(radius);
  while(radius<4000f){radius=Mathf.Min(4000f,radius+step);result.Add(radius);if(radius>=innerRadius+30f)step*=1.18f;}
  return result.ToArray();
 }
 private static readonly double[] wx={.47,-.16,1.9,.012,0},wz={.21,.83,1.3,.008,.018},ws={1.35,1.8,2.6,.65,.8};
 private double[] phaseSin,phaseCos;private readonly double[] timeSin=new double[5],timeCos=new double[5];
 private int[] ringStart, ringStride;
 private Vector2[] offsets;
 private Mesh mesh;private Vector3[] points,normals;private NavalWater water;
 public void Initialize(NavalWater owner,int edge,float innerRadius){
  water=owner;
  Edge=edge;Perimeter=edge*4;
  radii=BuildRadii(innerRadius);
  blendStart=innerRadius+30f;
  ringStart=new int[radii.Length];
  ringStride=new int[radii.Length];
  int vertexCount=0;
  for(int ring=0;ring<radii.Length;ring++){
   ringStart[ring]=vertexCount;
   ringStride[ring]=radii[ring]<220f?1:radii[ring]<500f?2:radii[ring]<1200f?4:10;
   vertexCount+=Perimeter/ringStride[ring];
  }
  points=new Vector3[vertexCount];normals=new Vector3[vertexCount];offsets=new Vector2[vertexCount];
  phaseSin=new double[vertexCount*5];phaseCos=new double[vertexCount*5];
  for(int ring=0;ring<radii.Length;ring++)for(int i=0;i<Perimeter;i+=ringStride[ring]){
   int side=i/Edge;float t=(i%Edge)*2f/Edge-1f;
   int index=RingVertex(ring,i);
   float x=radii[ring]*(side==0?t:side==1?1:side==2?-t:-1);
   float z=radii[ring]*(side==0?-1:side==1?t:side==2?1:-t);
   offsets[index]=new Vector2(x,z);
   for(int wave=0;wave<5;wave++){
    double angle=x*wx[wave]+z*wz[wave];
    phaseSin[index*5+wave]=System.Math.Sin(angle);phaseCos[index*5+wave]=System.Math.Cos(angle);
   }
  }
  var faces=new System.Collections.Generic.List<int>();
  for(int ring=0;ring<radii.Length-1;ring++){
   int inner=0,outer=0;
   while(inner<Perimeter||outer<Perimeter){
    int a=RingVertex(ring,inner),b=RingVertex(ring+1,outer);
    if(inner<Perimeter&&(outer>=Perimeter||inner+ringStride[ring]<=outer+ringStride[ring+1])){
     inner+=ringStride[ring];faces.Add(a);faces.Add(RingVertex(ring,inner));faces.Add(b);
    }else{
     outer+=ringStride[ring+1];faces.Add(a);faces.Add(RingVertex(ring+1,outer));faces.Add(b);
    }
   }
  }
  for(int i=0;i<normals.Length;i++)normals[i]=Vector3.up;
  mesh=new Mesh();mesh.name="Sparse distant ocean rings";mesh.MarkDynamic();mesh.vertices=points;mesh.SetTriangles(faces,0,false);mesh.normals=normals;
  gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;var renderer=gameObject.AddComponent<MeshRenderer>();renderer.sharedMaterial=owner.SurfaceMaterial;
  renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
 }
 public void Refresh(Vector3 focus,float time,float amplitude){
  if(mesh==null)return;
  Vector3 origin=water.transform.position;
  float cx=Mathf.Floor((focus.x-origin.x)/40f)*40f,cz=Mathf.Floor((focus.z-origin.z)/40f)*40f;
  for(int wave=0;wave<5;wave++){
   double angle=time*ws[wave]-cx*wx[wave]-cz*wz[wave];
   timeSin[wave]=System.Math.Sin(angle);timeCos[wave]=System.Math.Cos(angle);
  }
  for(int ring=0;ring<radii.Length;ring++){
   float r=radii[ring],blend=Mathf.SmoothStep(0f,1f,Mathf.Clamp01((r-blendStart)/(1200f-blendStart)));
   for(int i=0;i<Perimeter;i+=ringStride[ring]){
   int index=RingVertex(ring,i),phase=index*5;
   float x=cx+offsets[index].x,z=cz+offsets[index].y;
   if(ring==0){
    int gridX,gridZ;EdgePoint(i,out gridX,out gridZ);
    points[index]=new Vector3(x,water.EdgeHeight(gridX,gridZ),z);
    continue;
   }
   float detailed=blend<1f?amplitude*(float)(.62*Wave(phase,0)+.28*Wave(phase,1)+.10*Wave(phase,2)):0f;
   float swell=blend>0f?amplitude*(float)(Wave(phase,3)+.4*Wave(phase,4)):0f;
   points[index]=new Vector3(x,Mathf.Lerp(detailed,swell,blend),z);

  }
  }
  for(int ring=0;ring<radii.Length;ring++)for(int i=0;i<Perimeter;i+=ringStride[ring]){
   int index=RingVertex(ring,i);
   if(ring==0){
    int gridX,gridZ;EdgePoint(i,out gridX,out gridZ);
    normals[index]=water.EdgeNormal(gridX,gridZ);
    continue;
   }
   int step=ringStride[ring],nextRing=Mathf.Min(ring+1,radii.Length-1);
   Vector3 tangent=points[RingVertex(ring,i+step)]-points[RingVertex(ring,i+Perimeter-step)];
   Vector3 radial=points[RingVertex(nextRing,i)]-points[RingVertex(ring-1,i)];
   Vector3 normal=Vector3.Cross(tangent,radial).normalized;
   normals[index]=normal.y<0?-normal:normal;
  }
  mesh.vertices=points;mesh.normals=normals;mesh.bounds=new Bounds(new Vector3(cx,0,cz),new Vector3(8100,100+amplitude*8,8100));
 }
 private void EdgePoint(int i,out int gridX,out int gridZ){
  int side=i/Edge,along=i%Edge;
  gridX=side==0?along:side==1?Edge:side==2?Edge-along:0;
  gridZ=side==0?0:side==1?along:side==2?Edge:Edge-along;
 }
 private int RingVertex(int ring,int angle){return ringStart[ring]+(angle%Perimeter)/ringStride[ring];}
 private double Wave(int phase,int wave){return phaseSin[phase+wave]*timeCos[wave]-phaseCos[phase+wave]*timeSin[wave];}
 private void OnDestroy(){if(mesh!=null)Destroy(mesh);}
}
