// Stand-ins for the Unity types the panels in Assets/Scripts/UI use, so that
// hudcheck.sh can run the real OnGUI code outside Unity. Text is measured with
// the widths of Liberation Sans (as wide as Unity's default font); every label,
// button and box is written down, and text that its rectangle would cut is reported.
using System; using System.Collections.Generic; using System.Globalization; using System.IO; using System.Text;
namespace UnityEngine {
public class Object { public static void DontDestroyOnLoad(Object o){} public static void Destroy(Object o){} public static T FindFirstObjectByType<T>() where T:class { object o; return Fake.Found.TryGetValue(typeof(T), out o) ? (T)o : null; } }
public class Component:Object { public GameObject gameObject=new GameObject("x"); public Transform transform{get{return null;}} public virtual T GetComponent<T>() where T:class { return Fake.Component(this, typeof(T)) as T; } }
public class Behaviour:Component{} public class MonoBehaviour:Behaviour{}
public class GameObject:Object{ public GameObject(string n){} public Transform transform=new Transform(); public T AddComponent<T>() where T:class { return null; } }
public class Transform:Object{ public Vector3 position; public void SetParent(Transform p,bool b){} }
public class HeaderAttribute:Attribute{public HeaderAttribute(string s){}} public class TooltipAttribute:Attribute{public TooltipAttribute(string s){}}
public enum RuntimeInitializeLoadType{AfterSceneLoad} public class RuntimeInitializeOnLoadMethodAttribute:Attribute{public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType t){}}
public struct Vector2{public float x,y;public Vector2(float a,float b){x=a;y=b;} public static Vector2 zero{get{return new Vector2();}} public float magnitude{get{return 0;}} public static Vector2 operator-(Vector2 a,Vector2 b){return new Vector2(a.x-b.x,a.y-b.y);} }
public struct Vector3{public float x,y,z;public Vector3(float a,float b,float c=0){x=a;y=b;z=c;} public static implicit operator Vector2(Vector3 v){return new Vector2(v.x,v.y);} }
public struct Vector2Int{public int x,y;public Vector2Int(int a,int b){x=a;y=b;}} public struct Vector3Int{public Vector3Int(int a,int b,int c){}}
public struct Rect{public float x,y,width,height;public Rect(float a,float b,float c,float d){x=a;y=b;width=c;height=d;} public float xMax{get{return x+width;}} public float yMax{get{return y+height;}} public bool Contains(Vector2 p){return p.x>=x&&p.y>=y&&p.x<xMax&&p.y<yMax;}}
public struct Color{public float r,g,b,a;public Color(float r,float g,float b,float a=1){this.r=r;this.g=g;this.b=b;this.a=a;} public static Color white{get{return new Color(1,1,1);}} public static Color operator*(Color a,Color b){return new Color(a.r*b.r,a.g*b.g,a.b*b.b,a.a*b.a);} }
public struct Color32{public Color c;public Color32(byte r,byte g,byte b,byte a){c=new Color(r/255f,g/255f,b/255f,a/255f);} public static implicit operator Color32(Color c){return new Color32{c=c};} public static implicit operator Color(Color32 c){return c.c;}}
public static class Screen{public static int width=1920,height=1080;} public static class Time{public static float unscaledTime;public static int frameCount;}
public static class Debug{public static bool isDebugBuild=true;} public static class Application{public static bool isEditor;public static void OpenURL(string s){} public static void Quit(){Fake.Quit=true;}}
public enum KeyCode{F10,F12,Escape} public static class Input{public static Vector3 mousePosition;public static bool GetMouseButtonDown(int i){return false;}public static bool GetMouseButton(int i){return false;}public static bool GetMouseButtonUp(int i){return false;}public static bool GetKeyDown(KeyCode k){return false;}}
public class Camera:Behaviour{public static Camera main=new Camera();public Vector3 WorldToScreenPoint(Vector3 v){return new Vector3(Screen.width*0.45f+Fake.Bubble++*170,Screen.height*0.55f);} public Vector3 ScreenToWorldPoint(Vector3 v){return v;}}
public static class Mathf{public static float Min(params float[] a){float m=a[0];foreach(var v in a)m=Math.Min(m,v);return m;}public static float Max(params float[] a){float m=a[0];foreach(var v in a)m=Math.Max(m,v);return m;}public static int Min(int a,int b){return Math.Min(a,b);}public static int Max(int a,int b){return Math.Max(a,b);}public static float Abs(float a){return Math.Abs(a);}public static int Abs(int a){return Math.Abs(a);}public static int Clamp(int v,int a,int b){return v<a?a:v>b?b:v;}public static float Clamp(float v,float a,float b){return v<a?a:v>b?b:v;}public static float Clamp01(float v){return Clamp(v,0,1);}public static float Round(float v){return (float)Math.Round(v);}public static int RoundToInt(float v){return (int)Math.Round(v);}public static float Floor(float v){return (float)Math.Floor(v);}public static float Ceil(float v){return (float)Math.Ceiling(v);}public static float Pow(float a,float b){return (float)Math.Pow(a,b);}public static float Log10(float a){return (float)Math.Log10(a);}}
public enum TextureFormat{RGBA32} public enum FilterMode{Point} public enum TextureWrapMode{Clamp}
public class Texture2D:Object{public Color fill;public Texture2D(int w,int h){} public Texture2D(int w,int h,TextureFormat f,bool m){} public FilterMode filterMode;public TextureWrapMode wrapMode;public void SetPixels32(Color32[] c){fill=c[0];}public void SetPixels(Color[] c){fill=new Color(0,0,0,.35f);}public void SetPixel(int x,int y,Color c){fill=c;}public void Apply(){}}
public enum FontStyle{Normal,Bold} public enum TextAnchor{UpperLeft,MiddleLeft,MiddleCenter} public enum TextClipping{Clip}
public class RectOffset{public int left,right,top,bottom;public RectOffset(int l,int r,int t,int b){left=l;right=r;top=t;bottom=b;}}
public class GUIStyleState{public Texture2D background;public Color textColor=Color.white;public GUIStyleState Copy(){return new GUIStyleState{background=background,textColor=textColor};}}
public class GUIContent{public string text="";public static GUIContent none=new GUIContent("");public GUIContent(string s){text=s;}}
public class GUIStyle{public GUIStyleState normal=new GUIStyleState(),hover=new GUIStyleState(),onNormal=new GUIStyleState();public int fontSize=13;public FontStyle fontStyle;public bool wordWrap;public TextAnchor alignment;public TextClipping clipping;public string kind="";
 public RectOffset padding=new RectOffset(0,0,0,0),margin=new RectOffset(0,0,0,0);
 public GUIStyle(){} public GUIStyle(GUIStyle o){normal=o.normal.Copy();hover=o.hover.Copy();onNormal=o.onNormal.Copy();fontSize=o.fontSize;fontStyle=o.fontStyle;wordWrap=o.wordWrap;alignment=o.alignment;padding=o.padding;margin=o.margin;kind=o.kind;}
 public float LineHeight{get{return (float)Math.Ceiling(fontSize*1.149f);}}
 public Vector2 CalcSize(GUIContent c){float w=0;var l=c.text.Split('\n');foreach(var s in l)w=Math.Max(w,Fake.Width(s,this));return new Vector2(w+padding.left+padding.right,l.Length*LineHeight+padding.top+padding.bottom);}
 public float CalcHeight(GUIContent c,float w){return Fake.Wrap(c.text,w-padding.left-padding.right,this).Count*LineHeight+padding.top+padding.bottom;}}
public class GUISkin{public GUIStyle box=new GUIStyle{kind="box",normal=new GUIStyleState{background=new Texture2D(1,1){fill=new Color(.25f,.25f,.25f,.8f)}}},label=new GUIStyle{kind="label",padding=new RectOffset(3,3,3,3)},button=new GUIStyle{kind="button",alignment=TextAnchor.MiddleCenter,padding=new RectOffset(6,6,3,3)},toggle=new GUIStyle{kind="toggle",padding=new RectOffset(15,0,3,0)};}
public enum EventType{Layout,Repaint,MouseDown,MouseUp,ScrollWheel} public class Event{public static Event current=new Event();public EventType type=EventType.Repaint;public Vector2 mousePosition;public void Use(){}}
public static class GUI{public static int depth;public static GUISkin skin=new GUISkin();public static Color color=Color.white,contentColor=Color.white;
 public static void Box(Rect r,GUIContent c,GUIStyle s=null){Fake.Draw(r,c.text,s??skin.box);} public static void Label(Rect r,string t,GUIStyle s){Fake.Draw(r,t,s);}
 public static bool Button(Rect r,string t,GUIStyle s){Fake.Draw(r,t,s);if(Fake.Press!=null&&(t==Fake.Press||Fake.Press.EndsWith("*")&&t.StartsWith(Fake.Press.TrimEnd((char)42)))){Fake.Press=null;return true;}return false;}
 public static bool Toggle(Rect r,bool v,string t,GUIStyle s){Fake.Draw(r,t,s);return v;} public static void DrawTexture(Rect r,Texture2D t){Fake.Draw(r,"",new GUIStyle{kind="box",normal=new GUIStyleState{background=t}});}
 public static Vector2 BeginScrollView(Rect v,Vector2 s,Rect c){Fake.Push(v,true);if(c.height>v.height&&v.height<30)Fake.Problem("scroll view only "+v.height+" high");return s;} public static void EndScrollView(){Fake.Pop();}
 public static int SelectionGrid(Rect r,int sel,string[] t,int n,GUIStyle s){for(int i=0;i<t.Length;i++)Fake.Draw(new Rect(r.x,r.y+i*r.height/t.Length,r.width,r.height/t.Length),t[i],s);return sel;}}
public static class GUILayout{static float x,y,w;
 public static void BeginArea(Rect r,GUIStyle s=null){if(s!=null)Fake.Draw(r,"",s);var p=s!=null?s.padding:new RectOffset(0,0,0,0);Fake.Push(new Rect(r.x+p.left,r.y+p.top,r.width-p.left-p.right,r.height-p.top-p.bottom),false);y=0;w=r.width-p.left-p.right;} public static void EndArea(){Fake.Pop();}
 public static Vector2 BeginScrollView(Vector2 v){w-=16;Fake.Scrolls++;return v;} public static void EndScrollView(){Fake.Scrolls--;}
 public static void Label(string t,GUIStyle s){float h=s.CalcHeight(new GUIContent(t),w);Fake.Draw(new Rect(0,y+s.margin.top,w,h),t,s);y+=h+s.margin.top+s.margin.bottom;} public static void Space(float f){y+=f;}}
public static class Fake{
 public static Dictionary<Type,object> Found=new Dictionary<Type,object>(); public static Func<Component,Type,object> Component=(c,t)=>null;
 public static string Press; public static bool Quit; public static int Bubble, Scrolls, Problems, Texts; public static string Scene="";
 static float[] R=new float[0x3000],B=new float[0x3000]; public static StreamWriter Out; static readonly HashSet<string> Told=new HashSet<string>();
 struct G{public Rect r;public float ox,oy;public bool scroll;} static readonly List<G> Stack=new List<G>();
 public static void Load(string f){foreach(var l in File.ReadAllLines(f)){var p=l.Split(' ');int i=int.Parse(p[0]);R[i]=float.Parse(p[1],CultureInfo.InvariantCulture);B[i]=float.Parse(p[2],CultureInfo.InvariantCulture);}}
 public static float Width(string s,GUIStyle g){float w=0;var t=g.fontStyle==FontStyle.Bold?B:R;foreach(char c in s)w+=c<t.Length&&t[c]>0?t[c]:.6f;return w*g.fontSize;}
 public static List<string> Wrap(string s,float w,GUIStyle g){var o=new List<string>();foreach(var para in s.Split('\n')){if(!g.wordWrap){o.Add(para);continue;}string line="";foreach(var word in para.Split(' ')){string n=line==""?word:line+" "+word;if(Width(n,g)<=w||line=="")line=n;else{o.Add(line);line=word;}}o.Add(line);}return o;}
 public static void Push(Rect r,bool scroll){float ox=0,oy=0;foreach(var g in Stack){ox=g.ox;oy=g.oy;}Stack.Add(new G{r=new Rect(ox+r.x,oy+r.y,r.width,r.height),ox=ox+r.x,oy=oy+r.y,scroll=scroll});} public static void Pop(){Stack.RemoveAt(Stack.Count-1);}
 public static void Problem(string s){if(!Told.Add(Scene+s))return;Problems++;Console.WriteLine("CUT  "+Screen.width+"x"+Screen.height+" "+Scene+": "+s);}
 static string F(float v){return v.ToString("0.##",CultureInfo.InvariantCulture);} static string C(Color c){return F(c.r)+","+F(c.g)+","+F(c.b)+","+F(c.a);}
 public static void Draw(Rect r,string text,GUIStyle s){
  Rect at=r,clip=new Rect(0,0,Screen.width,Screen.height);bool scroll=Scrolls>0;foreach(var g in Stack){clip=g.r;at=new Rect(r.x+g.ox,r.y+g.oy,r.width,r.height);scroll|=g.scroll;}
  var lines=Wrap(text,r.width-s.padding.left-s.padding.right,s);
  if(text!=""){Texts++;float h=lines.Count*s.LineHeight,w=0;foreach(var l in lines)w=Math.Max(w,Width(l,s));float iw=r.width-s.padding.left-s.padding.right,ih=r.height-s.padding.top-s.padding.bottom;
   if(h>ih+0.5f)Problem("needs "+h+" px height, has "+ih+": \""+text+"\""); if(w>iw+0.5f)Problem("needs "+(int)w+" px width, has "+(int)iw+": \""+text+"\"");
   if(at.x<clip.x-1||at.xMax>clip.xMax+1)Problem("beyond the side of its panel: \""+text+"\""); if(!scroll&&(at.y<clip.y-1||at.yMax>clip.yMax+1))Problem("beyond the end of its panel: \""+text+"\"");}
  var bg=s.normal.background!=null?s.normal.background.fill*GUI.color:s.kind=="button"?new Color(.3f,.3f,.32f,.95f):new Color(0,0,0,0);
  if(Out!=null)Out.WriteLine(string.Join("\t",new[]{F(at.x),F(at.y),F(at.width),F(at.height),F(clip.x),F(clip.y),F(clip.width),F(clip.height),C(bg),C(s.normal.textColor*GUI.color*GUI.contentColor),s.fontSize.ToString(),s.fontStyle==FontStyle.Bold?"1":"0",s.alignment.ToString(),s.padding.left+","+s.padding.right+","+s.padding.top+","+s.padding.bottom,F(s.LineHeight),string.Join("\u0001",lines.ToArray())}));}
}}
namespace UnityEngine.Tilemaps{public class TileBase:UnityEngine.Object{} public class Tile:TileBase{} public class Tilemap:UnityEngine.Component{public GridLayout layoutGrid;public void ClearAllTiles(){}public void SetTiles(Vector3Int[] a,TileBase[] b){}public void SetColor(Vector3Int a,Color c){}} public class GridLayout:UnityEngine.Component{} public class TilemapRenderer:UnityEngine.Component{public int sortingOrder;}}
