using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Genesis
{
    public enum AtlasLayer { Terrain, Territory, Resources, Hazards }

    [Serializable]
    public sealed class AtlasLandmark
    {
        public string Name;
        public int Cell;
    }

    public sealed partial class Campaign
    {
        public List<AtlasLandmark> Landmarks = new();

        public bool AddLandmark(int cell, string name)
        {
            if (cell < 0 || cell >= Land.Length || Landmarks.Count >= 8 ||
                string.IsNullOrWhiteSpace(name) || Landmarks.Any(pin => pin.Cell == cell)) return false;
            name = name.Trim();
            Landmarks.Add(new AtlasLandmark { Cell = cell, Name = name.Substring(0, Mathf.Min(28, name.Length)) });
            return true;
        }

        public static Campaign ForecastCopy(Campaign live) => Restore(JsonUtility.ToJson(live));
    }

    public sealed partial class GenesisGame
    {
        enum StrategyPanel { None, Atlas, Forecast }
        StrategyPanel strategyPanel;
        AtlasLayer atlasLayer;
        Texture2D atlas;
        int atlasCell = -1;
        string landmarkName = "";
        string panelMessage;
        int horizon = 3;
        int interventionIndex;
        Coroutine forecastRun;
        (int Citizens, int Troops, float Food, float Water, float Gold) baseline, alternate;
        int forecastProgress;
        bool hasForecast;
        static readonly Order[] Interventions = { Order.Rain, Order.Raise, Order.Forest, Order.Flood, Order.Quake };

        void OpenStrategyPanel(StrategyPanel panelType)
        {
            strategyPanel = panelType;
            panelMessage = null;
            if (atlasCell < 0) atlasCell = world.Cell(focus.x, focus.y);
            if (panelType == StrategyPanel.Atlas) PaintAtlas();
        }

        void CloseStrategyPanel()
        {
            if (forecastRun != null) StopCoroutine(forecastRun);
            forecastRun = null;
            hasForecast = false;
            strategyPanel = StrategyPanel.None;
        }

        void PaintAtlas()
        {
            int grid = Campaign.Grid;
            if (atlas == null)
                atlas = new Texture2D(grid,grid,TextureFormat.RGBA32,false) {
                    filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
                };
            var pixels = new Color32[world.Land.Length];
            var towns = world.Towns.ToArray();
            for (int cell = 0; cell < pixels.Length; cell++)
            {
                var tile = world.Land[cell];
                Color color = tile.Height <= 0 ? Color.Lerp(new Color(.13f,.43f,.56f),new Color(.04f,.16f,.30f),-tile.Height/7) :
                    tile.Soil switch {
                        Biome.Forest => new Color(.11f,.27f,.17f),
                        Biome.Sand => new Color(.65f,.54f,.36f),
                        Biome.Gravel => new Color(.50f,.47f,.42f),
                        Biome.Snow => new Color(.85f,.90f,.92f),
                        Biome.Ash => new Color(.25f,.24f,.28f),
                        _ => new Color(.32f,.49f,.24f)
                    };
                if (tile.Height > 0)
                    color *= .75f + Mathf.Clamp01(tile.Height / 22) * .46f;
                if (atlasLayer == AtlasLayer.Territory && tile.Height > 0)
                {
                    var point = Campaign.Point(cell);
                    Town closest = null;
                    float best = 32 * 32;
                    foreach (var town in towns)
                    {
                        float d = (Campaign.Point(town.Cell) - point).sqrMagnitude;
                        if (d < best) { best = d; closest = town; }
                    }
                    if (closest != null) color = Color.Lerp(color,WorldView.Banners[closest.Owner],.62f);
                }
                if (atlasLayer == AtlasLayer.Resources && tile.Height > 0)
                    color = Color.Lerp(new Color(.46f,.29f,.19f),tile.Tree ? new Color(.13f,.39f,.24f) : new Color(.52f,.73f,.30f),tile.Fertility);
                if (atlasLayer == AtlasLayer.Hazards)
                {
                    if (tile.DrainIn > 0 && tile.Height > 0) color = Color.Lerp(color,Color.cyan,.65f);
                    if (tile.Fire > .15f) color = Color.Lerp(color,new Color(1f,.23f,.05f),tile.Fire);
                }
                pixels[cell] = color;
            }
            atlas.SetPixels32(pixels);
            atlas.Apply(false);
        }

        void DrawAtlas(float width, float height)
        {
            float side = Mathf.Min(570,height-132), x = (width - side - 240) * .5f, y = (height-side-74)*.5f;
            Panel(x,y,side+240,side+73);
            Label("World Atlas",x+18,y+9,210,34,head);
            if (Button("Close",x+side+146,y+10,78,32)) CloseStrategyPanel();
            var map = R(x+18,y+53,side,side);
            GUI.DrawTexture(map,atlas);
            if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && map.Contains(Event.current.mousePosition))
            {
                Vector2 local = (Event.current.mousePosition - map.position) / side;
                int col = Mathf.Clamp(Mathf.FloorToInt(local.x * Campaign.Grid),0,Campaign.Grid-1);
                int row = Mathf.Clamp(Mathf.FloorToInt((1-local.y) * Campaign.Grid),0,Campaign.Grid-1);
                atlasCell = row * Campaign.Grid + col;
                panelMessage = null;
                Event.current.Use();
            }
            Rect Marker(int cell, float size) => R(map.x + (cell % Campaign.Grid + .5f) / Campaign.Grid * side - size/2,
                map.y + (1-(cell/Campaign.Grid+.5f)/Campaign.Grid)*side - size/2,size,size);
            foreach (var town in world.Towns)
            {
                Color old = GUI.color;
                GUI.color = WorldView.Banners[town.Owner];
                GUI.DrawTexture(Marker(town.Cell,9),Texture2D.whiteTexture);
                GUI.color = old;
            }
            foreach (var pin in world.Landmarks)
            {
                var box = Marker(pin.Cell,9);
                GUI.DrawTexture(box,accent);
                Label(pin.Name,box.x+10,box.y-5,114,20,label);
            }
            GUI.DrawTexture(Marker(atlasCell,7),Texture2D.whiteTexture);

            float column = map.xMax + 13;
            var layers = (AtlasLayer[])Enum.GetValues(typeof(AtlasLayer));
            for (int i=0; i<layers.Length; i++)
                if (Button(layers[i].ToString(),column,y+54+i*37,190,31,atlasLayer == layers[i]))
                { atlasLayer = layers[i]; PaintAtlas(); }
            Vector2 position=Campaign.Point(atlasCell);
            var tile=world.Land[atlasCell];
            Label($"{position.x:0}, {position.y:0}\n{tile.Soil}   ·   {tile.Height:0.0} m",column,y+209,190,50,body);
            var nearest=world.ClosestTown(atlasCell);
            if (nearest!=null && Vector2.Distance(position,Campaign.Point(nearest.Cell))<=32)
                Label($"{nearest.Name}\n{nearest.Food:0} food · {nearest.Water:0} water",column,y+264,190,50,body);
            if (Button("Fly to selection",column,y+316,190,32))
            {
                focus=position;
                distance=72;
                CloseStrategyPanel();
            }
            landmarkName = GUI.TextField(R(column,y+366,190,28),landmarkName,28);
            if (Button("Add landmark",column,y+402,190,30))
            {
                panelMessage = world.AddLandmark(atlasCell,landmarkName) ?
                    "Landmark added." : "Enter a name and select a new position. Maximum eight landmarks.";
                landmarkName = "";
            }
            if (world.Landmarks.Any(pin => pin.Cell == atlasCell) && Button("Remove landmark",column,y+439,190,30))
                world.Landmarks.RemoveAll(pin=>pin.Cell==atlasCell);
            Label(panelMessage ?? "Click the map to select a location.",column,y+479,190,74,muted);
        }

        void DrawForecast(float width,float height)
        {
            float x=width*.5f-335,y=height*.5f-204;
            Panel(x,y,670,408);
            Label("What If",x+20,y+11,390,36,head);
            if (Button("Close",x+575,y+10,77,33)) CloseStrategyPanel();
            Label("Compare two timelines from the same checkpoint.",x+22,y+51,620,31,muted);
            GUI.enabled = forecastRun == null;
            for (int i=0; i<Interventions.Length; i++)
            {
                var order=Interventions[i];
                if (Button(order.ToString(),x+22+i*126,y+93,119,32,interventionIndex==i))
                { interventionIndex=i;hasForecast=false; }
            }
            int side=Mathf.Max(0,faction);
            var town = world.Towns.FirstOrDefault(t=>t.Id==selected && t.Owner==side) ??
                world.Towns.FirstOrDefault(t=>t.Owner==side);
            if (town != null)
                Label($"Target   {town.Name}     ·     Horizon   {horizon} months",x+23,y+138,435,30,label);
            if (Button("−",x+487,y+138,40,29)){horizon=Math.Max(1,horizon-1);hasForecast=false;}
            if (Button("+",x+534,y+138,40,29)){horizon=Math.Min(12,horizon+1);hasForecast=false;}
            if(town!=null && Button("Compare timelines",x+22,y+179,254,38,true))
                forecastRun=StartCoroutine(CompareTimelines(side,town,Interventions[interventionIndex]));
            GUI.enabled=true;
            if(forecastRun!=null)Label($"Simulating {forecastProgress}%…",x+294,y+181,270,31,label);
            if(hasForecast)
            {
                Label("Baseline",x+24,y+238,260,27,mark);
                Label("Intervention",x+347,y+238,267,27,mark);
                Label(ForecastText(baseline),x+24,y+273,302,90,body);
                Label(ForecastText(alternate),x+347,y+273,295,90,body);
            }
            Label(panelMessage ?? "The comparison uses copies of your campaign.",x+22,y+365,622,31,muted);
        }

        static string ForecastText((int Citizens,int Troops,float Food,float Water,float Gold) value) =>
            $"{value.Citizens} citizens · {value.Troops} troops\n{value.Food:0} food · {value.Water:0} water\n{value.Gold:0} gold";

        static (int,int,float,float,float) Totals(Campaign game,int side)
        {
            var towns=game.Towns.Where(t=>t.Owner==side).ToArray();
            return (towns.Sum(t=>t.Population),game.Troops.Count(u=>u.Owner==side&&!u.Civilian),
                towns.Sum(t=>t.Food),towns.Sum(t=>t.Water),game.Realms[side].Gold);
        }

        IEnumerator CompareTimelines(int side,Town town,Order order)
        {
            hasForecast=false;
            forecastProgress=0;
            var without=Campaign.ForecastCopy(world);
            var changed=Campaign.ForecastCopy(world);
            panelMessage=changed.Command(order,side,town.Cell,13);
            int frames=Mathf.CeilToInt((7*horizon-world.MonthTime)/.05f)+2;
            for(int i=0;i<frames;i++)
            {
                without.Step(.05f);
                changed.Step(.05f);
                if(i%14!=13)continue;
                forecastProgress=(i+1)*100/frames;
                yield return null;
            }
            baseline=Totals(without,side);
            alternate=Totals(changed,side);
            hasForecast=true;
            forecastRun=null;
        }
    }
}
