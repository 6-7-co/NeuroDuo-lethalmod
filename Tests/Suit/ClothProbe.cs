using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using NeuroWardrobe;
using Object=UnityEngine.Object;

// Runs only inside the isolated wardrobe profile. Test deformed triangles,
// including contacts between the sampled joints of adjacent pleats.
internal static class ClothProbe
{
    sealed class Surface
    {
        readonly SkinnedMeshRenderer source;
        readonly Mesh mesh=new Mesh();
        readonly List<Vector3> vertices=new();
        public readonly int[] index;
        public readonly Vector3[] v;
        public readonly Bounds[] bounds;
        public Surface(SkinnedMeshRenderer sk)
        {
            source=sk;
            source.BakeMesh(mesh,false);
            index=mesh.triangles;
            v=new Vector3[mesh.vertexCount];
            bounds=new Bounds[index.Length/3];
        }
        public void Update()
        {
            source.BakeMesh(mesh,false);
            mesh.GetVertices(vertices);
            var matrix=Matrix4x4.TRS(source.transform.position,source.transform.rotation,Vector3.one);
            for(int i=0;i<v.Length;i++)v[i]=matrix.MultiplyPoint3x4(vertices[i]);
            for(int i=0;i<bounds.Length;i++)
            {
                var b=new Bounds(v[index[3*i]],Vector3.zero);
                b.Encapsulate(v[index[3*i+1]]);b.Encapsulate(v[index[3*i+2]]);
                bounds[i]=b;
            }
        }
        public void Dispose()=>Object.DestroyImmediate(mesh);
    }
    static bool Cross(Vector3 a,Vector3 b,Vector3 p,Vector3 q,Vector3 r)
    {
        var d=b-a;var e=q-p;var f=r-p;
        var h=Vector3.Cross(d,f);
        float det=Vector3.Dot(e,h);
        if(Mathf.Abs(det)<1e-12f)return false;
        var s=a-p;float u=Vector3.Dot(s,h)/det;
        if(u<0 || u>1)return false;
        var k=Vector3.Cross(s,e);float v=Vector3.Dot(d,k)/det;
        if(v<0 || v+u>1)return false;
        float t=Vector3.Dot(f,k)/det;
        return t>=0 && t<=1;
    }
    static int Count(Surface cloth,Surface body,ref Bounds contact)
    {
        var region=cloth.bounds[0];
        foreach(var b in cloth.bounds)region.Encapsulate(b);
        // Index faces in horizontal slices to keep a full gait sweep fast.
        var bins=new List<int>[64];
        for(int i=0;i<bins.Length;i++)bins[i]=new List<int>();
        float scale=63/region.size.y;float origin=region.min.y;
        int Slice(float y)=>Mathf.Clamp((int)((y-origin)*scale),0,63);
        var first=new int[cloth.bounds.Length];
        for(int i=0;i<cloth.bounds.Length;i++)
        {
            first[i]=Slice(cloth.bounds[i].min.y);
            int last=Slice(cloth.bounds[i].max.y);
            for(int k=first[i];k<=last;k++)bins[k].Add(i);
        }
        int hits=0;
        for(int j=0;j<body.bounds.Length;j++)
        {
            if(!region.Intersects(body.bounds[j]))continue;
            var a=body.v[body.index[3*j]];var b=body.v[body.index[3*j+1]];var c=body.v[body.index[3*j+2]];
            int low=Slice(body.bounds[j].min.y);int high=Slice(body.bounds[j].max.y);
            for(int k=low;k<=high;k++)
            foreach(int i in bins[k])
            {
                if((k!=low && k!=first[i]) || !cloth.bounds[i].Intersects(body.bounds[j]))continue;
                var p=cloth.v[cloth.index[3*i]];var q=cloth.v[cloth.index[3*i+1]];var r=cloth.v[cloth.index[3*i+2]];
                if(Cross(a,b,p,q,r)||Cross(b,c,p,q,r)||Cross(c,a,p,q,r)||
                   Cross(p,q,a,b,c)||Cross(q,r,a,b,c)||Cross(r,p,a,b,c))
                {
                    if(hits==0)contact=cloth.bounds[i];else contact.Encapsulate(cloth.bounds[i]);
                    hits++;
                }
            }
        }
        return hits;
    }
    public static void Run()
    {
        var bundle=AssetBundle.GetAllLoadedAssetBundles().Single(b=>b.name=="nwerobundle");
        int total=0,bad=0;
        foreach(var prefab in bundle.LoadAllAssets<GameObject>())
        {
            var obj=Object.Instantiate(prefab);
            obj.transform.localScale*=.014f;
            var all=obj.GetComponentsInChildren<Transform>(true);
            Transform Bone(string name)=>all.First(t=>t.name==name);
            var left=Bone("DEF-thigh.L");var right=Bone("DEF-thigh.R");
            var hip=(left.position+right.position)*.5f;
            obj.transform.position-=hip;
            var kneeL=Bone("DEF-shin.L");var kneeR=Bone("DEF-shin.R");
            var l=left.rotation;var r=right.rotation;
            var kl=kneeL.localRotation;var kr=kneeR.localRotation;
            var hem=Hem.Create(obj);
            var cloth=new Surface(Bone("#Skirt").GetComponent<SkinnedMeshRenderer>());
            var body=new Surface(Bone("#Body").GetComponent<SkinnedMeshRenderer>());
            var boots=new Surface(Bone("#Bottom Clo").GetComponent<SkinnedMeshRenderer>());
            Debug.Log("PROBE "+obj.name+" thigh="+left.position.ToString("F3")+" knee="+kneeL.position.ToString("F3")+" hem="+Bone("Skirt.007").position.ToString("F3"));
            var top=new Surface(Bone("#Top Clo").GetComponent<SkinnedMeshRenderer>());
            int failures=0,poses=0;
            void Pose(string name,float a,float b,float spread=0,int frames=1)
            {
                left.rotation=Quaternion.Euler(a,0,-spread)*l;
                right.rotation=Quaternion.Euler(b,0,spread)*r;
                kneeL.localRotation=kl;kneeR.localRotation=kr;
                kneeL.rotation=Quaternion.AngleAxis(-Mathf.Max(0,a),Vector3.right)*kneeL.rotation;
                kneeR.rotation=Quaternion.AngleAxis(-Mathf.Max(0,b),Vector3.right)*kneeR.rotation;
                for(int i=0;i<frames;i++)hem.Step(1f/60);
                cloth.Update();body.Update();boots.Update();
                var contact=new Bounds();var other=new Bounds();
                int n=Count(cloth,body,ref contact);int m=Count(cloth,boots,ref other);
                top.Update();
                var clip=new Bounds();
                int upper=Count(cloth,top,ref clip);
                poses++;
                if(n+m+upper>0)failures++;
                if(n+m+upper>0 || poses<=9)Debug.Log($"PROBE {name} {n}+{m} top={upper} min {clip.min:F3} max {clip.max:F3}");
            }
            // Positive control. A raised thigh must cross an uncorrected
            // skirt, otherwise a transform mismatch could hide every failure.
            left.rotation=Quaternion.Euler(75,0,0)*l;
            cloth.Update();body.Update();
            var controlBounds=new Bounds();
            int control=Count(cloth,body,ref controlBounds);
            if(control==0)throw new InvalidOperationException("No contact in control pose");
            Debug.Log("PROBE uncorrected contact pairs="+control);
            Pose("idle",0,0,0,20);
            Pose("step",30,-20,0,18);
            Pose("run",55,-35,3,18);
            Pose("swap",-35,55,3);
            Pose("jump",70,5,6,18);
            Pose("crouch",85,85,5,18);
            Pose("deep",105,105,4,18);
            Pose("side",0,0,28,18);
            Pose("stand",0,0);
            for(int i=0;i<36;i++)
            {
                float phase=i*Mathf.PI/18;float cycle=Mathf.Sin(phase);
                Pose("stride"+i,11+48*cycle,11-48*cycle,4*Mathf.Cos(phase));
                Pose("squat"+i,45+50*cycle,45+44*cycle,7);
            }
            for(int i=-40;i<=100;i+=20)
            for(int j=-40;j<=100;j+=20)
                Pose("legs"+i+"/"+j,i,j,3);
            for(int i=0;i<32;i++)
            {
                float phase=i*Mathf.PI/16;
                obj.transform.position+=new Vector3(.045f,0,-.076f);
                Pose("strafe"+i,22+41*Mathf.Cos(phase),18-43*Mathf.Cos(phase),6+16*Mathf.Sin(phase));
            }
            obj.transform.position+=Vector3.one*8;
            Pose("teleport",85,86,0);
            for(int i=0;i<15;i++)
            {
                Pose("lungeL"+i,95,-14,2*i);
                Pose("lungeR"+i,-14,95,2*i);
            }
            var spine=Bone("DEF-spine.001");
            var rest=spine.localRotation;
            obj.transform.position-=Vector3.one*8;
            for(int i=-3;i<=3;i++)
            {
                spine.localRotation=rest;
                spine.rotation=Quaternion.Euler(i*6,3*i,2*i)*spine.rotation;
                Pose("bend"+i,0,0);
                Pose("lean"+i,85,83,4);
                Pose("strideLean"+i,45,-28,3);
            }
            Debug.Log($"PROBE {obj.name} poses={poses} failed={failures}");
            hem.Release();
            total+=poses;bad+=failures;
            cloth.Dispose();body.Dispose();boots.Dispose();top.Dispose();
            Object.DestroyImmediate(obj);
        }
        if(total<458 || bad!=0)throw new InvalidOperationException($"contacts in {bad}/{total} poses");
        Debug.Log($"HEM_CHECK PASS checked={total} contacts=0");
    }
}
