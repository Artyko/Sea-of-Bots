using System.Collections.Generic;
using UnityEngine;

internal static class NavalBombVisual
{
    private const int Sides=8;
    private const int Body=0, Tail=1, Marking=2;

    internal static Mesh Build(bool armorPiercing)
    {
        float radius=armorPiercing?.128f:.153f;
        // Ring radii and positions along the flight axis, in metres at 50 kg.
        Vector2[] profile={
            new Vector2(.034f,-.48f),new Vector2(.042f,-.36f),
            new Vector2(radius*.76f,-.22f),new Vector2(radius,-.04f),
            new Vector2(radius,.25f),new Vector2(radius*.99f,.29f),
            new Vector2(radius*(armorPiercing?.76f:.88f),.40f),
            new Vector2(armorPiercing?.018f:.043f,armorPiercing?.64f:.55f)
        };
        var vertices=new List<Vector3>();
        var triangles=new[]{new List<int>(),new List<int>(),new List<int>()};
        for(int ring=0;ring<profile.Length-1;ring++)
        {
            var surface=triangles[ring==4?Marking:ring<2?Tail:Body];
            for(int side=0;side<Sides;side++)
                Quad(vertices,surface,OnRing(profile[ring],side),OnRing(profile[ring],side+1),
                    OnRing(profile[ring+1],side+1),OnRing(profile[ring+1],side));
        }
        Cap(vertices,triangles[Tail],profile[0],false);
        Cap(vertices,triangles[Body],profile[profile.Length-1],true);

        for(int fin=0;fin<4;fin++)
        {
            Quaternion turn=Quaternion.AngleAxis(90f*fin,Vector3.forward);
            Vector3 a=turn*new Vector3(.030f,-.009f,-.51f);
            Vector3 b=turn*new Vector3(.270f,-.009f,-.55f);
            Vector3 c=turn*new Vector3(.235f,-.009f,-.38f);
            Vector3 d=turn*new Vector3(.065f,-.009f,-.23f);
            Vector3 thickness=turn*new Vector3(0f,.018f,0f);
            var surface=triangles[Tail];
            Quad(vertices,surface,a,b,c,d);
            Quad(vertices,surface,a+thickness,d+thickness,c+thickness,b+thickness);
            Quad(vertices,surface,a,a+thickness,b+thickness,b);
            Quad(vertices,surface,b,b+thickness,c+thickness,c);
            Quad(vertices,surface,c,c+thickness,d+thickness,d);
            Quad(vertices,surface,d,d+thickness,a+thickness,a);
        }

        var mesh=new Mesh{name=armorPiercing?"AP bomb with cruciform tail":"HE bomb with cruciform tail"};
        mesh.SetVertices(vertices);
        mesh.subMeshCount=triangles.Length;
        for(int i=0;i<triangles.Length;i++)mesh.SetTriangles(triangles[i],i);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static Vector3 OnRing(Vector2 ring,int side)
    {
        float angle=side%Sides*(2f*Mathf.PI/Sides);
        return new Vector3(Mathf.Cos(angle)*ring.x,Mathf.Sin(angle)*ring.x,ring.y);
    }

    private static void Quad(List<Vector3> vertices,List<int> indices,Vector3 a,Vector3 b,Vector3 c,Vector3 d)
    {
        int first=vertices.Count;
        vertices.Add(a);vertices.Add(b);vertices.Add(c);vertices.Add(d);
        indices.Add(first);indices.Add(first+1);indices.Add(first+2);
        indices.Add(first);indices.Add(first+2);indices.Add(first+3);
    }

    private static void Cap(List<Vector3> vertices,List<int> indices,Vector2 ring,bool nose)
    {
        int center=vertices.Count;
        vertices.Add(new Vector3(0f,0f,ring.y));
        for(int side=0;side<Sides;side++)vertices.Add(OnRing(ring,side));
        for(int side=0;side<Sides;side++)
        {
            int a=center+1+side,b=center+1+(side+1)%Sides;
            indices.Add(center);indices.Add(nose?a:b);indices.Add(nose?b:a);
        }
    }
}
