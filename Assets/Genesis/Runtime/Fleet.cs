using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Genesis
{
    [Serializable] public sealed class Voyage
    {
        public int Id, Side, Landing, SourceTown, RouteIndex, Origin, Destination;
        public bool Returning;
        public float X,Z,Heading;
        public List<int> Route;
    }

    public sealed partial class Campaign
    {
        public List<Voyage> Fleet=new();

        public string Embark(int owner,int destination)
        {
            var town=ClosestTown(destination,owner);
            if(town==null)return "Found a settlement first.";
            if(TruceMonths>0&&ClosestTown(destination)?.Owner!=owner)return "The truce prevents a hostile landing.";
            var realm=Realms[owner];
            if(Fleet.Any(v=>v.Side==owner))return "An expedition is already at sea.";
            if(!Setup.Sandbox&&(realm.Gold<55||town.Food<34||town.Wood<8))
                return "An expedition requires 55 gold, 16 food, 8 wood, and 18 food in reserve.";
            var crew=Troops.Where(u=>u.Owner==owner&&!u.Civilian&&u.Voyage==0&&u.Health>46&&u.Supply>40&&
                Vector2.Distance(Point(town.Cell),new Vector2(u.X,u.Z))<34).Take(5).ToArray();
            if(crew.Length<2)return "At least two supplied troops must be near the embarkation town.";

            int startLand=FindDry(town.Cell,8);
            int endLand=FindDry(destination,8);
            if(startLand<0||endLand<0)return "Choose a dry landing near the coast.";
            var origins=Coast(town.Cell,71,startLand).Take(16).ToArray();
            var landings=Coast(endLand,51,endLand).Take(16).GroupBy(s=>s.water).ToDictionary(g=>g.Key,g=>g.First().land);
            if(origins.Length==0||landings.Count==0)return "Both ends of an expedition need accessible shores.";
            var parents=new int[Land.Length];Array.Fill(parents,-2);
            var queue=new Queue<int>();
            foreach(var origin in origins)
            {
                if(parents[origin.water]!=-2)continue;
                parents[origin.water]=-1;
                queue.Enqueue(origin.water);
            }
            int goal=-1;
            while(queue.Count>0)
            {
                int current=queue.Dequeue();
                if(parents[current]>=0&&landings.ContainsKey(current)){goal=current;break;}
                foreach(int neighbor in Neighbors(current))
                {
                    if(parents[neighbor]!=-2||!Sea(neighbor))continue;
                    parents[neighbor]=current;queue.Enqueue(neighbor);
                }
            }
            if(goal<0)return "The coast has no navigable route to that landing.";
            var route=new List<int>();
            for(int c=goal;c>=0;c=parents[c])route.Add(c);
            route.Reverse();
            var berth=Point(route[0]);
            var voyage=new Voyage {Id=NextId++,Side=owner,Landing=landings[goal],SourceTown=town.Id,
                Origin=origins.First(shore=>shore.water==route[0]).land,Destination=endLand,
                Route=route,RouteIndex=1,X=berth.x,Z=berth.y};
            if(!Setup.Sandbox){realm.Gold-=55;town.Food-=16;town.Wood-=8;}
            foreach(var unit in crew)unit.Voyage=voyage.Id;
            Fleet.Add(voyage);
            Record($"{realm.Name} launched an expedition.");
            return $"Expedition launched with {crew.Length} troops.";
        }

        private bool Sea(int cell)=>Land[cell].Height<-.28f;

        private IEnumerable<(int water,int land)> Coast(int area,float range,int reachable)
        {
            var target=Point(area);
            foreach(int water in Around(area,range).Where(Sea).OrderBy(c=>(Point(c)-target).sqrMagnitude))
            {
                foreach(int land in Neighbors(water))
                {
                    if(!Walkable(land)||Path(reachable,land)==null)continue;
                    yield return (water,land);
                    break;
                }
            }
        }

        private void StepFleet(float dt)
        {
            for(int i=Fleet.Count-1;i>=0;i--)
            {
                var ship=Fleet[i];
                if(!ship.Returning&&TruceMonths>0&&ClosestTown(ship.Landing)?.Owner!=ship.Side)
                {
                    ship.Returning=true;
                    ship.Route=ship.Route.Take(Mathf.Min(ship.RouteIndex,ship.Route.Count)).Reverse().ToList();
                    ship.RouteIndex=0;ship.Landing=ship.Origin;ship.Destination=ship.Origin;
                    Record($"{Realms[ship.Side].Name}'s expedition turned back under the truce.");
                }
                if(ship.RouteIndex>=ship.Route.Count)
                {
                    int shore=Walkable(ship.Landing)?ship.Landing:FindDry(ship.Landing,3);
                    if(shore>=0)
                    {
                        Realms[ship.Side].Rally=Walkable(ship.Destination)?ship.Destination:shore;
                        Record($"{Realms[ship.Side].Name}'s expedition landed.");
                    }
                    foreach(var unit in Troops.Where(u=>u.Voyage==ship.Id))
                    {
                        unit.Voyage=0;
                        if(shore<0){unit.Health=0;continue;}
                        Vector2 point=Point(shore);
                        unit.X=point.x+Mathf.Sin(unit.Id*2.4f)*.76f;unit.Z=point.y+Mathf.Cos(unit.Id*2.4f)*.76f;
                        unit.LastTarget=-1;unit.Supply=Mathf.Max(40,unit.Supply);
                    }
                    Fleet.RemoveAt(i);continue;
                }
                int next=ship.Route[ship.RouteIndex];
                if(!Sea(next))
                {
                    foreach(var unit in Troops.Where(u=>u.Voyage==ship.Id))unit.Health=0;
                    Fleet.RemoveAt(i);
                    Record("An expedition was lost when its channel closed.");
                    continue;
                }
                Vector2 p=Point(next),at=new(ship.X,ship.Z);
                Vector2 moved=Vector2.MoveTowards(at,p,dt*11);
                ship.Heading=Mathf.Atan2(p.x-at.x,p.y-at.y)*Mathf.Rad2Deg;
                ship.X=moved.x;ship.Z=moved.y;
                if((moved-p).sqrMagnitude<.01f)ship.RouteIndex++;
            }
        }
    }
}
