using System;
using UnityEngine;

namespace Genesis
{
    internal static class HumanModels
    {
        [Serializable] private sealed class PartData
        {
            public float[] positions, normals, colors;
            public int[] triangles;

            public Mesh Create(string label)
            {
                int count=positions.Length/3;
                var vertices=new Vector3[count];
                var directions=new Vector3[count];
                var paint=new Color[count];
                var indices=(int[])triangles.Clone();
                for(int i=0;i<count;i++)
                {
                    // The shared asset faces -Z in Three.js. Unity characters face +Z.
                    vertices[i]=new Vector3(positions[i*3],positions[i*3+1],-positions[i*3+2]);
                    directions[i]=new Vector3(normals[i*3],normals[i*3+1],-normals[i*3+2]);
                    paint[i]=new Color(colors[i*4],colors[i*4+1],colors[i*4+2],colors[i*4+3]);
                }
                for(int i=0;i<indices.Length;i+=3)
                    (indices[i+1],indices[i+2])=(indices[i+2],indices[i+1]);
                var mesh=new Mesh{name=label,vertices=vertices,normals=directions,colors=paint,triangles=indices};
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        [Serializable] private sealed class Detail
        {
            public PartData coat, head, arm, leg, helmet, shield;
        }

        [Serializable] private sealed class FileData
        {
            public Detail near, far;
        }

        internal enum Part { Coat, Head, Arm, Leg, Helmet, Shield }
        private static Mesh[][] lods;

        internal static Mesh Get(Part part,bool close)
        {
            if(lods==null)
            {
                var asset=Resources.Load<TextAsset>("Genesis/HumanFigure");
                var data=JsonUtility.FromJson<FileData>(asset.text);
                lods=new[]{Create(data.far),Create(data.near)};
            }
            return lods[close?1:0][(int)part];
        }

        private static Mesh[] Create(Detail data) => new[]{
            data.coat.Create("Tailored coat"),data.head.Create("Human head"),
            data.arm.Create("Sleeve and bracer"),data.leg.Create("Breeches and boot"),
            data.helmet.Create("Infantry helmet"),data.shield.Create("Shield"),
        };
    }
}
