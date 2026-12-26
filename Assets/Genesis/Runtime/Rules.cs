using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Genesis
{
    public enum Biome { Meadow, Forest, Sand, Gravel, Snow, Ash }
    public enum Structure { Hearth, House, Farm, Well, Market, Barracks, Tower, Shelter, Academy, Levee }
    public enum Order { Inspect, Rally, Sail, Raise, Lower, Flatten, Forest, Meadow, Sand, Gravel, Snow, Rain, Flood, Cyclone, Quake, Fire, Volcano, Found, House, Farm, Well, Market, Barracks, Tower, Shelter, Academy, Levee }
    public enum Goal { Conquest, Treasury, Research, Territory }
    public enum MapKind { RiverValley, Archipelago, Highlands }
    public enum Charter { Agrarian, Mercantile, Industrial }
    public enum Muster { Balanced, Vanguard, Wardens }

    [Serializable] public sealed class Tile
    {
        public float Height, Moisture, Fertility, Water, DrainIn, Fire;
        public Biome Soil;
        public bool Tree, Ford;
    }
    [Serializable] public sealed class Town
    {
        public string Name;
        public int Id, Owner, Cell, Population = 14, Siege, Relief;
        public float Food = 55, Water = 58, Wood = 32, Morale = 72, FoodNet, WaterNet;
    }
    [Serializable] public sealed class Building
    {
        public int Id, Town, Cell;
        public Structure Kind;
        public float Health = 100;
    }
    [Serializable] public sealed class Soldier
    {
        public int Id, Owner, Home, Voyage, Workplace;
        public bool Guard, Civilian, Recovering;
        [NonSerialized] public bool Repairing, AtWork;
        [NonSerialized] public Vector2 Facing;
        [NonSerialized] public Vector2 PreviousPosition;
        [NonSerialized] public bool HasPreviousPosition;
        [NonSerialized] public int VisitCell=-1, VisitNumber;
        [NonSerialized] public float VisitPause;
        [NonSerialized] public int PostAnchor=-1, PostRevision=-1;
        [NonSerialized] public Vector2 Post;
        public float X, Z, Health = 100, Supply = 100, Strike;
        [NonSerialized] public List<int> Route;
        [NonSerialized] public float EvadeTime;
        [NonSerialized] public int EvadeCell=-1;
        [NonSerialized] public int RouteStep, LastTarget = -1, NavRevision = -1, RefugeCell = -1, RefugeRevision = -1, RefugeMonth = -1;
    }
    [Serializable] public sealed class Realm
    {
        public string Name, Plan;
        public int Id, Rally = -1, Technology, Difficulty, NextDefenseCastMonth;
        public float Gold = 145, Essence = 55, Research, GoldNet;
        public Charter Charter;
        public Muster Muster;
    }
    [Serializable] public sealed class Storm
    {
        public Order Kind;
        public float X, Z, VX, VZ, Time, Radius;
        public bool Surged;
    }
    [Serializable] public sealed class Blueprint
    {
        public Goal Goal;
        public MapKind Map;
        public Charter Economy;
        public Muster Muster;
        public int Difficulty = 1;
        public bool Sandbox;
    }

    [Serializable] public sealed partial class Campaign
    {
        public const int Grid = 128;
        public const float Span = 2.7f, Half = Grid * Span / 2, Wade = .54f;
        public const int Version = 1;
        public int SaveVersion = Version, Seed, Month = 1, NextId = 10, TruceMonths, Winner = -1;
        public Blueprint Setup;
        public Tile[] Land;
        public List<Town> Towns = new();
        public List<Building> Buildings = new();
        public List<Soldier> Troops = new();
        public List<Storm> Storms = new();
        public List<string> Chronicle = new();
        public Realm[] Realms;
        public float MonthTime;
        public int DecisionTick;
        [NonSerialized] public int TerrainRevision, FloraRevision, WaterRevision, StructureRevision, NavigationRevision;
        [NonSerialized] private bool[] solid;
        [NonSerialized] private int[] floodMarks, floodQueue;
        [NonSerialized] private int mark, pathBudget;

        public int Cell(float x, float z) =>
            Mathf.Clamp(Mathf.FloorToInt((z + Half) / Span), 0, Grid - 1) * Grid +
            Mathf.Clamp(Mathf.FloorToInt((x + Half) / Span), 0, Grid - 1);

        public static Vector2 Point(int cell) =>
            new((cell % Grid + .5f) * Span - Half, (cell / Grid + .5f) * Span - Half);

        public float Height(float x, float z)
        {
            float fx = Mathf.Clamp((x + Half) / Span - .5f, 0, Grid - 1);
            float fz = Mathf.Clamp((z + Half) / Span - .5f, 0, Grid - 1);
            int cx = Mathf.FloorToInt(fx), cz = Mathf.FloorToInt(fz);
            int east = Mathf.Min(Grid - 1, cx + 1), north = Mathf.Min(Grid - 1, cz + 1);
            return Mathf.Lerp(
                Mathf.Lerp(Land[cz * Grid + cx].Height, Land[cz * Grid + east].Height, fx - cx),
                Mathf.Lerp(Land[north * Grid + cx].Height, Land[north * Grid + east].Height, fx - cx), fz - cz);
        }

        public float Depth(int cell)
        {
            var tile = Land[cell];
            return Mathf.Max(Mathf.Max(0, -tile.Height), tile.DrainIn > 0 ? tile.Water - tile.Height : 0);
        }

        private static float Noise(float x, float z, int seed, float frequency)
        {
            uint code = unchecked((uint)seed);
            return Mathf.PerlinNoise(x * frequency + (code & 65535) * .019f + 19.2f,
                z * frequency + (code >> 16) * .017f + 9.1f);
        }

        public static Campaign Generate(Blueprint setup, int seed)
        {
            var world = new Campaign {Setup = setup, Seed = seed, Land = new Tile[Grid * Grid]};
            for (int cell = 0; cell < world.Land.Length; cell++)
            {
                Vector2 p = Point(cell);
                float u = p.x / Half, v = p.y / Half;
                float continental = 1 - Mathf.Pow(Mathf.Abs(u) * .94f, 3) - Mathf.Pow(Mathf.Abs(v) * .97f, 3);
                float broad = Noise(p.x, p.y, seed, .014f);
                float ridges = 1 - Mathf.Abs(Noise(p.x, p.y, seed + 312, .026f) * 2 - 1);
                float weather = Noise(p.x, p.y, seed + 79, .02f);
                float hill = Mathf.Pow(Mathf.Max(0, broad - .34f) * 1.47f, 1.6f) * (setup.Map == MapKind.Highlands ? 41 : 29);
                float height = continental * 13.5f - 7.6f + hill * Mathf.Clamp01(continental) + (ridges - .63f) * 2;
                if(setup.Map==MapKind.RiverValley)
                    height=world.ShapeRiverTerrain(p,height,continental,broad,weather);
                if (setup.Map == MapKind.Archipelago)
                {
                    float separation = Mathf.Abs(p.x - Mathf.Sin(v * 5f) * 9);
                    height *= Mathf.SmoothStep(.35f, 1, (separation - 15) / 32);
                    if (separation < 32) height -= (32 - separation) * .33f;
                }
                world.Land[cell]=world.LandCover(p,cell,height,weather);
            }
            world.Realms = new[] {
                new Realm{Id=0,Name="Riverwatch",Plan="Securing the river crossings",Charter=setup.Economy,Muster=setup.Muster},
                new Realm{Id=1,Name="Vesper March",Plan="Surveying the border",Charter=(Charter)((seed & 7)%3),Muster=(Muster)(setup.Difficulty%3),Difficulty=setup.Difficulty}
            };
            world.Reindex();
            world.SeedTown(0,world.StartingPlot(world.Cell(-47,-33)),"Alderhold",1);
            world.SeedTown(1,world.StartingPlot(world.Cell(52,46)),"Vesper Keep",2);
            world.Record("Two settlements have taken root.");
            return world;
        }

        public void Reindex()
        {
            solid = new bool[Grid * Grid];
            floodMarks = new int[Grid * Grid];
            floodQueue = new int[Grid * Grid];
            mark = 0;
            RefreshFootprints();
            TerrainRevision++; FloraRevision++; WaterRevision++; StructureRevision++; NavigationRevision++;
        }

        public bool Walkable(int cell)
        {
            if(cell<0||cell>=Land.Length||solid[cell]||Land[cell].Fire>=.25f)return false;
            var tile=Land[cell];
            return (tile.Height>.06f||tile.Ford&&tile.Height>=-.39f)&&Depth(cell)<Wade;
        }

        public int FindDry(int start, int ring)
        {
            if (start < 0 || start >= Land.Length) return -1;
            if (Walkable(start)) return start;
            int cx = start % Grid, cz = start / Grid;
            for (int r=1; r<=ring; r++)
            for (int dz=-r; dz<=r; dz++)
            for (int dx=-r; dx<=r; dx++)
            {
                if (Mathf.Max(Mathf.Abs(dx),Mathf.Abs(dz))!=r) continue;
                int x=cx+dx,z=cz+dz;
                if(x>0 && x<Grid-1 && z>0 && z<Grid-1 && Walkable(z*Grid+x)) return z*Grid+x;
            }
            return -1;
        }

        private IEnumerable<int> Around(int centre, float radius)
        {
            int cx=centre%Grid,cz=centre/Grid,r=Mathf.CeilToInt(radius/Span);
            float limit=radius*radius/(Span*Span);
            for(int z=Mathf.Max(1,cz-r);z<=Mathf.Min(Grid-2,cz+r);z++)
            for(int x=Mathf.Max(1,cx-r);x<=Mathf.Min(Grid-2,cx+r);x++)
                if((x-cx)*(x-cx)+(z-cz)*(z-cz)<=limit)yield return z*Grid+x;
        }

        private IEnumerable<int> Neighbors(int cell)
        {
            int x=cell%Grid,z=cell/Grid;
            if(x>0)yield return cell-1;
            if(x<Grid-1)yield return cell+1;
            if(z>0)yield return cell-Grid;
            if(z<Grid-1)yield return cell+Grid;
        }

        private void SeedTown(int owner,int cell,string name,int id)
        {
            if(cell<0)throw new InvalidOperationException("World generation produced no dry settlement site.");
            var town=new Town{Id=id,Owner=owner,Cell=cell,Name=name};
            Towns.Add(town);
            AddBuilding(town,Structure.Hearth,cell);
            foreach(var kind in new[]{Structure.House,Structure.Farm,Structure.Well})AddNear(town,kind);
            if(Realms[owner].Muster==Muster.Wardens){AddNear(town,Structure.Tower);AddNear(town,Structure.Shelter);}
            int initialGuard=Realms[owner].Muster==Muster.Vanguard||owner==1&&id==2&&Realms[owner].Difficulty>=2?8:5;
            for(int i=0;i<initialGuard;i++)MusterUnit(town,i%3==0);
            for(int i=0;i<4;i++)MusterUnit(town,false,true);
        }

        public Town ClosestTown(int cell,int owner=-1)
        {
            Town best=null;
            float distance=float.PositiveInfinity;
            Vector2 point=Point(cell);
            foreach(var town in Towns)
            {
                if(owner>=0 && town.Owner!=owner)continue;
                float d=(point-Point(town.Cell)).sqrMagnitude;
                if(d<distance){best=town;distance=d;}
            }
            return best;
        }

        private void AddBuilding(Town town,Structure kind,int cell)
        {
            Buildings.Add(new Building{Id=NextId++,Town=town.Id,Cell=cell,Kind=kind});
            CoverBuilding(Buildings[Buildings.Count-1]);
            foreach(int cleared in Around(cell,PlotRadius(kind)+(kind==Structure.Levee?.65f:2.9f)))Land[cleared].Tree=false;
            StructureRevision++;FloraRevision++;NavigationRevision++;
        }

        private int Site(Town town,Structure kind) => Around(town.Cell,23).Where(c=>ValidBuild(c,kind) &&
            (Point(c)-Point(town.Cell)).sqrMagnitude>24).OrderBy(c =>
                (Point(c)-Point(town.Cell)).magnitude+PlotRelief(c,kind)*5+
                (kind==Structure.Farm?-Land[c].Fertility*28:Land[c].Tree?9:0))
            .DefaultIfEmpty(-1).First();

        private bool ValidBuild(int cell,Structure kind)
        {
            if(!Walkable(cell)||Land[cell].Height<.65f||Depth(cell)>.08f)return false;
            if(kind==Structure.Farm && Land[cell].Soil is (Biome.Sand or Biome.Snow or Biome.Ash))return false;
            if(Neighbors(cell).Any(n=>Mathf.Abs(Land[n].Height-Land[cell].Height)>1.85f))return false;
            if(kind!=Structure.Levee&&PlotRelief(cell,kind)>1.18f)return false;
            return !Buildings.Any(b=>b.Health>0&&Vector2.Distance(Point(b.Cell),Point(cell))<
                PlotRadius(kind)+PlotRadius(b.Kind)+.4f);
        }

        internal static float PlotRadius(Structure kind)=>kind switch {
            Structure.Hearth=>4.8f, Structure.House or Structure.Shelter or Structure.Barracks or Structure.Market or Structure.Academy=>3.25f,
            Structure.Levee=>1f, Structure.Farm=>1.65f, _=>1.8f
        };

        private float PlotRelief(int cell,Structure kind)
        {
            Vector2 p=Point(cell);
            float radius=PlotRadius(kind)*.73f;
            float low=Land[cell].Height,high=low;
            for(int i=0;i<8;i++)
            {
                float angle=i*Mathf.PI*.25f;
                float height=Height(p.x+Mathf.Cos(angle)*radius,p.y+Mathf.Sin(angle)*radius);
                low=Mathf.Min(low,height);
                high=Mathf.Max(high,height);
            }
            return high-low;
        }

        private int StartingPlot(int anchor)
        {
            var origin=Point(anchor);
            bool SameBank(int cell)
            {
                var p=Point(cell);
                return Setup.Map!=MapKind.RiverValley||
                    Mathf.Sign(p.x-RiverCenter(p.y))==Mathf.Sign(origin.x-RiverCenter(origin.y));
            }
            return Around(anchor,43).Where(c=>SameBank(c)&&ValidBuild(c,Structure.Hearth)&&Land[c].Height>.95f)
                .OrderBy(c=>(Point(c)-origin).magnitude+PlotRelief(c,Structure.Hearth)*13)
                .DefaultIfEmpty(FindDry(anchor,24)).First();
        }
        private void CoverBuilding(Building building)
        {
            foreach(int cell in Around(building.Cell,PlotRadius(building.Kind)))solid[cell]=true;
            solid[building.Cell]=true;
        }
        private void RefreshFootprints()
        {
            Array.Clear(solid,0,solid.Length);
            foreach(var structure in Buildings)if(structure.Health>0)CoverBuilding(structure);
        }

        private void AddNear(Town town,Structure kind)
        {
            int cell=Site(town,kind);
            if(cell>=0)AddBuilding(town,kind,cell);
        }

        public static int Price(Structure kind)=>kind switch {
            Structure.House=>26,Structure.Farm=>22,Structure.Well=>19,Structure.Market=>45,
            Structure.Barracks=>42,Structure.Tower=>36,Structure.Shelter=>32,
            Structure.Academy=>56,Structure.Levee=>29,_=>52
        };

        private bool Commission(Town town,Structure kind)
        {
            var realm=Realms[town.Owner];
            if(realm.Gold<Price(kind)+12||town.Wood<4)return false;
            int cell=Site(town,kind);
            if(cell<0)return false;
            realm.Gold-=Price(kind);town.Wood-=4;AddBuilding(town,kind,cell);
            return true;
        }

        private void MusterUnit(Town town,bool guard,bool civilian=false)
        {
            int cell=FindDry(town.Cell,7);
            if(cell<0)return;
            int gate=cell;
            float best=float.NegativeInfinity;
            foreach(int site in Around(town.Cell,12))
            {
                if(Depth(site)>.18f||Land[site].Fire>.12f||!ConnectedDry(gate,site))continue;
                Vector2 spot=Point(site);
                float clearance=8;
                foreach(var other in Troops)
                    if(other.Voyage==0&&other.Health>0)
                        clearance=Mathf.Min(clearance,(spot-new Vector2(other.X,other.Z)).sqrMagnitude);
                float score=clearance-.055f*(spot-Point(town.Cell)).sqrMagnitude;
                if(score>best){best=score;cell=site;}
            }
            Vector2 p=Point(cell);
            Troops.Add(new Soldier{Id=NextId++,Owner=town.Owner,Home=town.Id,Guard=guard,Civilian=civilian,
                X=p.x+Mathf.Sin(NextId*2.4f)*.75f,Z=p.y+Mathf.Cos(NextId*2.4f)*.75f});
        }

        public void Record(string message)
        {
            Chronicle.Insert(0,message);
            if(Chronicle.Count>12)Chronicle.RemoveAt(12);
        }

        public static Campaign Restore(string json)
        {
            var w=JsonUtility.FromJson<Campaign>(json);
            if(w==null||w.SaveVersion!=Version||w.Setup==null||w.Land?.Length!=Grid*Grid||
               w.Realms?.Length!=2||w.Realms.Any(r=>r==null)||w.Land.Any(t=>t==null||float.IsNaN(t.Height)||float.IsInfinity(t.Height))||
               w.Towns==null||w.Troops==null||w.Buildings==null||w.Chronicle==null||w.Storms==null||
               w.Towns.Any(t=>t==null||t.Owner<0||t.Owner>1||t.Cell<0||t.Cell>=Grid*Grid)||
               w.Buildings.Any(b=>b==null||b.Cell<0||b.Cell>=Grid*Grid)||w.Troops.Any(u=>u==null||u.Owner<0||u.Owner>1))
                throw new InvalidOperationException("The checkpoint is invalid or uses a different version.");
            if(w.Fleet==null)w.Fleet=new List<Voyage>();
            if(w.Fleet.Any(v=>v==null||v.Side is <0 or >1||v.Route==null||v.RouteIndex<0||v.RouteIndex>v.Route.Count||
                v.Route.Any(c=>c<0||c>=Grid*Grid)||v.Landing<0||v.Landing>=Grid*Grid))
                throw new InvalidOperationException("The checkpoint contains an invalid expedition.");
            w.Landmarks=(w.Landmarks??new List<AtlasLandmark>())
                .Where(mark=>mark!=null&&mark.Cell>=0&&mark.Cell<Grid*Grid&&!string.IsNullOrWhiteSpace(mark.Name))
                .GroupBy(mark=>mark.Cell).Select(group=>group.First()).Take(8).ToList();
            w.Reindex();return w;
        }
    }
}
