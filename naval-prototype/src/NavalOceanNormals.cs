using System;
public struct NavalSurfaceNormal {public float X,Y,Z;}
// Height-gradient normals, shared by the unchanged grid and its clipped seam vertices.
public sealed class NavalOceanNormals
{
    private readonly int count;
    private readonly NavalSurfaceNormal[] normals;
    private readonly int[] previous,next;
    public NavalOceanNormals(int size)
    {
        count=size;
        normals=new NavalSurfaceNormal[size*size];
        previous=new int[size];next=new int[size];
        for(int i=0;i<size;i++){previous[i]=Math.Max(0,i-1);next[i]=Math.Min(size-1,i+1);}
    }
    private static NavalSurfaceNormal Unit(float x,float y,float z)
    {float inverse=1f/(float)Math.Sqrt(x*x+y*y+z*z);return new NavalSurfaceNormal{X=x*inverse,Y=y*inverse,Z=z*inverse};}
    public void Build(float[] heights,float spacing)
    {
        float edgeGradient=1f/spacing,centerGradient=edgeGradient*.5f;
        for(int z=0;z<count;z++)
        {
            int row=z*count,back=previous[z]*count,front=next[z]*count;
            float normalZ=z==0||z==count-1?edgeGradient:centerGradient;
            for(int x=0;x<count;x++)
            {
                float normalX=x==0||x==count-1?edgeGradient:centerGradient;
                normals[row+x]=Unit((heights[row+previous[x]]-heights[row+next[x]])*normalX,1f,
                    (heights[back+x]-heights[front+x])*normalZ);
            }
        }
    }
    public NavalSurfaceNormal At(int index){return normals[index];}
    public NavalSurfaceNormal Sample(float x,float z)
    {
        x=Math.Max(0,Math.Min(count-1,x));z=Math.Max(0,Math.Min(count-1,z));
        int left=(int)x,back=(int)z,right=Math.Min(count-1,left+1),front=Math.Min(count-1,back+1);float u=x-left,v=z-back;
        NavalSurfaceNormal a=normals[back*count+left],b=normals[back*count+right],c=normals[front*count+left],d=normals[front*count+right];
        float aa=(1-u)*(1-v),bb=u*(1-v),cc=(1-u)*v,dd=u*v;
        return Unit(a.X*aa+b.X*bb+c.X*cc+d.X*dd,a.Y*aa+b.Y*bb+c.Y*cc+d.Y*dd,a.Z*aa+b.Z*bb+c.Z*cc+d.Z*dd);
    }
}
