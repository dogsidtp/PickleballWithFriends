using UnityEngine;
using System.Collections.Generic;
using UnityEngine.Rendering;

namespace PickleballGame.Feel
{
    public sealed class ArenaStyle : MonoBehaviour
    {
        readonly List<Material> materials = new List<Material>();
        readonly List<Mesh> meshes = new List<Mesh>();
        readonly Dictionary<string,List<CombineInstance>> groups = new Dictionary<string,List<CombineInstance>>();
        readonly System.Random random = new System.Random(717);
        GameObject stands, reverse;
        public void ShowReverse(bool visible)
        {
            if(!stands) return;
            if(visible && !reverse)
            {
                // Share the combined meshes and materials, facing the other end.
                reverse=Instantiate(stands,stands.transform.parent,true);
                reverse.transform.rotation=Quaternion.Euler(0,180,0);
                foreach(Transform row in reverse.transform) row.gameObject.layer=LocalSplitView.RightLayer;
            }
            if(reverse) reverse.SetActive(visible);
        }
        Material template;
        Mesh cube;
        Matrix4x4 section;
        float Rand() => (float)random.NextDouble();

        Material Paint(Material source, string hex)
        {
            var mat = new Material(source);
            ColorUtility.TryParseHtmlString("#"+hex,out Color color);
            mat.color=color;
            mat.SetFloat("_Smoothness",.16f);
            materials.Add(mat);
            return mat;
        }

        public void Setup()
        {
            var court=GameObject.Find("Court_Arena");
            if(!court || template) return;
            var palette=new Dictionary<string,string>{
                {"Mat_Court_Service","1854AC"},{"Mat_Court_Kitchen","128892"},
                {"Mat_Court_Apron","104154"},{"Mat_Stadium_Ground","102338"},
                {"Mat_Fence_Panel","0B1D36"},{"Mat_Fence_Frame","1D334C"}
            };
            foreach(var mesh in court.GetComponentsInChildren<MeshRenderer>())
            {
                if(mesh.name.StartsWith("Court_Barrier_"))
                {
                    // The wall behind a player must not obscure that player's feet.
                    if(mesh.name.EndsWith("_Far") || mesh.name=="Court_Barrier_Posts") mesh.gameObject.layer=LocalSplitView.LeftLayer;
                    if(mesh.name.Contains("_Near_")) mesh.gameObject.layer=LocalSplitView.RightLayer;
                }
                var mat=mesh.sharedMaterial;
                if(!mat) continue;
                if(mat.name=="Mat_Court_Service") template=mat;
                if(palette.TryGetValue(mat.name,out string color)) mesh.sharedMaterial=Paint(mat,color);
            }
            if(!template) return;
            if(RenderSettings.sun)
            {
                RenderSettings.sun.transform.rotation=Quaternion.Euler(46,-38,0);
                RenderSettings.sun.color=new Color(1,.932f,.825f);
                RenderSettings.sun.shadowStrength=.62f;
            }
            cube=Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            Stand(new Vector3(0,0,10.3f),0,22);
            Stand(new Vector3(-6.4f,0,-1),-90,17);
            Stand(new Vector3(6.4f,0,-1),90,17);
            // A single static draw per colour, no individual spectator objects or colliders.
            stands=new GameObject("Arena stands");
            stands.transform.SetParent(court.transform,true);
            foreach(var g in groups)
            {
                var mesh=new Mesh { indexFormat=IndexFormat.UInt32 };
                mesh.CombineMeshes(g.Value.ToArray());
                meshes.Add(mesh);
                var go=new GameObject("Tribune "+g.Key);
                go.transform.SetParent(stands.transform,true);
                go.layer=LocalSplitView.LeftLayer;
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                var mr=go.AddComponent<MeshRenderer>();
                mr.sharedMaterial=Paint(template,g.Key);
                if(g.Key!="26CBB9" && g.Key!="EDF1DE")
                    mr.sharedMaterial.color *= new Color(.49f,.53f,.62f,1);
                mr.shadowCastingMode=ShadowCastingMode.Off;
            }
            groups.Clear();
        }

        void Box(string color,float x,float y,float z,float w,float h,float d,float roll=0)
        {
            if(!groups.TryGetValue(color,out var items)) groups[color]=items=new List<CombineInstance>();
            items.Add(new CombineInstance{mesh=cube,transform=section*Matrix4x4.TRS(
                new Vector3(x,y,z),Quaternion.Euler(0,0,roll),new Vector3(w,h,d))});
        }

        void Stand(Vector3 origin,float yaw,int half)
        {
            section=Matrix4x4.TRS(origin,Quaternion.Euler(0,yaw,0),Vector3.one);
            string[] shirts={"236881","162B46","255291","A84C45","BDAC90","447B79","354361"};
            string[] skins={"AC7250","784836","DBA779"};
            const string navy="101F36", slate="243957", mint="26CBB9";
            float width=half*1.28f+.64f;
            Box(navy,0,3,7,width+12,8,.4f);
            Box(navy,0,.78f,-.48f,width,1.64f,.15f);
            Box(mint,0,1.58f,-.57f,width,.035f,.05f);
            Box(slate,0,6.4f,5.5f,width,.23f,3.4f);
            Box(mint,0,6.26f,3.8f,width,.055f,.08f);
            for(int i=-half;i<=half;i+=4)
            {
                Box(slate,i*.64f,3,6.6f,.14f,6,.2f);
                Box("EDF1DE",i*.64f,6.14f,4.2f,1.65f,.12f,.32f);
            }
            for(int row=0;row<7;row++)
            {
                float y=.64f+row*.51f,z=.76f*row;
                Box(navy,0,y-.4f,z,width,.8f,.78f);
                Box(slate,0,y,z,width,.055f,.78f);
                for(int i=-half;i<=half;i++)
                {
                    float x=.64f*i;
                    if(Mathf.Abs(i)%10==5)
                    {
                        Box("447B79",x,y-.12f,z-.37f,.58f,.23f,.25f);
                        continue;
                    }
                    Box("255291",x,y+.48f,z+.22f,.47f,.72f,.1f);
                    if(Rand()<.17f) continue;
                    string skin=skins[random.Next(skins.Length)],shirt=shirts[random.Next(shirts.Length)];
                    float chest=y+.62f+Rand()*.14f;
                    float lean=Rand()*.11f-.055f;
                    Box(navy,x,y+.37f,z-.12f,.36f,.19f,.49f);
                    Box(shirt,x+lean,chest,z,.4f,.51f,.28f,-lean*140);
                    Box(skin,x+lean,chest+.36f,z-.04f,.204f,.235f,.21f);
                    Box(Rand()<.84f?navy:shirt,x+lean,chest+.47f,z-.03f,.228f,.108f,.245f);
                    for(int side=-1;side<=1;side+=2)
                        Box(skin,x+lean+side*.187f,chest-.08f,z-.12f,.086f,.27f,.13f,-side*18);
                }
            }
            Box(navy,0,3.24f,2.56f,width,.68f,.13f);
            Box(mint,0,2.92f,2.47f,width,.045f,.08f);
            for(int i=-half;i<=half;i+=6)
                for(int j=0;j<3;j++) Box(j==2?"EDF1DE":mint,.64f*i+j*.25f,3.25f,2.47f,.15f,.4f,.04f,-24);
        }
        void OnDestroy()
        {
            foreach(var m in meshes) Destroy(m);
            foreach(var m in materials) Destroy(m);
        }
    }
}
