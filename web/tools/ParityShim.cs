// Minimal UnityEngine stand-in so the original C# physics can run outside Unity for tools/parity.sh
namespace UnityEngine {
  using System;
  public class ScriptableObject {} public class HeaderAttribute:Attribute{public HeaderAttribute(string s){}} public class RangeAttribute:Attribute{public RangeAttribute(float a,float b){}}
  public class CreateAssetMenuAttribute:Attribute{public string fileName,menuName;public int order;}
  public struct Color{public Color(float r,float g,float b,float a){}}
  public struct Vector3 { public float x,y,z; public Vector3(float a,float b,float c){x=a;y=b;z=c;}
    public static Vector3 zero{get{return new Vector3();}} public static Vector3 up{get{return new Vector3(0,1,0);}} public static Vector3 down{get{return new Vector3(0,-1,0);}}
    public float sqrMagnitude{get{return x*x+y*y+z*z;}} public float magnitude{get{return (float)Math.Sqrt(sqrMagnitude);}}
    public Vector3 normalized{get{float m=magnitude;return m>1e-5f?this/m:zero;}}
    public static float Dot(Vector3 a,Vector3 b){return a.x*b.x+a.y*b.y+a.z*b.z;}
    public static Vector3 ClampMagnitude(Vector3 v,float m){return v.sqrMagnitude>m*m?v.normalized*m:v;}
    public static Vector3 operator+(Vector3 a,Vector3 b){return new Vector3(a.x+b.x,a.y+b.y,a.z+b.z);} public static Vector3 operator-(Vector3 a,Vector3 b){return new Vector3(a.x-b.x,a.y-b.y,a.z-b.z);}
    public static Vector3 operator-(Vector3 a){return new Vector3(-a.x,-a.y,-a.z);} public static Vector3 operator*(Vector3 a,float f){return new Vector3(a.x*f,a.y*f,a.z*f);} public static Vector3 operator*(float f,Vector3 a){return a*f;} public static Vector3 operator/(Vector3 a,float f){return a*(1f/f);} }
  public static class Mathf { public const float Deg2Rad=(float)(Math.PI/180); public static float Sqrt(float a){return (float)Math.Sqrt(a);} public static float Sin(float a){return (float)Math.Sin(a);} public static float Cos(float a){return (float)Math.Cos(a);} public static float Tan(float a){return (float)Math.Tan(a);}
    public static float Atan2(float a,float b){return (float)Math.Atan2(a,b);} public static float Exp(float a){return (float)Math.Exp(a);} public static float Pow(float a,float b){return (float)Math.Pow(a,b);} public static float Abs(float a){return Math.Abs(a);} public static float Min(float a,float b){return Math.Min(a,b);} public static int Min(int a,int b){return Math.Min(a,b);} public static float Max(float a,float b){return Math.Max(a,b);}
    public static float Clamp(float v,float a,float b){return v<a?a:v>b?b:v;} public static float Clamp01(float v){return Clamp(v,0,1);} public static float Lerp(float a,float b,float t){return a+(b-a)*Clamp01(t);} public static float InverseLerp(float a,float b,float v){return Clamp01((v-a)/(b-a));} public static float Sign(float a){return a>=0?1:-1;} public static int CeilToInt(float a){return (int)Math.Ceiling(a);} }
}
