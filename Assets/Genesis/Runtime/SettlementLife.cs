using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Genesis
{
    public sealed partial class Campaign
    {
        [NonSerialized] int[] landRegions, regionQueue;
        [NonSerialized] int regionsRevision=-1, workplaceRevision=-1, workplaceMonth=-1, workplacePopulation=-1;
        readonly Dictionary<int,int> workCells=new();

        private void IndexLandConnections()
        {
            if(regionsRevision==NavigationRevision&&landRegions!=null)return;
            landRegions??=new int[Land.Length];
            regionQueue??=new int[Land.Length];
            Array.Clear(landRegions,0,landRegions.Length);
            int region=0;
            for(int cell=0;cell<Land.Length;cell++)
            {
                if(landRegions[cell]!=0||!Walkable(cell))continue;
                landRegions[cell]=++region;
                int read=0,write=1;
                regionQueue[0]=cell;
                while(read<write)
                {
                    int current=regionQueue[read++];
                    int x=current%Grid,z=current/Grid;
                    void Visit(int next)
                    {
                        if(landRegions[next]!=0||!Walkable(next)||Mathf.Abs(Land[next].Height-Land[current].Height)>2.75f)return;
                        landRegions[next]=region;
                        regionQueue[write++]=next;
                    }
                    if(x>0)Visit(current-1);
                    if(x<Grid-1)Visit(current+1);
                    if(z>0)Visit(current-Grid);
                    if(z<Grid-1)Visit(current+Grid);
                }
            }
            regionsRevision=NavigationRevision;
        }

        private bool ConnectedDry(int start,int end)
        {
            if(start<0||end<0||start>=Land.Length||end>=Land.Length)return false;
            IndexLandConnections();
            return landRegions[start]!=0&&landRegions[start]==landRegions[end];
        }

        private int ReachableEntrance(int start,int center,float radius,HashSet<int> occupied=null,bool outside=false)
        {
            IndexLandConnections();
            if(start<0||start>=Land.Length||landRegions[start]==0)return -1;
            int region=landRegions[start],nearest=-1;
            Vector2 point=Point(center),origin=Point(start);
            float best=float.PositiveInfinity;
            foreach(int cell in Around(center,radius))
            {
                if(landRegions[cell]!=region||Land[cell].Fire>.25f||Depth(cell)>.26f||
                    occupied?.Contains(cell)==true||outside&&cell==center)continue;
                Vector2 spot=Point(cell);
                float score=(spot-point).sqrMagnitude+(spot-origin).sqrMagnitude*.035f;
                if(score<best){nearest=cell;best=score;}
            }
            return nearest;
        }

        private void PlanCivilianWork()
        {
            if(workplaceRevision==NavigationRevision&&workplaceMonth==Month&&workplacePopulation==Troops.Count)return;
            workCells.Clear();
            workplaceRevision=NavigationRevision;workplaceMonth=Month;workplacePopulation=Troops.Count;
            foreach(var town in Towns)
            {
                var staff=new Dictionary<int,int>();
                var occupied=new HashSet<int>();
                var repairs=town.Wood>=1&&town.Siege==0?
                    Buildings.Where(b=>b.Town==town.Id&&b.Health<100&&Operational(b))
                    .OrderBy(b=>b.Health-(b.Kind is Structure.Farm or Structure.Well?20:0)).ThenBy(b=>b.Id).ToArray():
                    Array.Empty<Building>();
                var repairCrew=new HashSet<int>();
                var jobs=Buildings.Where(b=>b.Town==town.Id&&b.Health>0&&Depth(b.Cell)<.29f&&Land[b.Cell].Fire<.25f&&
                    b.Kind is (Structure.Farm or Structure.Well or Structure.Market or Structure.Academy)).ToArray();
                var residents=Troops.Where(u=>u.Civilian&&u.Home==town.Id&&u.Owner==town.Owner&&u.Health>0)
                    .OrderByDescending(u=>u.Workplace>0).ThenBy(u=>u.Id);
                foreach(var worker in residents)
                {
                    worker.Repairing=false;
                    int start=Cell(worker.X,worker.Z),position=-1,job=0;
                    float best=-float.MaxValue;
                    foreach(var building in jobs)
                    {
                        int assigned=staff.TryGetValue(building.Id,out int existing)?existing:0;
                        if(assigned>=(building.Kind==Structure.Farm?2:1))continue;
                        float need=building.Kind switch {
                            Structure.Farm=>3+Mathf.Clamp((town.Population-town.Food)/6,-1,4)+Land[building.Cell].Fertility,
                            Structure.Well=>2.8f+Mathf.Clamp((town.Population-town.Water)/6,-1,5),
                            Structure.Academy=>Setup.Goal==Goal.Research?2.9f:1.65f,
                            _=>Realms[town.Owner].Gold<42?3.2f:1.85f
                        };
                        float rating=need+(building.Id==worker.Workplace?1.15f:0)-assigned*1.15f-
                            Vector2.Distance(Point(start),Point(building.Cell))*.035f;
                        if(rating<=best)continue;
                        int gate=ReachableEntrance(start,building.Cell,PlotRadius(building.Kind)+Span*1.55f,occupied,true);
                        if(gate<0)continue;
                        position=gate;job=building.Id;best=rating;
                    }
                    if(job==0)
                        foreach(var building in repairs)
                        {
                            if(repairCrew.Contains(building.Id))continue;
                            position=ReachableEntrance(start,building.Cell,PlotRadius(building.Kind)+Span*1.55f,occupied,true);
                            if(position<0)continue;
                            job=building.Id;worker.Repairing=true;repairCrew.Add(job);
                            break;
                        }
                    worker.Workplace=job;
                    if(job==0)continue;
                    if(!worker.Repairing)staff[job]=staff.TryGetValue(job,out int count)?count+1:1;
                    occupied.Add(position);
                    workCells[worker.Id]=position;
                }
            }
        }

        public (int Farmers,int Waterkeepers,int Other) Workforce(Town town)
        {
            PlanCivilianWork();
            return CountWorkforce(town);
        }

        private (int Farmers,int Waterkeepers,int Other) CountWorkforce(Town town)
        {
            int farmers=0,water=0,other=0;
            foreach(var unit in Troops)
            {
                if(!unit.Civilian||unit.Health<=0||unit.Home!=town.Id||unit.Owner!=town.Owner||unit.EvadeTime>0||unit.Repairing)continue;
                var building=unit.Workplace==0?null:Buildings.Find(b=>b.Id==unit.Workplace&&b.Health>0);
                if(building==null)continue;
                if(building.Kind==Structure.Farm)farmers++;
                else if(building.Kind==Structure.Well)water++;
                else other++;
            }
            return (farmers,water,other);
        }

        private int CivilianGoal(Soldier unit,Town town,int current,Vector2 at,float dt)
        {
            unit.EvadeTime=Mathf.Max(0,unit.EvadeTime-dt);
            // Stagger danger checks so villagers do not all scan on the same step.
            if((DecisionTick+unit.Id)%7==0&&TruceMonths==0)
            {
                var centre=TroopCell(unit.X,unit.Z);
                Soldier threat=null;
                float nearest=144;
                for(int dz=-1;dz<=1;dz++)for(int dx=-1;dx<=1;dx++)
                {
                    if(!troopCells.TryGetValue(centre+new Vector2Int(dx,dz),out var units))continue;
                    foreach(var foe in units)
                    {
                        if(foe.Owner==unit.Owner||foe.Civilian||foe.Health<=15||foe.Recovering||foe.Voyage!=0)continue;
                        float distance=(new Vector2(foe.X,foe.Z)-at).sqrMagnitude;
                        if(distance<nearest&&ConnectedDry(current,Cell(foe.X,foe.Z))){threat=foe;nearest=distance;}
                    }
                }
                if(threat!=null)
                {
                    Vector2 danger=new(threat.X,threat.Z);
                    unit.EvadeTime=2.4f;
                    if(unit.EvadeCell<0||(Point(unit.EvadeCell)-danger).sqrMagnitude<144||!ConnectedDry(current,unit.EvadeCell))
                    {
                        unit.EvadeCell=-1;
                        float best=nearest;
                        foreach(int cell in Around(current,18))
                        {
                            if(!ConnectedDry(current,cell)||Land[cell].Fire>.25f||Depth(cell)>.28f)continue;
                            Vector2 site=Point(cell);
                            float score=(site-danger).sqrMagnitude-(site-Point(town.Cell)).sqrMagnitude*.19f;
                            if(score>best){best=score;unit.EvadeCell=cell;}
                        }
                    }
                }
            }
            if(unit.EvadeTime>0)return unit.EvadeCell>=0&&ConnectedDry(current,unit.EvadeCell)?unit.EvadeCell:current;
            if(workCells.TryGetValue(unit.Id,out int workplace)&&ConnectedDry(current,workplace))
            {
                if((at-Point(workplace)).sqrMagnitude<.22f)
                {
                    var job=Buildings.Find(b=>b.Id==unit.Workplace);
                    if(job!=null&&Operational(job))
                    {
                        unit.AtWork=!unit.Repairing||job.Health<100&&town.Wood>=1&&town.Siege==0;
                        unit.Facing=Point(job.Cell)-at;
                        if(unit.AtWork&&unit.Repairing)
                        {
                            float repair=Mathf.Min(dt*2,100-job.Health,town.Wood*6);
                            job.Health+=repair;town.Wood-=repair/6;
                            if(job.Health>=100)workplaceMonth=-1;
                        }
                    }
                }
                return workplace;
            }
            if(unit.VisitCell>=0&&ConnectedDry(current,unit.VisitCell)&&Land[unit.VisitCell].Fire<.15f&&Depth(unit.VisitCell)<.26f)
            {
                if((at-Point(unit.VisitCell)).sqrMagnitude>.22f)return unit.VisitCell;
                unit.VisitPause-=dt;
                if(unit.VisitPause>0)return unit.VisitCell;
            }
            unit.VisitCell=current;
            unit.VisitPause=1.9f+unit.Id%4*.6f;
            int first=(unit.Id+unit.VisitNumber++)%Math.Max(1,Buildings.Count);
            for(int i=0;i<Buildings.Count;i++)
            {
                var place=Buildings[(i+first)%Buildings.Count];
                if(place.Town!=town.Id||!Operational(place)||
                    place.Kind is not (Structure.Hearth or Structure.House or Structure.Market or Structure.Well))continue;
                int entrance=ReachableEntrance(current,place.Cell,PlotRadius(place.Kind)+Span*1.5f);
                if(entrance<0||entrance==current)continue;
                unit.VisitCell=entrance;
                break;
            }
            return unit.VisitCell;
        }

        private static float FightingStrength(Soldier u) =>
            u.Civilian||u.Health<=0||u.Recovering||u.Voyage!=0 ? 0 :
                (u.Guard?1.35f:1)*Mathf.Clamp01(u.Health/100f)*Mathf.Lerp(.20f,1,Mathf.Clamp01(u.Supply/82f));

        private Vector2 FormationPoint(Soldier unit,int goal,int here)
        {
            if(unit.PostAnchor==goal&&unit.PostRevision==NavigationRevision&&ConnectedDry(here,Cell(unit.Post.x,unit.Post.y)))return unit.Post;
            Vector2 center=Point(goal);
            bool inTown=Towns.Any(t=>t.Cell==goal);
            float angle=unit.Id*2.39996f,spread=(inTown?6.4f:1.5f)+unit.Id%7*.65f;
            Vector2 radial=new(Mathf.Cos(angle),Mathf.Sin(angle));
            Vector2 point=center+radial*spread;
            int slot=Cell(point.x,point.y);
            if(!ConnectedDry(here,slot))
            {
                slot=ReachableEntrance(here,slot,Span*3.5f);
                point=slot>=0?Point(slot)+radial*.55f:new Vector2(unit.X,unit.Z);
            }
            unit.PostAnchor=goal;unit.PostRevision=NavigationRevision;unit.Post=point;
            return point;
        }
    }
}

