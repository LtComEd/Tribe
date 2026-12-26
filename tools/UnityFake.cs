// Working stand-ins for the few Unity types GroundTiles and IsoView use, so the
// real code can draw a preview outside Unity.
namespace UnityEngine {
public class Object { public static bool operator==(Object a, Object b){return ReferenceEquals(a,b);} public static bool operator!=(Object a, Object b){return !ReferenceEquals(a,b);} public override bool Equals(object o){return base.Equals(o);} public override int GetHashCode(){return 0;} }
public class ScriptableObject : Object { public static T CreateInstance<T>() where T: ScriptableObject, new(){ return new T(); } }
public class Component : Object { public Transform transform; public GameObject gameObject; public T[] GetComponentsInChildren<T>(){return null;} }
public class GameObject : Object { public Transform transform; public string name; public System.Collections.Generic.List<Component> comps = new System.Collections.Generic.List<Component>();
  public GameObject(string n){ name=n; transform=new Transform(); transform.gameObject=this; }
  public T AddComponent<T>() where T: Component, new() { var c=new T(); c.gameObject=this; c.transform=transform; comps.Add(c); return c; } }
public struct Quaternion { public static Quaternion identity { get { return new Quaternion(); } } }
public struct Matrix4x4 { public float m00,m03,m13; public static Matrix4x4 identity { get { return new Matrix4x4{m00=1}; } }
  public static Matrix4x4 TRS(Vector3 p, Quaternion q, Vector3 s){ return new Matrix4x4{m00=s.x,m03=p.x,m13=p.y}; } }
public class Transform : Component { public Vector3 position; public Transform parent; public void SetParent(Transform p, bool w){ parent=p; } }
public struct Vector2 { public float x,y; public Vector2(float x,float y){this.x=x;this.y=y;} }
public struct Vector3 { public float x,y,z; public Vector3(float x,float y,float z){this.x=x;this.y=y;this.z=z;} }
public struct Vector3Int { public int x,y,z; public Vector3Int(int x,int y,int z){this.x=x;this.y=y;this.z=z;} }
public struct RectInt { public int xMin,yMin,xMax,yMax; public RectInt(int x,int y,int w,int h){xMin=x;yMin=y;xMax=x+w;yMax=y+h;} }
public struct Rect { public float x,y,width,height; public Rect(float x,float y,float w,float h){this.x=x;this.y=y;width=w;height=h;} }
public struct Color { public float r,g,b,a; public Color(float r,float g,float b,float a=1){this.r=r;this.g=g;this.b=b;this.a=a;}
  public static Color Lerp(Color a, Color b, float t){ t=t<0?0:(t>1?1:t); return new Color(a.r+(b.r-a.r)*t,a.g+(b.g-a.g)*t,a.b+(b.b-a.b)*t,a.a+(b.a-a.a)*t);} public static Color white { get { return new Color(1,1,1,1);} } public static Color clear { get { return new Color(0,0,0,0);} } public static Color magenta { get { return new Color(1,0,1,1);} }
  public static Color operator*(Color c,float f){return new Color(c.r*f,c.g*f,c.b*f,c.a*f);}
  static byte B(float v){ v = v<0?0:(v>1?1:v); return (byte)System.Math.Round(v*255); }
  public static implicit operator Color32(Color c){return new Color32(B(c.r),B(c.g),B(c.b),B(c.a));} }
public struct Color32 { public byte r,g,b,a; public Color32(byte r,byte g,byte b,byte a){this.r=r;this.g=g;this.b=b;this.a=a;} }
public static class Mathf { public static float Abs(float v){return System.Math.Abs(v);} public static float Floor(float v){return (float)System.Math.Floor(v);} public static int Max(int a,int b){return a>b?a:b;} public static float Max(float a,float b){return a>b?a:b;} public static float Clamp01(float v){return v<0?0:(v>1?1:v);} public static float Clamp(float v,float a,float b){return v<a?a:(v>b?b:v);} public static int Clamp(int v,int a,int b){return v<a?a:(v>b?b:v);} public static float Min(float a,float b){return a<b?a:b;} public static int Min(int a,int b){return a<b?a:b;} public static float Lerp(float a,float b,float t){return a+(b-a)*t;} public static int RoundToInt(float v){return (int)System.Math.Round(v);} public static int FloorToInt(float v){return (int)System.Math.Floor(v);} }
public class Camera : Component { public float orthographicSize, aspect; public Vector3 ScreenToWorldPoint(Vector3 v){return v;} }
public class GridLayout : Component { public enum CellLayout{Rectangle,Hexagon,Isometric,IsometricZAsY} public enum CellSwizzle{XYZ} public CellLayout cellLayout; public Vector3 cellSize; public CellSwizzle cellSwizzle; }
public class Grid : GridLayout { }
public enum TextureFormat{RGBA32} public enum FilterMode{Point} public enum TextureWrapMode{Clamp}
public class Texture2D : Object { public int width,height; public Color32[] px; public FilterMode filterMode; public TextureWrapMode wrapMode; public Texture2D(int w,int h,TextureFormat f,bool m){width=w;height=h;} public void SetPixels32(Color32[] p){px=p;} public void Apply(){} }
public class Sprite : Object { public Texture2D texture; public Rect rect; public static Sprite Create(Texture2D t, Rect r, Vector2 p, float ppu){return new Sprite{texture=t,rect=r};} public static Sprite Create(Texture2D t, Rect r, Vector2 p, float ppu, uint ex, SpriteMeshType m){return new Sprite{texture=t,rect=r};} }
public enum SpriteMeshType { FullRect, Tight }
}
namespace UnityEngine.Tilemaps {
public struct TileChangeData { public Vector3Int position; public TileBase tile; public Color color; public Matrix4x4 transform; }
public class Tilemap : Component { public System.Collections.Generic.Dictionary<long,TileChangeData> cells = new System.Collections.Generic.Dictionary<long,TileChangeData>();
  static long K(Vector3Int p){ return ((long)p.x<<32) ^ (uint)p.y; }
  public void SetTile(TileChangeData d, bool ignore){ cells[K(d.position)] = d; }
  public void SetTile(Vector3Int p, TileBase t){ if (t==null) cells.Remove(K(p)); else cells[K(p)] = new TileChangeData{position=p,tile=t,color=Color.white,transform=Matrix4x4.identity}; }
  public void ClearAllTiles(){ cells.Clear(); } }
public class TilemapRenderer : Component { public enum Mode{Chunk,Individual} public enum SortOrder{BottomLeft,TopRight} public int sortingOrder; public Mode mode; public SortOrder sortOrder; }
public enum TileFlags{None}
public class TileBase : ScriptableObject {}
public class Tile : TileBase { public enum ColliderType{None} public Sprite sprite; public ColliderType colliderType; public TileFlags flags; }
}
namespace UnityEngine { public struct Vector2Int { public int x, y; public Vector2Int(int x, int y) { this.x = x; this.y = y; } } }
