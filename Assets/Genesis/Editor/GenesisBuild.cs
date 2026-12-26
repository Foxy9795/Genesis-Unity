using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Genesis;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public sealed class GenesisTextureImport : AssetPostprocessor
{
    void OnPreprocessModel()
    {
        if(!assetPath.StartsWith("Assets/Resources/Genesis/",StringComparison.Ordinal))return;
        var model=(ModelImporter)assetImporter;
        model.bakeAxisConversion=true;
        model.isReadable=true;
        model.importCameras=false;
        model.importLights=false;
        model.importAnimation=false;
    }

    void OnPreprocessTexture()
    {
        if(!assetPath.StartsWith("Assets/Resources/Genesis/",StringComparison.Ordinal) ||
            !(assetPath.EndsWith(".png",StringComparison.OrdinalIgnoreCase) ||
              assetPath.EndsWith(".hdr",StringComparison.OrdinalIgnoreCase)))return;
        var texture=(TextureImporter)assetImporter;
        texture.mipmapEnabled=true;
        texture.wrapMode=TextureWrapMode.Repeat;
        texture.anisoLevel=8;
        texture.maxTextureSize=2048;
        if(assetPath.EndsWith(".hdr",StringComparison.OrdinalIgnoreCase))
        {
            texture.sRGBTexture=false;
            texture.textureShape=TextureImporterShape.Texture2D;
            texture.wrapModeV=TextureWrapMode.Clamp;
        }
        string name=Path.GetFileNameWithoutExtension(assetPath);
        if(name is "BroadleafPhoto" or "FirNeedlePhoto")texture.alphaTestReferenceValue=.37f;
        if(name.EndsWith("Atlas",StringComparison.Ordinal)||name is "BroadleafPhoto" or "FirNeedlePhoto")
        {
            texture.alphaIsTransparency=true;
            texture.mipMapsPreserveCoverage=true;
        }
        if(Path.GetFileNameWithoutExtension(assetPath).EndsWith("Normal",StringComparison.Ordinal))
            texture.textureType=TextureImporterType.NormalMap;
    }
}

public static class GenesisBuild
{
    const string ScenePath="Assets/Genesis/Genesis.unity";

    [MenuItem("Genesis/Create or Open Campaign Scene")]
    public static void OpenScene()
    {
        if(File.Exists(ScenePath)){EditorSceneManager.OpenScene(ScenePath);return;}
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        new GameObject("Genesis Campaign",typeof(GenesisGame));
        if(!EditorSceneManager.SaveScene(scene,ScenePath))throw new Exception("Could not save the campaign scene.");
        EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(ScenePath,true)};
    }

    [MenuItem("Genesis/Build Windows Player")]
    public static void BuildWindows()
    {
        OpenScene();
        if(!File.Exists("Assets/Resources/Genesis/Standard Template.mat"))
            AssetDatabase.CreateAsset(new Material(Shader.Find("Standard")),"Assets/Resources/Genesis/Standard Template.mat");
        PlayerSettings.companyName="Genesis";
        PlayerSettings.productName="Genesis Unity";
        PlayerSettings.bundleVersion="2.0.6";
        PlayerSettings.colorSpace=ColorSpace.Linear;
        PlayerSettings.defaultScreenWidth=1280;
        PlayerSettings.defaultScreenHeight=800;
        PlayerSettings.fullScreenMode=FullScreenMode.Windowed;
        PlayerSettings.allowFullscreenSwitch=false;
        PlayerSettings.resizableWindow=true;
        PlayerSettings.runInBackground=true;
        AssetDatabase.SaveAssets();
        RunChecks();
        string output=Environment.GetEnvironmentVariable("GENESIS_WINDOWS_BUILD")??"Builds/Windows";
        Directory.CreateDirectory(output);
        var build=BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes=new[]{ScenePath},locationPathName=Path.Combine(output,"Genesis.exe"),target=BuildTarget.StandaloneWindows64,
            options=BuildOptions.None
        });
        if(build.summary.result!=BuildResult.Succeeded)
            throw new Exception($"Windows build {build.summary.result} with {build.summary.totalErrors} errors.");
        foreach(string path in AssetDatabase.FindAssets("t:Shader",new[]{"Assets/Resources/Genesis"}).Select(AssetDatabase.GUIDToAssetPath))
            if(ShaderUtil.ShaderHasError(AssetDatabase.LoadAssetAtPath<Shader>(path)))
                throw new Exception($"Windows shader compilation failed for {path}.");
        Debug.Log($"Genesis Windows player compiled successfully. {build.summary.totalSize:N0} bytes.");
    }

    static void Check(bool condition,string message)
    {
        if(!condition)throw new Exception("Genesis simulation check failed. "+message);
    }

    [MenuItem("Genesis/Run Simulation Checks")]
    public static void RunChecks()
    {
        Check(Resources.Load<AudioClip>("Genesis/GenesisAmbient")==null,"The native player has no background soundtrack resource.");
        int checks=0;
        foreach(MapKind map in Enum.GetValues(typeof(MapKind)))
        foreach(Goal goal in Enum.GetValues(typeof(Goal)))
        for(int difficulty=0;difficulty<3;difficulty++)
        {
            var game=Campaign.Generate(new Blueprint{Map=map,Goal=goal,Difficulty=difficulty},116729);
            Check(game.Towns.Count==2&&game.Troops.Count>=10,"World starts with viable realms.");
            for(int turn=0;turn<5;turn++)game.AdvanceMonth();
            Check(game.Realms.All(r=>r.Gold>=0&&r.Essence>=0&&!string.IsNullOrEmpty(r.Plan)),"Finite economy and rival decisions.");
            Check(game.Towns.All(t=>t.Food>=0&&t.Water>=0),"Nonnegative reserves.");
            var copy=Campaign.Restore(JsonUtility.ToJson(game));
            Check(copy.Month==game.Month&&copy.Buildings.Count==game.Buildings.Count,"Checkpoint round trip.");
            checks++;
        }

        foreach(int seed in new[]{116729,42077,31821,96172,83479,134501})
        {
            var valley=Campaign.Generate(new Blueprint{Map=MapKind.RiverValley},seed);
            int south=Campaign.Grid/2,north=Campaign.Grid*(Campaign.Grid-1)+south;
            var water=new Queue<int>();
            var visited=new HashSet<int>{south};
            water.Enqueue(south);
            while(water.Count>0&&!visited.Contains(north))
            {
                int cell=water.Dequeue(),column=cell%Campaign.Grid;
                foreach(int next in new[]{column>0?cell-1:-1,column<Campaign.Grid-1?cell+1:-1,
                    cell-Campaign.Grid,cell+Campaign.Grid})
                {
                    if(next<0||next>=valley.Land.Length||Mathf.Abs(Campaign.Point(next).x)>50||
                        valley.Land[next].Height>=0||!visited.Add(next))continue;
                    water.Enqueue(next);
                }
            }
            Check(visited.Contains(north),$"Seed {seed} has continuous river water between the two outlets.");
            Check(valley.Land.Where(t=>t.Ford).Any(t=>t.Height<0&&t.Height>-.28f),
                $"Seed {seed} has a shallow ford with visible water.");
            Check(valley.Path(valley.FindDry(valley.Towns[0].Cell,7),valley.FindDry(valley.Towns[1].Cell,7))!=null,
                $"Seed {seed} keeps the two settlements connected by land and ford.");
            foreach(var settlement in valley.Towns)
            {
                var p=Campaign.Point(settlement.Cell);
                var elevations=Enumerable.Range(0,8).Select(i=>
                {
                    float angle=i*Mathf.PI/4;
                    return valley.Height(p.x+3.5f*Mathf.Cos(angle),p.y+3.5f*Mathf.Sin(angle));
                }).ToArray();
                Check(elevations.Max()-elevations.Min()<1.23f,
                    $"Seed {seed} places {settlement.Name} on a plot with an even footprint.");
            }
        }

        var basin=Campaign.Generate(new Blueprint{Sandbox=true},116729);
        foreach(var tile in basin.Land){tile.Height=1;tile.Fire=.4f;}
        int x=Campaign.Grid/2,z=Campaign.Grid/2;
        int centre=z*Campaign.Grid+x;
        for(int row=z-20;row<=z+20;row++)basin.Land[row*Campaign.Grid+x+2].Height=6;
        float safe=basin.Land[centre+3].Height;
        Check(basin.Flood(centre,22,1.4f,false)>0,"Flood reaches connected dry cells.");
        Check(basin.Depth(centre)>Campaign.Wade&&!basin.Walkable(centre),"Deep water closes movement.");
        Check(basin.Land[centre].Fire==0&&basin.Land[centre].Moisture==1,"Flood extinguishes and saturates low ground.");
        Check(basin.Depth(centre+3)==0&&basin.Land[centre+3].Height==safe,"A ridge protects the adjacent basin.");
        var loaded=Campaign.Restore(JsonUtility.ToJson(basin));
        Check(loaded.Depth(centre)>.8f,"Active flood survived reload.");
        for(int i=0;i<460;i++)loaded.Step(.05f);
        Check(loaded.Depth(centre)==0,"Flood receded on simulation time.");
        var prep=Campaign.Generate(new Blueprint{Goal=Goal.Research},116729);
        var town=prep.Towns[0];
        float before=prep.Realms[0].Gold;
        Check(prep.Command(Order.Found,0,town.Cell,8).StartsWith("Found a colony")&&prep.Realms[0].Gold==before,
            "Invalid order is transactional.");
        float pool=prep.Realms[0].Essence;
        prep.OfferTruce();
        Check(prep.Command(Order.Flood,0,prep.Towns[1].Cell,12).StartsWith("The truce")&&prep.Realms[0].Essence==pool,
            "Truce prevents a hostile flood cast.");
        int coast=prep.Cell(0,-48);
        for(int i=0;i<prep.Land.Length;i++){prep.Land[i].Height=3;prep.Land[i].Moisture=.2f;}
        prep.Land[coast].Height=.15f;prep.Land[coast+1].Height=.58f;
        prep.Command(Order.Cyclone,0,coast,13);
        Check(prep.Depth(coast+1)>.7f&&prep.Storms.Count==1,"Coastal cyclone produces a surge.");
        var crossing=Campaign.Generate(new Blueprint{Map=MapKind.Archipelago},116729);
        for(int tile=0;tile<crossing.Land.Length;tile++)
            crossing.Land[tile].Height=Mathf.Abs(Campaign.Point(tile).x)<15?-1.5f:1.6f;
        crossing.Reindex();
        float shippingGold=crossing.Realms[0].Gold;
        float shippingFood=crossing.Towns[0].Food;
        string manifest=crossing.Embark(0,crossing.Towns[1].Cell);
        Check(manifest.StartsWith("Expedition launched"),manifest);
        Check(crossing.Realms[0].Gold==shippingGold-55&&crossing.Towns[0].Food==shippingFood-16,
            "A ship pays once and boards existing soldiers.");
        Check(crossing.Troops.Count(u=>u.Voyage!=0)>=2&&crossing.Troops.All(u=>!u.Civilian||u.Voyage==0),
            "Civilians do not board military expeditions.");
        int passengers=crossing.Troops.Count;
        var resumed=Campaign.Restore(JsonUtility.ToJson(crossing));
        for(int i=0;i<200&&resumed.Fleet.Count>0;i++)resumed.Step(.05f);
        Check(resumed.Fleet.Count==0&&resumed.Troops.Count==passengers&&resumed.Troops.Any(u=>u.Owner==0&&!u.Civilian&&u.X>10),
            "The saved expedition lands troops across the strait without creating units.");
        var hall=crossing.Towns[0];
        Check(!crossing.Walkable(hall.Cell)&&!crossing.Walkable(hall.Cell+1),
            "A longhouse blocks the surrounding footprint.");
        var defense=Campaign.Generate(new Blueprint{Map=MapKind.Highlands,Goal=Goal.Research},116729);
        foreach(var tile in defense.Land){tile.Height=1.6f;tile.Fire=0;}
        defense.Reindex();
        var home=defense.Towns[1];
        var attackers=defense.Troops.Where(u=>u.Owner==0&&!u.Civilian).Take(3).ToArray();
        int flank=defense.FindDry(home.Cell-8,5);
        var approach=Campaign.Point(flank);
        Check(attackers.Length==3,"The interception fixture has a field army.");
        foreach(var soldier in attackers){soldier.X=approach.x;soldier.Z=approach.y;}
        defense.AdvanceMonth();
        Check(home.Siege==0&&defense.Realms[1].Plan.Contains("Intercepting"),"The rival intercepts an approaching army before siege begins.");

        for(int difficulty=0;difficulty<=2;difficulty+=2)
        {
            var rush=Campaign.Generate(new Blueprint{Difficulty=difficulty},116729);
            foreach(var tile in rush.Land){tile.Height=1.6f;tile.Moisture=.48f;tile.Fire=0;}
            rush.Reindex();
            var keep=rush.Towns[1];
            var staging=Campaign.Point(keep.Cell)-new Vector2(52,0);
            var raiders=rush.Troops.Where(u=>u.Owner==0&&!u.Civilian).ToArray();
            for(int i=0;i<raiders.Length;i++){raiders[i].X=staging.x;raiders[i].Z=staging.y+i*.4f;}
            float startingEssence=rush.Realms[1].Essence;
            rush.AdvanceMonth();
            bool intercepted=rush.Realms[1].Plan.Contains("with fire");
            Check(intercepted==(difficulty==2),"Only Relentless intercepts a massed army 52 m from town.");
            if(intercepted)
            {
                Check(rush.Land[rush.Cell(staging.x,staging.y)].Fire>.45f&&rush.Realms[1].Essence==startingEssence+5-Campaign.PowerCost(Order.Fire),
                    "The interception spends essence and ignites the correct patch of ground.");
                Check(rush.Land[keep.Cell].Fire==0,"The interception keeps fire clear of its own settlement.");
                var copy=Campaign.Restore(JsonUtility.ToJson(rush));
                Check(copy.Realms[1].NextDefenseCastMonth==rush.Month+3,"The defensive cooldown survives saving.");
            }
        }

        defense.OfferTruce();
        home.Water=5;home.Food=48;
        int jobs=defense.Buildings.Count(b=>b.Town==home.Id&&b.Kind==Structure.Well);
        defense.AdvanceMonth();
        Check(defense.Realms[1].Plan.Contains("water")&&defense.Buildings.Count(b=>b.Town==home.Id&&b.Kind==Structure.Well)>jobs,
            "The rival invests in water relief before research while a truce holds.");
        int markCell=home.Cell+4;
        Check(defense.AddLandmark(markCell,"Field camp"),"The atlas stores a landmark.");
        var forecast=Campaign.ForecastCopy(defense);
        float original=defense.Land[markCell].Height;
        forecast.Command(Order.Raise,1,markCell,10);
        Check(forecast.Landmarks.Single().Name=="Field camp"&&forecast.Land[markCell].Height>original&&defense.Land[markCell].Height==original,
            "The atlas survives checkpoints and a forecast edits only its own copy.");

        var relief=Campaign.Generate(new Blueprint(),116729);
        var struggling=relief.Towns[0];
        struggling.Food=struggling.Water=0;struggling.FoodNet=-7;struggling.WaterNet=-8;
        float beforeRelief=relief.Realms[0].Gold;
        relief.FixShortages(0,struggling);
        Check(struggling.Food>=15&&struggling.Water>=15&&relief.Realms[0].Gold<beforeRelief,"Paid emergency relief restores both reserves.");
        var scarce=Campaign.Generate(new Blueprint(),116729);
        var settlementInCrisis=scarce.Towns[0];
        foreach(var tile in scarce.Land){tile.Height=1.6f;tile.Fire=0;tile.Soil=Biome.Meadow;tile.Fertility=.8f;}
        scarce.Buildings.RemoveAll(b=>b.Town==settlementInCrisis.Id&&b.Kind is (Structure.Farm or Structure.Well));
        scarce.Reindex();
        settlementInCrisis.Food=settlementInCrisis.Water=0;
        scarce.Realms[0].Gold=70;
        string emergency=scarce.FixShortages(0,settlementInCrisis);
        Check(emergency.Contains("built")&&settlementInCrisis.Food>=8&&settlementInCrisis.Water>=8,
            "A limited emergency budget buys rations and funds a lasting supply improvement.");
        var shipment=Campaign.Generate(new Blueprint{Goal=Goal.Research},116729);
        foreach(var tile in shipment.Land){tile.Height=1.6f;tile.Fire=0;}
        shipment.Reindex();
        var receiver=shipment.Towns[0];
        receiver.Food=receiver.Water=0;
        var grainDonor=new Town{Id=9001,Owner=0,Cell=centre-10,Food=125,Water=15};
        var wellDonor=new Town{Id=9002,Owner=0,Cell=centre+10,Food=15,Water=125};
        shipment.Towns.Add(grainDonor);
        shipment.Towns.Add(wellDonor);
        shipment.AdvanceMonth();
        Check(receiver.Food>=16&&receiver.Water>=16&&grainDonor.Food<105&&wellDonor.Water<105,
            "A settlement receives both supplies when its grain and water donors are different.");
        var clash=Campaign.Generate(new Blueprint(),116729);
        foreach(var tile in clash.Land){tile.Height=1.6f;tile.Fire=0;}
        foreach(var empty in clash.Towns)empty.Food=empty.Water=0;
        clash.TruceMonths=0;
        var first=clash.Troops.First(t=>t.Owner==0&&!t.Civilian);
        var second=clash.Troops.First(t=>t.Owner==1&&!t.Civilian);
        clash.Troops.RemoveAll(t=>t!=first&&t!=second);
        first.X=second.X=0;first.Z=0;second.Z=1;first.Supply=1;
        clash.Step(.05f);
        Check(first.Supply<1&&first.Health<100&&second.Health>90&&second.Health<100,"Supply drains in melee and a starving unit deals less damage.");

        var labor=Campaign.Generate(new Blueprint{Sandbox=true},116729);
        foreach(var settlement in labor.Towns)
        {
            var arrivals=labor.Troops.Where(u=>u.Home==settlement.Id).Select(u=>labor.Cell(u.X,u.Z)).ToArray();
            Check(arrivals.All(labor.Walkable)&&arrivals.Distinct().Count()==arrivals.Length,
                "Recruits start on separate reachable village plots.");
        }
        foreach(var tile in labor.Land){tile.Height=1.6f;tile.Fire=0;}
        labor.Reindex();
        var village=labor.Towns[0];
        Check(labor.Workforce(village).Farmers>0&&labor.Workforce(village).Waterkeepers>0,
            "Civilian representatives operate both farms and wells.");
        var worker=labor.Troops.First(u=>u.Civilian&&u.Home==village.Id&&u.Workplace>0);
        var job=labor.Buildings.Single(b=>b.Id==worker.Workplace);
        for(int i=0;i<96;i++)labor.Step(.05f);
        Check(worker.Workplace==job.Id,"A worker keeps an accessible job over multiple movement decisions.");
        job.Health=0;
        labor.Step(.05f);labor.Step(.05f);
        Check(worker.Workplace!=job.Id,"A worker releases a destroyed workplace.");

        var upkeep=Campaign.Generate(new Blueprint(),116729);
        var hamlet=upkeep.Towns[0];
        var cottage=upkeep.Buildings.First(b=>b.Town==hamlet.Id&&b.Kind==Structure.House);
        cottage.Health=50;
        float timber=hamlet.Wood;
        // Hold the accounting month constant to measure only the timber spent on this repair.
        for(int i=0;i<600&&cottage.Health<52;i++){upkeep.MonthTime=0;upkeep.Step(.05f);}
        Check(cottage.Health>50&&Mathf.Abs((cottage.Health-50)/6-(timber-hamlet.Wood))<.003f,
            $"On-site repair requires timber. House {cottage.Health:F2}, timber {hamlet.Wood:F3} (started {timber}), workers "+
            string.Join(", ",upkeep.Troops.Where(u=>u.Home==hamlet.Id&&u.Civilian).Select(u=>$"{u.Id}/{u.Workplace} repair={u.Repairing} at={u.AtWork} target={u.LastTarget} cell={upkeep.Cell(u.X,u.Z)} waypoint={u.RouteStep}/{u.Route?.Count}")));

        var lanes=Campaign.Generate(new Blueprint(),116729);
        lanes.TruceMonths=99;
        foreach(var tile in lanes.Land){tile.Height=2;tile.Tree=false;tile.Fire=0;}
        lanes.Buildings.Clear();
        int courtyard=lanes.Cell(0,0);
        foreach(int offset in new[]{-1,0,1,Campaign.Grid-1,Campaign.Grid+1})
            lanes.Buildings.Add(new Building{Id=lanes.NextId++,Town=lanes.Towns[0].Id,Kind=Structure.Levee,Cell=courtyard+offset});
        lanes.Reindex();
        var marchers=lanes.Troops.Where(u=>u.Owner==0&&!u.Civilian).ToArray();
        Vector2 muster=Campaign.Point(courtyard+Campaign.Grid),flag=Campaign.Point(courtyard-Campaign.Grid*4);
        foreach(var u in marchers){u.X=muster.x;u.Z=muster.y;}
        lanes.Realms[0].Rally=courtyard-Campaign.Grid*4;
        for(int tick=0;tick<420;tick++)
        {
            lanes.Step(.05f);
            Check(marchers.All(u=>lanes.Walkable(lanes.Cell(u.X,u.Z))),"Marchers stay outside courtyard walls.");
        }
        Check(marchers.All(u=>Vector2.Distance(new Vector2(u.X,u.Z),flag)<6.5f)&&
            marchers.All(a=>marchers.All(b=>a==b||Vector2.Distance(new Vector2(a.X,a.Z),new Vector2(b.X,b.Z))>.48f)),
            "A stacked squad exits a walled courtyard, reaches its flag, and settles into separate places.");

        var river=Campaign.Generate(new Blueprint(),116729);
        foreach(var tile in river.Land){tile.Height=1.6f;tile.Fire=0;}
        for(int row=0;row<Campaign.Grid;row++)
            for(int strip=-1;strip<=1;strip++)river.Land[row*Campaign.Grid+x+strip].Height=-2;
        river.Buildings.Clear();
        var depot=river.Towns[0];
        depot.Cell=centre-3;depot.Food=depot.Water=100;
        var isolated=river.Troops.First(u=>u.Owner==0&&!u.Civilian);
        river.Troops.RemoveAll(u=>u!=isolated);
        var island=Campaign.Point(centre+3);
        isolated.X=island.x;isolated.Z=island.y;isolated.Supply=50;
        river.Reindex();
        river.Step(.5f);
        Check(isolated.Supply<50&&river.Path(centre+3,depot.Cell)==null,
            "A nearby depot can only refill units on connected ground.");

        var siege=Campaign.Generate(new Blueprint(),116729);
        foreach(var tile in siege.Land){tile.Height=1.6f;tile.Fire=0;}
        siege.Reindex();
        var target=siege.Towns[1];
        var tower=new Building{Id=siege.NextId++,Town=target.Id,Cell=target.Cell,Kind=Structure.Tower};
        siege.Buildings.Add(tower);
        siege.Reindex();
        var field=siege.Troops.Where(u=>u.Owner==0&&!u.Civilian).ToArray();
        siege.Troops.RemoveAll(u=>!u.Civilian&&u.Owner==1);
        var gate=Campaign.Point(siege.FindDry(target.Cell,5));
        foreach(var unit in field){unit.X=gate.x;unit.Z=gate.y;unit.Supply=22;}
        siege.AdvanceMonth();
        Check(tower.Health==100&&target.Siege==0,"An undersupplied army cannot breach the defenses or occupy a town.");
        foreach(var unit in field)unit.Supply=100;
        siege.AdvanceMonth();
        Check(tower.Health<100&&target.Siege>0,"A supplied army can damage a watchtower and maintain a blockade.");

        Debug.Log($"Genesis simulation checks passed. {checks} map, difficulty, and goal combinations plus six river terrain seeds, flood, checkpoint, relief, starvation, siege, civilian work, river supply, and naval checks.");
    }
}
