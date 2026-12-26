using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

namespace Genesis
{
    public sealed partial class Campaign
    {
        readonly Dictionary<Vector2Int,List<Soldier>> troopCells=new();
        static Vector2Int TroopCell(float x,float z) => new(Mathf.FloorToInt(x/12),Mathf.FloorToInt(z/12));

        public List<int> Path(int start,int finish)
        {
            if(start<0||start>=Land.Length||!Walkable(finish))return null;
            if(start==finish)return new List<int>();
            if(Walkable(start)&&!ConnectedDry(start,finish))return null;
            var open=new SortedSet<(int Cost,int Cell)>();
            var parent=new int[Land.Length]; Array.Fill(parent,-1);
            var best=new int[Land.Length]; Array.Fill(best,int.MaxValue);
            var closed=new bool[Land.Length];
            open.Add((0,start));best[start]=0;
            Vector2 target=Point(finish);
            while(open.Count>0)
            {
                var next=open.Min;open.Remove(next);
                int cell=next.Cell;
                if(closed[cell])continue;
                closed[cell]=true;
                if(cell==finish)
                {
                    var result=new List<int>();
                    for(int c=finish;c!=start;c=parent[c])result.Add(c);
                    result.Reverse();return result;
                }
                foreach(int n in Neighbors(cell))
                {
                    if(closed[n]||!Walkable(n)||Mathf.Abs(Land[n].Height-Land[cell].Height)>2.75f)continue;
                    int cost=best[cell]+10+(int)(Depth(n)*14)+(Land[n].Tree?3:0);
                    if(cost>=best[n])continue;
                    parent[n]=cell;best[n]=cost;
                    Vector2 d=Point(n)-target;
                    open.Add((cost+Mathf.RoundToInt((Mathf.Abs(d.x)+Mathf.Abs(d.y))*10/Span),n));
                }
            }
            return null;
        }

        bool CanRecruit(Town town) => town.Siege==0&&town.Population>=7&&town.Food>=17&&town.Water>=11&&FindDry(town.Cell,7)>=0;

        public string Recruit(int owner)
        {
            var town=Towns.Where(t=>t.Owner==owner&&CanRecruit(t))
                .OrderByDescending(t=>Count(t,Structure.Barracks)>0).ThenByDescending(t=>Mathf.Min(t.Food,t.Water)).FirstOrDefault();
            return RecruitAt(owner,town);
        }

        string RecruitAt(int owner,Town town)
        {
            if(town==null||!CanRecruit(town)||Realms[owner].Gold<24)
                return "Recruiting requires 24 gold, 17 food in reserve, 11 water, and a healthy unbesieged settlement.";
            Realms[owner].Gold-=24;town.Food-=8;town.Water-=5;town.Population--;
            MusterUnit(town,Count(town,Structure.Barracks)>0);
            return "Reinforcements mustered.";
        }

        public string Trade(int owner,Town town,bool buy)
        {
            if(town==null||town.Owner!=owner||town.Siege>0||Count(town,Structure.Market)==0)
                return "Select an unbesieged settlement with a working market.";
            if(buy)
            {
                if(Realms[owner].Gold<22||town.Food>170)return "Trade requires 22 gold and space for 10 food.";
                Realms[owner].Gold-=22;town.Food+=10;
            }
            else
            {
                if(town.Food<25)return "The market keeps 15 food in reserve.";
                town.Food-=10;Realms[owner].Gold+=12;
            }
            return buy?"Bought 10 food for 22 gold.":"Sold 10 food for 12 gold.";
        }

        public string FixShortages(int owner,Town town)
        {
            if(town==null||town.Owner!=owner||town.Siege>0)return "Relief needs a friendly settlement outside a siege.";
            var realm=Realms[owner];
            float startingGold=realm.Gold;
            var first=BuyRelief(town,8,8);
            var built=new List<string>();
            PlanCivilianWork();
            var balance=SupplyBalance(town,false);
            var priorities=balance.Water<balance.Food ?
                new[]{Structure.Well,Structure.Farm}:new[]{Structure.Farm,Structure.Well};
            foreach(var kind in priorities)
            {
                float net=kind==Structure.Well?balance.Water:balance.Food;
                if(net>=-.5f||!Commission(town,kind))continue;
                built.Add(kind==Structure.Well?"well":"farm");
                PlanCivilianWork();
                balance=SupplyBalance(town,false);
            }
            town.FoodNet=balance.Food;town.WaterNet=balance.Water;
            float foodTarget=Mathf.Clamp(town.Population*1.25f-Mathf.Min(0,balance.Food),20,110);
            float waterTarget=Mathf.Clamp(town.Population*1.15f-Mathf.Min(0,balance.Water),20,110);
            var last=BuyRelief(town,foodTarget,waterTarget);
            string work=built.Count==0?"":$" · built {string.Join(" and ",built)}";
            return startingGold==realm.Gold?"Supplies are stable, or relief needs more gold and dry building space.":
                $"{town.Name} received {first.Food+last.Food} food and {first.Water+last.Water} water{work}. Spent {startingGold-realm.Gold:0} gold.";
        }

        private (int Food,int Water) BuyRelief(Town town,float foodTarget,float waterTarget)
        {
            var realm=Realms[town.Owner];
            int food=0,water=0;
            while(realm.Gold>=2)
            {
                bool needsFood=town.Food+1<=foodTarget,needsWater=town.Water+1<=waterTarget;
                if(!needsFood&&!needsWater)break;
                if(needsWater&&(!needsFood||town.Water/waterTarget<=town.Food/foodTarget))
                {town.Water++;water++;}
                else {town.Food++;food++;}
                realm.Gold-=2;
            }
            return (food,water);
        }

        public void Step(float dt)
        {
            if(Winner>=0)return;
            DecisionTick=(DecisionTick+1)&int.MaxValue;
            pathBudget=6;
            StepDisasters(dt);
            StepFleet(dt);
            PlanCivilianWork();
            foreach(var list in troopCells.Values)list.Clear();
            foreach(var unit in Troops)
            {
                if(unit.Health<=0||unit.Voyage!=0)continue;
                var cell=TroopCell(unit.X,unit.Z);
                if(!troopCells.TryGetValue(cell,out var list))troopCells[cell]=list=new List<Soldier>();
                list.Add(unit);
            }
            int count=Troops.Count;
            for(int i=0;i<count;i++)
            {
                var unit=Troops[(DecisionTick%count+i)%count];
                if(unit.Health>0&&unit.Voyage==0)StepUnit(unit,dt);
            }
            Cleanup();
            MonthTime+=dt;
            if(MonthTime>=7){MonthTime-=7;AdvanceMonth();}
        }

        private void StepUnit(Soldier unit,float dt)
        {
            Vector2 p=new(unit.X,unit.Z);
            unit.PreviousPosition=p;unit.HasPreviousPosition=true;
            unit.AtWork=false;unit.Facing=Vector2.zero;
            int current=Cell(unit.X,unit.Z);
            float depth=Depth(current);
            if(!Walkable(current))
            {
                unit.Health-=dt*(Mathf.Max(0,depth-.49f)*15+Land[current].Fire*17);
                int safe=FindDry(current,24);
                if(safe>=0&&safe!=current)
                {
                    Vector2 escape=Vector2.MoveTowards(p,Point(safe),dt*3);
                    int nextCell=Cell(escape.x,escape.y);
                    if(!solid[nextCell]||solid[current])
                    {
                        unit.X=escape.x;unit.Z=escape.y;
                        if(Walkable(nextCell))
                        {
                            unit.NavRevision=-1;
                            if(unit.Civilian)workplaceMonth=-1;
                        }
                    }
                }
                return;
            }
            if(unit.Strike>0)unit.Strike-=dt;
            if(!unit.Civilian)
            {
                Town depot=null;
                float closest=700;
                foreach(var town in Towns)
                {
                    if(town.Owner!=unit.Owner||town.Siege>0||town.Food<=8||town.Water<=9||Depth(town.Cell)>=.3f)continue;
                    float distance=(p-Point(town.Cell)).sqrMagnitude;
                    if(distance>=closest||!ConnectedDry(current,FindDry(town.Cell,3)))continue;
                    depot=town;closest=distance;
                }
                if(depot!=null)
                {
                    float refill=Mathf.Min(100-unit.Supply,dt*9);
                    unit.Supply+=refill;
                    if(depot.Id!=unit.Home){depot.Food-=refill*.023f;depot.Water-=refill*.014f;}
                    if(unit.Recovering||TruceMonths>0)unit.Health=Mathf.Min(100,unit.Health+dt*2.8f);
                }
                else
                {
                    unit.Supply=Mathf.Max(0,unit.Supply-dt*1.8f);
                    if(unit.Supply<10)unit.Health-=dt*1.25f;
                    if(unit.Health<=0)return;
                }
            }
            Soldier foe=null;
            bool wasRecovering=unit.Recovering;
            if(!unit.Civilian)
                unit.Recovering=wasRecovering ? unit.Health<58||unit.Supply<62 : unit.Health<36||unit.Supply<22;
            float nearest=unit.Recovering?7:77,rank=float.PositiveInfinity;
            if(TruceMonths==0&&!unit.Civilian)
            {
                var cell=TroopCell(unit.X,unit.Z);
                for(int dz=-1;dz<=1;dz++)for(int dx=-1;dx<=1;dx++)
                {
                    if(!troopCells.TryGetValue(new Vector2Int(cell.x+dx,cell.y+dz),out var nearby))continue;
                    foreach(var enemy in nearby)
                    {
                        if(enemy.Owner==unit.Owner||enemy.Health<=0||enemy.Voyage!=0)continue;
                        Vector2 enemyPoint=new(enemy.X,enemy.Z);
                        float d=(p-enemyPoint).sqrMagnitude;
                        float priority=d+(enemy.Civilian?12:0);
                        if(d>=(unit.Recovering?7:77)||priority>=rank||!ConnectedDry(current,Cell(enemy.X,enemy.Z))||
                            d<7&&!ClearMeleeLane(p,enemyPoint))continue;
                        foe=enemy;nearest=d;rank=priority;
                    }
                }
            }
            if(foe!=null&&nearest<7)
            {
                unit.Facing=new Vector2(foe.X,foe.Z)-p;
                if(unit.Strike<=0)
                {
                    foe.Health-=(unit.Guard?18:13)*Mathf.Lerp(.27f,1,Mathf.Clamp01(unit.Supply/75));
                    unit.Strike=1;
                }
                return;
            }
            var home=Towns.FirstOrDefault(t=>t.Id==unit.Home&&t.Owner==unit.Owner)??Rehome(unit,current);
            if(home==null)return;
            if(!unit.Recovering)unit.RefugeMonth=-1;
            if(unit.Recovering&&(unit.RefugeRevision!=NavigationRevision||unit.RefugeMonth!=Month))
            {
                unit.RefugeCell=-1;
                unit.RefugeRevision=NavigationRevision;unit.RefugeMonth=Month;
                foreach(var town in Towns.Where(t=>t.Owner==unit.Owner&&t.Siege==0&&t.Food>8&&t.Water>9)
                    .OrderBy(t=>(p-Point(t.Cell)).sqrMagnitude))
                {
                    int refuge=ReachableEntrance(current,town.Cell,7*Span);
                    if(refuge<0)continue;
                    unit.RefugeCell=refuge;
                    break;
                }
            }
            int aim=unit.Recovering?(unit.RefugeCell>=0?unit.RefugeCell:current):
                foe!=null?FindDry(Cell(foe.X,foe.Z),2):Realms[unit.Owner].Rally;
            bool forming=!unit.Civilian&&!unit.Recovering&&foe==null;
            if(unit.Civilian)aim=CivilianGoal(unit,home,current,p,dt);
            if(aim<0)aim=forming?home.Cell:current;
            Vector2 destination=forming?FormationPoint(unit,aim,current):Point(aim);
            aim=Cell(destination.x,destination.y);
            if(!ConnectedDry(current,aim))return;
            if(unit.LastTarget!=aim||unit.NavRevision!=NavigationRevision)
            {
                if((destination-p).sqrMagnitude<18*18&&ClearWalkingLane(p,destination))
                {
                    unit.Route??=new List<int>();
                    unit.Route.Clear();
                }
                else
                {
                    if(pathBudget<=0)return;
                    pathBudget--;
                    unit.Route=Path(current,aim);
                }
                unit.RouteStep=0;unit.LastTarget=aim;unit.NavRevision=NavigationRevision;
            }
            if(unit.Route==null)return;
            // Cut across open stretches but keep corners that a body cannot safely cross.
            int last=Math.Min(unit.RouteStep+6,unit.Route.Count-1);
            for(int i=last;i>unit.RouteStep;i--)
                if(ClearWalkingLane(p,Point(unit.Route[i]))){unit.RouteStep=i;break;}
            float speed=(unit.Civilian?3.05f:unit.Guard?4.8f:5.6f)*(unit.Supply<16?.65f:1);
            Vector2 point=unit.RouteStep>=unit.Route.Count?destination:Point(unit.Route[unit.RouteStep]);
            bool settled=unit.RouteStep>=unit.Route.Count&&(point-p).sqrMagnitude<.12f;
            Vector2 desired=settled?Vector2.zero:Vector2.ClampMagnitude(point-p,dt*speed);
            Vector2 step=AvoidCrowd(unit,p,desired,dt,speed);
            Vector2 next=p+step;
            if(!ClearWalkingLane(p,next))next=p+desired;
            if(ClearWalkingLane(p,next)){unit.X=next.x;unit.Z=next.y;}
            else unit.NavRevision=-1;
            if((new Vector2(unit.X,unit.Z)-point).sqrMagnitude<.18f&&unit.RouteStep<unit.Route.Count)unit.RouteStep++;
        }

        private Vector2 AvoidCrowd(Soldier unit,Vector2 at,Vector2 desired,float dt,float speed)
        {
            var cell=TroopCell(at.x,at.y);
            Vector2 push=Vector2.zero,heading=desired.normalized;
            for(int z=-1;z<=1;z++)for(int x=-1;x<=1;x++)
            {
                if(!troopCells.TryGetValue(cell+new Vector2Int(x,z),out var nearby))continue;
                foreach(var other in nearby)
                {
                    if(other==unit||other.Health<=0||other.Voyage!=0)continue;
                    Vector2 away=at-new Vector2(other.X,other.Z);
                    float sq=away.sqrMagnitude;
                    if(sq>=1.45f*1.45f)continue;
                    float distance=Mathf.Sqrt(sq);
                    if(distance>.001f)away/=distance;
                    else
                    {
                        float angle=Math.Min(unit.Id,other.Id)*2.4f;
                        away=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*(unit.Id<other.Id?-1:1);
                    }
                    if(distance<.88f)push+=away*(.88f-distance)*4.5f;
                    if(Vector2.Dot(heading,away)<-.62f)
                        push+=new Vector2(heading.y,-heading.x)*(1.45f-distance)*1.4f;
                }
            }
            return Vector2.ClampMagnitude(desired+Vector2.ClampMagnitude(push,3)*dt,dt*speed);
        }

        private bool ClearWalkingLane(Vector2 from,Vector2 to)
        {
            int previous=Cell(from.x,from.y);
            int steps=Math.Max(1,Mathf.CeilToInt(Vector2.Distance(from,to)/(Span*.37f)));
            for(int i=1;i<=steps;i++)
            {
                Vector2 p=Vector2.Lerp(from,to,(float)i/steps);
                int cell=Cell(p.x,p.y);
                if(!Walkable(cell)||Mathf.Abs(Land[cell].Height-Land[previous].Height)>2.75f)return false;
                int across=cell%Grid-previous%Grid;
                if(across!=0&&cell/Grid!=previous/Grid&&(!Walkable(previous+across)||!Walkable(cell-across)))return false;
                previous=cell;
            }
            return true;
        }

        private bool ClearMeleeLane(Vector2 from,Vector2 to)
        {
            int previous=Cell(from.x,from.y);
            for(int i=1;i<=4;i++)
            {
                Vector2 p=Vector2.Lerp(from,to,i*.25f);
                int next=Cell(p.x,p.y);
                if(!Walkable(next)||Mathf.Abs(Land[next].Height-Land[previous].Height)>2.75f)return false;
                previous=next;
            }
            return true;
        }

        private Town Rehome(Soldier unit,int current)
        {
            Vector2 position=Point(current);
            var owned=Towns.Where(t=>t.Owner==unit.Owner).OrderBy(t=>(Point(t.Cell)-position).sqrMagnitude);
            var home=owned.FirstOrDefault(t=>ConnectedDry(current,FindDry(t.Cell,5)))??ClosestTown(current,unit.Owner);
            if(home!=null)unit.Home=home.Id;
            return home;
        }

        private bool Operational(Building building)=>building.Health>0&&Depth(building.Cell)<.3f&&Land[building.Cell].Fire<.25f;

        private int Count(Town town,Structure kind)=>Buildings.Count(b=>b.Town==town.Id&&b.Kind==kind&&Operational(b));

        private (float Food,float Water) SupplyBalance(Town town,bool blockaded)
        {
            int farms=0,wells=0;
            float harvest=0;
            foreach(var building in Buildings)
            {
                if(building.Town!=town.Id||!Operational(building))continue;
                var plot=Land[building.Cell];
                if(building.Kind==Structure.Farm)
                {
                    farms++;
                    harvest+=plot.Fertility*(10+plot.Moisture*10)*(plot.Soil is Biome.Ash or Biome.Snow?.22f:1);
                }
                else if(building.Kind==Structure.Well)wells++;
            }
            var workers=CountWorkforce(town);
            float labor=Mathf.Clamp(town.Population/11f,.24f,1.15f);
            float farmCoverage=Mathf.Clamp01(workers.Farmers/(float)Math.Max(1,farms));
            float wellCoverage=Mathf.Clamp01(workers.Waterkeepers/(float)Math.Max(1,wells));
            float charter=Realms[town.Owner].Charter==Charter.Agrarian?1.24f:1;
            int army=AssignedArmy(town);
            float blockade=blockaded?.48f:1;
            return (blockade*(4+harvest*labor*Mathf.Lerp(.82f,1,farmCoverage)*charter)-town.Population*.63f-army*.50f,
                blockade*(4+wells*(13+Land[town.Cell].Moisture*6)*Mathf.Lerp(.90f,1,wellCoverage))-town.Population*.58f-army*.49f);
        }

        private int AssignedArmy(Town town)=>Troops.Count(u=>u.Home==town.Id&&u.Owner==town.Owner&&!u.Civilian&&u.Health>0);

        public void AdvanceMonth()
        {
            Month++;
            PlanCivilianWork();
            if(TruceMonths>0)TruceMonths--;
            foreach(var realm in Realms){realm.GoldNet=0;realm.Essence=Mathf.Min(120,realm.Essence+5);}
            foreach(var town in Towns)
            {
                var realm=Realms[town.Owner];
                var bld=Buildings.Where(b=>b.Town==town.Id&&Operational(b)).ToList();
                float labor=Mathf.Clamp(town.Population/11f,.24f,1.15f);
                int army=AssignedArmy(town);
                float attack=0,garrison=0;
                int attackers=0,gate=FindDry(town.Cell,5);
                foreach(var unit in Troops)
                {
                    float strength=FightingStrength(unit);
                    if(strength<=0||(Point(town.Cell)-new Vector2(unit.X,unit.Z)).sqrMagnitude>=330||
                        !ConnectedDry(Cell(unit.X,unit.Z),gate))continue;
                    if(unit.Owner==town.Owner){garrison+=strength;continue;}
                    if(unit.Supply<28)continue;
                    attack+=strength;attackers++;
                }
                bool pressure=TruceMonths==0&&attackers>=3;
                var tower=pressure&&attack>garrison+.75f?bld.FirstOrDefault(b=>b.Kind==Structure.Tower):null;
                if(tower!=null)
                {
                    tower.Health-=Mathf.Min(32,(attack-garrison)*5);
                    if(tower.Health<=0)Record($"The attacking army breached a watchtower at {town.Name}.");
                }
                bool siege=pressure&&attack>=garrison+TowerStrength(town)+.50f;
                town.Siege=siege?town.Siege+1:Mathf.Max(0,town.Siege-1);
                if(town.Siege>=3)
                {
                    town.Owner=1-town.Owner;
                    foreach(var resident in Troops.Where(u=>u.Home==town.Id))
                    {
                        if(resident.Civilian)resident.Owner=town.Owner;
                        else if(resident.Owner!=town.Owner)Rehome(resident,Cell(resident.X,resident.Z));
                    }
                    town.Siege=0;town.Morale=Mathf.Max(25,town.Morale-24);
                    Record($"{Realms[town.Owner].Name} captured {town.Name}.");
                    StructureRevision++;workplaceMonth=-1;continue;
                }
                float blockade=siege?.48f:1;
                (town.FoodNet,town.WaterNet)=SupplyBalance(town,siege);
                town.Food=Mathf.Clamp(town.Food+town.FoodNet,0,180);
                town.Water=Mathf.Clamp(town.Water+town.WaterNet,0,180);
                town.Wood=Mathf.Min(100,town.Wood+(Land[town.Cell].Moisture>.35f?5:3)+(realm.Charter==Charter.Industrial?3:0));
                realm.GoldNet+=blockade*(town.Population*.45f+bld.Count(b=>b.Kind==Structure.Market)*
                    (realm.Charter==Charter.Mercantile?15:11))-army*.9f-bld.Count(b=>b.Kind==Structure.Tower)*1.6f;
                if(town.Food<8||town.Water<8){town.Morale-=5;if(Month%3==0)town.Population=Mathf.Max(2,town.Population-1);}
                else
                {
                    town.Morale+=siege?-5:1.8f;
                    if(Month%3==0&&town.Food>35&&town.Water>30&&town.Population<16+Count(town,Structure.House)*8)town.Population++;
                }
                town.Morale=Mathf.Clamp(town.Morale,0,100);
                realm.Research+=bld.Count(b=>b.Kind==Structure.Academy)*(realm.Charter==Charter.Industrial?8:6)*labor;
            }
            foreach(var realm in Realms)
            {
                realm.Gold=Mathf.Max(0,realm.Gold+realm.GoldNet);
                if(realm.Research>=25+realm.Technology*8)
                {
                    realm.Research-=25+realm.Technology*8;realm.Technology++;
                    Record($"{realm.Name} completed research level {realm.Technology}.");
                }
            }
            DeliverRelief();
            Think(1);
            if(Setup.Sandbox)Think(0);
            if(!Setup.Sandbox)CheckWinner();
        }

        private void DeliverRelief()
        {
            foreach(var receiver in Towns.Where(t=>t.Siege==0&&Mathf.Min(t.Food,t.Water)<20)
                .OrderBy(t=>Mathf.Min(t.Food,t.Water)).ThenBy(t=>t.Id))
            {
                int gate=FindDry(receiver.Cell,6);
                float foodNeeded=Mathf.Clamp(20-receiver.Food,0,18),waterNeeded=Mathf.Clamp(20-receiver.Water,0,18);
                foreach(var donor in Towns.Where(t=>t.Id!=receiver.Id&&t.Owner==receiver.Owner&&t.Siege==0)
                    .OrderBy(t=>(Point(t.Cell)-Point(receiver.Cell)).sqrMagnitude).ThenBy(t=>t.Id))
                {
                    float food=Mathf.Min(foodNeeded,Mathf.Max(0,donor.Food-Mathf.Max(42,12-donor.FoodNet*4)));
                    float water=Mathf.Min(waterNeeded,Mathf.Max(0,donor.Water-Mathf.Max(42,12-donor.WaterNet*4)));
                    if(food+water<=0||!ConnectedDry(FindDry(donor.Cell,6),gate))continue;
                    donor.Food-=food;receiver.Food+=food;foodNeeded-=food;
                    donor.Water-=water;receiver.Water+=water;waterNeeded-=water;
                    receiver.Relief=Month;
                    if(foodNeeded<=0&&waterNeeded<=0)break;
                }
            }
        }

        static float ReserveMonths(float amount,float income) => income<0?amount/-income:float.PositiveInfinity;

        float IncomingThreat(Town town, Soldier[] invaders, float radius)
        {
            int gate=FindDry(town.Cell,7);
            var point=Point(town.Cell);
            return invaders.Where(u=>(new Vector2(u.X,u.Z)-point).sqrMagnitude<radius*radius&&
                ConnectedDry(Cell(u.X,u.Z),gate)).Sum(FightingStrength);
        }

        bool InterceptWithFire(Realm realm,Town town,Soldier[] invaders)
        {
            const float radius=10;
            if(realm.Difficulty<2||realm.NextDefenseCastMonth>Month||realm.Essence<PowerCost(Order.Fire)+10||invaders.Length<4)return false;
            var friendly=Troops.Where(u=>u.Owner==realm.Id&&u.Health>0&&u.Voyage==0).ToArray();
            var points=invaders.Select(u=>Cell(u.X,u.Z)).Distinct();
            int target=-1;float strongest=0;
            foreach(int cell in points)
            {
                var point=Point(cell);
                float distance=(point-Point(town.Cell)).sqrMagnitude;
                if(distance<20*20||distance>63*63||!Walkable(cell)||Land[cell].Moisture>.78f||
                    !ConnectedDry(FindDry(town.Cell,7),cell)||
                    Towns.Any(t=>t.Owner==realm.Id&&(Point(t.Cell)-point).sqrMagnitude<22*22)||
                    Buildings.Any(b=>b.Health>0&&(Point(b.Cell)-point).sqrMagnitude<16*16&&
                        Towns.Any(t=>t.Id==b.Town&&t.Owner==realm.Id))||
                    friendly.Any(u=>(new Vector2(u.X,u.Z)-point).sqrMagnitude<16*16))continue;
                float strength=invaders.Where(u=>(new Vector2(u.X,u.Z)-point).sqrMagnitude<=radius*radius*.49f).Sum(FightingStrength);
                if(strength>=3.3f&&strength>strongest){target=cell;strongest=strength;}
            }
            if(target<0)return false;
            Command(Order.Fire,realm.Id,target,radius);
            realm.NextDefenseCastMonth=Month+3;
            Record($"{realm.Name} set fire to a clustered army approaching {town.Name}.");
            return true;
        }

        private float TowerStrength(Town town)=>Buildings.Where(b=>b.Town==town.Id&&b.Kind==Structure.Tower&&
            Operational(b)).Sum(b=>Mathf.Clamp01(b.Health/100f)*1.8f);

        private void Think(int owner)
        {
            var realm=Realms[owner];var towns=Towns.Where(t=>t.Owner==owner).ToList();
            if(towns.Count==0)return;
            bool relentless=realm.Difficulty>=2;
            int reserveTarget=relentless?12:6+realm.Difficulty;
            int fieldLimit=relentless?27:16+realm.Difficulty*2;
            var wet=towns.FirstOrDefault(t=>Depth(t.Cell)>Wade||Buildings.Any(b=>b.Town==t.Id&&b.Health>0&&Depth(b.Cell)>Wade));
            if(wet!=null)
            {
                realm.Rally=FindDry(wet.Cell,18);realm.Plan=$"Evacuating low ground near {wet.Name}";
                if(Count(wet,Structure.Shelter)==0)Commission(wet,Structure.Shelter);
                return;
            }
            var burn=Buildings.FirstOrDefault(b=>b.Health>0&&Land[b.Cell].Fire>.55f&&towns.Any(t=>t.Id==b.Town));
            if(burn!=null&&realm.Essence>=6)
            { realm.Plan="Dousing fires around the settlement";Command(Order.Rain,owner,burn.Cell,15);return; }

            Town defended=null;
            float incomingStrength=0;
            bool countered=false;
            if(TruceMonths==0)
            {
                var invaders=Troops.Where(u=>u.Owner!=owner&&!u.Civilian&&u.Voyage==0&&u.Health>18&&u.Supply>14).ToArray();
                var threat=towns.Select(t=>(Town:t,Force:IncomingThreat(t,invaders,relentless?63:42)))
                    .Where(t=>t.Town.Siege>0||t.Force>=2.8f).OrderByDescending(t=>t.Town.Siege*10+t.Force).FirstOrDefault();
                if(threat.Town!=null)
                {
                    defended=threat.Town;
                    incomingStrength=threat.Force;
                    realm.Rally=FindDry(defended.Cell,7);
                    if(!Setup.Sandbox)countered=InterceptWithFire(realm,defended,invaders);
                }
            }

            var local=towns.OrderByDescending(t=>Mathf.Min(t.Food,t.Water)).First();
            var needs=towns.Select(t=>(
                Town:t,
                Food:Mathf.Max((25-t.Food)/8,4-ReserveMonths(t.Food,t.FoodNet)),
                Water:Mathf.Max((22-t.Water)/7,4-ReserveMonths(t.Water,t.WaterNet))))
                .OrderByDescending(t=>Mathf.Max(t.Food,t.Water)).First();
            if(needs.Food>0||needs.Water>0)
            {
                bool water=needs.Water>needs.Food;
                var target=needs.Town;
                realm.Plan=$"Restoring {(water?"water":"food")} at {target.Name}";
                if(!Commission(target,water?Structure.Well:Structure.Farm))
                {
                    var point=Point(target.Cell);
                    if(water&&target.Water<16&&realm.Essence>=6&&
                        !Storms.Any(storm=>storm.Kind==Order.Rain&&(new Vector2(storm.X,storm.Z)-point).sqrMagnitude<storm.Radius*storm.Radius))
                        Command(Order.Rain,owner,target.Cell,10);
                    else if(target.Siege==0&&(target.Food<8||target.Water<8))
                        BuyRelief(target,8,8);
                }
                if(defended==null)realm.Rally=FindDry(local.Cell,7);
                else realm.Plan+=$" while defending {defended.Name}";
                return;
            }
            if(defended!=null)
            {
                realm.Plan=defended.Siege>0?$"Relieving the siege at {defended.Name}":$"Intercepting an army near {defended.Name}";
                if(countered)realm.Plan+=" with fire";
                float defense=TowerStrength(defended)+Troops.Where(u=>u.Owner==owner&&FightingStrength(u)>0&&
                    (new Vector2(u.X,u.Z)-Point(defended.Cell)).sqrMagnitude<1764&&
                    ConnectedDry(Cell(u.X,u.Z),realm.Rally)).Sum(FightingStrength);
                if(defense<incomingStrength*(relentless?1.35f:1.15f))
                {
                    bool fortifying=defended.Siege==0&&defended.Food>=22&&defended.Water>=20&&
                        Count(defended,Structure.Tower)<2&&realm.Gold>=60&&Commission(defended,Structure.Tower);
                    if((relentless||!fortifying)&&Troops.Count(u=>u.Owner==owner&&!u.Civilian)<fieldLimit)
                    {
                        var depots=towns.Where(t=>ConnectedDry(FindDry(t.Cell,7),realm.Rally)).ToList();
                        if(MusterSuppliedArmy(owner,depots))realm.Plan+=$" with reinforcements";
                    }
                }
                return;
            }
            if(Setup.Goal==Goal.Treasury)
            {
                realm.Plan="Collecting tax and investing in trade";
                var market=towns.FirstOrDefault(t=>Count(t,Structure.Market)==0);
                if(market!=null&&realm.Gold<650)Commission(market,Structure.Market);
                return;
            }
            if(Setup.Goal==Goal.Research)
            {
                realm.Plan="Staffing academies and funding research";
                if(Count(local,Structure.Academy)<(relentless?3:2))Commission(local,Structure.Academy);
                return;
            }
            bool expand=Setup.Goal==Goal.Territory||(owner==1&&Month%4==0);
            if(expand&&towns.Count<5&&realm.Gold>147&&Month%3==0)
            {
                var site=Around(local.Cell,78).Where(c=>ValidBuild(c,Structure.Hearth)&&Land[c].Fertility>.62f&&
                    Towns.All(t=>Vector2.Distance(Point(t.Cell),Point(c))>39)).OrderByDescending(c=>Land[c].Fertility).DefaultIfEmpty(-1).First();
                if(site>=0&&Path(FindDry(local.Cell,6),site)!=null)
                {realm.Plan="Founding a fertile frontier colony";Command(Order.Found,owner,site,12);return;}
            }
            if(TruceMonths>0){realm.Plan="Rebuilding reserves during the truce";return;}
            if(Fleet.Any(v=>v.Side==owner)){realm.Plan="An expedition is crossing to the enemy coast";return;}
            var forces=Troops.Where(u=>u.Owner==owner&&FightingStrength(u)>0).ToArray();
            int ready=forces.Count(u=>u.Supply>45&&u.Health>60);
            if(relentless&&realm.Gold>=75&&realm.GoldNet<9&&Count(local,Structure.Market)==0&&Commission(local,Structure.Market))
            {realm.Plan="Financing the next campaign through trade";return;}
            bool trainingReserve=relentless&&forces.Length<reserveTarget&&MusterSuppliedArmy(owner,towns);
            if(ready<(relentless?8:reserveTarget))
            {
                bool trained=!relentless&&MusterSuppliedArmy(owner,towns);
                realm.Plan=trained||trainingReserve?"Mustering a supplied field army":"Saving reserves before recruitment";
                return;
            }
            Town fortified=null;
            int shore=-1;
            foreach(var enemy in Towns.Where(t=>t.Owner!=owner).OrderBy(t=>
                Vector2.Distance(Point(t.Cell),Point(local.Cell))+t.Population*.8f+Count(t,Structure.Tower)*22-t.Siege*11))
            {
                int assault=FindDry(enemy.Cell,6);
                if(assault<0)continue;
                var candidates=forces.Where(u=>u.Supply>=32&&ConnectedDry(Cell(u.X,u.Z),assault)).ToArray();
                if(candidates.Length==0)
                {
                    if(shore<0)shore=assault;
                    continue;
                }
                float defense=TowerStrength(enemy)+Troops.Where(u=>u.Owner==enemy.Owner&&FightingStrength(u)>0&&
                    (new Vector2(u.X,u.Z)-Point(enemy.Cell)).sqrMagnitude<1100&&
                    ConnectedDry(Cell(u.X,u.Z),assault)).Sum(FightingStrength);
                if(candidates.Length<3||candidates.Sum(FightingStrength)<defense*1.10f+.8f)
                {
                    fortified??=enemy;
                    continue;
                }
                realm.Plan=$"Marching on {enemy.Name}";realm.Rally=assault;return;
            }
            if(fortified!=null)
            {
                realm.Rally=FindDry(local.Cell,8);
                bool training=trainingReserve||forces.Length<(relentless?fieldLimit:12+realm.Difficulty*2)&&
                    (!relentless||forces.Length>=reserveTarget)&&MusterSuppliedArmy(owner,towns);
                realm.Plan=training?$"Reinforcing before attacking {fortified.Name}":$"Holding for an opening at {fortified.Name}";
                return;
            }
            if(shore>=0&&Month%3==0&&Embark(owner,shore).StartsWith("Expedition launched"))
            {realm.Plan="Sailing toward the enemy coast";return;}
            realm.Rally=FindDry(local.Cell,8);
            realm.Plan="Holding the frontier while crossings are closed";
        }

        private bool MusterSuppliedArmy(int owner,List<Town> towns)
        {
            if(Realms[owner].Gold<48)return false;
            var muster=towns.Where(t=>CanRecruit(t)&&t.Food>=29&&t.Water>=24&&
                ReserveMonths(t.Food-8,t.FoodNet-.5f)>=4&&ReserveMonths(t.Water-5,t.WaterNet-.49f)>=4)
                .OrderByDescending(t=>Count(t,Structure.Barracks)>0).ThenByDescending(t=>Mathf.Min(t.Food,t.Water)).FirstOrDefault();
            if(muster==null)return false;
            return Count(muster,Structure.Barracks)==0?Commission(muster,Structure.Barracks):
                RecruitAt(owner,muster)=="Reinforcements mustered.";
        }

        private void CheckWinner()
        {
            int result=-1;
            for(int side=0;side<2;side++)
            {
                int cities=Towns.Count(t=>t.Owner==side);
                bool won=Setup.Goal switch {
                    Goal.Treasury=>Realms[side].Gold>=800,
                    Goal.Research=>Realms[side].Technology>=4,
                    Goal.Territory=>cities>=5,
                    _=>cities>0&&Towns.All(t=>t.Owner==side)
                };
                if(won||(cities>0&&Towns.All(t=>t.Owner==side)))result=result<0?side:2;
            }
            if(result>=0){Winner=result;Record(result==2?"The campaign ended in a draw.":$"{Realms[result].Name} won the campaign.");}
        }

        public void OfferTruce()
        {
            if(TruceMonths>0){TruceMonths=0;Record("The truce ended.");return;}
            TruceMonths=4;
            foreach(var realm in Realms)realm.Rally=-1;
            foreach(var town in Towns)town.Siege=0;
            Record("Both realms agreed to a four-month truce.");
        }

        private void Cleanup()
        {
            foreach(var casualty in Troops.Where(u=>u.Health<=0&&u.Civilian))
            {
                var town=Towns.FirstOrDefault(t=>t.Id==casualty.Home&&t.Owner==casualty.Owner);
                if(town!=null)town.Population=Mathf.Max(2,town.Population-2);
            }
            Troops.RemoveAll(u=>u.Health<=0);
            bool removed=false;
            for(int i=Buildings.Count-1;i>=0;i--)
            {
                if(Buildings[i].Health>0)continue;
                Buildings.RemoveAt(i);removed=true;
            }
            if(removed){RefreshFootprints();StructureRevision++;NavigationRevision++;}
        }
    }
}
