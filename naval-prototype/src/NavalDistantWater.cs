using UnityEngine;
using UnityEngine.Rendering;
// Visual-only sparse annulus: no collision, flooding or hull clipping work.
public sealed class NavalDistantWater:MonoBehaviour {
 private int Edge,Perimeter;
 private float[] radii;
 private float[] ringBlend;
 private int[] edgeGridX,edgeGridZ;
 private struct Neighbors {public int Forward,Back,Outer,Inner;}
 private Neighbors[] normalNeighbors;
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
  float blendStart=innerRadius+30f;
  ringBlend=new float[radii.Length];
  ringStart=new int[radii.Length];
  ringStride=new int[radii.Length];
  int vertexCount=0;
  for(int ring=0;ring<radii.Length;ring++){
   ringStart[ring]=vertexCount;
   ringBlend[ring]=Mathf.SmoothStep(0f,1f,Mathf.Clamp01((radii[ring]-blendStart)/(1200f-blendStart)));
   ringStride[ring]=radii[ring]<220f?1:radii[ring]<500f?2:radii[ring]<1200f?4:10;
   vertexCount+=Perimeter/ringStride[ring];
  }
  points=new Vector3[vertexCount];normals=new Vector3[vertexCount];offsets=new Vector2[vertexCount];
  phaseSin=new double[vertexCount*5];phaseCos=new double[vertexCount*5];
  edgeGridX=new int[Perimeter];edgeGridZ=new int[Perimeter];
  normalNeighbors=new Neighbors[vertexCount];
  for(int ring=0;ring<radii.Length;ring++)for(int i=0;i<Perimeter;i+=ringStride[ring]){
   int side=i/Edge;float t=(i%Edge)*2f/Edge-1f;
   int index=RingVertex(ring,i);
   float x=radii[ring]*(side==0?t:side==1?1:side==2?-t:-1);
   float z=radii[ring]*(side==0?-1:side==1?t:side==2?1:-t);
   offsets[index]=new Vector2(x,z);
   if(ring==0)EdgePoint(i,out edgeGridX[index],out edgeGridZ[index]);
   else{
    int step=ringStride[ring],outer=Mathf.Min(ring+1,radii.Length-1);
    normalNeighbors[index]=new Neighbors{Forward=RingVertex(ring,i+step),Back=RingVertex(ring,i+Perimeter-step),
     Outer=RingVertex(outer,i),Inner=RingVertex(ring-1,i)};
   }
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
 public void Refresh(float cx,float cz,float time,float amplitude){
  if(mesh==null)return;
  for(int wave=0;wave<5;wave++){
   double angle=time*ws[wave]-cx*wx[wave]-cz*wz[wave];
   timeSin[wave]=System.Math.Sin(angle);timeCos[wave]=System.Math.Cos(angle);
  }
  for(int i=0;i<Perimeter;i++){
   points[i]=new Vector3(cx+offsets[i].x,water.EdgeHeight(edgeGridX[i],edgeGridZ[i]),cz+offsets[i].y);
   normals[i]=water.EdgeNormal(edgeGridX[i],edgeGridZ[i]);
  }
  for(int ring=1;ring<radii.Length;ring++){
   float blend=ringBlend[ring];
   int end=ring+1<ringStart.Length?ringStart[ring+1]:points.Length;
   for(int index=ringStart[ring];index<end;index++){
    int phase=index*5;
    float detailed=blend<1f?amplitude*(float)(.62*Wave(phase,0)+.28*Wave(phase,1)+.10*Wave(phase,2)):0f;
    float swell=blend>0f?amplitude*(float)(Wave(phase,3)+.4*Wave(phase,4)):0f;
    points[index]=new Vector3(cx+offsets[index].x,Mathf.Lerp(detailed,swell,blend),cz+offsets[index].y);
   }
  }
  for(int index=Perimeter;index<points.Length;index++){
   var neighbors=normalNeighbors[index];
   Vector3 tangent=points[neighbors.Forward]-points[neighbors.Back];
   Vector3 radial=points[neighbors.Outer]-points[neighbors.Inner];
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
