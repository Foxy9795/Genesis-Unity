using System;
using UnityEngine;

namespace Genesis
{
    internal static class ArchitectureModels
    {
        internal enum Model { Cottage, Barn, Tower }

        [Serializable] internal sealed class MaterialGroup { public int[] indices; }
        [Serializable] private sealed class Detail { public Surface cottage, barn, tower; }
        [Serializable] private sealed class FileData { public Detail near, far; }

        [Serializable] internal sealed class Surface
        {
            public float[] positions, normals, uv, shade;
            public MaterialGroup[] triangles;

            public Mesh Create(string label)
            {
                int count=shade.Length;
                var vertices=new Vector3[count];
                var directions=new Vector3[count];
                var coordinates=new Vector2[count];
                var colors=new Color[count];
                for(int i=0;i<count;i++)
                {
                    // Reflect the Blender export in Z for Unity's coordinate system.
                    vertices[i]=new Vector3(positions[i*3],positions[i*3+1],-positions[i*3+2]);
                    directions[i]=new Vector3(normals[i*3],normals[i*3+1],-normals[i*3+2]);
                    coordinates[i]=new Vector2(uv[i*2],uv[i*2+1]);
                    colors[i]=new Color(shade[i],shade[i],shade[i]);
                }
                var mesh=new Mesh{name=label,vertices=vertices,normals=directions,uv=coordinates,colors=colors,
                    subMeshCount=triangles.Length};
                for(int material=0;material<triangles.Length;material++)
                {
                    var indices=triangles[material].indices;
                    for(int i=0;i<indices.Length;i+=3)
                        (indices[i+1],indices[i+2])=(indices[i+2],indices[i+1]);
                    mesh.SetTriangles(indices,material,false);
                }
                mesh.RecalculateBounds();
                mesh.RecalculateTangents();
                return mesh;
            }
        }

        private static Mesh[][] lodMeshes;

        internal static void Add(Transform parent,Model model,Material[] materials,Vector3 scale,Vector3 offset=default)
        {
            if(lodMeshes==null)
            {
                var asset=Resources.Load<TextAsset>("Genesis/Architecture");
                var data=JsonUtility.FromJson<FileData>(asset.text);
                lodMeshes=new[]{Create(data.near,"Detail"),Create(data.far,"Distant")};
            }
            Attach(parent,model.ToString(),materials,lodMeshes[0][(int)model],lodMeshes[1][(int)model],scale,offset);
        }

        internal static Transform Attach(Transform parent,string label,Material[] materials,Mesh close,Mesh distant,
            Vector3 scale,Vector3 offset=default)
        {
            var group=new GameObject(label,typeof(LODGroup));
            group.transform.SetParent(parent,false);
            group.transform.localPosition=offset;
            group.transform.localScale=scale;
            var levels=new LOD[2];
            for(int i=0;i<levels.Length;i++)
            {
                Mesh mesh=i==0?close:distant;
                var visual=new GameObject(mesh.name,typeof(MeshFilter),typeof(MeshRenderer));
                visual.transform.SetParent(group.transform,false);
                visual.GetComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=visual.GetComponent<MeshRenderer>();
                renderer.sharedMaterials=materials;
                levels[i]=new LOD(i==0?.083f:0,new Renderer[]{renderer});
            }
            var lod=group.GetComponent<LODGroup>();
            lod.SetLODs(levels);
            lod.RecalculateBounds();
            return group.transform;
        }

        private static Mesh[] Create(Detail d,string level) => new[]{
            d.cottage.Create(level+" cottage"),d.barn.Create(level+" barn"),d.tower.Create(level+" watchtower"),
        };

        internal static Material[] CreateMaterials()
        {
            var shader=Resources.Load<Shader>("Genesis/Architecture");
            return new[]{
                SurfaceMaterial(shader,"Weathered fieldstone",new Color(.91f,.84f,.74f),.14f,0,"Fieldstone","FieldstoneNormal"),
                SurfaceMaterial(shader,"Riven oak",new Color(.64f,.52f,.42f),.10f,0,"OakGrain","OakGrainNormal",.50f),
                SurfaceMaterial(shader,"Lime plaster",new Color(.94f,.87f,.76f),.08f,0,"WeatheredLime","WeatheredLimeNormal",.47f),
                SurfaceMaterial(shader,"Slate courses",new Color(.73f,.77f,.88f),.17f,0,"Roof","RoofNormal"),
                SurfaceMaterial(shader,"Old glass",new Color(.15f,.21f,.22f),.72f,.10f),
                SurfaceMaterial(shader,"Iron fittings",new Color(.32f,.27f,.22f),.29f,.57f),
                SurfaceMaterial(shader,"Rubble mortar",new Color(.63f,.61f,.55f),.09f,0,"Cliff","CliffNormal",.42f),
            };
        }

        internal static Material SurfaceMaterial(Shader shader,string name,Color color,float smoothness,float metallic=0,
            string diffuse=null,string normal=null,float relief=.55f)
        {
            var material=new Material(shader){name=name,color=color,enableInstancing=true};
            material.SetFloat("_Glossiness",smoothness);
            material.SetFloat("_Metallic",metallic);
            material.SetFloat("_BumpStrength",relief);
            if(diffuse!=null)material.mainTexture=Resources.Load<Texture2D>("Genesis/"+diffuse);
            if(normal!=null)material.SetTexture("_BumpMap",Resources.Load<Texture2D>("Genesis/"+normal));
            return material;
        }
    }
}


