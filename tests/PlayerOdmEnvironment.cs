namespace UnityEngine { public enum KeyCode { D,A,W,S,J,I,K,L,B,V,Semicolon } }
namespace AotWings
{
    internal static class Controls
    {
        internal static UnityEngine.KeyCode Hook=UnityEngine.KeyCode.J,Left=UnityEngine.KeyCode.I,Right=UnityEngine.KeyCode.K,
            Slash=UnityEngine.KeyCode.L,Supply=UnityEngine.KeyCode.Semicolon,Release=UnityEngine.KeyCode.B,Boost=UnityEngine.KeyCode.V;
        internal static bool Held(UnityEngine.KeyCode key){return false;}
        internal static bool Down(UnityEngine.KeyCode key){return false;}
        internal static string Label(UnityEngine.KeyCode key){return key.ToString();}
    }
}
