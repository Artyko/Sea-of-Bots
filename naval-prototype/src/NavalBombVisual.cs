using System.Collections.Generic;
using UnityEngine;

internal static class NavalBombVisual
{
    private const int Sides=8;
    private const int Body=0, Tail=1, Marking=2;

    internal static Mesh Build(bool armorPiercing)
    {
        float radius=armorPiercing?.185f:.208f;
        // Stylized exterior: a broad cylindrical case, rounded nose and a separate box tail.
        Vector2[] profile={
            new Vector2(.065f,-.48f),new Vector2(.105f,-.37f),
            new Vector2(radius*.84f,-.28f),new Vector2(radius,-.24f),
            new Vector2(radius,-.205f),new Vector2(radius,.205f),
            new Vector2(radius*.94f,.31f),new Vector2(radius*.74f,.40f),
            new Vector2(radius*(armorPiercing?.36f:.47f),armorPiercing?.48f:.46f),
            new Vector2(radius*.23f,armorPiercing?.50f:.47f)
        };
        var vertices=new List<Vector3>();
        var triangles=new[]{new List<int>(),new List<int>(),new List<int>()};
        for(int ring=0;ring<profile.Length-1;ring++)
        {
            var surface=triangles[ring==3?Marking:ring<2?Tail:Body];
            for(int side=0;side<Sides;side++)
                Quad(vertices,surface,OnRing(profile[ring],side),OnRing(profile[ring],side+1),
                    OnRing(profile[ring+1],side+1),OnRing(profile[ring+1],side));
        }
        Cap(vertices,triangles[Tail],profile[0],false);
        Cap(vertices,triangles[Body],profile[profile.Length-1],true);

        for(int fin=0;fin<4;fin++)
        {
            Quaternion turn=Quaternion.AngleAxis(90f*fin,Vector3.forward);
            Vector3 a=turn*new Vector3(.053f,-.009f,-.51f);
            Vector3 b=turn*new Vector3(.204f,-.009f,-.54f);
            Vector3 c=turn*new Vector3(.204f,-.009f,-.40f);
            Vector3 d=turn*new Vector3(.117f,-.009f,-.31f);
            Vector3 thickness=turn*new Vector3(0f,.018f,0f);
            var surface=triangles[Tail];
            Quad(vertices,surface,a,b,c,d);
            Quad(vertices,surface,a+thickness,d+thickness,c+thickness,b+thickness);
            Quad(vertices,surface,a,a+thickness,b+thickness,b);
            Quad(vertices,surface,b,b+thickness,c+thickness,c);
            Quad(vertices,surface,c,c+thickness,d+thickness,d);
            Quad(vertices,surface,d,d+thickness,a+thickness,a);

            Vector3 lowerA=turn*new Vector3(.205f,-.205f,-.54f);
            Vector3 lowerB=turn*new Vector3(.205f,.205f,-.54f);
            Vector3 upperB=lowerB+Vector3.forward*.14f;
            Vector3 upperA=lowerA+Vector3.forward*.14f;
            Quad(vertices,surface,lowerA,lowerB,upperB,upperA);
            Quad(vertices,surface,lowerA,upperA,upperB,lowerB);
        }

        Stencil(vertices,triangles[Marking],radius,armorPiercing);
        var mesh=new Mesh{name=armorPiercing?"AP bomb with box tail":"HE bomb with box tail"};
        mesh.SetVertices(vertices);
        mesh.subMeshCount=triangles.Length;
        for(int i=0;i<triangles.Length;i++)mesh.SetTriangles(triangles[i],i);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    // Cyrillic paint stencils built into the two shared meshes. No font or extra renderer is needed.
    private static readonly int[] LetterF={4,14,21,21,14,4,4};
    private static readonly int[] LetterU={17,17,17,15,1,1,14};
    private static readonly int[] LetterG={31,16,16,16,16,16,16};
    private static readonly int[] LetterB={30,16,16,30,17,17,30};

    private static void Stencil(List<Vector3> vertices,List<int> indices,float radius,bool armorPiercing)
    {
        int[][] letters=armorPiercing?new[]{LetterB,LetterB}:new[]{LetterF,LetterU,LetterG};
        const float pixel=.020f;
        float angle=Mathf.PI/Sides;
        Vector3 face=new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0f);
        for(int side=-1;side<=1;side+=2)
        {
            Vector3 normal=face*side,across=Vector3.forward*side,up=Vector3.Cross(across,normal);
            Vector3 center=normal*(radius*Mathf.Cos(angle)+.001f);
            for(int letter=0;letter<letters.Length;letter++)
            for(int row=0;row<7;row++)
            for(int col=0;col<5;col++)
            {
                if((letters[letter][row]&(16>>col))==0)continue;
                Vector3 p=center+across*((letter*6+col-(letters.Length*6-1)*.5f)*pixel)+up*((2.5f-row)*pixel);
                Quad(vertices,indices,p,p+across*pixel,p+(across+up)*pixel,p+up*pixel);
            }
        }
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
