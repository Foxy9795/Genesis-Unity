using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace Genesis
{
    public sealed partial class GenesisGame : MonoBehaviour
    {
        enum ScreenState { Menu, Draft, Live, Pause }
        enum LeaveAction { None, Title, Quit }
        readonly Color ink=new Color32(248,250,252,255), quiet=new Color32(203,213,225,255), gold=new Color32(252,211,77,255);
        readonly Blueprint draft=new(){Map=MapKind.RiverValley,Economy=Charter.Agrarian,Difficulty=2};
        readonly CompleteCampaign completeCampaign = new();
        bool completeOpen,completeStartedFullscreen;
        int windowWidth=1280, windowHeight=800;
        string FullscreenLabel=>Screen.fullScreen?"Exit fullscreen  ·  Alt + Enter":"Fullscreen  ·  Alt + Enter";
        Campaign world;
        Camera viewCamera;
        int nativeCameraLayers;
        Color nativeCameraColor;
        WorldView view;
        ScreenState screen;
        Vector2 focus;
        float distance=105,yaw=-24,pitch=48,accumulator,remaining=45, radius=13;
        float lastBrush;
        float hudFrameTime;
        int hudFrames;
        string hudFrameRate=string.Empty;
        bool paused,help,startedDraft,draftSandbox,hasCheckpoint,loadedFromBackup;
        bool high=true;
        LeaveAction leaveAction;
        string seedInput;
        int speed=1, selected=-1, faction=0, brushGroup, seed=116729;
        Order tool;
        string status=string.Empty;
        GUIStyle large, mark, head, body, label, muted, statusLabel, buttons, chosen, primary, box;
        Texture2D panel, active, idle, accent, reserveTile;
        string checkpoint;

        void Awake()
        {
            Application.targetFrameRate=60;
            QualitySettings.vSyncCount=0;
            QualitySettings.shadows=ShadowQuality.All;
            QualitySettings.shadowResolution=ShadowResolution.High;
            QualitySettings.shadowCascades=2;
            QualitySettings.anisotropicFiltering=AnisotropicFiltering.Enable;
            checkpoint=Path.Combine(Application.persistentDataPath,"campaign.json");
            hasCheckpoint=CheckpointStore.Exists(checkpoint);
            high=PlayerPrefs.GetInt("HighGraphics",1)!=0;

            var camObject=new GameObject("Strategy Camera",typeof(Camera),typeof(AudioListener));
            viewCamera=camObject.GetComponent<Camera>();
            viewCamera.nearClipPlane=.20f;viewCamera.farClipPlane=750;viewCamera.fieldOfView=49;
            viewCamera.clearFlags=CameraClearFlags.Skybox;viewCamera.backgroundColor=new Color(.56f,.68f,.69f);
            var sun=new GameObject("Late morning sun",typeof(Light));
            sun.transform.rotation=Quaternion.Euler(36,-36,0);
            var light=sun.GetComponent<Light>();light.type=LightType.Directional;light.color=new Color(1f,.94f,.83f);
            light.intensity=1.16f;light.shadows=LightShadows.Soft;light.shadowStrength=.93f;
            light.shadowBias=.027f;light.shadowNormalBias=.23f;light.shadowNearPlane=.22f;
            Shader.SetGlobalVector("_GenesisSun",-sun.transform.forward);
            var skyTexture=Resources.Load<Texture2D>("Genesis/OpenMorningSky");
            if(skyTexture!=null)
            {
                RenderSettings.skybox=new Material(Resources.Load<Shader>("Genesis/Sky"));
                RenderSettings.skybox.SetTexture("_Sky",skyTexture);
            }
            RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=new Color(.44f,.53f,.66f);
            RenderSettings.ambientEquatorColor=new Color(.29f,.35f,.40f);
            RenderSettings.ambientGroundColor=new Color(.215f,.202f,.165f);
            RenderSettings.fog=true;RenderSettings.fogMode=FogMode.ExponentialSquared;
            RenderSettings.fogColor=viewCamera.backgroundColor;RenderSettings.fogDensity=.0023f;
            view=new WorldView(transform);view.Fidelity(high);
            SetWorld(Campaign.Generate(new Blueprint{Map=MapKind.RiverValley,Sandbox=true},seed));
            focus=new Vector2(-23,-8);
            var args=Environment.GetCommandLineArgs();
            if(args.Contains("-genesis-smoke"))StartCoroutine(Smoke(args));
            if(args.Contains("-genesis-complete-smoke"))StartCoroutine(LaunchCompleteOnStartup());
        }

        IEnumerator LaunchCompleteOnStartup()
        {
            yield return new WaitForSecondsRealtime(1);
            LaunchComplete();
        }

        void LaunchComplete()
        {
            var error=completeCampaign.Launch();
            if(error!=null){status=error;return;}
            status=string.Empty;
            completeOpen=true;
            completeStartedFullscreen=Screen.fullScreen;
            nativeCameraLayers=viewCamera.cullingMask;
            nativeCameraColor=viewCamera.backgroundColor;
            viewCamera.cullingMask=0;
            viewCamera.clearFlags=CameraClearFlags.SolidColor;
            viewCamera.backgroundColor=new Color(.045f,.065f,.085f);
            view.Brush(Vector3.zero,1,false);
        }

        void OnDestroy()
        {
            completeCampaign.Dispose();
            if(atlas!=null)Destroy(atlas);
        }

        void SetWorld(Campaign campaign)
        {
            CloseStrategyPanel();
            atlasCell=-1;
            world=campaign;view.Bind(campaign);accumulator=0;tool=Order.Inspect;selected=-1;
            faction=campaign.Setup.Sandbox?-1:0;
            var home=world.Towns.FirstOrDefault(t=>t.Owner==0);
            focus=home!=null?Campaign.Point(home.Cell):Vector2.zero;
            distance=88;paused=false;speed=1;
        }

        void OpenDraft(bool sandbox)
        {
            draftSandbox=sandbox;
            startedDraft=false;
            remaining=45;
            seedInput=UnityEngine.Random.Range(10000,1000000).ToString();
            screen=ScreenState.Draft;
            status=string.Empty;
        }

        void Begin(bool sandbox)
        {
            if(int.TryParse(seedInput,out int selectedSeed)) seed=selectedSeed;
            SetWorld(Campaign.Generate(new Blueprint {
                Sandbox=sandbox,Map=draft.Map,Goal=draft.Goal,Economy=draft.Economy,
                Muster=draft.Muster,Difficulty=draft.Difficulty
            },seed));
            screen=ScreenState.Live;startedDraft=false;leaveAction=LeaveAction.None;
            status=sandbox?"Observer mode. Select a realm to issue kingdom orders.":"Your charter is active. Raise a rally flag or invest in your settlement.";
        }

        void Update()
        {
            if(world==null)return;
            if(completeOpen)
            {
                if(!completeCampaign.TakeClosed(out var message))
                {
                    if(completeCampaign.TryReadFullscreen(out bool requested))SetFullscreen(requested);
                    return;
                }
                completeOpen=false;
                SetFullscreen(completeStartedFullscreen);
                viewCamera.cullingMask=nativeCameraLayers;
                viewCamera.clearFlags=CameraClearFlags.Skybox;
                viewCamera.backgroundColor=nativeCameraColor;
                status=message??string.Empty;
                return;
            }
            if(Input.GetKeyDown(KeyCode.Return)&&(Input.GetKey(KeyCode.LeftAlt)||Input.GetKey(KeyCode.RightAlt)))
                SetFullscreen(!Screen.fullScreen);
            if(strategyPanel!=StrategyPanel.None)
            {
                if(Input.GetKeyDown(KeyCode.Escape))CloseStrategyPanel();
                else return;
            }
            float dt=Mathf.Min(Time.unscaledDeltaTime,.09f);
            if(screen==ScreenState.Draft&&startedDraft)
            {
                remaining-=Time.unscaledDeltaTime;
                if(remaining<=0)Begin(false);
            }
            if(Input.GetKeyDown(KeyCode.Escape))
            {
                if(help)help=false;
                else if(leaveAction!=LeaveAction.None)leaveAction=LeaveAction.None;
                else if(screen==ScreenState.Live)EnterPause();
                else if(screen==ScreenState.Pause)screen=ScreenState.Live;
                else if(screen==ScreenState.Draft)screen=ScreenState.Menu;
            }
            if(screen==ScreenState.Live&&!help)
            {
                if(Input.GetKeyDown(KeyCode.Space))paused=!paused;
                if(Input.GetKeyDown(KeyCode.H))Home();
                if(Input.GetKeyDown(KeyCode.Alpha1)){tool=Order.Inspect;brushGroup=0;}
                if(Input.GetKeyDown(KeyCode.Alpha2)){tool=Order.Rally;brushGroup=0;}
                if(Input.GetKeyDown(KeyCode.F)){tool=Order.Flood;brushGroup=2;}
                if(Input.GetKeyDown(KeyCode.C)){tool=Order.Cyclone;brushGroup=2;}
                HandleCamera(dt);
                if(!paused)
                {
                    accumulator+=dt*speed;
                    int count=0;
                    while(accumulator>=.05f&&count++<14){world.Step(.05f);accumulator-=.05f;}
                    if(count>=14)accumulator=Mathf.Min(accumulator,.30f);
                }
            }
            var pivot=new Vector3(focus.x,Mathf.Max(0,world.Height(focus.x,focus.y)),focus.y);
            pivot.y*=1-Mathf.SmoothStep(0,1,(distance-48)/41);
            var heading=Quaternion.Euler(pitch,yaw,0);
            viewCamera.transform.SetPositionAndRotation(pivot+heading*new Vector3(0,0,-distance),heading);
            HandlePointer();
        }

        private void LateUpdate()
        {
            if(world==null||completeOpen)return;
            bool live=screen==ScreenState.Live&&!paused&&!help;
            view.Render(viewCamera,distance,live?Mathf.Clamp01(accumulator/.05f):1);
            hudFrameTime+=Time.unscaledDeltaTime;
            hudFrames++;
            if(hudFrameTime>=1)
            {
                hudFrameRate=$"{hudFrames/hudFrameTime:0} FPS";
                hudFrameTime=0;
                hudFrames=0;
            }
        }

        private void HandleCamera(float dt)
        {
            Vector2 dir=Vector2.zero;
            if(Input.GetKey(KeyCode.W)||Input.GetKey(KeyCode.UpArrow))dir.y++;
            if(Input.GetKey(KeyCode.S)||Input.GetKey(KeyCode.DownArrow))dir.y--;
            if(Input.GetKey(KeyCode.A)||Input.GetKey(KeyCode.LeftArrow))dir.x--;
            if(Input.GetKey(KeyCode.D)||Input.GetKey(KeyCode.RightArrow))dir.x++;
            if(Input.GetKey(KeyCode.Q))yaw-=dt*72;
            if(Input.GetKey(KeyCode.E))yaw+=dt*72;
            if(Input.GetMouseButton(1))
            {
                yaw+=Input.GetAxisRaw("Mouse X")*5;
                pitch=Mathf.Clamp(pitch-Input.GetAxisRaw("Mouse Y")*3.2f,28,72);
            }
            if(Input.GetMouseButton(2))dir-=new Vector2(Input.GetAxisRaw("Mouse X"),Input.GetAxisRaw("Mouse Y"))*2.8f;
            distance=Mathf.Clamp(distance*Mathf.Exp(-Input.mouseScrollDelta.y*.13f),19,278);
            var rotated=Quaternion.Euler(0,yaw,0)*new Vector3(dir.x,0,dir.y);
            focus+=new Vector2(rotated.x,rotated.z)*dt*Mathf.Max(18,distance*.52f);
            focus.x=Mathf.Clamp(focus.x,-Campaign.Half,Campaign.Half);
            focus.y=Mathf.Clamp(focus.y,-Campaign.Half,Campaign.Half);
        }

        bool OnUi(Vector2 cursor)
        {
            float s=UiScale;
            return cursor.y<107*s || cursor.y>Screen.height-112*s ||
                (selected>=0&&cursor.x>Screen.width-301*s&&cursor.y<418*s);
        }

        bool PointOnMap(out Vector3 position)
        {
            var pointer=Input.mousePosition;
            position=Vector3.zero;
            if(OnUi(new Vector2(pointer.x,Screen.height-pointer.y)))return false;
            Ray ray=viewCamera.ScreenPointToRay(pointer);
            if(Physics.Raycast(ray,out RaycastHit hit,650))position=hit.point;
            else
            {
                if(!new Plane(Vector3.up,Vector3.zero).Raycast(ray,out float depth))return false;
                position=ray.GetPoint(depth);
            }
            return Mathf.Abs(position.x)<Campaign.Half&&Mathf.Abs(position.z)<Campaign.Half;
        }

        void HandlePointer()
        {
            if(screen!=ScreenState.Live||help||world.Winner>=0||strategyPanel!=StrategyPanel.None||!PointOnMap(out Vector3 point))
            {view.Brush(Vector3.zero,1,false);return;}
            bool broad=(int)tool >= (int)Order.Raise && (int)tool <= (int)Order.Volcano;
            view.Brush(point,broad?radius:.9f,tool!=Order.Inspect);
            if(!Input.GetMouseButtonDown(0)||Time.unscaledTime-lastBrush<.11f)return;
            lastBrush=Time.unscaledTime;
            int cell=world.Cell(point.x,point.z);
            if(tool==Order.Inspect)
            {
                var town=world.ClosestTown(cell);
                selected=town!=null&&Vector2.Distance(Campaign.Point(cell),Campaign.Point(town.Cell))<23?town.Id:-1;
                var tile=world.Land[cell];
                status=$"{tile.Soil}   ·   Elevation {tile.Height:0.0} m   ·   Fertility {tile.Fertility:P0}   ·   Water depth {world.Depth(cell):0.0} m";
                return;
            }
            if(faction<0 && ((tool==Order.Rally || tool==Order.Sail) || (int)tool>=(int)Order.Found)){status="Select a realm to issue kingdom orders.";return;}
            status=world.Command(tool,Mathf.Max(0,faction),cell,radius);
        }

        void Home()
        {
            var target=world.Towns.FirstOrDefault(t=>t.Owner==Mathf.Max(0,faction));
            if(target!=null){focus=Campaign.Point(target.Cell);distance=62;selected=target.Id;}
        }

        void EnterPause()
        {
            screen=ScreenState.Pause;
            leaveAction=LeaveAction.None;
            status=string.Empty;
        }

        bool Save()
        {
            try
            {
                CheckpointStore.Save(checkpoint,world,loadedFromBackup);
                loadedFromBackup=false;
                hasCheckpoint=true;
                status="Campaign saved.";
                return true;
            }
            catch(Exception e) {status="Could not save the campaign. "+e.Message;return false;}
        }

        void Load()
        {
            try
            {
                var saved=CheckpointStore.Load(checkpoint,out loadedFromBackup);
                SetWorld(saved);
                screen=ScreenState.Live;
                status=loadedFromBackup?"Recovered the previous valid checkpoint.":"Campaign loaded.";
            }
            catch(Exception e) {status=e.Message;}
        }

        void SetFullscreen(bool enabled)
        {
            if(Screen.fullScreen==enabled)return;
            if(enabled)
            {
                windowWidth=Screen.width;windowHeight=Screen.height;
                Screen.SetResolution(Display.main.systemWidth,Display.main.systemHeight,FullScreenMode.FullScreenWindow);
            }
            else Screen.SetResolution(windowWidth,windowHeight,FullScreenMode.Windowed);
        }

        void ToggleGraphics()
        {
            high=!high;
            view.Fidelity(high);
            PlayerPrefs.SetInt("HighGraphics",high?1:0);
            PlayerPrefs.Save();
        }

        void LeaveCampaign()
        {
            if(leaveAction==LeaveAction.Quit){Application.Quit();return;}
            SetWorld(Campaign.Generate(new Blueprint{Map=MapKind.RiverValley,Sandbox=true},116729));
            focus=new Vector2(-23,-8);
            screen=ScreenState.Menu;
            leaveAction=LeaveAction.None;
        }

        private IEnumerator Smoke(string[] args)
        {
            int key=Array.IndexOf(args,"-genesis-output");
            string directory=key>=0&&key+1<args.Length?args[key+1]:Application.persistentDataPath;
            Directory.CreateDirectory(directory);
            yield return new WaitForSecondsRealtime(1.4f);
            ScreenCapture.CaptureScreenshot(Path.Combine(directory,"main-menu.png"));
            yield return new WaitForSecondsRealtime(.6f);
            screen=ScreenState.Draft;startedDraft=true;remaining=29;seedInput=seed.ToString();
            yield return new WaitForSecondsRealtime(.6f);
            ScreenCapture.CaptureScreenshot(Path.Combine(directory,"conquest-draft.png"));
            yield return new WaitForSecondsRealtime(.6f);
            Begin(true);paused=false;screen=ScreenState.Live;faction=0;Home();
            distance=40;pitch=36;focus+=new Vector2(1.8f,2.2f);
            yield return new WaitForSecondsRealtime(1.6f);
            float start=Time.realtimeSinceStartup;
            int frame=Time.frameCount;
            yield return new WaitForSecondsRealtime(2.3f);
            float average=(Time.frameCount-frame)/Mathf.Max(.01f,Time.realtimeSinceStartup-start);
            ScreenCapture.CaptureScreenshot(Path.Combine(directory,"settlement.png"));
            yield return new WaitForSecondsRealtime(.7f);
            distance=27;pitch=30;selected=-1;
            yield return new WaitForSecondsRealtime(.8f);
            ScreenCapture.CaptureScreenshot(Path.Combine(directory,"ground-level.png"));
            yield return new WaitForSecondsRealtime(.65f);
            if(args.Contains("-genesis-walk-proof"))
            {
                var townCenter=Campaign.Point(world.Towns[0].Cell);
                int marker=world.Cell(townCenter.x+4,townCenter.y-8);
                world.Command(Order.Rally,0,marker,1);
                for(int frameIndex=0;frameIndex<24;frameIndex++)
                {
                    ScreenCapture.CaptureScreenshot(Path.Combine(directory,$"walk-{frameIndex:D2}.png"));
                    yield return new WaitForSecondsRealtime(.13f);
                }
            }
            paused=true;
            distance=171;pitch=42;focus=new Vector2(-15,-7);
            yield return new WaitForSecondsRealtime(.85f);
            ScreenCapture.CaptureScreenshot(Path.Combine(directory,"river-valley.png"));
            yield return new WaitForSecondsRealtime(.75f);
            int coast=world.Cell(5,-53);
            int low=Enumerable.Range(0,world.Land.Length).Where(c=>world.Land[c].Height>.27f&&world.Land[c].Height<1.29f&&
                Campaign.Point(c).y<0&&Mathf.Abs(Campaign.Point(c).x)<52).OrderBy(c=>(Campaign.Point(c)-Campaign.Point(coast)).sqrMagnitude).First();
            focus=Campaign.Point(low);distance=64;pitch=39;selected=-1;
            status=world.Command(Order.Flood,0,low,17);
            var zone=Campaign.Point(low);
            world.Command(Order.Cyclone,0,world.Cell(zone.x-6,zone.y+4),13);
            yield return new WaitForSecondsRealtime(2);
            ScreenCapture.CaptureScreenshot(Path.Combine(directory,"flood-and-cyclone.png"));
            yield return new WaitForSecondsRealtime(1);
            OpenStrategyPanel(StrategyPanel.Atlas);
            yield return new WaitForSecondsRealtime(.35f);
            ScreenCapture.CaptureScreenshot(Path.Combine(directory,"world-atlas.png"));
            yield return new WaitForSecondsRealtime(.35f);
            OpenStrategyPanel(StrategyPanel.Forecast);
            horizon=2;
            forecastRun=StartCoroutine(CompareTimelines(0,world.Towns.First(t=>t.Owner==0),Order.Rain));
            while (!hasForecast) yield return null;
            yield return new WaitForSecondsRealtime(.35f);
            ScreenCapture.CaptureScreenshot(Path.Combine(directory,"what-if.png"));
            yield return new WaitForSecondsRealtime(.4f);
            CloseStrategyPanel();
            int wet=world.Land.Count(t=>t.DrainIn>0);
            checkpoint=Path.Combine(directory,"release-checkpoint.json");
            bool saved=Save()&&Save();
            File.WriteAllText(checkpoint,"invalid checkpoint");
            Load();
            bool recovered=status.StartsWith("Recovered")&&world.Land.Count(t=>t.DrainIn>0)==wet;
            EnterPause();
            yield return new WaitForSecondsRealtime(.35f);
            ScreenCapture.CaptureScreenshot(Path.Combine(directory,"pause-menu.png"));
            yield return new WaitForSecondsRealtime(.45f);
            SetFullscreen(true);
            yield return new WaitForSecondsRealtime(.6f);
            bool fullscreenEntered=Screen.fullScreen&&Screen.fullScreenMode==FullScreenMode.FullScreenWindow;
            SetFullscreen(false);
            yield return new WaitForSecondsRealtime(.6f);
            bool restoredWindow=!Screen.fullScreen;
            int wetStorms=world.Storms.Count,smokePopulation=world.Troops.Count;
            // The production renderer must instantiate the asset from a real expedition.
            Campaign voyageWorld=Campaign.Generate(new Blueprint{Map=MapKind.RiverValley,Sandbox=true},seed);
            voyageWorld.Embark(0,voyageWorld.Towns[1].Cell);
            if(voyageWorld.Fleet.Count==0)
            {
                voyageWorld=Campaign.Generate(new Blueprint{Map=MapKind.Archipelago,Sandbox=true},116729);
                for(int tile=0;tile<voyageWorld.Land.Length;tile++)
                    voyageWorld.Land[tile].Height=Mathf.Abs(Campaign.Point(tile).x)<15?-1.5f:1.6f;
                voyageWorld.Reindex();
                voyageWorld.Embark(0,voyageWorld.Towns[1].Cell);
            }
            bool vesselDrawn=false;
            if(voyageWorld.Fleet.Count>0)
            {
                SetWorld(voyageWorld);
                screen=ScreenState.Live;paused=true;
                distance=12.5f;pitch=27;yaw=-43;selected=-1;
                Voyage voyage=voyageWorld.Fleet[0];
                focus=new Vector2(voyage.X,voyage.Z);
                yield return new WaitForSecondsRealtime(.65f);
                for(int i=0;i<14&&voyageWorld.Fleet.Count>0;i++)
                {
                    voyageWorld.Step(.012f);
                    focus=new Vector2(voyage.X,voyage.Z);
                    yield return null;
                }
                vesselDrawn=GameObject.Find("Clinker-built river trader")!=null;
                ScreenCapture.CaptureScreenshot(Path.Combine(directory,"river-trader.png"));
                yield return new WaitForSecondsRealtime(.4f);
            }
            string check=JsonUtility.ToJson(new SmokeResult{wetTiles=wet,storms=wetStorms,startingUnits=smokePopulation,
                settlementFps=average,checkpointSaved=saved,backupRecovered=recovered,fullscreenEntered=fullscreenEntered,
                windowRestored=restoredWindow,vesselDrawn=vesselDrawn});
            File.WriteAllText(Path.Combine(directory,"smoke.json"),check);
            Application.Quit(wet>0&&saved&&recovered&&fullscreenEntered&&restoredWindow&&vesselDrawn?0:2);
        }
        [Serializable] class SmokeResult {public int wetTiles,storms,startingUnits;public float settlementFps;public bool checkpointSaved,backupRecovered,fullscreenEntered,windowRestored,vesselDrawn;}

        float UiScale=>Mathf.Min(Screen.width/1280f,Screen.height/800f);
        static Texture2D Pixel(Color color)
        {
            var tex=new Texture2D(1,1,TextureFormat.RGBA32,false);
            tex.SetPixel(0,0,color);tex.Apply();return tex;
        }

        static Texture2D RoundedSurface(Color fill,Color border)
        {
            const int size=24;
            var tex=new Texture2D(size,size,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color[size*size];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                float dx=Mathf.Max(0,Mathf.Abs(x+.5f-size/2f)-5);
                float dy=Mathf.Max(0,Mathf.Abs(y+.5f-size/2f)-5);
                float distance=Mathf.Sqrt(dx*dx+dy*dy);
                var tint=Color.Lerp(fill,border,Mathf.Clamp01(distance-5.5f));
                tint.a*=1-Mathf.Clamp01(distance-6.5f);
                pixels[y*size+x]=tint;
            }
            tex.SetPixels(pixels);tex.Apply();return tex;
        }

        void Styles()
        {
            if(large!=null)return;
            var outline=new Color32(71,85,105,255);
            panel=RoundedSurface(new Color32(12,20,33,247),outline);
            active=RoundedSurface(new Color32(56,49,26,255),gold);
            idle=RoundedSurface(new Color32(17,24,39,255),outline);
            accent=Pixel(gold);
            reserveTile=Pixel(new Color32(25,36,53,255));
            large=new GUIStyle(GUI.skin.label){fontSize=52,fontStyle=FontStyle.Bold,normal={textColor=ink}};
            mark=new GUIStyle(GUI.skin.label){fontSize=13,fontStyle=FontStyle.Bold,normal={textColor=gold}};
            head=new GUIStyle(GUI.skin.label){fontSize=22,fontStyle=FontStyle.Bold,normal={textColor=ink}};
            label=new GUIStyle(GUI.skin.label){fontSize=14,fontStyle=FontStyle.Bold,normal={textColor=ink}};
            statusLabel=new GUIStyle(GUI.skin.label){fontSize=12,fontStyle=FontStyle.Bold,normal={textColor=ink}};
            body=new GUIStyle(GUI.skin.label){fontSize=15,wordWrap=true,normal={textColor=ink}};
            muted=new GUIStyle(GUI.skin.label){fontSize=13,wordWrap=true,normal={textColor=quiet}};
            box=new GUIStyle(GUI.skin.box){border=new RectOffset(8,8,8,8),normal={background=panel}};
            buttons=new GUIStyle(GUI.skin.button){border=new RectOffset(8,8,8,8),fontSize=14,fontStyle=FontStyle.Bold,normal={background=idle,textColor=ink},
                hover={background=active,textColor=ink},active={background=active,textColor=gold}};
            chosen=new GUIStyle(buttons){normal={background=active,textColor=gold}};
            var callToAction=RoundedSurface(gold,new Color32(251,191,36,255));
            var hoverAction=RoundedSurface(new Color32(253,230,138,255),gold);
            var dark=new Color32(15,23,42,255);
            primary=new GUIStyle(buttons){normal={background=callToAction,textColor=dark},
                hover={background=hoverAction,textColor=dark},active={background=callToAction,textColor=dark}};
        }

        void OnGUI()
        {
            if(world==null||completeOpen)return;
            Styles();
            GUI.matrix=Matrix4x4.Scale(new Vector3(UiScale,UiScale,1));
            float w=Screen.width/UiScale,h=Screen.height/UiScale;
            GUI.enabled=!help;
            if(screen==ScreenState.Menu)Menu(w,h);
            else if(screen==ScreenState.Draft)Draft(w,h);
            else
            {
                GUI.enabled=screen==ScreenState.Live&&strategyPanel==StrategyPanel.None&&!help&&world.Winner<0;
                Play(w,h);
                GUI.enabled=!help;
                if(screen==ScreenState.Pause)PauseMenu(w,h);
                else if(strategyPanel==StrategyPanel.Atlas)DrawAtlas(w,h);
                else if(strategyPanel==StrategyPanel.Forecast)DrawForecast(w,h);
                else if(world.Winner>=0)ShowResult(w,h);
            }
            GUI.enabled=true;
            if(help)Help(w,h);
        }

        static Rect R(float x,float y,float w,float h)=>new(x,y,w,h);
        bool Button(string text,float x,float y,float w,float h,bool select=false)=>
            GUI.Button(R(x,y,w,h),text,select?chosen:buttons);
        void Label(string text,float x,float y,float w,float h,GUIStyle style)=>GUI.Label(R(x,y,w,h),text,style);
        void Panel(float x,float y,float w,float h)
        {
            GUI.Box(R(x,y,w,h),GUIContent.none,box);
            GUI.DrawTexture(R(x+9,y,w-18,2),accent);
        }

        void Menu(float w,float h)
        {
            float y=Mathf.Max(80,h*.17f);
            Panel(42,y,407,414);
            Label("THE ENGINE OF CREATION",62,y+19,358,23,mark);
            Label("GENESIS",60,y+37,365,75,large);
            Label("Shape the land, sustain a civilization, or challenge a rival realm.",65,y+112,345,54,body);
            if(GUI.Button(R(65,y+170,361,47),"Play Complete Campaign",primary))LaunchComplete();
            if(Button("Native 3D Conquest",65,y+225,178,43))OpenDraft(false);
            if(Button("Native 3D Sandbox",248,y+225,178,43))OpenDraft(true);
            bool wasEnabled=GUI.enabled;
            GUI.enabled=wasEnabled&&hasCheckpoint;
            if(Button("Continue Native",65,y+277,178,39))Load();
            GUI.enabled=wasEnabled;
            if(Button("Controls",248,y+277,178,39))help=true;
            if(Button(high?"Graphics · High":"Graphics · Balanced",65,y+324,178,34))ToggleGraphics();
            if(Button("Quit",248,y+324,178,34))Application.Quit();
            if(Button(FullscreenLabel,w-244,16,220,36))SetFullscreen(!Screen.fullScreen);
            if(!string.IsNullOrEmpty(status))Label(status,65,y+365,360,44,muted);
        }

        void Draft(float w,float h)
        {
            float x=w*.5f-315,y=h*.5f-265;
            Panel(x,y,630,530);
            Label(draftSandbox?"NATIVE SANDBOX":"CONQUEST PREPARATION",x+21,y+17,430,24,mark);
            Label(draftSandbox?"Create a world":"Choose your charter",x+21,y+42,568,39,head);
            DraftRow("Land",new[]{"River Valley","Archipelago","Highlands"},(int)draft.Map,v=>draft.Map=(MapKind)v,x,y+93);
            DraftRow("Economy",Enum.GetNames(typeof(Charter)),(int)draft.Economy,v=>draft.Economy=(Charter)v,x,y+151);
            DraftRow("Army",Enum.GetNames(typeof(Muster)),(int)draft.Muster,v=>draft.Muster=(Muster)v,x,y+209);
            DraftRow(draftSandbox?"AI":"Rival",new[]{"Calm","Tactical","Relentless"},draft.Difficulty,v=>draft.Difficulty=v,x,y+267);
            if(!draftSandbox)DraftRow("Victory",Enum.GetNames(typeof(Goal)),(int)draft.Goal,v=>draft.Goal=(Goal)v,x,y+325);
            else Label("Starts in observer mode. Select a realm later to take control.",x+21,y+330,574,39,body);
            Label("World seed",x+21,y+389,105,27,label);
            seedInput=GUI.TextField(R(x+128,y+389,179,30),seedInput??seed.ToString(),11);
            if(Button("Random seed",x+320,y+389,153,30))
                seedInput=UnityEngine.Random.Range(10000,1000000).ToString();
            string action=draftSandbox?"Enter Sandbox":!startedDraft?"Start 45-second preparation":
                remaining<39?$"Begin early · Rival ready · {Mathf.CeilToInt(remaining)}s":$"Rival preparing · {Mathf.CeilToInt(remaining)}s";
            bool canBegin=int.TryParse(seedInput,out _);
            GUI.enabled=canBegin&&(!startedDraft||remaining<39);
            if(Button(action,x+21,y+456,442,43,true))
            {
                if(draftSandbox)Begin(true);
                else if(!startedDraft){seed=int.Parse(seedInput);startedDraft=true;remaining=45;}
                else Begin(false);
            }
            GUI.enabled=true;
            if(Button("Back",x+477,y+456,133,43)){screen=ScreenState.Menu;startedDraft=false;}
            if(!canBegin)Label("Enter a whole number for the seed.",x+21,y+422,442,29,muted);
            else if(!draftSandbox)Label(draft.Difficulty switch {
                0=>"Calm gives you more time to prepare.",
                1=>"Tactical reinforces towns when attacked.",
                _=>"Relentless intercepts early and trains a larger reserve."
            },x+21,y+423,575,27,muted);
        }

        void PauseMenu(float w,float h)
        {
            float x=w*.5f-195,y=h*.5f-207;
            Panel(x,y,390,414);
            Label(leaveAction==LeaveAction.Title?"Return to main menu?":
                leaveAction==LeaveAction.Quit?"Quit Genesis?":"Campaign paused",x+22,y+21,346,43,head);
            if(leaveAction!=LeaveAction.None)
            {
                Label("Save a checkpoint to keep your current progress.",x+22,y+76,346,49,body);
                if(Button(leaveAction==LeaveAction.Quit?"Save and quit":"Save and return",x+22,y+133,346,43,true)&&Save())LeaveCampaign();
                if(Button(leaveAction==LeaveAction.Quit?"Quit without saving":"Return without saving",x+22,y+183,346,40))LeaveCampaign();
                if(Button("Cancel",x+22,y+230,346,40))leaveAction=LeaveAction.None;
            }
            else
            {
                if(Button("Resume campaign",x+22,y+77,346,43,true))screen=ScreenState.Live;
                if(Button("Save checkpoint",x+22,y+129,346,40))Save();
                if(Button(high?"Graphics · High":"Graphics · Balanced",x+22,y+179,346,38))ToggleGraphics();
                if(Button(FullscreenLabel,x+22,y+227,346,39))SetFullscreen(!Screen.fullScreen);
                if(Button("Main menu",x+22,y+276,164,39)){leaveAction=LeaveAction.Title;status=string.Empty;}
                if(Button("Quit game",x+202,y+276,166,39)){leaveAction=LeaveAction.Quit;status=string.Empty;}
            }
            if(!string.IsNullOrEmpty(status))Label(status,x+22,y+324,346,76,body);
        }

        void ShowResult(float w,float h)
        {
            float x=w*.5f-235,y=h*.5f-110;
            Panel(x,y,470,220);
            string title=world.Winner==2?"Campaign drawn":world.Winner==0?"Victory":"Defeat";
            Label(title,x+22,y+17,426,38,head);
            string winner=world.Winner==2?"Both realms reached the objective.":world.Realms[world.Winner].Name+" won.";
            Label($"{winner}  ·  Month {world.Month}",x+22,y+65,426,31,body);
            if(Button("Continue in Sandbox",x+22,y+105,426,43,true))
            {
                world.Setup.Sandbox=true;
                world.Winner=-1;
                faction=-1;
                paused=true;
                status="Observer mode. Resume when ready.";
            }
            if(Button("Campaign menu",x+22,y+157,426,39))EnterPause();
        }

        void DraftRow(string title,string[] names,int index,Action<int> change,float x,float y)
        {
            Label(title,x+21,y+7,98,27,label);
            for(int i=0;i<names.Length;i++)
            {
                float width=474f/names.Length-7;
                if(Button(names[i],x+128+i*(width+7),y,width,38,i==index))change(i);
            }
        }

        static readonly Order[][] Tools = {
            new[]{Order.Inspect,Order.Rally,Order.Sail,Order.Found,Order.House,Order.Farm,Order.Well,Order.Market,Order.Barracks,Order.Tower,Order.Shelter,Order.Academy,Order.Levee},
            new[]{Order.Raise,Order.Lower,Order.Flatten,Order.Forest,Order.Meadow,Order.Sand,Order.Gravel,Order.Snow},
            new[]{Order.Rain,Order.Flood,Order.Cyclone,Order.Fire,Order.Quake,Order.Volcano}
        };

        void Play(float w,float h)
        {
            Panel(0,0,w,107);
            Label("Genesis",24,7,118,29,head);
            Label($"{(world.Setup.Sandbox?"Sandbox":world.Setup.Goal.ToString())}  ·  Month {world.Month}",24,34,189,20,statusLabel);
            int owner=Mathf.Max(0,faction);
            var realm=world.Realms[owner];
            if(Event.current.type==EventType.Repaint)
            {
                if(faction<0)Label("Observer mode",222,17,166,29,label);
                else
                {
                    float food=0,water=0;
                    foreach(var city in world.Towns)
                    {
                        if(city.Owner!=owner)continue;
                        food+=city.Food;
                        water+=city.Water;
                    }
                    Stat("Gold",realm.Gold.ToString("0"),222);
                    Stat("Food",food.ToString("0"),341);
                    Stat("Water",water.ToString("0"),460);
                    Stat("Essence",realm.Essence.ToString("0"),579);
                    Stat("Research",$"Lv. {realm.Technology}",698);
                }
                Label(hudFrameRate,w-387,14,74,22,statusLabel);
            }
            if(Button("Menu",w-98,13,72,33)){EnterPause();return;}
            if(Button(FullscreenLabel,w-301,13,195,33))SetFullscreen(!Screen.fullScreen);
            if(Button(paused?"Resume":"Pause",24,59,92,31,paused))paused=!paused;
            if(Button("1×",124,59,51,31,speed==1))speed=1;
            if(Button("2×",182,59,51,31,speed==2))speed=2;
            if(Button("4×",240,59,51,31,speed==4))speed=4;
            if(Button("Home",307,59,81,31))Home();
            if(Button("Save",396,59,69,31))Save();
            if(Button("Help",473,59,67,31))help=true;
            if(world.Setup.Sandbox)
            {
                if(Button(faction<0?"Observing":world.Realms[faction].Name,551,59,149,31,faction>=0))
                    faction=faction==1?-1:faction+1;
            }
            else if(Button(world.TruceMonths>0?$"End truce ({world.TruceMonths})":"Offer truce",551,59,149,31,world.TruceMonths>0))
                world.OfferTruce();
            if(faction>=0&&Button("Recruit · 24G",712,59,129,31))status=world.Recruit(owner);
            if(Button("Atlas",w-202,59,79,31))OpenStrategyPanel(StrategyPanel.Atlas);
            if(Button("What If",w-114,59,88,31))OpenStrategyPanel(StrategyPanel.Forecast);
            Label($"Rival · {world.Realms[1].Plan}",855,58,w-1068,38,muted);

            var town=world.Towns.FirstOrDefault(t=>t.Id==selected);
            if(town!=null)Settlement(town,w,owner);
            if(Event.current.type==EventType.Repaint)foreach(var settlement in world.Towns)
            {
                var p=Campaign.Point(settlement.Cell);
                var projected=viewCamera.WorldToScreenPoint(new Vector3(p.x,world.Height(p.x,p.y)+3.9f,p.y));
                if(projected.z<=0||distance<23)continue;
                float px=projected.x/UiScale,py=h-projected.y/UiScale;
                if(px<87||px>w-87||py<109||py>h-158||town!=null&&px>w-310&&py<420)continue;
                GUI.DrawTexture(R(px-68,py-10,136,21),panel);
                GUI.color=WorldView.Banners[settlement.Owner];
                GUI.DrawTexture(R(px-67,py-9,3,19),Texture2D.whiteTexture);
                GUI.color=Color.white;
                Label($"{settlement.Name}  {settlement.Population}",px-59,py-12,125,24,label);
            }

            if(world.Chronicle.Count>0)Label(world.Chronicle[0],24,h-169,w-55,24,muted);
            if(!string.IsNullOrEmpty(status))Label(status,24,h-145,w-55,29,body);
            Panel(0,h-112,w,112);
            string[] groups={"Orders & buildings","Terrain","Disasters"};
            for(int i=0;i<groups.Length;i++)
                if(Button(groups[i],24+i*146,h-99,137,33,brushGroup==i))brushGroup=i;
            Label("Brush",472,h-95,57,27,muted);
            if(Button("S",530,h-99,37,32,radius==8))radius=8;
            if(Button("M",574,h-99,37,32,radius==13))radius=13;
            if(Button("L",618,h-99,37,32,radius==22))radius=22;
            Label(ToolDescription(tool),681,h-96,w-710,34,muted);
            var row=Tools[brushGroup];
            float tileWidth=Mathf.Min(124,(w-48-((row.Length-1)*6))/row.Length);
            for(int i=0;i<row.Length;i++)
                if(Button(row[i].ToString(),24+i*(tileWidth+6),h-55,tileWidth,37,tool==row[i]))tool=row[i];
        }

        void Stat(string title,string text,float x)
        {
            GUI.DrawTexture(R(x,9,113,39),reserveTile);
            Label(title,x+8,10,97,18,statusLabel);
            Label(text,x+8,27,97,19,label);
        }

        void Settlement(Town town,float w,int owner)
        {
            float x=w-301;
            Panel(x,125,279,320);
            Label(town.Name,x+16,135,242,38,head);
            Label(world.Realms[town.Owner].Name,x+16,171,243,22,mark);
            string pressure=town.Siege>0?$"Siege pressure {town.Siege}/3":
                world.Depth(town.Cell)>.30f?"Flooded settlement":town.Relief==world.Month?"Relief arrived this month":"Settled";
            Label(pressure,x+16,204,232,22,body);
            Label($"Food  {town.Food:0}  ({town.FoodNet:+0.0;-0.0;0.0}/mo)\nWater  {town.Water:0}  ({town.WaterNet:+0.0;-0.0;0.0}/mo)\nWood  {town.Wood:0}     Morale  {town.Morale:0}%\nPopulation  {town.Population}",x+16,234,252,88,body);
            var work=world.Workforce(town);
            Label($"Farmers {work.Farmers}    Well workers {work.Waterkeepers}",x+16,320,252,22,body);
            if(faction>=0&&town.Owner==owner)
            {
                if(Button("Fix shortages · Gold",x+16,346,244,33))status=world.FixShortages(owner,town);
                if(Button("Buy food",x+16,387,115,31))status=world.Trade(owner,town,true);
                if(Button("Sell food",x+145,387,115,31))status=world.Trade(owner,town,false);
            }
        }

        static string ToolDescription(Order order)=>order switch {
            Order.Inspect=>"Click a settlement or tile to inspect it.",
            Order.Rally=>"Click dry ground to rally the army.",
            Order.Sail=>"Click a coastal landing. Costs 55 gold, 16 food, and 8 wood.",
            Order.Flood=>"Water spreads downhill and closes deep crossings.",
            Order.Cyclone=>"A coastal cyclone can push water inland.",
            Order.Rain=>"Prolonged rain can flood saturated ground.",
            Order.Levee=>"Stone barrier. Connect several tiles to protect a basin.",
            Order.Found=>"Found a colony on open dry ground.",
            _=>(int)order>=(int)Order.House?$"Build for {Campaign.Price(Enum.Parse<Structure>(order.ToString()))} gold and 4 wood.":$"{Campaign.PowerCost(order)} essence in Conquest."
        };

        void Help(float w,float h)
        {
            float x=w*.5f-281,y=h*.5f-215;
            Panel(x,y,562,430);
            Label("Controls",x+24,y+23,399,39,head);
            Label("WASD or arrow keys    Move camera\nMouse wheel    Zoom\nQ / E    Rotate     Right-drag    Orbit and tilt\nMiddle-drag    Move camera\nH    Locate home\nSpace    Pause or resume\n1    Inspect     2    Rally\nF    Flood     C    Cyclone\nLeft click    Apply the selected tool",x+27,y+76,504,223,body);
            Label("Floodwater recedes. Use higher ground, relief routes, and levees to protect your settlements.",x+27,y+302,498,58,muted);
            if(Button("Close",x+26,y+371,507,37,true))help=false;
        }
    }
}
