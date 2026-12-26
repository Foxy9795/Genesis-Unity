using System;
using UnityEngine;

namespace Genesis
{
    internal sealed class RiverTraderModels
    {
        [Serializable] private sealed class FileData { public ArchitectureModels.Surface near,far; }
        private readonly Material[][] finishes;
        private readonly Mesh close,distant;
        internal readonly Mesh Wake;
        internal readonly Material WakeMaterial;

        internal RiverTraderModels(Color[] banners)
        {
            var payload=Resources.Load<TextAsset>("Genesis/RiverTrader");
            var data=JsonUtility.FromJson<FileData>(payload.text);
            close=data.near.Create("River trader · detail");
            distant=data.far.Create("River trader · distant");
            var shader=Resources.Load<Shader>("Genesis/Architecture");
            Material Surface(string name,Color color,float smoothness=.1f,float metal=0,bool oak=false) =>
                ArchitectureModels.SurfaceMaterial(shader,name,color,smoothness,metal,
                    oak?"OakGrain":null,oak?"OakGrainNormal":null,.38f);
            var common=new[]{
                Surface("Tarred hull",new Color(.40f,.265f,.185f),.29f,0,true),
                Surface("Deck and rails",new Color(.71f,.56f,.37f),.17f,0,true),
                Surface("Sail linen",new Color(.85f,.78f,.64f),.07f),
                null,
                Surface("Plank laps",new Color(.20f,.15f,.11f)),
                Surface("Iron straps",new Color(.34f,.31f,.27f),.32f,.36f),
                Surface("Rigging",new Color(.54f,.45f,.32f)),
            };
            finishes=new Material[banners.Length][];
            for(int side=0;side<banners.Length;side++)
            {
                finishes[side]=(Material[])common.Clone();
                finishes[side][3]=Surface("Dyed pennant",Color.Lerp(banners[side],new Color(.50f,.38f,.27f),.34f));
            }
            Wake=new Mesh{name="Stern wake",
                vertices=new[]{new Vector3(-2.3f,.016f,-7.4f),new Vector3(-2.3f,.016f,-.9f),
                    new Vector3(2.3f,.016f,-.9f),new Vector3(2.3f,.016f,-7.4f)},
                uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right},
                triangles=new[]{0,1,2,0,2,3}};
            WakeMaterial=new Material(Resources.Load<Shader>("Genesis/Wake"));
        }

        internal Transform Attach(Transform parent,int side)
        {
            var hull=ArchitectureModels.Attach(parent,"Clinker-built river trader",finishes[side],close,distant,Vector3.one);
            hull.localRotation=Quaternion.Euler(0,180,0);
            return hull;
        }
    }
}

