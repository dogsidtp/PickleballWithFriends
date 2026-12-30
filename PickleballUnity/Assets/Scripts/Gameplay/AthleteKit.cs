using System.Collections.Generic;
using UnityEngine;

namespace PickleballGame.Gameplay
{
    // Construct a single weighted mesh in the original rig's bind pose. The FBX stays untouched.
    sealed class AthleteKit
    {
        const int N=20, Skin=0, Jersey=1, Ink=2, Trim=3, White=4, Hair=5, Dark=6, Lip=7;
        readonly List<Vector3> vertices=new();
        readonly List<BoneWeight> weights=new();
        readonly List<int>[] faces=new List<int>[8];
        readonly List<Transform> joints=new();
        readonly Dictionary<string,int> ids=new();
        readonly Transform root;
        readonly SkinnedMeshRenderer renderer;
        readonly bool red;
        readonly Matrix4x4 toMesh;
        int previous=-1;

        public static void Fit(Transform player, int index)
        {
            var skin=player.GetComponentInChildren<SkinnedMeshRenderer>();
            if(!skin || !skin.sharedMesh || skin.sharedMesh.name=="Court Pro") return;
            new AthleteKit(player,skin,index==0).Build();
        }

        AthleteKit(Transform player,SkinnedMeshRenderer skin,bool first)
        {
            root=player;
            renderer=skin;
            red=first;
            toMesh=skin.transform.worldToLocalMatrix*root.localToWorldMatrix;
            for(int i=0;i<faces.Length;i++) faces[i]=new List<int>();
            foreach(var t in root.GetComponentsInChildren<Transform>())
            {
                ids[t.name]=joints.Count;
                joints.Add(t);
            }
        }

        Vector3 Pos(string bone)=>root.InverseTransformPoint(joints[ids[bone]].position);
        void Begin()=>previous=-1;
        void Ring(string bone, Vector3 center, Vector3 axis, float width, float depth, int color,
                  string blend=null, float mix=0, bool stripe=false)
        {
            var x=Vector3.Cross(axis.normalized,Vector3.forward).normalized;
            if(x.sqrMagnitude<0.1f) x=Vector3.right;
            var z=Vector3.Cross(x,axis.normalized);
            int start=vertices.Count;
            var w=new BoneWeight {boneIndex0=ids[bone],weight0=1-mix,boneIndex1=ids[blend??bone],weight1=mix};
            for(int i=0;i<N;i++)
            {
                float a=i*2*Mathf.PI/N;
                vertices.Add(toMesh.MultiplyPoint3x4(center+x*(width*Mathf.Cos(a))+z*(depth*Mathf.Sin(a))));
                weights.Add(w);
                if(previous<0) continue;
                int j=(i+1)%N;
                var f=faces[stripe && (i%10==0 || i%10==9) ? Trim : color];
                f.Add(previous+i); f.Add(start+i); f.Add(start+j);
                f.Add(previous+i); f.Add(start+j); f.Add(previous+j);
            }
            previous=start;
        }

        void Oval(string bone, Vector3 center, float x,float y,float z,int color,float roll=0)
        {
            Begin();
            Vector3 axis=Quaternion.AngleAxis(roll,Vector3.forward)*Vector3.up;
            for(int i=0;i<=10;i++)
            {
                float a=(i-5)*Mathf.PI/10;
                Ring(bone,center+axis*(Mathf.Sin(a)*y),axis,x*Mathf.Cos(a),z*Mathf.Cos(a),color);
            }
        }

        void Build()
        {
            const string hip="Hips", chest="Chest", head="Head";
            Vector3 up=Vector3.up;
            Oval(hip,Pos(hip),.168f,.123f,.123f,Ink);
            // Taper the waist into a broad shoulder yoke. Two narrow hem bands.
            Begin();
            void Shirt(float y,float width,float depth,float z,int mat,float weight)
            {
                bool lower=weight<.5f;
                Ring(lower?hip:"Spine",new Vector3(0,y,z),up,width,depth,mat,
                    lower?"Spine":chest,lower?weight*2:weight*2-1,mat==Jersey);
            }
            Shirt(.794f,.151f,.112f,0,Ink,0);
            Shirt(.82f,.173f,.13f,0,Ink,0);
            Shirt(.836f,.172f,.13f,0,Trim,0);
            Shirt(.859f,.176f,.129f,0,Jersey,.03f);
            Shirt(.878f,.167f,.123f,.004f,Jersey,.06f);
            Shirt(.901f,.172f,.126f,.01f,Jersey,.1f);
            Shirt(.96f,.155f,.119f,.018f,Jersey,.21f);
            Shirt(1.06f,.17f,.122f,.045f,Jersey,.5f);
            Shirt(1.144f,.199f,.136f,.071f,Jersey,.84f);
            Shirt(1.19f,.208f,.134f,.089f,Jersey,1);
            Shirt(1.205f,.211f,.13f,.095f,White,1);
            Shirt(1.265f,.215f,.115f,.115f,Jersey,1);
            Shirt(1.298f,.167f,.096f,.126f,Ink,1);
            Shirt(1.317f,.085f,.08f,.13f,Ink,1);
            Shirt(1.319f,.059f,.066f,.13f,Trim,1);
            Oval("Neck",Pos("Neck")+up*.025f,.069f,.111f,.073f,Skin);
            // Chest crest and contrasting back chevrons.
            Oval(chest,new Vector3(-.091f,1.239f,.224f),.028f,.009f,.007f,White,20);
            foreach(int s in new[]{-1,1})
            {
                Oval(chest,new Vector3(.035f*s,1.145f,-.065f),.041f,.009f,.009f,White,24*s);
                Limb(s);
            }

            Vector3 h=Pos(head)+new Vector3(0,.087f,.006f);
            Begin();
            void Face(float y,float x,float z,float f,int mat)=>Ring(head,h+new Vector3(0,y,f),up,x,z,mat);
            Face(-.129f,.002f,.002f,.052f,Skin);
            Face(-.119f,.048f,.055f,.046f,Skin);
            Face(-.087f,.088f,.093f,.019f,Skin);
            Face(-.025f,.112f,.115f,.005f,Skin);
            Face(.049f,.115f,.117f,0,Skin);
            Face(.11f,.087f,.095f,0,Skin);
            Face(.14f,0,0,0,Skin);
            Oval(head,h+new Vector3(0,-.044f,.117f),.014f,.018f,.015f,Skin);
            Oval(head,h+new Vector3(0,-.078f,.114f),.026f,.004f,.005f,Lip);
            foreach(int s in new[]{-1,1})
            {
                Oval(head,h+new Vector3(.106f*s,-.026f,0),.02f,.033f,.019f,Skin);
                Oval(head,h+new Vector3(.044f*s,-.013f,.109f),.018f,.021f,.009f,White);
                Oval(head,h+new Vector3(.043f*s,-.012f,.115f),.012f,.018f,.007f,Dark);
                Oval(head,h+new Vector3(.043f*s-.003f,-.005f,.121f),.004f,.005f,.003f,White);
                Oval(head,h+new Vector3(.045f*s,.017f,.11f),.026f,.006f,.006f,Hair,s*12);
            }
            Oval(head,h+new Vector3(0,.034f,-.047f),.121f,.124f,.101f,Hair);
            for(int i=-2;i<=2;i++)
                Oval(head,h+new Vector3(.037f*i,.117f-.007f*i*i,.016f),.057f,.052f,.098f,Hair,red?-26:23);
            Begin();
            Face(.035f,.12f,.127f,0,Jersey);
            Face(.046f,.124f,.129f,0,Trim);
            Face(.077f,.125f,.13f,0,Jersey);
            Face(.079f,.114f,.118f,0,Ink);
            if(red) Oval(head,h+new Vector3(0,.044f,.111f),.121f,.009f,.083f,Jersey);
            Finish();
        }

        void Limb(int s)
        {
            string suffix=s<0?"_L":"_R";
            string thigh="UpperLeg"+suffix, shin="LowerLeg"+suffix, shoe="Foot"+suffix;
            string arm="UpperArm"+suffix, fore="LowerArm"+suffix, hand="Hand"+suffix;
            void Segment(string bone,string end,float t,float radius,int color,bool stripe=false)
            {
                Vector3 axis=Pos(end)-Pos(bone);
                Ring(bone,Pos(bone)+axis*t,axis,radius,radius*.97f,color,null,0,stripe);
            }
            void Joint(string a,string b,string c,float radius)
            {
                var axis=(Pos(c)-Pos(a)).normalized;
                Ring(ids.ContainsKey(b+"_Bend") ? b+"_Bend" : b,Pos(b),axis,radius,radius,Skin);
            }
            Begin();
            Segment(thigh,shin,-.13f,.06f,Ink);
            Segment(thigh,shin,.08f,.112f,Ink,true);
            Segment(thigh,shin,.4f,.105f,Ink,true);
            Segment(thigh,shin,.44f,.105f,White);
            Segment(thigh,shin,.5f,.103f,Ink);
            Segment(thigh,shin,.49f,.082f,Ink);
            Segment(thigh,shin,.65f,.08f,Skin);
            Segment(thigh,shin,.86f,.063f,Skin);
            Joint(thigh,shin,shoe,.066f);
            Segment(shin,shoe,.14f,.058f,Skin);
            Segment(shin,shoe,.32f,.068f,Skin);
            Segment(shin,shoe,.58f,.051f,Skin);
            Segment(shin,shoe,.63f,.052f,White);
            Segment(shin,shoe,.67f,.052f,Jersey);
            Segment(shin,shoe,.7f,.051f,White);
            Segment(shin,shoe,.74f,.05f,Ink);
            Segment(shin,shoe,1.06f,.041f,White);
            var p=Pos(shoe);
            Begin();
            void Sole(float y,float width,float length,float z,int mat)=>
                Ring(shoe,p+new Vector3(0,y,z),Vector3.up,width,length,mat);
            Sole(-.094f,0,0,.045f,Ink);
            Sole(-.093f,.072f,.138f,.053f,Ink);
            Sole(-.081f,.076f,.14f,.053f,Ink);
            Sole(-.059f,.078f,.142f,.053f,White);
            Sole(-.05f,.076f,.141f,.053f,Trim);
            Sole(-.021f,.07f,.127f,.045f,White);
            Sole(.013f,.062f,.081f,.002f,White);
            Sole(.031f,.06f,.073f,0,Jersey);
            Sole(.034f,0,0,0,Ink);
            for(int i=0;i<3;i++) Oval(shoe,p+new Vector3(0,.017f-i*.009f,.061f+i*.022f),.039f,.005f,.007f,Ink);
            Begin();
            Segment(arm,fore,-.25f,.008f,Jersey);
            Segment(arm,fore,-.16f,.063f,Jersey);
            Segment(arm,fore,.1f,.091f,Jersey);
            Segment(arm,fore,.39f,.076f,Jersey);
            Segment(arm,fore,.44f,.076f,Trim);
            Segment(arm,fore,.49f,.074f,Ink);
            Segment(arm,fore,.49f,.061f,Ink);
            Segment(arm,fore,.63f,.064f,Skin);
            Segment(arm,fore,.88f,.045f,Skin);
            Joint(arm,fore,hand,.048f);
            Segment(fore,hand,.18f,.055f,Skin);
            Segment(fore,hand,.57f,.043f,Skin);
            Segment(fore,hand,.73f,.038f,Skin);
            Segment(fore,hand,.76f,.041f,White);
            Segment(fore,hand,.89f,.041f,Jersey);
            Segment(fore,hand,.92f,.037f,White);
            Segment(fore,hand,1,.034f,Skin);
            Oval(hand,Pos(hand)+new Vector3(-s*.01f,0,.018f),.044f,.052f,.054f,Skin);
            Oval(hand,Pos(hand)+new Vector3(-s*.035f,.022f,.017f),.022f,.028f,.038f,Skin);
        }

        void Finish()
        {
            var mesh=new Mesh {name="Court Pro"};
            mesh.SetVertices(vertices);
            mesh.boneWeights=weights.ToArray();
            mesh.bindposes=joints.ConvertAll(t=>t.worldToLocalMatrix*renderer.transform.localToWorldMatrix).ToArray();
            mesh.subMeshCount=faces.Length;
            for(int i=0;i<faces.Length;i++) mesh.SetTriangles(faces[i],i);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            string[] palette={red?"E09A70":"C17B55",red?"F13846":"009FAE","16203A",red?"FFBB4A":"ACF354","F6FAFF",red?"402638":"231C29","14172A","803C36"};
            var materials=new Material[palette.Length];
            for(int i=0;i<palette.Length;i++)
            {
                var mat=new Material(renderer.sharedMaterial) { name="Court Pro "+i };
                ColorUtility.TryParseHtmlString("#"+palette[i],out var color);
                mat.SetColor("_BaseColor",color);
                mat.SetFloat("_Smoothness",i==Dark?.5f:.23f);
                materials[i]=mat;
            }
            renderer.bones=joints.ToArray();
            renderer.sharedMesh=mesh;
            renderer.sharedMaterials=materials;
            renderer.localBounds=new Bounds(mesh.bounds.center,Vector3.one*4);
        }
    }
}
