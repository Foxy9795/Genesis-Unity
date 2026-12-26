using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Genesis
{
    public sealed class WorldView
    {
        public static readonly Color[] Banners = {new(.27f,.53f,.78f),new(.77f,.29f,.22f)};
        readonly Transform root;
        readonly Terrain terrain;
        readonly TerrainData data;
        readonly float[,] heights=new float[129,129];
        readonly MeshFilter landSurface;
        readonly Dictionary<string,Material> materials=new();
        readonly Dictionary<int,Transform> figures=new();
        readonly Dictionary<int,VesselVisual> vessels=new();
        readonly Dictionary<int,Figure> bodies=new();
        readonly HashSet<int> activeFigures=new();
        readonly List<int> retiredFigures=new();
        readonly Matrix4x4[] contactInstances=new Matrix4x4[256];
        private sealed class Figure
        {
            public Transform Body, LeftLeg, RightLeg, LeftArm, RightArm;
            public readonly List<(MeshFilter filter,HumanModels.Part part)> Parts=new();
        }
        readonly List<FloraBatch> woods=new(), leaves=new(), rocks=new(), groundCover=new(), rushBeds=new();
        readonly Plane[] frustum=new Plane[6];
        readonly struct FloraBatch
        {
            public readonly Matrix4x4[] Matrices;
            public readonly Bounds Bounds;
            public FloraBatch(Matrix4x4[] matrices,Bounds bounds){Matrices=matrices;Bounds=bounds;}
        }
        readonly List<Matrix4x4> vapour=new(), embers=new();
        readonly Transform props;
        readonly List<Mesh> plotGeometry=new();
        readonly Material trail;
        readonly MeshFilter sea, flood;
        readonly Mesh grass, puff, cube, capsule, sphere, roof, scan, bulrush;
        readonly Material reedMaterial;
        readonly WoodlandModels woodland;
        readonly Material[] architecture;
        RiverTraderModels riverTrader;
        readonly Material barkMat, pineMat, leafMat, distantPine, distantLeaf, grassMat, waterMat, marshMat, vapourMat, fireMat, rockMat;
        readonly Material[] faction=new Material[2];
        readonly Mesh contactPlane;
        readonly Material contactMaterial;
        readonly Material[] coat=new Material[2], faces=new Material[4];
        readonly Material fieldCoat, breeches, helmet;
        readonly Material stone, plaster, timber, slate, flagStone, metal;
        readonly MeshFilter marker;
        Campaign world;
        int terrainRev=-1, floraRev=-1, waterRev=-1, structuresRev=-1;
        bool high=true;
        bool closeFigures, overview, closeAntiAliasing;
        Vector3 lastMark;
        float lastRadius=-1;
        int lastMarkTerrain=-1;

        public WorldView(Transform parent)
        {
            root=new GameObject("Genesis Landscape").transform;
            root.SetParent(parent,false);
            props=new GameObject("Settlements").transform;props.SetParent(root,false);
            cube=Primitive(PrimitiveType.Cube);sphere=Primitive(PrimitiveType.Sphere);capsule=Primitive(PrimitiveType.Capsule);
            puff=Primitive(PrimitiveType.Sphere);
            contactPlane=new Mesh{name="Contact shadow plane",
                vertices=new[]{new Vector3(-1,0,-1),new Vector3(-1,0,1),new Vector3(1,0,1),new Vector3(1,0,-1)},
                uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right},
                triangles=new[]{0,1,2,0,2,3}};
            contactMaterial=new Material(Resources.Load<Shader>("Genesis/ContactShadow")){enableInstancing=true};
            roof=RoofMesh();
            architecture=ArchitectureModels.CreateMaterials();
            woodland=new WoodlandModels();
            grass=GrassPatch();
            bulrush=BulrushMesh();
            reedMaterial=FigureMaterial("Reed pigments",Color.white,.18f);
            reedMaterial.SetInt("_Cull",(int)CullMode.Off);
            scan=ModelMesh("Moss Boulder");
            data=new TerrainData {heightmapResolution=129,alphamapResolution=256,
                size=new Vector3(Campaign.Half*2,57,Campaign.Half*2)};
            GameObject surface=Terrain.CreateTerrainGameObject(data);
            surface.name="Heightfield Collider";surface.transform.SetParent(root,false);
            surface.transform.position=new Vector3(-Campaign.Half,-13,-Campaign.Half);
            terrain=surface.GetComponent<Terrain>();
            terrain.drawHeightmap=false;
            var localMaterial=new Material(Resources.Load<Shader>("Genesis/Terrain"));
            foreach(string key in new[]{"Meadow","Cliff","Beach","Snow"})
                localMaterial.SetTexture("_"+key,Resources.Load<Texture2D>("Genesis/"+key));
            localMaterial.SetTexture("_Grain",Resources.Load<Texture2D>("Genesis/MeadowNormal"));
            localMaterial.SetTexture("_CliffNormal",Resources.Load<Texture2D>("Genesis/CliffNormal"));
            localMaterial.SetTexture("_BeachNormal",Resources.Load<Texture2D>("Genesis/BeachNormal"));
            localMaterial.SetTexture("_ForestFloor",Resources.Load<Texture2D>("Genesis/WoodlandGround"));
            localMaterial.SetTexture("_ForestRelief",Resources.Load<Texture2D>("Genesis/WoodlandGroundNormal"));
            landSurface=NewMesh("Lit terrain surface",root,null,localMaterial).GetComponent<MeshFilter>();

            var seaShader=Resources.Load<Shader>("Genesis/Water");
            waterMat=new Material(seaShader);waterMat.SetColor("_Shallow",new Color(.24f,.43f,.38f));waterMat.SetColor("_Deep",new Color(.055f,.17f,.22f));
            marshMat=new Material(seaShader){renderQueue=3001};marshMat.SetColor("_Shallow",new Color(.45f,.52f,.37f));marshMat.SetColor("_Deep",new Color(.18f,.31f,.26f));
            var sky=Resources.Load<Texture2D>("Genesis/OpenMorningSky");
            if(sky!=null){waterMat.SetTexture("_Sky",sky);marshMat.SetTexture("_Sky",sky);}
            var ripples=Resources.Load<Texture2D>("Genesis/MeadowNormal");
            waterMat.SetTexture("_Ripples",ripples);marshMat.SetTexture("_Ripples",ripples);
            sea=NewMesh("Ocean and River",root,null,waterMat).GetComponent<MeshFilter>();
            flood=NewMesh("Inundation",root,null,marshMat).GetComponent<MeshFilter>();

            var atmosphere=Resources.Load<Shader>("Genesis/Atmosphere");
            vapourMat=new Material(atmosphere){enableInstancing=true};vapourMat.SetColor("_Color",new Color(.47f,.50f,.48f,.33f));
            fireMat=new Material(atmosphere){enableInstancing=true};fireMat.SetColor("_Color",new Color(1f,.40f,.095f,.48f));
            barkMat=ArchitectureModels.SurfaceMaterial(Resources.Load<Shader>("Genesis/Architecture"),"Tree bark",
                new Color(.69f,.61f,.50f),.08f,0,"Bark",null);
            pineMat=Cutout("Silver fir needles",Resources.Load<Texture2D>("Genesis/FirNeedlePhoto"),
                new Color(.80f,.88f,.76f),.038f);
            leafMat=Cutout("Broadleaf sprigs",Resources.Load<Texture2D>("Genesis/BroadleafPhoto"),
                new Color(.91f,.89f,.76f),.054f);
            pineMat.SetFloat("_VertexShade",1);
            leafMat.SetFloat("_VertexShade",1);
            distantPine=new Material(pineMat);
            distantLeaf=new Material(leafMat);
            foreach(Material distant in new[]{distantPine,distantLeaf})
            {
                distant.SetFloat("_Bend",0);
                distant.SetFloat("_Cutoff",.32f);
            }
            var grassAtlas=Resources.Load<Texture2D>("Genesis/GrassAtlas");
            grassMat=grassAtlas==null?Lit("Ground cover",new Color(.32f,.46f,.21f)):
                Cutout("Meadow blades",grassAtlas,new Color(.83f,.84f,.66f),.075f);
            rockMat=Lit("Moss rock scan",new Color(.88f,.87f,.82f),"RockPhoto");
            var rockNormal=Resources.Load<Texture2D>("Genesis/RockPhotoNormal");
            if(rockNormal!=null){rockMat.SetTexture("_BumpMap",rockNormal);rockMat.EnableKeyword("_NORMALMAP");}
            stone=Lit("Masonry",new Color(.91f,.86f,.73f),"Masonry",new Vector2(1.1f,1.1f));
            plaster=Lit("Plaster",new Color(.80f,.76f,.62f));
            timber=Lit("Oak beams",new Color(.31f,.21f,.13f),"Bark",new Vector2(1,2));
            slate=Lit("Roof tiles",new Color(.52f,.56f,.62f),"Roof",new Vector2(2,2));
            flagStone=Lit("Farm soil",new Color(.42f,.37f,.28f),"Beach");
            trail=new Material(Resources.Load<Shader>("Genesis/Footpath"));
            trail.SetTexture("_Soil",Resources.Load<Texture2D>("Genesis/Beach"));
            metal=Lit("Armor",new Color(.37f,.46f,.49f),null,Vector2.one,.28f);
            for(int i=0;i<2;i++)faction[i]=Lit("Banner "+i,Banners[i]);
            for(int i=0;i<2;i++)coat[i]=FigureMaterial("Dyed wool",Color.Lerp(Banners[i],new Color(.58f,.53f,.45f),.32f),.17f);
            var tones=new[]{new Color(.91f,.73f,.62f),new Color(.79f,.57f,.44f),new Color(.66f,.44f,.32f),new Color(.53f,.34f,.24f)};
            for(int i=0;i<tones.Length;i++)faces[i]=FigureMaterial("Skin",tones[i],.27f);
            fieldCoat=FigureMaterial("Undyed field wool",new Color(.71f,.58f,.38f),.14f);
            breeches=FigureMaterial("Wool and leather",Color.white,.18f);
            helmet=FigureMaterial("Worked iron",Color.white,.41f,.23f);
            marker=NewMesh("Target ring",root,null,Lit("Marker",new Color(.98f,.74f,.38f))).GetComponent<MeshFilter>();
            marker.GetComponent<MeshRenderer>().shadowCastingMode=ShadowCastingMode.Off;
            marker.gameObject.SetActive(false);
        }

        private Material Lit(string key,Color color,string texture=null,Vector2 scale=default,float gloss=.10f)
        {
            if(materials.TryGetValue(key,out var current))return current;
            var template=Resources.Load<Material>("Genesis/Standard Template");
            var material=template==null?new Material(Shader.Find("Standard")):new Material(template);
            material.name=key;material.enableInstancing=true;material.color=color;
            material.SetFloat("_Glossiness",gloss);
            if(texture!=null)
            {
                material.mainTexture=Resources.Load<Texture2D>("Genesis/"+texture);
                material.mainTextureScale=scale==default?Vector2.one:scale;
            }
            materials.Add(key,material);return material;
        }

        private static Material FigureMaterial(string name,Color tint,float gloss,float metalness=0)
        {
            var material=new Material(Resources.Load<Shader>("Genesis/Figure")){name=name,enableInstancing=true,color=tint};
            material.SetFloat("_Glossiness",gloss);
            material.SetFloat("_Metallic",metalness);
            return material;
        }

        private static Mesh Primitive(PrimitiveType type)
        {
            var go=GameObject.CreatePrimitive(type);
            var mesh=go.GetComponent<MeshFilter>().sharedMesh;
            Object.Destroy(go);return mesh;
        }

        private static GameObject NewMesh(string name,Transform parent,Mesh mesh,Material material)
        {
            var go=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
            go.transform.SetParent(parent,false);
            go.GetComponent<MeshFilter>().sharedMesh=mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial=material;
            return go;
        }

        private Transform Part(Transform parent,Mesh mesh,Material material,Vector3 pos,Vector3 scale,Vector3 rotation=default)
        {
            var part=NewMesh(material.name,parent,mesh,material).transform;
            part.localPosition=pos;part.localScale=scale;part.localRotation=Quaternion.Euler(rotation);
            return part;
        }

        public void Bind(Campaign simulation)
        {
            world=simulation;lastMarkTerrain=-1;
            terrainRev=floraRev=waterRev=structuresRev=-1;
            foreach(var f in figures.Values)Object.Destroy(f.gameObject);
            figures.Clear();bodies.Clear();
            foreach(var vessel in vessels.Values)Object.Destroy(vessel.Root.gameObject);
            vessels.Clear();
        }

        public void Fidelity(bool enabled)
        {
            high=enabled;
            waterMat.SetFloat("_Detail",enabled?1:0);
            QualitySettings.shadowDistance=overview?74:enabled?145:80;
            QualitySettings.antiAliasing=enabled&&closeAntiAliasing?4:2;
        }

        public void Render(Camera camera,float focalDistance,float tickFraction)
        {
            if(world==null)return;
            bool terrainChanged=terrainRev!=world.TerrainRevision;
            bool buildingsChanged=structuresRev!=world.StructureRevision;
            if(terrainChanged) BakeTerrain();
            if(waterRev!=world.WaterRevision) BakeWater();
            if(terrainChanged||buildingsChanged||floraRev!=world.FloraRevision) BakeTrees();
            if(terrainChanged||buildingsChanged) BakeTowns();
            GeometryUtility.CalculateFrustumPlanes(camera,frustum);
            Vector3 position=camera.transform.position;
            bool wide=focalDistance>(overview?112:125);
            if(wide!=overview)
            {
                overview=wide;
                QualitySettings.shadowDistance=overview?74:high?145:80;
            }
            bool close=focalDistance<(closeAntiAliasing?35:31);
            if(close!=closeAntiAliasing)
            {
                closeAntiAliasing=close;
                QualitySettings.antiAliasing=high&&closeAntiAliasing?4:2;
            }
            if(scan!=null)Draw(rocks,scan,rockMat,true,position,103);
            Vector3 target=position+camera.transform.forward*focalDistance;
            if(focalDistance<94)Draw(rushBeds,bulrush,reedMaterial,high,target,high?72:38);
            DrawWoodland(woods,woodland.FirNear,woodland.FirFar,pineMat,distantPine,position,target,225,focalDistance);
            DrawWoodland(leaves,woodland.BroadleafNear,woodland.BroadleafFar,leafMat,distantLeaf,position,target,210,focalDistance);
            // The terrain material supplies the meadow surface once clumps are too small to resolve.
            if(high&&focalDistance<35)
                Draw(groundCover,grass,grassMat,false,position+camera.transform.forward*focalDistance,33);
            UpdateFigures(high&&focalDistance<(closeFigures?36:31),focalDistance<58,position,tickFraction);
            UpdateVessels();
            DrawWeather();
        }

        private void BakeTerrain()
        {
            terrainRev=world.TerrainRevision;
            var vertices=new List<Vector3>(129*129);
            var colors=new List<Color>(129*129);
            var uv=new List<Vector2>(129*129);
            var wetGround=new float[129,129];
            var indices=new List<int>(128*128*6);
            for(int z=0;z<=128;z++)
            for(int x=0;x<=128;x++)
            {
                float wx=x*Campaign.Span-Campaign.Half,wz=z*Campaign.Span-Campaign.Half;
                float h=world.Height(wx,wz);
                heights[z,x]=(h+13)/57;
                vertices.Add(new Vector3(wx,h,wz));
                uv.Add(new Vector2(x/128f,z/128f));
                float slope=Mathf.Abs(world.Height(wx+1.1f,wz)-h)+Mathf.Abs(world.Height(wx,wz+1.1f)-h);
                float patch=Mathf.PerlinNoise(wx*.062f+63,wz*.056f+19);
                int cell=world.Cell(wx,wz);
                Tile tile=world.Land[cell];
                var soil=tile.Soil;
                float wetPatch=Mathf.PerlinNoise(wx*.115f+61,wz*.113f+37);
                float shoreline=1-Mathf.SmoothStep(0,1,(h-.05f-patch*.19f)/(.26f+.55f*wetPatch));
                float beach=Mathf.Max(soil==Biome.Sand?.59f+wetPatch*.23f:0,shoreline*.82f);
                wetGround[z,x]=Mathf.Clamp01(shoreline*.72f+tile.Moisture*.34f);
                float snow=Mathf.Max(soil==Biome.Snow?.85f:0,Mathf.SmoothStep(0,1,(h-26+patch*1.6f)/5.5f));
                float rock=Mathf.Max(Mathf.SmoothStep(0,1,(slope-.65f)*.93f),soil is Biome.Gravel or Biome.Ash?.86f:0);
                float canopy=tile.Tree?1:0;
                int row=cell/Campaign.Grid,column=cell%Campaign.Grid,adjacent=1;
                for(int wy=Mathf.Max(0,row-1);wy<=Mathf.Min(Campaign.Grid-1,row+1);wy++)
                for(int wxi=Mathf.Max(0,column-1);wxi<=Mathf.Min(Campaign.Grid-1,column+1);wxi++)
                {
                    canopy+=world.Land[wy*Campaign.Grid+wxi].Tree?1:0;
                    adjacent++;
                }
                float forest=Mathf.Clamp01((soil==Biome.Forest?.36f:.07f)+canopy/adjacent*.67f+patch*.12f);
                colors.Add(new Color(forest,rock,beach,snow));
                if(x==0||z==0)continue;
                int i=z*129+x;
                indices.Add(i-130);indices.Add(i-1);indices.Add(i);indices.Add(i-130);indices.Add(i);indices.Add(i-129);
            }
            data.SetHeights(0,0,heights);
            Replace(landSurface,vertices,indices,colors);
            var mesh=landSurface.sharedMesh;
            mesh.SetUVs(0,uv);mesh.RecalculateNormals();mesh.RecalculateTangents();
            var skyExposure=new List<Vector2>(129*129);
            for(int z=0;z<=128;z++)
            for(int x=0;x<=128;x++)
            {
                float height=heights[z,x];
                float enclosure=0;
                for(int dz=-1;dz<=1;dz++)
                for(int dx=-1;dx<=1;dx++)
                {
                    if(dx==0&&dz==0)continue;
                    float near=heights[Mathf.Clamp(z+dz,0,128),Mathf.Clamp(x+dx,0,128)];
                    float far=heights[Mathf.Clamp(z+dz*3,0,128),Mathf.Clamp(x+dx*3,0,128)];
                    float run=Campaign.Span*(dx!=0&&dz!=0?1.4142f:1f);
                    enclosure+=Mathf.Max(0,Mathf.Max(near-height,(far-height)/3))*57/run;
                }
                skyExposure.Add(new Vector2(1-Mathf.Min(.38f,enclosure*.075f),wetGround[z,x]));
            }
            mesh.SetUVs(1,skyExposure);
        }

        private float SurfaceHeight(float x,float z)
        {
            float gridX=Mathf.Clamp((x+Campaign.Half)/Campaign.Span,0,127.999f);
            float gridZ=Mathf.Clamp((z+Campaign.Half)/Campaign.Span,0,127.999f);
            int u=(int)gridX,v=(int)gridZ;
            float fx=gridX-u,fz=gridZ-v;
            float a=heights[v,u],c=heights[v+1,u+1];
            float normalized;
            if(fz>=fx)
            {
                float north=heights[v+1,u];
                normalized=a+fz*(north-a)+fx*(c-north);
            }
            else
            {
                float east=heights[v,u+1];
                normalized=a+fx*(east-a)+fz*(c-east);
            }
            return normalized*57-13;
        }

        private void BakeWater()
        {
            waterRev=world.WaterRevision;
            var v=new List<Vector3>();var colors=new List<Color>();var ids=new List<int>();
            bool valley=world.Setup.Map==MapKind.RiverValley;
            for(int z=0;z<=130;z++)
            {
                float wz=z==0?-560:z==130?560:(z-1)*Campaign.Span-Campaign.Half;
                float riverX=valley?world.RiverCenter(wz):0;
                float heading=valley?(world.RiverCenter(wz+2)-world.RiverCenter(wz-2))/4:0;
                float inland=1-Mathf.SmoothStep(0,1,(Mathf.Abs(wz)-Campaign.Half*.68f)/(Campaign.Half*.28f));
                for(int x=0;x<=130;x++)
                {
                    float wx=x==0?-560:x==130?560:(x-1)*Campaign.Span-Campaign.Half;
                    bool beyondCoast=x==0||x==130||z==0||z==130;
                    float depth=beyondCoast?Mathf.Max(6,-world.Height(wx,wz)):-world.Height(wx,wz);
                    float river=valley?inland*(1-Mathf.SmoothStep(0,1,(Mathf.Abs(wx-riverX)-8)/13)):0;
                    v.Add(new Vector3(wx,0,wz));
                    colors.Add(new Color(depth,0,heading,river));
                    if(x==0||z==0)continue;
                    int i=z*131+x;
                    ids.Add(i-132);ids.Add(i-1);ids.Add(i);ids.Add(i-132);ids.Add(i);ids.Add(i-131);
                }
            }
            Replace(sea,v,ids,colors);
            v.Clear();colors.Clear();ids.Clear();
            var wet=new HashSet<int>();
            var banks=new HashSet<int>();
            for(int cell=0;cell<world.Land.Length;cell++)
            {
                var tile=world.Land[cell];
                if(tile.DrainIn<=0||tile.Water-tile.Height<.08f)continue;
                wet.Add(cell);banks.Add(cell);
                if(cell>=Campaign.Grid)banks.Add(cell-Campaign.Grid);
                if(cell%Campaign.Grid>0)
                {
                    banks.Add(cell-1);
                    if(cell>=Campaign.Grid)banks.Add(cell-Campaign.Grid-1);
                }
            }
            (Vector2 p,float height,float depth) Spot(int cell)
            {
                var tile=world.Land[cell];
                return (Campaign.Point(cell),tile.Water+.022f,wet.Contains(cell)?Mathf.Min(2,tile.Water-tile.Height):-.82f);
            }
            void Clip(int a,int b,int c)
            {
                var triangle=new[]{Spot(a),Spot(b),Spot(c)};
                var face=new List<(Vector2 p,float height,float depth)>(4);
                for(int i=0;i<3;i++)
                {
                    var start=triangle[i];var end=triangle[(i+1)%3];
                    if(start.depth>0)face.Add(start);
                    if((start.depth>0)==(end.depth>0))continue;
                    float ratio=start.depth/(start.depth-end.depth);
                    face.Add((Vector2.Lerp(start.p,end.p,ratio),start.depth>0?start.height:end.height,0));
                }
                if(face.Count<3)return;
                int startIndex=v.Count;
                foreach(var point in face)
                {
                    v.Add(new Vector3(point.p.x,point.height,point.p.y));
                    colors.Add(new Color(point.depth,1,0,0));
                }
                for(int n=1;n<face.Count-1;n++){ids.Add(startIndex);ids.Add(startIndex+n);ids.Add(startIndex+n+1);}
            }
            foreach(int tile in banks)
            {
                if(tile%Campaign.Grid>=Campaign.Grid-1||tile>=Campaign.Grid*(Campaign.Grid-1))continue;
                Clip(tile,tile+Campaign.Grid,tile+Campaign.Grid+1);
                Clip(tile,tile+Campaign.Grid+1,tile+1);
            }
            Replace(flood,v,ids,colors);
        }

        private static void Replace(MeshFilter filter,List<Vector3> vertices,List<int> indices,List<Color> colors)
        {
            if(filter.sharedMesh!=null)Object.Destroy(filter.sharedMesh);
            if(vertices.Count==0){filter.sharedMesh=null;return;}
            var mesh=new Mesh{name=filter.name,indexFormat=IndexFormat.UInt32};
            mesh.SetVertices(vertices);mesh.SetTriangles(indices,0);mesh.SetColors(colors);mesh.RecalculateBounds();
            filter.sharedMesh=mesh;
        }

        private static float Rand(int i,int a)
        {
            uint n=unchecked((uint)i*747796405u+(uint)a*2891336453u);
            n=(n^(n>>16))*2246822519u;n^=n>>13;
            return (n&65535)/65535f;
        }

        private void BakeTrees()
        {
            floraRev=world.FloraRevision;
            var f=new List<Matrix4x4>();var o=new List<Matrix4x4>();var g=new List<Matrix4x4>();
            var r=new List<Matrix4x4>();var reeds=new List<Matrix4x4>();
            var plots=new float[world.Land.Length];
            foreach(var building in world.Buildings)
                if(building.Health>0)plots[building.Cell]=Campaign.PlotRadius(building.Kind);
            bool CoversProp(int cell,Vector2 point,float buffer)
            {
                int row=cell/Campaign.Grid,column=cell%Campaign.Grid;
                for(int z=Mathf.Max(0,row-3);z<=Mathf.Min(Campaign.Grid-1,row+3);z++)
                for(int x=Mathf.Max(0,column-3);x<=Mathf.Min(Campaign.Grid-1,column+3);x++)
                {
                    int around=z*Campaign.Grid+x;
                    float radius=plots[around];
                    if(radius>0 && (Campaign.Point(around)-point).sqrMagnitude<(radius+buffer)*(radius+buffer))
                        return true;
                }
                return false;
            }
            bool OnWaterMargin(int row,int column)
            {
                for(int z=Mathf.Max(0,row-1);z<=Mathf.Min(Campaign.Grid-1,row+1);z++)
                for(int x=Mathf.Max(0,column-1);x<=Mathf.Min(Campaign.Grid-1,column+1);x++)
                    if(world.Land[z*Campaign.Grid+x].Height<-.08f)return true;
                return false;
            }
            for(int c=0;c<world.Land.Length;c++)
            {
                var tile=world.Land[c];
                Vector2 center=Campaign.Point(c);
                if(tile.Height>-.38f&&tile.Height<.81f&&!tile.Tree&&tile.Soil is not (Biome.Snow or Biome.Ash)&&
                    OnWaterMargin(c/Campaign.Grid,c%Campaign.Grid)&&Mathf.PerlinNoise(center.x*.065f+81,center.y*.071f+33)>.44f)
                {
                    for(int n=0;n<3;n++)
                    {
                        Vector2 root=center+new Vector2(Rand(c,80+n*2)-.5f,Rand(c,81+n*2)-.5f)*Campaign.Span;
                        float level=SurfaceHeight(root.x,root.y);
                        if(level<-.29f||level>.58f||CoversProp(c,root,.5f))continue;
                        float reedScale=.67f+Rand(c,90+n)*.58f;
                        reeds.Add(Matrix4x4.TRS(new Vector3(root.x,level-.025f,root.y),
                            Quaternion.Euler(0,360*Rand(c,95+n),0),new Vector3(reedScale,reedScale*(.83f+Rand(c,101+n)*.29f),reedScale)));
                    }
                }
                bool stoneScatter=scan!=null&&tile.Height>.24f&&(
                    tile.Soil is Biome.Gravel or Biome.Sand ? Rand(c,19)>.935f : Rand(c,19)>.991f);
                Vector2 p=Campaign.Point(c);
                bool meadow=tile.Height>.31f&&tile.Soil is (Biome.Meadow or Biome.Forest);
                bool bank=tile.Height>.17f&&tile.Height<1.4f&&tile.Soil is not (Biome.Snow or Biome.Ash)&&
                    OnWaterMargin(c/Campaign.Grid,c%Campaign.Grid);
                bool scatterGrass=false;
                if(!tile.Tree&&(meadow||bank))
                {
                    // Group plants at a landscape scale before thinning individual clumps.
                    float cover=Mathf.PerlinNoise(p.x*.071f+18,p.y*.062f+27);
                    scatterGrass=Rand(c,8)<(bank?.1f+cover*.55f:.06f+cover*cover*.84f);
                }
                if(!tile.Tree&&!scatterGrass&&!stoneScatter)continue;
                p+=new Vector2(Rand(c,2)-.5f,Rand(c,5)-.5f)*2.26f;
                float size=Rand(c,1);
                if(CoversProp(c,p,tile.Tree?1.75f+size:stoneScatter?.65f:.38f))continue;
                Vector3 at=new(p.x,SurfaceHeight(p.x,p.y),p.y);
                if(at.y<.2f)continue;
                Quaternion rotation=Quaternion.Euler(0,360*Rand(c,4),0);
                if(stoneScatter)
                {
                    float pebble=tile.Soil==Biome.Sand?.095f+size*.15f:tile.Soil==Biome.Gravel?.18f+size*.28f:.30f+size*.73f;
                    r.Add(Matrix4x4.TRS(at+Vector3.down*.06f*pebble,rotation,Vector3.one*pebble));
                }
                if(tile.Tree)
                {
                    float stand=Mathf.PerlinNoise(p.x*.041f+29,p.y*.042f+14);
                    float firChance=Mathf.Clamp01(.22f+at.y*.035f+(stand-.5f)*.81f-tile.Moisture*.13f);
                    bool fir=Rand(c,71)<firChance;
                    float tall=.58f+Mathf.Pow(size,1.48f)*.93f;
                    float crown=tall*(.83f+Rand(c,23)*.43f);
                    (fir?f:o).Add(Matrix4x4.TRS(at,rotation,new Vector3(crown,tall,crown)));
                }
                else if(scatterGrass)
                {
                    float grade=Mathf.Max(Mathf.Abs(SurfaceHeight(p.x+.7f,p.y)-SurfaceHeight(p.x-.7f,p.y)),
                        Mathf.Abs(SurfaceHeight(p.x,p.y+.7f)-SurfaceHeight(p.x,p.y-.7f)));
                    if(grade<.56f)
                    {
                        Vector3 shape=bank?new Vector3(.54f+size*.35f,1.20f+size*.65f,.54f+size*.35f):
                            Vector3.one*(.70f+size*.65f);
                        g.Add(Matrix4x4.TRS(at,rotation,shape));
                    }
                }
            }
            Chunks(woods,f);Chunks(leaves,o);Chunks(rocks,r);Chunks(groundCover,g);
            Chunks(rushBeds,reeds);
        }

        private static void Chunks(List<FloraBatch> batches,List<Matrix4x4> matrices)
        {
            const float sector=24;
            batches.Clear();
            foreach(var group in matrices.GroupBy(m=>(Mathf.FloorToInt(m.m03/sector),Mathf.FloorToInt(m.m23/sector))))
            {
                var members=group.ToArray();
                for(int i=0;i<members.Length;i+=480)
                {
                    var batch=members.Skip(i).Take(480).ToArray();
                    var bounds=new Bounds(new Vector3(batch[0].m03,batch[0].m13,batch[0].m23),Vector3.one);
                    foreach(var m in batch)bounds.Encapsulate(new Vector3(m.m03,m.m13,m.m23));
                    bounds.Expand(new Vector3(11,18,11));
                    batches.Add(new FloraBatch(batch,bounds));
                }
            }
        }

        private void DrawWoodland(List<FloraBatch> batches,Mesh near,Mesh far,Material foliage,Material distantFoliage,
            Vector3 camera,Vector3 target,float range,float focalDistance)
        {
            foreach(var batch in batches)
            {
                Vector3 point=new(camera.x,batch.Bounds.center.y,camera.z);
                float distance=batch.Bounds.SqrDistance(point);
                if(distance>range*range||!GeometryUtility.TestPlanesAABB(frustum,batch.Bounds))continue;
                Vector3 focus=new(target.x,batch.Bounds.center.y,target.z);
                bool detail=high&&focalDistance<38&&batch.Bounds.SqrDistance(focus)<26*26;
                Mesh mesh=detail?near:far;
                var draw=new RenderParams(barkMat) {
                    shadowCastingMode=!overview&&distance<77*77?ShadowCastingMode.On:ShadowCastingMode.Off,
                    receiveShadows=true,worldBounds=batch.Bounds
                };
                Graphics.RenderMeshInstanced(in draw,mesh,0,batch.Matrices,batch.Matrices.Length);
                draw.material=detail?foliage:distantFoliage;
                bool proxyShadow=detail&&draw.shadowCastingMode==ShadowCastingMode.On;
                if(proxyShadow)draw.shadowCastingMode=ShadowCastingMode.Off;
                Graphics.RenderMeshInstanced(in draw,mesh,1,batch.Matrices,batch.Matrices.Length);
                if(proxyShadow)
                {
                    draw.material=distantFoliage;
                    draw.shadowCastingMode=ShadowCastingMode.ShadowsOnly;
                    Graphics.RenderMeshInstanced(in draw,far,1,batch.Matrices,batch.Matrices.Length);
                }
            }
        }

        private void Draw(List<FloraBatch> batches,Mesh mesh,Material material,bool cast,Vector3 camera,float range)
        {
            foreach(var batch in batches)
            {
                Vector3 ground=new(camera.x,batch.Bounds.center.y,camera.z);
                float distance=batch.Bounds.SqrDistance(ground);
                if(distance>range*range||!GeometryUtility.TestPlanesAABB(frustum,batch.Bounds))continue;
                bool castNearby=cast&&!overview&&distance<88*88;
                var command=new RenderParams(material) {
                    shadowCastingMode=castNearby?ShadowCastingMode.On:ShadowCastingMode.Off,receiveShadows=true,
                    worldBounds=batch.Bounds
                };
                Graphics.RenderMeshInstanced(in command,mesh,0,batch.Matrices,batch.Matrices.Length);
            }
        }

        private void BakeTowns()
        {
            structuresRev=world.StructureRevision;
            foreach(Transform child in props)Object.Destroy(child.gameObject);
            foreach(Mesh mesh in plotGeometry)Object.Destroy(mesh);
            plotGeometry.Clear();
            var roads=new List<Vector3>();
            var roadUv=new List<Vector2>();
            var roadTriangles=new List<int>();
            var towns=world.Towns.ToDictionary(t=>t.Id);
            foreach(var b in world.Buildings)
            {
                if(!towns.TryGetValue(b.Town,out var town))continue;
                var p=Campaign.Point(b.Cell);
                var group=new GameObject($"{town.Name} · {b.Kind}").transform;
                group.SetParent(props,false);
                group.localPosition=new Vector3(p.x,SurfaceHeight(p.x,p.y),p.y);
                Vector2 towardSquare=Campaign.Point(town.Cell)-p;
                float orientation=towardSquare.sqrMagnitude>.1f?Mathf.Atan2(towardSquare.x,towardSquare.y)*Mathf.Rad2Deg:
                    Rand(b.Id,5)*360;
                group.localRotation=Quaternion.Euler(0,orientation+(Rand(b.Id,7)-.5f)*17,0);
                if(b.Kind==Structure.Farm)
                {
                    PlantField(group,b.Id);
                    var shed=new GameObject("Grounded farm shed").transform;
                    shed.SetParent(group,false);
                    shed.localPosition=new Vector3(0,0,.63f);
                    SeatFoundation(shed,.68f,.59f,-.119f,false);
                    ArchitectureModels.Add(shed,ArchitectureModels.Model.Barn,architecture,Vector3.one*1.08f);
                }
                else if(b.Kind==Structure.Well)
                {
                    Part(group,cube,stone,new(0,.34f,0),new(1.45f,.68f,1.45f));
                    Part(group,cube,timber,new(-.64f,.79f,0),new(.11f,1.58f,.12f));
                    Part(group,cube,timber,new(.64f,.79f,0),new(.11f,1.58f,.12f));
                    Part(group,roof,slate,new(0,1.58f,0),new(1.65f,.48f,1.43f));
                }
                else if(b.Kind==Structure.Tower)
                {
                    SeatFoundation(group,.79f,.79f,-.184f,true);
                    ArchitectureModels.Add(group,ArchitectureModels.Model.Tower,architecture,Vector3.one*1.15f);
                    Banner(group,town.Owner,2.22f,.68f);
                }
                else if(b.Kind==Structure.Levee)
                {
                    Part(group,cube,stone,new(0,.69f,0),new(2.69f,1.4f,.77f));
                    Part(group,cube,plaster,new(0,1.45f,0),new(2.73f,.20f,.84f));
                }
                else
                {
                    bool hall=b.Kind==Structure.Hearth;
                    var scale=hall?new Vector3(3.35f,3.35f,5.15f):
                        b.Kind==Structure.Shelter?new Vector3(2.88f,2.45f,2.88f):Vector3.one*3.05f;
                    var model=b.Kind is Structure.Barracks or Structure.Market?ArchitectureModels.Model.Barn:ArchitectureModels.Model.Cottage;
                    SeatFoundation(group,scale.x*(model==ArchitectureModels.Model.Barn?.637f:.604f),
                        scale.z*(model==ArchitectureModels.Model.Barn?.555f:.541f),-.11f*scale.y,false);
                    ArchitectureModels.Add(group,model,architecture,scale);
                    if(hall||b.Kind is Structure.Barracks or Structure.Academy or Structure.Market)
                        Banner(group,town.Owner,1.10f,hall?3.02f:1.96f);
                }
                if(b.Cell!=town.Cell)
                {
                    float roadEdge=b.Kind switch {
                        Structure.Tower or Structure.Well or Structure.Levee=>1.08f,
                        Structure.Farm=>1.22f, _=>2.16f
                    };
                    Footpath(Campaign.Point(town.Cell),p,roadEdge,roads,roadUv,roadTriangles);
                }
            }
            if(roadTriangles.Count>0)
            {
                var mesh=new Mesh{name="Settlement tracks",indexFormat=IndexFormat.UInt32};
                mesh.SetVertices(roads);mesh.SetUVs(0,roadUv);mesh.SetTriangles(roadTriangles,0);mesh.RecalculateNormals();
                plotGeometry.Add(mesh);
                var renderer=NewMesh("Footpaths",props,mesh,trail).GetComponent<MeshRenderer>();
                renderer.shadowCastingMode=ShadowCastingMode.Off;
            }
        }

        private void PlantField(Transform plot,int seed)
        {
            var soil=new List<Vector3>();var uv=new List<Vector2>();var faces=new List<int>();
            var stems=new List<Vector3>();var pigment=new List<Color>();var grainFaces=new List<int>();
            float Ground(float x,float z)
            {
                var at=plot.TransformPoint(new Vector3(x,0,z));
                return SurfaceHeight(at.x,at.z)-plot.position.y;
            }
            const int across=16,along=6;
            for(int z=0;z<=along;z++)
            for(int x=0;x<=across;x++)
            {
                float px=(x/(float)across-.5f)*2.65f, pz=-1.46f+z*.24f+(Rand(x,seed)-.5f)*.08f;
                float raised=(x%4==2?.07f:x%2==1?.04f:.02f);
                soil.Add(new Vector3(px,Ground(px,pz)+raised,pz));uv.Add(new Vector2(px,pz));
                if(x==0||z==0)continue;
                int i=soil.Count-1;
                faces.AddRange(new[]{i-across-2,i-1,i,i-across-2,i,i-across-1});
            }
            var bed=new Mesh{name="Planted furrows"};
            bed.SetVertices(soil);bed.SetUVs(0,uv);bed.SetTriangles(faces,0);bed.RecalculateNormals();
            plotGeometry.Add(bed);NewMesh("Worked earth",plot,bed,flagStone);
            for(int row=0;row<4;row++)
            for(int j=0;j<8;j++)
            for(int blade=0;blade<3;blade++)
            {
                int id=row*24+j*3+blade;
                float x=-1+row*.66f+(Rand(id,seed+8)-.5f)*.16f, z=-1.37f+j*.17f+(Rand(id,seed+3)-.5f)*.11f;
                Vector3 root=new(x,Ground(x,z)+.045f,z);
                float h=.28f+Rand(id,seed+4)*.32f;
                Vector3 top=root+new Vector3(.06f,h,.025f);
                Vector3 side=Quaternion.Euler(0,120*blade+Rand(id,2)*33,0)*Vector3.right;
                int i=stems.Count;
                stems.AddRange(new[]{root-side*.012f,root+side*.012f,top,root+Vector3.up*h*.34f,
                    root+Vector3.up*h*.58f+side*.05f,root+Vector3.up*h*.70f+side*.14f,
                    top,top+Vector3.up*.06f-side*.026f,top+Vector3.up*.075f+side*.024f,top+Vector3.up*.15f+side*.016f});
                for(int k=0;k<10;k++)pigment.Add(k<6?new Color(.18f,.25f,.07f):new Color(.48f,.35f,.12f));
                grainFaces.AddRange(new[]{i,i+1,i+2,i+3,i+4,i+5,i+6,i+7,i+8,i+7,i+9,i+8});
            }
            var crop=new Mesh{name="Ripening grain"};
            crop.SetVertices(stems);crop.SetColors(pigment);crop.SetTriangles(grainFaces,0);crop.RecalculateNormals();
            plotGeometry.Add(crop);NewMesh("Grain rows",plot,crop,reedMaterial);
        }

        private void SeatFoundation(Transform building,float halfWidth,float halfDepth,float authoredBottom,bool round)
        {
            Vector3 center=building.position;
            float seat=SurfaceHeight(center.x,center.z);
            var outline=new List<Vector3>();
            var ground=new List<float>();
            Vector2[] corners={new(-1,1),new(0,1),new(1,1),new(1,0),new(1,-1),new(0,-1),new(-1,-1),new(-1,0)};
            int parts=round?12:corners.Length;
            for(int i=0;i<parts;i++)
            {
                float angle=-i*Mathf.PI/6;
                Vector2 direction=round?new Vector2(Mathf.Cos(angle),Mathf.Sin(angle)):corners[i];
                var corner=new Vector3(direction.x*halfWidth,0,direction.y*halfDepth);
                Vector3 worldCorner=building.TransformPoint(corner);
                float h=SurfaceHeight(worldCorner.x,worldCorner.z);
                outline.Add(corner);ground.Add(h);
                seat=Mathf.Max(seat,h-.10f);
            }
            building.position=new Vector3(center.x,seat,center.z);
            if(ground.All(h=>h-seat>=authoredBottom-.025f))return;

            var positions=new List<Vector3>();
            var uv=new List<Vector2>();
            var colors=new List<Color>();
            var triangles=new List<int>();
            float top=authoredBottom+.04f, length=0;
            for(int i=0;i<parts;i++)
            {
                int j=(i+1)%parts;
                Vector3 a=outline[i], b=outline[j];
                int start=positions.Count;
                float end=length+Vector3.Distance(a,b);
                float lowA=Mathf.Min(top-.035f,ground[i]-seat-.09f);
                float lowB=Mathf.Min(top-.035f,ground[j]-seat-.09f);
                positions.AddRange(new[]{a+Vector3.up*lowA,b+Vector3.up*lowB,b+Vector3.up*top,a+Vector3.up*top});
                uv.AddRange(new[]{new Vector2(length*.65f,lowA*.67f),new Vector2(end*.65f,lowB*.67f),
                    new Vector2(end*.65f,top*.67f),new Vector2(length*.65f,top*.67f)});
                colors.AddRange(new[]{Color.white*.63f,Color.white*.63f,Color.white*.93f,Color.white*.93f});
                triangles.AddRange(new[]{start,start+1,start+2,start,start+2,start+3});
                length=end;
            }
            var mesh=new Mesh{name="Stone foundation skirt"};
            mesh.SetVertices(positions);mesh.SetUVs(0,uv);mesh.SetColors(colors);mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();mesh.RecalculateTangents();
            plotGeometry.Add(mesh);
            NewMesh("Stone foundation",building,mesh,architecture[6]);
        }

        private void Banner(Transform parent,int owner,float y,float z)
        {
            Part(parent,cube,timber,new(-.34f,y+.4f,z),new(.064f,1.10f,.063f));
            Part(parent,cube,faction[owner],new(-.04f,y+.68f,z),new(.58f,.35f,.038f));
        }

        private void Footpath(Vector2 a,Vector2 b,float endClearance,
            List<Vector3> vertices,List<Vector2> uv,List<int> indices)
        {
            Vector2 axis=(b-a).normalized;
            float distance=Vector2.Distance(a,b);
            const float townClearance=2.85f;
            float span=distance-townClearance-endClearance;
            if(span<1.1f)return;
            Vector2 shoulder=new Vector2(axis.y,-axis.x)*.56f;
            int samples=Mathf.CeilToInt(span/.65f);
            for(int i=0;i<=samples;i++)
            {
                float t=(float)i/samples;
                Vector2 center=a+axis*(townClearance+t*span);
                Vector2 side=shoulder*(1+.1f*Mathf.Sin(center.x*.69f+center.y*.87f));
                int row=vertices.Count;
                for(int column=0;column<3;column++)
                {
                    Vector2 p=center+(column-1)*side;
                    vertices.Add(new Vector3(p.x,SurfaceHeight(p.x,p.y)+.028f,p.y));
                    uv.Add(new Vector2(Mathf.Min(t,1-t)*span,column*.5f));
                }
                if(i==0)continue;
                for(int column=0;column<2;column++)
                {
                    int current=row+column, previous=current-3;
                    indices.AddRange(new[]{previous,current,current+1,previous,current+1,previous+1});
                }
            }
        }

        private Transform FigurePart(Figure figure,Transform parent,HumanModels.Part part,Material material,Vector3 position)
        {
            var node=Part(parent,HumanModels.Get(part,closeFigures),material,position,Vector3.one);
            if(part!=HumanModels.Part.Coat&&part!=HumanModels.Part.Head)
                node.GetComponent<MeshRenderer>().shadowCastingMode=ShadowCastingMode.Off;
            figure.Parts.Add((node.GetComponent<MeshFilter>(),part));
            return node;
        }

        private void UpdateFigures(bool close,bool contactShadows,Vector3 eye,float tickFraction)
        {
            if(close!=closeFigures)
            {
                closeFigures=close;
                foreach(var body in bodies.Values)
                    foreach(var (filter,part) in body.Parts)filter.sharedMesh=HumanModels.Get(part,close);
            }
            activeFigures.Clear();
            int contacts=0;
            var contactRender=new RenderParams(contactMaterial)
            {
                shadowCastingMode=ShadowCastingMode.Off,receiveShadows=false,
            };
            foreach(var unit in world.Troops)
            {
                if(unit.Voyage!=0)continue;
                activeFigures.Add(unit.Id);
                if(!figures.TryGetValue(unit.Id,out var figure))
                {
                    figure=new GameObject(unit.Civilian?"Worker":unit.Guard?"Guard":"Infantry").transform;
                    figure.SetParent(root,false);
                    figures.Add(unit.Id,figure);
                    var body=new GameObject("Animated figure").transform;body.SetParent(figure,false);
                    body.localScale=Vector3.one*.62f;
                    var rig=new Figure{Body=body};
                    var uniform=unit.Civilian?fieldCoat:coat[unit.Owner];
                    FigurePart(rig,body,HumanModels.Part.Coat,uniform,new(0,1.43f,0));
                    FigurePart(rig,body,HumanModels.Part.Head,faces[unit.Id%faces.Length],new(0,2.025f,0));
                    rig.LeftLeg=FigurePart(rig,body,HumanModels.Part.Leg,breeches,new(-.128f,.988f,0));
                    rig.RightLeg=FigurePart(rig,body,HumanModels.Part.Leg,breeches,new(.128f,.988f,0));
                    rig.LeftArm=FigurePart(rig,body,HumanModels.Part.Arm,uniform,new(-.276f,1.69f,0));
                    rig.RightArm=FigurePart(rig,body,HumanModels.Part.Arm,uniform,new(.276f,1.69f,0));
                    if(!unit.Civilian)
                    {
                        FigurePart(rig,body,HumanModels.Part.Helmet,helmet,new(0,2.114f,0));
                        FigurePart(rig,rig.LeftArm,HumanModels.Part.Shield,uniform,new(-.10f,-.56f,.18f));
                        Part(rig.RightArm,cube,metal,new(.005f,-.55f,.095f),new(.052f,.70f,.046f),new(42,0,-9));
                    }
                    else Part(body,cube,timber,new(.16f,1.20f,-.17f),new(.17f,.32f,.16f),new(0,0,-14));
                    bodies[unit.Id]=rig;
                    figure.position=new Vector3(unit.X,world.Height(unit.X,unit.Z),unit.Z);
                }
                Vector2 sim=new(unit.X,unit.Z);
                Vector2 step=unit.HasPreviousPosition?sim-unit.PreviousPosition:Vector2.zero;
                Vector2 display=sim-step*(1-tickFraction);
                float height=SurfaceHeight(display.x,display.y);
                float water=world.Depth(world.Cell(display.x,display.y));
                Vector3 next=new(display.x,height+Mathf.Max(0,water-.44f),display.y);
                bool moving=step.sqrMagnitude>.00012f;
                Vector2 facing=moving?step:unit.Facing;
                if(facing.sqrMagnitude>.0001f)
                    figure.rotation=Quaternion.Slerp(figure.rotation,Quaternion.LookRotation(new Vector3(facing.x,0,facing.y)),1-Mathf.Exp(-12*Time.deltaTime));
                figure.position=next;
                if(contactShadows&&water<.31f&&height>.04f&&(next-eye).sqrMagnitude<90*90)
                {
                    var at=new Vector3(next.x,height+.034f,next.z);
                    contactInstances[contacts++]=Matrix4x4.TRS(at,figure.rotation,new Vector3(.48f,1,.38f));
                    if(contacts==contactInstances.Length)
                    {
                        Graphics.RenderMeshInstanced(in contactRender,contactPlane,0,contactInstances,contacts);
                        contacts=0;
                    }
                }
                var animation=bodies[unit.Id];
                float clock=(world.DecisionTick+tickFraction)*.05f;
                float stride=moving?Mathf.Sin(clock*(unit.Civilian?10:15)+unit.Id)*24:0;
                float work=unit.AtWork&&!moving?.5f+.5f*Mathf.Sin(clock*(unit.Repairing?4.2f:2.7f)+unit.Id):0;
                float swing=unit.Strike>.75f?-40+Mathf.Sin(unit.Strike*13)*38:0;
                animation.LeftLeg.localRotation=Quaternion.Euler(stride,0,0);
                animation.RightLeg.localRotation=Quaternion.Euler(-stride,0,0);
                animation.LeftArm.localRotation=Quaternion.Euler(-stride*.55f-work*23,0,0);
                animation.RightArm.localRotation=Quaternion.Euler(stride*.65f+swing-work*54,0,0);
                animation.Body.localRotation=Quaternion.Euler(work*13,swing*.18f-work*6,0);
            }
            if(contacts>0)Graphics.RenderMeshInstanced(in contactRender,contactPlane,0,contactInstances,contacts);
            retiredFigures.Clear();
            foreach(int key in figures.Keys)
                if(!activeFigures.Contains(key))retiredFigures.Add(key);
            foreach(int key in retiredFigures)
            {Object.Destroy(figures[key].gameObject);figures.Remove(key);bodies.Remove(key);}
        }

        private sealed class VesselVisual
        {
            public Transform Root,Hull;
            public MeshRenderer Wake;
            public readonly MaterialPropertyBlock WakeProps=new();
            public Vector2 Last;
            public float Speed;
        }

        private void UpdateVessels()
        {
            if(world.Fleet.Count==0&&vessels.Count==0)return;
            foreach(var expedition in world.Fleet)
            {
                Vector2 at=new(expedition.X,expedition.Z);
                if(!vessels.TryGetValue(expedition.Id,out var ship))
                {
                    riverTrader??=new RiverTraderModels(Banners);
                    var vesselRoot=new GameObject("Expedition vessel").transform;
                    vesselRoot.SetParent(root,false);
                    var wake=NewMesh("Wake",vesselRoot,riverTrader.Wake,riverTrader.WakeMaterial).GetComponent<MeshRenderer>();
                    wake.shadowCastingMode=ShadowCastingMode.Off;
                    wake.receiveShadows=false;
                    ship=new VesselVisual {Root=vesselRoot,Hull=riverTrader.Attach(vesselRoot,expedition.Side),Wake=wake,Last=at};
                    vessels.Add(expedition.Id,ship);
                }
                float dt=Time.unscaledDeltaTime;
                float speed=Vector2.Distance(at,ship.Last)/Mathf.Max(.001f,dt);
                ship.Speed=Mathf.Lerp(ship.Speed,Mathf.Min(12,speed),1-Mathf.Exp(-5*dt));
                ship.Last=at;
                ship.Root.SetPositionAndRotation(new Vector3(at.x,0,at.y),Quaternion.Euler(0,expedition.Heading,0));
                float phase=Time.time*1.65f+(at.x+at.y)*.12f;
                ship.Hull.localPosition=Vector3.up*(Mathf.Sin(phase)*.043f);
                ship.Hull.localRotation=Quaternion.Euler(Mathf.Cos(phase*.85f)*.91f,180,Mathf.Sin(phase+.7f)*2.98f);
                ship.WakeProps.SetFloat("_Strength",Mathf.Min(.84f,ship.Speed*.17f));
                ship.Wake.SetPropertyBlock(ship.WakeProps);
            }
            foreach(int id in vessels.Keys.Where(id=>world.Fleet.All(v=>v.Id!=id)).ToArray())
            {Object.Destroy(vessels[id].Root.gameObject);vessels.Remove(id);}
        }

        private void DrawWeather()
        {
            vapour.Clear();embers.Clear();
            float time=Time.time;
            foreach(var storm in world.Storms)
            {
                float y=SurfaceHeight(storm.X,storm.Z);
                int count=storm.Kind==Order.Cyclone?138:62;
                for(int i=0;i<count;i++)
                {
                    float phase=i*2.4f+time*(storm.Kind==Order.Cyclone?2.7f:1.1f);
                    float rise=(i/(float)count+time*.105f)%1f;
                    float radius=storm.Kind==Order.Cyclone ?
                        (.56f+Mathf.Pow(rise,1.57f)*7.5f)*(.66f+Rand(i,43)*.42f) : Rand(i,83)*storm.Radius;
                    float h=storm.Kind==Order.Cyclone?rise*20:6-rise*5.5f;
                    Vector3 at=new(storm.X+Mathf.Cos(phase)*radius,Mathf.Max(.10f,y)+h,storm.Z+Mathf.Sin(phase)*radius);
                    float size=storm.Kind==Order.Cyclone?1.19f+rise*2.24f+Rand(i,47)*.67f:.115f;
                    vapour.Add(Matrix4x4.TRS(at,Quaternion.identity,new Vector3(size*(.89f+Rand(i,22)*.30f),storm.Kind==Order.Cyclone?size*(.68f+Rand(i,23)*.39f):.90f,size)));
                }
            }
            for(int i=0;i<world.Land.Length&&embers.Count<600;i++)
            {
                var cell=world.Land[i];
                if(cell.Fire<.2f)continue;
                Vector2 point=Campaign.Point(i);
                for(int j=0;j<3;j++)
                {
                    float age=(time*.9f+Rand(i,j*11+5))%1f;
                    float phase=i*2.4f+j*1.9f;
                    Vector3 at=new(point.x+Mathf.Cos(phase)*.66f,cell.Height+.18f+age*1.18f,point.y+Mathf.Sin(phase)*.66f);
                    embers.Add(Matrix4x4.TRS(at,Quaternion.identity,Vector3.one*(.22f+(1-age)*.68f)));
                }
            }
            DrawEffect(vapour,vapourMat);DrawEffect(embers,fireMat);
        }

        private void DrawEffect(List<Matrix4x4> all,Material material)
        {
            for(int i=0;i<all.Count;i+=480)
            {
                int count=Mathf.Min(480,all.Count-i);
                var range=all.GetRange(i,count);
                var render=new RenderParams(material){shadowCastingMode=ShadowCastingMode.Off,receiveShadows=false,
                    worldBounds=new Bounds(Vector3.up*28,new Vector3(380,130,380))};
                Graphics.RenderMeshInstanced(in render,puff,0,range,count);
            }
        }

        public void Brush(Vector3 position,float radius,bool visible)
        {
            marker.gameObject.SetActive(visible);
            if(!visible)return;
            if((position-lastMark).sqrMagnitude<.033f && lastRadius==radius && lastMarkTerrain==world.TerrainRevision)return;
            lastMark=position;lastRadius=radius;lastMarkTerrain=world.TerrainRevision;
            var vertex=new List<Vector3>();var index=new List<int>();var colors=new List<Color>();
            for(int i=0;i<=48;i++)
            {
                float phase=i*Mathf.PI/24;
                foreach(float ring in new[]{radius-.08f,radius+.08f})
                {
                    float x=position.x+Mathf.Cos(phase)*ring,z=position.z+Mathf.Sin(phase)*ring;
                    vertex.Add(new Vector3(x,Mathf.Max(0,SurfaceHeight(x,z))+.065f,z));
                    colors.Add(Color.white);
                }
                if(i>0)
                {int n=i*2;index.AddRange(new[]{n-2,n+1,n,n-2,n-1,n+1});}
            }
            Replace(marker,vertex,index,colors);
        }

        private static Mesh RoofMesh()
        {
            var v=new List<Vector3>();var ids=new List<int>();var uv=new List<Vector2>();
            Vector3 a=new(-.5f,0,-.5f),b=new(.5f,0,-.5f),c=new(.5f,0,.5f),d=new(-.5f,0,.5f);
            Vector3 e=new(0,1,-.5f),f=new(0,1,.5f);
            void Face(params Vector3[] face)
            {
                int start=v.Count;v.AddRange(face);
                uv.AddRange(face.Length==4?new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up}:
                    new[]{Vector2.zero,Vector2.right,new Vector2(.5f,1)});
                for(int i=1;i<face.Length-1;i++)ids.AddRange(new[]{start,start+i,start+i+1});
            }
            Face(a,d,f,e);Face(b,e,f,c);Face(a,e,b);Face(d,c,f);
            var mesh=new Mesh{name="Gabled roof"};mesh.SetVertices(v);mesh.SetTriangles(ids,0);mesh.SetUVs(0,uv);mesh.RecalculateNormals();return mesh;
        }

        private static Mesh ModelMesh(string name)
        {
            var asset=Resources.Load<GameObject>("Genesis/"+name);
            if(asset==null)return null;
            var meshFilters=asset.GetComponentsInChildren<MeshFilter>();
            if(meshFilters.Length==0)return null;
            var mesh=new Mesh{name=name,indexFormat=IndexFormat.UInt32};
            mesh.CombineMeshes(meshFilters.Select(f=>new CombineInstance{mesh=f.sharedMesh,
                transform=asset.transform.worldToLocalMatrix*f.transform.localToWorldMatrix}).ToArray(),true,true);
            return mesh;
        }

        [Serializable] private sealed class ReedData { public float[] positions,colors; public int[] indices; }

        private static Mesh BulrushMesh()
        {
            var data=JsonUtility.FromJson<ReedData>(Resources.Load<TextAsset>("Genesis/Bulrush").text);
            var vertices=new Vector3[data.positions.Length/3];
            var colors=new Color[vertices.Length];
            for(int i=0;i<vertices.Length;i++)
            {
                int j=i*3;
                vertices[i]=new Vector3(data.positions[j],data.positions[j+1],-data.positions[j+2]);
                colors[i]=new Color(data.colors[j],data.colors[j+1],data.colors[j+2]);
            }
            for(int i=0;i<data.indices.Length;i+=3)
                (data.indices[i],data.indices[i+2])=(data.indices[i+2],data.indices[i]);
            var mesh=new Mesh{name="Flowering bulrush",vertices=vertices,colors=colors,triangles=data.indices};
            mesh.RecalculateNormals();return mesh;
        }

        private static Mesh GrassPatch()
        {
            var scan=ModelMesh("Meadow Clump");
            if(scan==null)return Blades();
            var elements=new CombineInstance[4];
            for(int n=0;n<elements.Length;n++)
            {
                float angle=n*2.4f;
                elements[n]=new CombineInstance{mesh=scan,transform=Matrix4x4.TRS(
                    new Vector3(Mathf.Cos(angle)*.14f,0,Mathf.Sin(angle)*.14f),Quaternion.Euler(0,angle*Mathf.Rad2Deg,0),
                    Vector3.one*(.79f+Rand(n,44)*.5f))};
            }
            var mesh=new Mesh{name="Meadow clump with varied blades"};
            mesh.CombineMeshes(elements,true,true);
            return mesh;
        }

        private static Material Cutout(string name,Texture2D texture,Color color,float amplitude)
        {
            var mat=new Material(Resources.Load<Shader>("Genesis/Foliage")){name=name,enableInstancing=true,mainTexture=texture,color=color};
            mat.SetFloat("_Bend",amplitude);return mat;
        }

        private static Mesh Blades()
        {
            var v=new List<Vector3>();var t=new List<int>();
            for(int n=0;n<8;n++)
            {
                float phase=n*2.4f;
                Vector3 dir=new(Mathf.Cos(phase),0,Mathf.Sin(phase));
                Vector3 side=new(-dir.z,0,dir.x);
                Vector3 p=dir*(.10f+Rand(n,4)*.20f);
                float h=.19f+Rand(n,8)*.26f;
                int s=v.Count;
                v.Add(p-side*.027f);v.Add(p+side*.027f);v.Add(p+Vector3.up*h+dir*.14f);
                t.AddRange(new[]{s,s+1,s+2,s+1,s,s+2});
            }
            var m=new Mesh{name="Meadow blades"};m.SetVertices(v);m.SetTriangles(t,0);m.RecalculateNormals();return m;
        }
    }
}
