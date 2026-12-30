using System;
using System.Collections.Generic;
using UnityEngine;
namespace FoE {
    // A single static mesh for the landscape, one dynamic batch for the army.
    public sealed class PaintedMesh {
        readonly List<Vector3> v=new List<Vector3>();
        readonly List<Color32> colors=new List<Color32>();
        readonly List<int> ids=new List<int>();
        public readonly Mesh mesh=new Mesh();
        public PaintedMesh(Transform parent,Material material,string label,bool dynamicMesh){
            GameObject go=new GameObject(label);go.transform.SetParent(parent,false);
            mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            if(dynamicMesh)mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial=material;
        }
        public void Upload(){
            mesh.Clear();mesh.SetVertices(v);mesh.SetColors(colors);mesh.SetTriangles(ids,0);
            v.Clear();colors.Clear();ids.Clear();
        }
        static Color32 Ink(int rgb,float light){
            return new Color32((byte)Math.Min(255,((rgb>>16)&255)*light),(byte)Math.Min(255,((rgb>>8)&255)*light),(byte)Math.Min(255,(rgb&255)*light),255);
        }
        void Tri(Vector3 a,Vector3 b,Vector3 c,int color,float light){
            int k=v.Count;v.Add(a);v.Add(b);v.Add(c);
            var tint=Ink(color,light);colors.Add(tint);colors.Add(tint);colors.Add(tint);
            ids.Add(k);ids.Add(k+1);ids.Add(k+2);
        }
        public void Tile(float x,float z,float dx,float dz,float y,int color,float tone=1){
            var a=new Vector3(x-dx/2,y,z-dz/2);var b=a+Vector3.right*dx;
            var c=b+Vector3.forward*dz;var d=a+Vector3.forward*dz;
            Tri(a,b,c,color,tone);Tri(c,d,a,color,tone);
        }
        public void Cone(float x,float z,float y,float r,float top,float h,int color,int n=7,float squash=1){
            for(int i=0;i<n;i++){
                float a=2*Mathf.PI*i/n,b=2*Mathf.PI*(i+1)/n;
                var u=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a)*squash);
                var w=new Vector3(Mathf.Cos(b),0,Mathf.Sin(b)*squash);
                var p=new Vector3(x,y,z);var q=p+Vector3.up*h;
                float t=0.83f-0.19f*Mathf.Cos(a+0.8f);
                Tri(p+u*r,p+w*r,q+w*top,color,t);
                if(top>0){
                    Tri(p+u*r,q+w*top,q+u*top,color,t);
                    if(top!=r||h>0)Tri(q,q+u*top,q+w*top,color,1.04f);
                }
            }
        }
        public void Banner(float x,float z,float h,int col){
            Cone(x,z,0,.09f,.06f,h,0x503321,5);
            TileFlag(x,z,h,col);
        }
        void TileFlag(float x,float z,float h,int col){
            var a=new Vector3(x,h,z);var b=a+new Vector3(2,-.55f,0);
            Tri(a,b,a+Vector3.down*1.16f,col,1);
        }
        public void Ground(Valley g,int[][] camps){
            var rng=new System.Random(3401);
            for(int j=0;j<g.H;j++)for(int i=0;i<g.W;i++){
                int p=g.Index(i,j),k=g.Crossing(p);
                float x=2*i+1,z=-2*j-1;
                float light=.96f+.034f*Mathf.Sin(i*.32f+j*.15f)+.027f*Mathf.Cos(j*.43f-i*.15f)+(float)rng.NextDouble()*.065f;
                bool shore=i==g.L-1||i==g.R+1;
                bool road=Math.Abs(j-48-3*Mathf.Sin((i-64)*.11f))<1.35f&&i>16&&i<112;
                int color=shore?0xb5a876:road?0xc4a46e:0x849750;
                if(g.Water(p))color=k>=0?(g.Closed[k]?0x754132:0xb8a77c):i==g.L||i==g.R?0x49958c:0x286f80;
                Tile(x,z,2,2,0,color,light);
                if(g.Water(p)&&k<0&&rng.Next(3)==0)Tile(x,z,.64f,.07f,.02f,0x77b5b0);
                if(g.Blocked[p]){
                    // Camp footprints are handled below.
                    bool camp=false;foreach(var c in camps)if(Math.Abs(i-c[0])<=2&&Math.Abs(j-c[1])<=2)camp=true;
                    if(camp)continue;
                    float h=3.3f+(float)rng.NextDouble()*2;
                    Cone(x+.48f,z-.2f,.04f,1.52f,0,.001f,0x526836,8,.7f);
                    Cone(x,z,0,.21f,.14f,1.9f,0x735138,5);
                    Cone(x,z,1,1.48f,0,h*.72f,0x295639);
                    Cone(x,z,h*.43f,1.12f,0,h*.65f,0x42723b);
                    Cone(x,z,h*.77f,.8f,0,h*.46f,0x628637);
                } else if(!g.Water(p)&&!road&&!shore&&rng.Next(7)==0){
                    Cone(x,z,0,.16f,0,.36f,0xb2b764,4);
                }
            }
            foreach(var c in camps){
                float x=c[0]*2+1,z=-c[1]*2-1;
                Tile(x,z,10,10,.02f,0x9f8854);
                for(int t=-1;t<=1;t++){
                    float xx=x+t*3,zz=z+(t==0?1.5f:-1);
                    Cone(xx,zz,0,1.7f,1.55f,2,0xe2cc98,8);
                    Cone(xx,zz,2,2.1f,.12f,2.1f,0xb67a39,8);
                    Tile(xx,zz-1.86f,1,.8f,.07f,0x635238);
                }
                Banner(x,z+1,6,c==camps[0]?0x3569ef:0xd9412d);
            }
            Upload();
        }
        public void Man(float x,float z,bool selected,bool walking,float phase,bool detailed){
            if(selected)Cone(x,z,.07f,.89f,.72f,0,0xffdd71,10);
            Cone(x+.18f,z,.04f,.68f,0,0,0x485034,6,.66f);
            if(!detailed){
                Cone(x,z,.12f,.54f,.3f,1.6f,0x275dda,5);
                Cone(x,z,1.72f,.34f,0,.5f,0xd6d6bf,5);return;
            }
            float stride=walking?.18f*Mathf.Sin(phase):0;
            for(int i=-1;i<=1;i+=2)Cone(x+i*.17f,z+i*stride,.08f,.12f,.15f,.66f,0x46302c,4);
            Cone(x,z,.59f,.48f,.33f,.82f,0x2359b5,6);
            Cone(x,z,1.04f,.44f,.43f,.12f,0xc6944d,6);
            Cone(x,z,1.4f,.25f,.25f,.4f,0xe4aa77,6);
            Cone(x,z,1.71f,.37f,.12f,.35f,0xd3d5c8,6);
            Cone(x+.52f,z,.25f,.048f,.048f,2.5f,0x64482c,4);
            Cone(x+.52f,z,2.75f,.115f,0,.42f,0xe2ddd1,4);
            Cone(x-.36f,z-.26f,.59f,.26f,.26f,.87f,0x99522b,6,.55f);
        }
    }
}
