// Runs every panel of the HUD with a real village at several window sizes and
// reports text that doesn't fit. See hudcheck.sh.
using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Reflection; using UnityEngine; using UnityEngine.Tilemaps;
public static class GameRoot{public static SimulationContext Context;}
public class SimulationManager:MonoBehaviour{public static SimulationManager Instance;public bool isPaused,slowFights=true;public bool IsSlowed{get{return true;}}public float InterpolationAlpha{get{return 1f;}}public void SetPaused(bool b){isPaused=b;}public void SetTimeScale(float f){}public string GetDateString(){return GameRoot.Context.Calendar.GetDateString();}}
public class SaveGameManager:MonoBehaviour{public static SaveGameManager Instance;public bool Works;public bool QuickSave(){return Works;}public bool QuickLoad(){return Works;}}
public class CharacterVisuals:MonoBehaviour{public float HalfSize=.25f,CentreHeight=.2f,Height=.7f;}
public class BrainController:MonoBehaviour{public Character C;public Brain Brain{get{return C.Brain;}}public BrainState CurrentState{get{return Brain.State;}}public BrainTask CurrentTask{get{return Brain.CurrentTask;}}public Cargo Cargo{get{return Brain.Cargo;}}public float SpeedFactor{get{return C.Body.SpeedFactor;}}public float JobHoursToday{get{return Brain.JobHoursToday;}}}
public class CharacterController2D:MonoBehaviour{public Character C;public CharacterSheet Sheet{get{return C.Sheet;}}public CharacterVisuals Visuals{get{return null;}}}
public class TribeManager:MonoBehaviour{public static TribeManager Instance;public List<CharacterController2D> Characters=new List<CharacterController2D>();public Goods Goods{get{return GameRoot.Context.Goods;}}public int Population{get{return Characters.Count;}}public CharacterController2D FindController(int id){return null;}}
public class WorldRenderer:MonoBehaviour{public const float DragThresholdPixels=5;public bool followTarget;public Camera mainCamera;public Tilemap terrainTilemap,buildingTilemap;public int objectSortingOrder;public void StopFollowing(){}public void FollowTransform(Transform t,bool snapNow){}public void JumpToTile(Vector2Int v){}}
public static class FoeView{public static bool IsShown(SimulationContext c,Foe f){return true;}public static Vector3 PlaceOf(Foe f){return new Vector3(f.walk.X,f.walk.Y);}}
public static class IsoView{public static Vector3 TileToWorld(float x,float y,float z=0){return new Vector3(x,y);}public static GridPos TileUnderScreen(Camera c,Vector2 s){return new GridPos(0,0);}}
public static class GroundTiles{public const int Width=64,Height=32;public static bool InDiamond(int x,int y){return true;}public static Tile MakeTile(Texture2D t,Rect r){return null;}}
public static class FoePictures{public const int Width=64,Height=72;public static Texture2D Of(EntranceType t){return new Texture2D(1,1){fill=new Color(.5f,.6f,.4f)};}}
public class DungeonEntranceViews{public void Show(IList<DungeonEntrance> e,int o){}public void Clear(){}}
public static class LogFiles{public static string Folder="/tmp/hudlogs";} public static class Adapt{public static Vector2Int ToVector2Int(this GridPos p){return new Vector2Int(p.x,p.y);}}
public class HudBench:TribeGame.Core.Tests.CoreTestBase{public SimulationContext Game(int seed,int days){var sim=Sim().Size(200,200).Random(new SeededRandom(seed)).AtHour(6).Build();sim.WorldSeed=seed;new WorldGenerationAlgorithm(new WorldGenSettings(),new PerlinNoise(seed),seed,null).GenerateAll(sim.Grid);sim.Tribe.Settle(sim.Planner.ChooseStart(),12,Config.Individuals.generation.parsedStartingStock);Days=days;return sim;} public int Days;}
public static class HudCheck{
 const BindingFlags Any=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.FlattenHierarchy;
 static void Call(object o,string m){var f=o.GetType().GetMethod(m,Any);if(f!=null)f.Invoke(o,null);} static void Set(object o,string f,object v){o.GetType().GetField(f,Any).SetValue(o,v);} static T Get<T>(object o,string f){return (T)o.GetType().GetField(f,Any).GetValue(o);}
 static object[] _views;
 // Three passes: scroll heights and shared places come from the pass before.
 static void Frame(string name,bool picture){Fake.Scene=name;for(int i=0;i<3;i++){Time.frameCount++;Fake.Bubble=0;bool last=i==2;Fake.Out=last&&picture?new StreamWriter("/tmp/pv/hud_"+name+"_"+Screen.width+".tsv"):null;foreach(var v in _views)Call(v,"OnGUI");if(Fake.Out!=null){Fake.Out.Close();Fake.Out=null;}}}
 static void Press(object view,string label){Fake.Press=label;Fake.Scene="press "+label;Call(view,"OnGUI");if(Fake.Press!=null)Fake.Problem("no button \""+label+"\"");Fake.Press=null;}
 public static void Main(string[] a){
  Fake.Load(a[0]);var bench=new HudBench();Call(bench,"SetUp");Call(bench,"BaseSetUp");foreach(var m in typeof(HudBench).GetMethods(Any))if(m.GetCustomAttributes(typeof(NUnit.Framework.SetUpAttribute),true).Length>0)m.Invoke(bench,null);
  var ctx=bench.Game(7,int.Parse(a[1]));GameRoot.Context=ctx;
  var speech=new SpeechView();Call(speech,"Awake");Call(speech,"Update");
  ctx.AdvanceHours(24);Call(speech,"Update");ctx.AdvanceHours(24*(bench.Days-1)+9);
  // Every sign, told once with its longest text, so that the elder and the log have the long lines.
  foreach(var c in ctx.Tribe.Members)foreach(SkillType k in Enum.GetValues(typeof(SkillType)))c.Sheet.Skills[k]=55f;
  foreach(var s in ctx.Config.Speech.lines.Where(l=>l.replyTo=="").OrderByDescending(l=>l.text.Length).Take(30))ctx.ElderBook.Hear(new Utterance{topic=s.topic=="weather"?"rumour":s.topic,speaker="Jorunn",text=s.text,date=ctx.Calendar.GetDateString(),hour=ctx.Calendar.TotalHours});
  // Foes seen: each kind's longest description, three kinds.
  var snap=ctx.Dungeon.Capture();var sighted=new List<FoeSighting>();
  foreach(var e in ctx.Dungeon.Entrances.Take(3))for(int n=0;n<2;n++)sighted.Add(new FoeSighting{hour=1,date="x",type=(int)e.type,tile=new GridPos(1,1),seer="Jorunn",text=e.config.signs.First(z=>z.parsedKind==SignKind.Sighting).texts.OrderByDescending(z=>z.Length).First()});
  snap.sightings=sighted.ToArray();ctx.Dungeon.Restore(snap);
  // Every kind of hold-up, with every reason: the longest texts.
  var stuck=new List<Trouble>();foreach(TroubleKind k in Enum.GetValues(typeof(TroubleKind)))foreach(TroubleWhy w in Enum.GetValues(typeof(TroubleWhy)))stuck.Add(new Trouble{key="x"+k+w,kind=(int)k,why=(int)w,hasResource=true,resource=(int)ResourceType.WildGame,building=(int)BuildingType.MaterialStockpile,work="do the work at the building material stockpile",job="carpenter",told=1+(int)w,hasTile=true,tile=new GridPos(190,190),direction="to the north-west"});
  ctx.Troubles.Restore(stuck.ToArray());
  var sim=new SimulationManager();SimulationManager.Instance=sim;var save=new SaveGameManager();SaveGameManager.Instance=save;var tribe=new TribeManager();TribeManager.Instance=tribe;
  foreach(var c in ctx.Tribe.Members)tribe.Characters.Add(new CharacterController2D{C=c});
  Fake.Component=(c,t)=>c is CharacterController2D&&t==typeof(BrainController)?new BrainController{C=((CharacterController2D)c).C}:null;
  var world=new WorldRenderer{followTarget=true};Fake.Found[typeof(WorldRenderer)]=world;Fake.Found[typeof(SimulationManager)]=sim;Fake.Found[typeof(TribeManager)]=tribe;
  var ui=new OnScreenUI();Fake.Found[typeof(OnScreenUI)]=ui;Call(ui,"Start");EventLog.Current=ctx.EventLog;
  var zones=new ZoneTool();Call(zones,"Awake");var elder=new ElderView();var exit=new ExitView();var diag=new DiagnosticsPanel();Call(diag,"Start");
  var dev=new DevView();var fight=new FightView();Call(fight,"Update");var emissary=new EmissaryView();_views=new object[]{ui,diag,zones,speech,elder,exit,dev,fight,emissary};
  foreach(var size in new[]{new[]{1920,1080},new[]{1366,768},new[]{1280,720},new[]{2560,1440}}){
   Screen.width=size[0];Screen.height=size[1];bool pic=size[0]==1920||size[0]==1280;
   Frame("plain",pic);
   foreach(var c in tribe.Characters){ui.SelectCharacter(c);Frame("sheet",false);ui.SelectCharacter(c);}
   ui.SelectCharacter(tribe.Characters[2]);
   // The tile panel for every kind of building, plant and ground on the map
   var seen=new HashSet<string>();
   for(int x=0;x<ctx.Grid.Width;x+=1)for(int y=0;y<ctx.Grid.Height;y+=1){var lines=TileInfo.Describe(ctx,new GridPos(x,y));string key=string.Join("|",lines.Select(l=>l.Length>12?l.Substring(0,12):l).ToArray());if(!seen.Add(key)||seen.Count>400)continue;Set(ui,"_hasTile",true);Set(ui,"_selectedTile",new GridPos(x,y));Fake.Scene="tile";Call(ui,"OnGUI");}
   Set(ui,"_selectedTile",ctx.Grid.Buildings.First(b=>b.width>1).position);
   ui.showStockGraph=true;Press(speech,"Talk");Frame("all",pic);ui.showStockGraph=false;
   Press(zones,"Zones");
   foreach(ZoneLayer l in Enum.GetValues(typeof(ZoneLayer))){typeof(ZoneTool).GetProperty("Layer").SetValue(zones,l,null);foreach(ZoneTool.Mode m in Enum.GetValues(typeof(ZoneTool.Mode))){typeof(ZoneTool).GetProperty("Current").SetValue(zones,m,null);Frame("zones",pic&&l==ZoneLayer.Building&&m==ZoneTool.Mode.Forbid);if(pic&&l==ZoneLayer.Building&&m==ZoneTool.Mode.Forbid)File.Copy("/tmp/pv/hud_zones_"+Screen.width+".tsv","/tmp/pv/hud_zoning_"+Screen.width+".tsv",true);}}
   Press(zones,"Close");Press(speech,"Close");
   Press(elder,"Elder*");for(int i=0;i<ctx.ElderBook.Subjects.Count;i++){Set(elder,"_subject",i);Frame("elder"+i,pic&&i<3);}Press(elder,"Close");
   diag.visible=true;Frame("diagnostics",pic);Set(diag,"_showOpen",false);Set(diag,"_showInfo",true);Frame("diagnostics2",false);Set(diag,"_showOpen",true);diag.visible=false;
   save.Works=false;Press(exit,"Exit");if(!sim.isPaused)Fake.Problem("not paused");Press(exit,"Save and quit");if(Fake.Quit)Fake.Problem("quit although saving failed");Frame("exit",pic);Press(exit,"Keep playing");if(sim.isPaused)Fake.Problem("still paused");
   // The developer menu and a fight
   foreach(var k in ctx.Config.Dungeon.entrances)k.attack.courage=100;
   ctx.Fights.Place(EntranceType.CaveMouth,ctx.Tribe.Members[0].Body.TilePosition,4);for(int n=0;n<120&&!ctx.Fights.IsOn;n++)ctx.AdvanceMinutes(1);
   if(!ctx.Fights.IsOn)Fake.Problem("nobody saw the foes");Frame("fight",pic);
   Press(dev,"Dev");Press(dev,"cave goblins");Frame("dev",pic);foreach(var k in ctx.Config.Dungeon.entrances)Set(dev,"_said","3 "+k.foe+" attack from (123, 123).");Frame("dev2",false);
   // The character sheet of someone with a class and two former ones
   foreach(var m in ctx.Tribe.Members)if(m.Sheet.IsAdult){ClassRules.Become(m.Sheet,"mage");m.Sheet.Career.minutes=170000*60;ClassRules.Become(m.Sheet,"soldier");ClassRules.Become(m.Sheet,"shopkeeper");}
   Frame("career",pic);
   // The emissary, for every kind of foe and reason; both answers
   foreach(var k in ctx.Config.Dungeon.entrances)foreach(EmissaryWhy w in Enum.GetValues(typeof(EmissaryWhy)))foreach(EmissaryAnswer n in new[]{EmissaryAnswer.Fight,EmissaryAnswer.Submit}){
    ctx.Emissary.Dismiss();Frame("emissary0",false);ctx.Emissary.Send((int)k.parsedType,w);Frame("emissary",pic&&w==EmissaryWhy.TooStrong);Press(emissary,"Look round");Frame("emissary1",pic);Press(emissary,"Back");Press(emissary,n==EmissaryAnswer.Fight?"We fight":"We submit");if(ctx.Emissary.Answer!=n)Fake.Problem("wrong answer");
    save.Works=false;Press(emissary,"Load the quick save");Frame("emissary2",pic);Press(emissary,"Look round");Frame("emissary3",false);}
   ctx.Emissary.Dismiss();Press(dev,"Their emissary comes now");if(!ctx.Emissary.IsHere)Fake.Problem("no emissary");Press(dev,"Remove all foes");if(ctx.Emissary.IsHere)Fake.Problem("emissary left");
   Press(dev,"This map's foe attacks now");Frame("dev3",false);Press(dev,"Heal everyone");Press(dev,"Remove all foes");if(ctx.Fights.Foes.Count>0)Fake.Problem("foes left");Press(dev,"Close");
   Set(ui,"_hasTile",false);ui.SelectCharacter(tribe.Characters[2]);
  }
  Press(exit,"Exit");save.Works=true;Press(exit,"Save and quit");if(!Fake.Quit)Fake.Problem("did not quit");
  Console.WriteLine(Fake.Texts+" texts measured, "+Fake.Problems+" problems");
 }
}
