using System;
using System.Linq;
using UnityEngine;

namespace Genesis
{
    public sealed partial class Campaign
    {
        public string Command(Order order,int owner,int cell,float radius)
        {
            var realm=Realms[owner];
            if(Winner>=0)return "This campaign has ended.";
            if(order==Order.Rally)
            {
                int aim=FindDry(cell,8);
                if(aim<0)return "Choose a dry rally point.";
                realm.Rally=aim;return "Rally flag raised.";
            }
            if(order==Order.Sail)return Embark(owner,cell);
            if(order==Order.Inspect)return string.Empty;
            if(order==Order.Found)
            {
                if(!ValidBuild(cell,Structure.Hearth)||Towns.Any(t=>Vector2.Distance(Point(t.Cell),Point(cell))<36))
                    return "Found a colony on level, clear ground at least 36 m from other settlements.";
                if(!Setup.Sandbox&&realm.Gold<108)return "Founding a colony costs 108 gold.";
                if(!Setup.Sandbox)realm.Gold-=108;
                SeedTown(owner,cell,owner==0?$"Riverhold {Towns.Count+1}":$"Vesper Outpost {Towns.Count+1}",NextId++);
                return "New colony founded.";
            }
            if((int)order>=(int)Order.House)
            {
                var kind=Enum.Parse<Structure>(order.ToString());
                Town town=ClosestTown(cell);
                if(town==null||town.Owner!=owner||Vector2.Distance(Point(town.Cell),Point(cell))>31||!ValidBuild(cell,kind))
                    return "Choose level, clear ground near a settlement you manage. Use Flatten on steep plots.";
                if(!Setup.Sandbox&&(realm.Gold<Price(kind)||town.Wood<4))return $"Requires {Price(kind)} gold and 4 wood.";
                if(!Setup.Sandbox){realm.Gold-=Price(kind);town.Wood-=4;}
                AddBuilding(town,kind,cell);
                return $"{kind} built in {town.Name}.";
            }

            int cost=PowerCost(order);
            if(!Setup.Sandbox&&realm.Essence<cost)return $"Requires {cost} essence.";
            if(!Setup.Sandbox&&TruceMonths>0&&order is (Order.Flood or Order.Cyclone or Order.Quake or Order.Fire or Order.Volcano) &&
                ClosestTown(cell)?.Owner!=owner)return "The truce protects rival ground from destructive powers.";
            Vector2 p=Point(cell);
            if(order==Order.Flood&&Flood(cell,radius*1.6f,1.85f,false)==0)return "Choose a low basin within reach of the flood.";
            if(order is Order.Cyclone or Order.Rain)
            {
                var storm=new Storm{Kind=order,X=p.x,Z=p.y,Radius=radius*1.25f,
                    Time=order==Order.Cyclone?22:14,VX=order==Order.Cyclone?2.4f:.46f,VZ=.76f};
                Storms.Add(storm);
                if(order==Order.Cyclone&&Land[cell].Height<1.2f&&Flood(cell,radius*2,1.7f,true)>0)
                { storm.Surged=true;Record("A coastal cyclone sent a storm surge inland."); }
            }
            if(order is (Order.Raise or Order.Lower or Order.Flatten or Order.Forest or Order.Meadow or Order.Sand or Order.Gravel or Order.Snow or Order.Quake or Order.Fire or Order.Volcano))
                Edit(order,cell,radius);
            if(!Setup.Sandbox)realm.Essence-=cost;
            if(order is (Order.Flood or Order.Cyclone or Order.Quake or Order.Volcano))Record($"{order} struck the realm.");
            return order switch {
                Order.Flood=>"Floodwater is flowing into connected low ground.",
                Order.Cyclone=>"Cyclone approaching. Move troops out of its path.",
                Order.Rain=>"Rain replenishes soil and can flood saturated lowlands.",
                _=>$"{order} applied."
            };
        }

        public static int PowerCost(Order order)=>order switch {
            Order.Inspect or Order.Rally=>0,Order.Rain=>6,Order.Flood=>20,Order.Cyclone=>24,
            Order.Fire=>12,Order.Quake=>24,Order.Volcano=>36,_=>3
        };

        private void Edit(Order order,int cell,float radius)
        {
            float centre=Land[cell].Height;
            Vector2 p=Point(cell);
            foreach(int c in Around(cell,radius))
            {
                var tile=Land[c];
                float power=Mathf.Clamp01(1-Vector2.Distance(p,Point(c))/radius);
                switch(order)
                {
                    case Order.Raise:tile.Height+=2.2f*power;break;
                    case Order.Lower:tile.Height-=2.2f*power;break;
                    case Order.Flatten:tile.Height=Mathf.Lerp(tile.Height,centre,.35f+.65f*power);break;
                    case Order.Forest:
                        tile.Soil=Biome.Forest;
                        tile.Tree=tile.Height>.55f&&!solid[c]&&!Buildings.Any(b=>b.Health>0&&
                            Vector2.Distance(Point(c),Point(b.Cell))<PlotRadius(b.Kind)+2.1f);
                        break;
                    case Order.Meadow:tile.Soil=Biome.Meadow;tile.Tree=false;tile.Fertility=Mathf.Max(.7f,tile.Fertility);break;
                    case Order.Sand:tile.Soil=Biome.Sand;tile.Tree=false;tile.Fertility=.22f;break;
                    case Order.Gravel:tile.Soil=Biome.Gravel;tile.Tree=false;tile.Fertility=.34f;break;
                    case Order.Snow:tile.Soil=Biome.Snow;tile.Tree=false;break;
                    case Order.Quake:tile.Height+=(Noise(c,Seed,Month,.31f)-.48f)*6.4f*power;break;
                    case Order.Fire:if(Depth(c)<.1f)tile.Fire=Mathf.Max(tile.Fire,power);break;
                    case Order.Volcano:tile.Height+=Mathf.Pow(power,1.4f)*10;tile.Fire=Mathf.Max(tile.Fire,power);tile.Soil=Biome.Ash;tile.Tree=false;break;
                }
                tile.Height=Mathf.Clamp(tile.Height,-12,42);
                if(tile.Height<.25f){tile.Tree=false;tile.Fire=0;tile.Soil=Biome.Sand;}
            }
            if(order is Order.Quake or Order.Volcano)
            {
                foreach(var unit in Troops.Where(unit=>unit.Voyage==0))
                    unit.Health-=145*Mathf.Clamp01(1-Vector2.Distance(p,new Vector2(unit.X,unit.Z))/radius)*
                        (Sheltered(unit.Owner,Cell(unit.X,unit.Z))?.35f:1);
                foreach(var b in Buildings)
                    b.Health-=103*Mathf.Clamp01(1-Vector2.Distance(p,Point(b.Cell))/radius)*(b.Kind==Structure.Shelter?.3f:1);
            }
            TerrainRevision++;FloraRevision++;WaterRevision++;NavigationRevision++;
            Cleanup();
        }

        public int Flood(int start,float radius,float height,bool coastal)
        {
            float startHeight=Land[start].Height;
            if((coastal&&startHeight>1.2f)||(!coastal&&startHeight>9.5f))return 0;
            float level=coastal?height:Mathf.Max(.65f,startHeight+height);
            mark++;
            int head=0,tail=0,count=0;
            floodQueue[tail++]=start;floodMarks[start]=mark;
            Vector2 centre=Point(start);
            while(head<tail)
            {
                int cell=floodQueue[head++];
                var tile=Land[cell];
                if(tile.Height>.03f&&tile.Height<level-.08f)count++;
                foreach(int next in Neighbors(cell))
                {
                    if(floodMarks[next]==mark)continue;
                    floodMarks[next]=mark;
                    if((Point(next)-centre).sqrMagnitude>radius*radius||Land[next].Height>=level-.08f||LeveeAt(next,level))continue;
                    floodQueue[tail++]=next;
                }
            }
            if(count==0)return 0;
            for(int i=0;i<tail;i++)
            {
                int cell=floodQueue[i];
                var tile=Land[cell];
                if(tile.Height>=level-.08f)continue;
                float before=Depth(cell);
                tile.Water=Mathf.Max(level,tile.Water);
                tile.DrainIn=Mathf.Max(22,tile.DrainIn);
                tile.Fire=0;tile.Moisture=1;
                if(tile.Height>.03f&&tile.Height+.65f<tile.Water)tile.Fertility=Mathf.Max(.14f,tile.Fertility-.12f);
                if(before<Wade&&Depth(cell)>=Wade)NavigationRevision++;
            }
            WaterRevision++;
            return count;
        }

        private bool LeveeAt(int cell,float level)=>solid[cell]&&Buildings.Any(b=>b.Cell==cell&&
            b.Kind==Structure.Levee&&b.Health>0&&Land[cell].Height+2.35f>level);

        private bool Sheltered(int owner,int cell)
        {
            Vector2 p=Point(cell);
            return Buildings.Any(b=>b.Kind==Structure.Shelter&&b.Health>0&&(Point(b.Cell)-p).sqrMagnitude<98&&
                Towns.Any(t=>t.Id==b.Town&&t.Owner==owner));
        }

        private void StepDisasters(float dt)
        {
            for(int index=Storms.Count-1;index>=0;index--)
            {
                var storm=Storms[index];
                storm.Time-=dt;
                if(storm.Time<=0){Storms.RemoveAt(index);continue;}
                storm.X+=storm.VX*dt;storm.Z+=storm.VZ*dt;
                int centre=Cell(storm.X,storm.Z);
                if(storm.Kind==Order.Rain)
                {
                    var cloud=new Vector2(storm.X,storm.Z);
                    foreach(var town in Towns)
                        if(Depth(town.Cell)<Wade&&(cloud-Point(town.Cell)).sqrMagnitude<storm.Radius*storm.Radius)
                            town.Water=Mathf.Min(180,town.Water+dt*1.3f);
                    foreach(int tile in Around(centre,storm.Radius))
                    {
                        Land[tile].Moisture=Mathf.Min(1,Land[tile].Moisture+dt*.15f);
                        Land[tile].Fire=Mathf.Max(0,Land[tile].Fire-dt*1.4f);
                    }
                    if(!storm.Surged&&Land[centre].Moisture>.91f&&Land[centre].Height<2.7f)
                    {
                        storm.Surged=true;
                        if(Flood(centre,storm.Radius*1.25f,.83f,false)>0)Record("Heavy rain overflowed the lowlands.");
                    }
                }
                else
                {
                    Vector2 p=new(storm.X,storm.Z);
                    if(!storm.Surged&&Land[centre].Height<1.2f&&Flood(centre,storm.Radius*1.5f,1.55f,true)>0)
                    {storm.Surged=true;Record("A storm surge breached the coast.");}
                    foreach(var unit in Troops.Where(unit=>unit.Voyage==0))
                    {
                        Vector2 at=new(unit.X,unit.Z);
                        float strength=Mathf.Clamp01(1-Vector2.Distance(at,p)/storm.Radius);
                        if(strength<=0)continue;
                        Vector2 direction=(p-at).normalized;
                        Vector2 moved=at+(direction+new Vector2(-direction.y,direction.x)*.8f)*dt*3f*strength;
                        if(Walkable(Cell(moved.x,moved.y))){unit.X=moved.x;unit.Z=moved.y;}
                        unit.Health-=dt*17*strength;
                    }
                    foreach(var b in Buildings)b.Health-=dt*10*Mathf.Clamp01(1-Vector2.Distance(p,Point(b.Cell))/storm.Radius);
                    foreach(int cell in Around(centre,storm.Radius*.55f))
                        if(Land[cell].Tree){Land[cell].Tree=false;FloraRevision++;}
                }
            }
            for(int i=0;i<Land.Length;i++)
            {
                var tile=Land[i];
                if(tile.DrainIn>0)
                {
                    float before=Depth(i);
                    tile.DrainIn-=dt;
                    if(tile.DrainIn<=0){tile.Water=0;WaterRevision++;if(before>=Wade)NavigationRevision++;}
                }
                if(tile.Fire>0)
                {
                    float old=tile.Fire;
                    tile.Fire=Mathf.Max(0,tile.Fire-dt*.042f);
                    if(old>=.25f&&tile.Fire<.25f)NavigationRevision++;
                    if(tile.Fire>.55f&&tile.Tree){tile.Tree=false;FloraRevision++;}
                }
            }
            foreach(var b in Buildings)
            {
                float resistance=b.Kind is Structure.Shelter or Structure.Levee?.3f:1;
                b.Health-=dt*resistance*(Mathf.Max(0,Depth(b.Cell)-.44f)*5+Land[b.Cell].Fire*11);
            }
        }
    }
}
