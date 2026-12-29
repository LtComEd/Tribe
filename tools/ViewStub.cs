// Stand-ins for the Unity types the views in viewcheck.sh use: only so that they compile.
using System; using System.Collections; using System.Collections.Generic;
namespace UnityEngine {
public class Object{public string name;public static void DontDestroyOnLoad(Object o){}public static void Destroy(Object o){}public static T FindFirstObjectByType<T>()where T:class{return null;}}
public class Component:Object{public GameObject gameObject;public Transform transform;public T GetComponent<T>()where T:class{return null;}}
public class MonoBehaviour:Component{public object StartCoroutine(IEnumerator e){return null;}}
public class GameObject:Object{public GameObject(string n){}public Transform transform;public T AddComponent<T>()where T:class{return null;}}
public class Transform:Component{public Vector3 position,localScale;public Quaternion rotation;}
public struct Quaternion{public static Quaternion Euler(float a,float b,float c){return new Quaternion();}}
public struct Vector2{public float x,y;public Vector2(float a,float b){x=a;y=b;}}
public struct Vector3{public float x,y,z;public Vector3(float a,float b,float c){x=a;y=b;z=c;}public static Vector3 zero,one;public static Vector3 operator+(Vector3 a,Vector3 b){return a;}public static Vector3 MoveTowards(Vector3 a,Vector3 b,float c){return a;}}
public struct Color{public float r,g,b,a;public Color(float r,float g,float b,float a=1){this.r=r;this.g=g;this.b=b;this.a=a;}public static Color white;}
public struct Color32{} public struct Rect{public Rect(float a,float b,float c,float d){}}
public class Sprite:Object{public static Sprite Create(Texture2D t,Rect r,Vector2 p,float u,uint e,SpriteMeshType m){return null;}}
public enum SpriteMeshType{FullRect} public enum SpriteSortPoint{Pivot} public enum TextureFormat{RGBA32} public enum FilterMode{Point} public enum TextureWrapMode{Clamp}
public class Texture2D:Object{public Texture2D(int a,int b,TextureFormat f,bool m){}public FilterMode filterMode;public TextureWrapMode wrapMode;public void SetPixels32(Color32[] c){}public void Apply(){}}
public class SpriteRenderer:Component{public Sprite sprite;public Color color;public bool flipX;public int sortingOrder;public string sortingLayerName;public SpriteSortPoint spriteSortPoint;}
public class CircleCollider2D:Component{public float radius;public Vector2 offset;}
public static class Mathf{public static float Max(float a,float b){return a;}public static float Lerp(float a,float b,float c){return a;}public static float Clamp(float a,float b,float c){return a;}}
public static class Time{public static float deltaTime;}
public class HeaderAttribute:Attribute{public HeaderAttribute(string s){}} public class TooltipAttribute:Attribute{public TooltipAttribute(string s){}} public class RangeAttribute:Attribute{public RangeAttribute(float a,float b){}} public class DefaultExecutionOrder:Attribute{public DefaultExecutionOrder(int i){}} public class RequireComponent:Attribute{public RequireComponent(Type t){}} public class DisallowMultipleComponent:Attribute{}
public enum RuntimeInitializeLoadType{AfterSceneLoad} public class RuntimeInitializeOnLoadMethodAttribute:Attribute{public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType t){}}
}
public static class GameRoot{public static SimulationContext Context;public static void EnsureCreated(){}public static event Action<SimulationContext> ContextReplaced;}
public static class FoeArt{public const int Width=1,Height=1,FootX=1,FootY=1;public static UnityEngine.Color32[] Paint(EntranceType t){return null;}}
public static class SettlerArt{public const int Width=1,Height=1,FootX=1,FootY=1;public static int TallOf(LifeStage s){return 1;}public static UnityEngine.Color32[] Paint(Gender g,LifeStage s,int v,bool b){return null;}}
public static class GroundTiles{public const int Width=64;} public class WorldRenderer:UnityEngine.MonoBehaviour{public int objectSortingOrder;}
public static class IsoView{public static UnityEngine.Vector3 TileToWorld(float x,float y,float z=0){return new UnityEngine.Vector3();}public static UnityEngine.Vector3 TileCentre(int x,int y){return new UnityEngine.Vector3();}}
public static class DevView{public static bool ShowUnseen,Busy;} public static class Hud{public static bool HasMouse;} public class UIManager{public static UIManager Instance;public void ShowCharacterSheet(CharacterController2D c){}}
public class BrainController:UnityEngine.MonoBehaviour{public void Bind(Character c){}}
