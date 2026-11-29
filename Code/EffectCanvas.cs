using UnityEngine;

// ===== 在世界坐标上画临时贴图特效（烟、闪光、冲击）。 =====

namespace AotWings
{

    internal static class EffectCanvas
    {
        internal static bool Sprite(Sprite sprite,Vector2 position,Vector2 scale,Color tint)
        {
            Camera camera=Camera.main;
            if(sprite==null || camera==null || tint.a<=0)return false;
            Vector2 min=position+Vector2.Scale(sprite.bounds.min,scale);
            Vector2 max=position+Vector2.Scale(sprite.bounds.max,scale);
            Vector3 a=camera.WorldToScreenPoint(min),b=camera.WorldToScreenPoint(max);
            Rect rect=new Rect(Mathf.Min(a.x,b.x),Screen.height-Mathf.Max(a.y,b.y),Mathf.Abs(b.x-a.x),Mathf.Abs(b.y-a.y));
            if(rect.width<=0 || rect.height<=0 || rect.xMax<0 || rect.xMin>Screen.width || rect.yMax<0 || rect.yMin>Screen.height)return false;
            Rect source=sprite.textureRect;
            source=new Rect(source.x/sprite.texture.width,source.y/sprite.texture.height,source.width/sprite.texture.width,source.height/sprite.texture.height);
            Color old=GUI.color;GUI.color=tint;
            GUI.DrawTextureWithTexCoords(rect,sprite.texture,source,true);GUI.color=old;
            return true;
        }
    }
}
