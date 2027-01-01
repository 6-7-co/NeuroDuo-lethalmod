using System;
using System.Collections.Generic;
using ModelReplacement;
using UnityEngine;

namespace NeuroWardrobe;

// Run after the API has retargeted the legs. Only touch the two supplied
// replacements, leaving the independent plytha costume and ragdolls alone.
[DefaultExecutionOrder(19000)]
internal sealed class HemDriver : MonoBehaviour
{
    readonly Dictionary<GameObject,Hem> active=new();
    readonly List<GameObject> expired=new();
    internal int Count => active.Count;
    internal float Peak;
    void LateUpdate()
    {
        if(BodyReplacementBase.allBodies==null)return;
        foreach(var body in BodyReplacementBase.allBodies)
        {
            if(!body || !body.isActiveAndEnabled || !body.replacementModel)continue;
            var model=body.replacementModel;
            if(!active.TryGetValue(model,out var hem))
            {
                string kind=body.GetType().FullName;
                if(kind!="Koryaga.NeuroDuo.Neuro" && kind!="Koryaga.NeuroDuo.Evil")continue;
                hem=Hem.Create(model);
                active.Add(model,hem);
                Debug.Log(hem==null?"HEM_UNSUPPORTED "+kind:"HEM_BOUND "+kind+" panels="+hem.Panels);
            }
            if(hem!=null)Peak=Mathf.Max(Peak,hem.Step(Time.deltaTime));
        }
        foreach(var pair in active)
            if(!pair.Key || !pair.Key.activeInHierarchy)expired.Add(pair.Key);
        foreach(var key in expired){if(key)active[key]?.Release();active.Remove(key);}
        expired.Clear();
    }
    void OnDisable()
    {
        foreach(var pair in active)if(pair.Key)pair.Value?.Release();
        active.Clear();
    }
}

internal sealed class Hem
{
    sealed class Lap
    {
        public Transform bone;
        public Quaternion rest;
        public Vector3 start,radial,offset;
        public Quaternion bind;
    }
    readonly List<Lap> laps=new();
    readonly List<(SkinnedMeshRenderer view,Transform[] original)> belts=new();
    readonly Dictionary<(Transform,bool),Transform> proxies=new();
    // The shirt and waistband share the motion of the pelvis only at the
    // seam. Private transforms let the rest of the spine animate normally.
    void FitBelt(GameObject model,Transform template)
    {
        foreach(var sk in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            bool coat=sk.name=="#Top Clo" || sk.name=="$Top Clo - OL";
            if(!coat && sk.name!="#Skirt" && sk.name!="$Skirt - OL")continue;
            var original=sk.bones;var array=(Transform[])original.Clone();
            for(int i=0;i<array.Length;i++)
            {
                var t=array[i];
                if(!t || (coat?t.name!="DEF-spine.001":!(t.name=="DEF-spine" || t.name=="DEF-spine.001" || t.name=="skirtbasebone")))continue;
                if(!proxies.TryGetValue((t,coat),out var child))
                {
                    child=new GameObject("Belt lining").transform;
                    child.SetParent(t,false);child.localScale=Vector3.one*(coat?1f:1.092f);
                    if(t.name=="DEF-spine.001")
                    {
                        child.SetParent(waist,true);
                        if(template)
                        {
                            var spine=template.parent.Find(t.name);
                            if(spine)
                            {
                                child.localPosition=template.InverseTransformPoint(spine.position);
                                child.localRotation=Quaternion.Inverse(template.rotation)*spine.rotation;
                            }
                        }
                    }
                    proxies.Add((t,coat),child);
                }
                array[i]=child;
            }
            belts.Add((sk,original));sk.bones=array;
        }
    }
    sealed class Panel
    {
        public readonly Transform[] bones=new Transform[4];
        public readonly Quaternion[] rest=new Quaternion[4];
        public Vector3 radial;
        public float sway,velocity;
        public Vector3 target,applied;
    }
    readonly List<Panel> panels=new();
    readonly Transform waist,left,right,leftKnee,rightKnee;
    public int Panels=>panels.Count;
    Vector3 previous,drift,down;
    Quaternion previousRotation;
    float length;
    Hem(Transform belt,Transform a,Transform b,Transform c,Transform d)
    {
        waist=belt;left=a;right=b;leftKnee=c;rightKnee=d;
        previous=belt.position;previousRotation=belt.rotation;
    }
    public static Hem Create(GameObject model)
    {
        var all=model.GetComponentsInChildren<Transform>(true);
        Transform Bone(string name)=>Array.Find(all,t=>t.name==name);
        var h=new Hem(Bone("skirtbasebone"),Bone("DEF-thigh.L"),Bone("DEF-thigh.R"),
            Bone("DEF-shin.L"),Bone("DEF-shin.R"));
        if(!h.waist || !h.left || !h.right || !h.leftKnee || !h.rightKnee)return null;
        Vector3 centre=Vector3.zero;
        foreach(Transform root in h.waist)
        {
            if(!root.name.StartsWith("Skirt",StringComparison.Ordinal))continue;
            var p=new Panel();var t=root;
            for(int j=0;j<4;j++)
            {
                if(!t)return null;
                p.bones[j]=t;p.rest[j]=t.localRotation;
                t=t.childCount>0?t.GetChild(0):null;
            }
            centre+=root.position;
            var dir=p.bones[3].position-root.position;
            h.down+=dir;h.length+=dir.magnitude;
            h.panels.Add(p);
        }
        if(h.Panels<8 || h.length<.01f)return null;
        centre/=h.Panels;h.length/=h.Panels;
        h.down=h.waist.InverseTransformDirection(h.down.normalized);
        foreach(var p in h.panels)
            p.radial=Vector3.ProjectOnPlane(h.waist.InverseTransformDirection(p.bones[0].position-centre),h.down).normalized;
        var x=h.panels[0].radial;var y=Vector3.Cross(h.down,x);
        float Phase(Panel p)=>Mathf.Atan2(Vector3.Dot(y,p.radial),Vector3.Dot(x,p.radial));
        h.panels.Sort((a,b)=>Phase(a).CompareTo(Phase(b)));
        // Equipping in a crouch must not turn a bent pose into the bind pose.
        Transform template=null,guide=null;
        foreach(var bundle in AssetBundle.GetAllLoadedAssetBundles())
        {
            if(bundle.name!="nwerobundle")continue;
            foreach(var source in bundle.LoadAllAssets<GameObject>())
            {
                if((source.name.EndsWith("_no_OL",StringComparison.Ordinal))!=(Bone("$Skirt - OL")==null))continue;
                var refBones=source.GetComponentsInChildren<Transform>(true);
                template=Array.Find(refBones,t=>t.name=="skirtbasebone");
                guide=Array.Find(refBones,t=>t.name=="Cardigan_Helper");
                if(template && guide)break;
            }
            break;
        }
        var helper=Bone("Cardigan_Helper");
        if(helper)foreach(Transform root in helper)
        {
            if(!root.name.StartsWith("cardigan",StringComparison.Ordinal))continue;
            var neutral=guide?guide.Find(root.name):null;
            var anchor=neutral && template?template:h.waist;
            if(!neutral || !template)neutral=root;
            var offset=anchor.InverseTransformPoint(neutral.position);
            var direction=Vector3.ProjectOnPlane(offset-h.waist.InverseTransformPoint(centre),h.down).normalized;
            h.laps.Add(new Lap{bone=root,rest=root.localRotation,start=root.localPosition,
                radial=direction,offset=offset,bind=Quaternion.Inverse(anchor.rotation)*neutral.rotation});
        }
        h.FitBelt(model,template);
        return h;
    }
    public void Release()
    {
        Restore();
        foreach(var item in belts)if(item.view)item.view.bones=item.original;
        foreach(var child in proxies.Values)if(child)UnityEngine.Object.Destroy(child.gameObject);
        proxies.Clear();belts.Clear();
    }
    void Restore()
    {
        foreach(var lap in laps)if(lap.bone){lap.bone.localPosition=lap.start;lap.bone.localRotation=lap.rest;}
        foreach(var p in panels)
            for(int j=0;j<4;j++)if(p.bones[j])p.bones[j].localRotation=p.rest[j];
    }
    // Express the thigh swing in the moving waistband frame. Signed angles
    // still identify the leading side when the knee has passed the old hem.
    static Vector3 Swing(Vector3 direction,Vector3 fall)
    {
        direction.Normalize();
        var plane=Vector3.ProjectOnPlane(direction,fall);
        return plane.normalized*Mathf.Atan2(plane.magnitude,Vector3.Dot(direction,fall))*Mathf.Rad2Deg;
    }
    static Vector3 Lift(Vector3 swing,Vector3 normal,float side)
    {
        // Blend over adjoining pleats, including the side of the leg.
        // Leave the first nine degrees to the natural flare of the skirt.
        float angle=swing.magnitude;
        if(angle<.01f)return Vector3.zero;
        var dir=swing/angle;
        float coverage=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.23f,.47f,Vector3.Dot(dir,normal)));
        float weight=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.67f,.06f,side));
        // Give the transition folds room beside the thigh as they lift.
        return Vector3.Slerp(dir,normal,.32f)*(Mathf.Clamp(angle-9f,0,110)*coverage*weight);
    }
    public float Step(float dt)
    {
        if(dt<=0 || !waist || !left || !right || !leftKnee || !rightKnee)return 0;
        Restore();
        var delta=waist.position-previous;
        bool snap=delta.magnitude>length*2 || dt>.15f || Quaternion.Angle(previousRotation,waist.rotation)>70;
        previous=waist.position;previousRotation=waist.rotation;
        dt=Mathf.Min(dt,.06f);
        drift=snap?Vector3.zero:Vector3.Lerp(drift,Vector3.ClampMagnitude(delta/Mathf.Max(dt,.001f),length*22),1-Mathf.Exp(-11*dt));
        var fall=waist.TransformDirection(down);
        var side=Vector3.ProjectOnPlane(left.position-right.position,fall).normalized;
        var a=Swing(leftKnee.position-left.position,fall);
        var b=Swing(rightKnee.position-right.position,fall);
        foreach(var p in panels)
        {
            var radial=waist.TransformDirection(p.radial);
            float across=Vector3.Dot(side,radial);
            var l=Lift(a,radial,across);
            var r=Lift(b,radial,-across);
            float influence=l.sqrMagnitude+r.sqrMagnitude;
            // The leg with the larger displacement drives the centre pleats.
            p.target=influence>.0001f?(l*l.sqrMagnitude+r*r.sqrMagnitude)/influence:Vector3.zero;
            var sway=-Vector3.Dot(drift,radial)/length*.39f+Vector3.Dot(Vector3.down,radial)*7;
            p.sway=snap?0:Mathf.SmoothDamp(p.sway,Mathf.Max(0,sway),ref p.velocity,.12f,100,dt);
        }
        float peak=0;
        for(int i=0;i<Panels;i++)
        {
            var p=panels[i];
            var neighbours=panels[(i+Panels-1)%Panels].target+panels[(i+1)%Panels].target;
            var target=p.target*.66f+neighbours*.17f;
            target+=waist.TransformDirection(p.radial)*p.sway;
            p.applied=target;
            var axis=Vector3.Cross(fall,target).normalized;
            float angle=target.magnitude;
            p.bones[0].rotation=Quaternion.AngleAxis(angle,axis)*p.bones[0].rotation;
            // Let the lower edge fall back towards the leg instead of
            // projecting a rigid plane out of the waistband.
            p.bones[2].rotation=Quaternion.AngleAxis(-.14f*angle,axis)*p.bones[2].rotation;
            peak=Mathf.Max(peak,angle);
        }
        foreach(var lap in laps)
        {
            if(!lap.bone)continue;
            var radial=waist.TransformDirection(lap.radial);
            Vector3 motion=Vector3.zero;
            float sum=0;
            foreach(var p in panels)
            {
                float w=Mathf.Max(0,Vector3.Dot(lap.radial,p.radial)-.79f);
                if(w==0)continue;
                motion+=w*p.applied;
                sum+=w;
            }
            if(sum>0)motion/=sum;
            motion+=radial*8;
            lap.bone.position=waist.TransformPoint(lap.offset)+radial*length*.075f-fall*(length*.24f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(25,83,motion.magnitude)));
            lap.bone.rotation=Quaternion.AngleAxis(motion.magnitude,Vector3.Cross(fall,motion).normalized)*waist.rotation*lap.bind;
        }
        return peak;
    }
}
