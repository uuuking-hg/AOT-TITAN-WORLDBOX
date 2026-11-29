using UnityEngine;

// ===== 战役地图上的地区标注与选中态。 =====

namespace AotWings
{

    internal static class CampaignMap
    {
        private static readonly string[] Images={"farm","workshop","refinery","academy","hospital","outpost","flag"};
        private static readonly Sprite[] Art=new Sprite[7];
        private static readonly Vector2[] Offsets={new Vector2(-7,-5),new Vector2(0,-7),new Vector2(7,-5),new Vector2(-5,4),new Vector2(5,4)};
        private static Font font;
        private static GUIStyle label;
        private static Texture2D pixel;
        private static readonly Color Gold=new Color(.94f,.78f,.36f);
        internal static void Draw()
        {
            if(!Campaign.Enabled || Event.current.type!=EventType.Repaint || Camera.main==null)return;
            EnsureArt();
            Camera camera=Camera.main;
            float zoom=camera.orthographicSize;
            bool confirmed = SiegeEvents.Confirmed;
            if (confirmed || SiegeEvents.Preparing)
            {
                Marker(SiegeEvents.Target, confirmed ? new Color(.95f,.30f,.20f) : Gold, confirmed);
                Label(SiegeEvents.Target + Vector2.up * 4, SiegeEvents.Report, Gold);
                Vector2 refuge = SiegeEvacuation.Refuge(SiegeEvents.FrontRing);
                Marker(refuge,new Color(.54f,.78f,.55f),false);
            }
            for(int i=0;i<5;i++)
            {
                Building building=CampaignBuildings.Get(i);if(building==null)continue;
                Vector2 p=building.current_position;
                if(zoom>105)Marker(p,new Color(.60f,.76f,.60f),false);
                else
                {
                    if(zoom<58)Label(p+Vector2.up*3.2f,CampaignModel.FacilityName(i)+" "+Campaign.Data.Facilities[i]+"级",new Color(.93f,.91f,.77f));
                }
            }
            Building headquarters = CampaignBuildings.SurveyHeadquarters();
            if (headquarters != null)
            {
                Vector2 point = headquarters.current_position;
                if (zoom > 105) Marker(point, Gold, false);
                else if (zoom < 68) Label(point + Vector2.up * 5, "调查兵团总部", Gold);
            }
            for(int i=0;i<8;i++)
            {
                if(!Campaign.Save.Available[i])continue;
                bool current=Campaign.MissionActive && Campaign.Data.MissionRegion==i;
                int stage=Campaign.Data.Regions[i];
                if(stage==0 && !current)continue;
                Vector2 p=new Vector2(Campaign.Save.RegionX[i],Campaign.Save.RegionY[i]);
                Color color=current?Gold:stage>=3?new Color(.64f,.90f,.72f):new Color(.82f,.87f,.76f);
                if(zoom>95)Marker(p,color,current);
                else
                {
                    if(stage<3)DrawGround(Art[6],p,2.5f,color);
                    if(current)Marker(p+Vector2.up*3.8f,Gold,true);
                }
                if(current || zoom<62)
                    Label(p+Vector2.up*(zoom>95?1:4.7f),CampaignModel.RegionName(i)+(current?" · "+CampaignModel.MissionName(Campaign.Data.MissionKind):stage>=3?" · 据点":stage==2?" · 已清理":" · 已调查"),color);
            }
        }
        private static void EnsureArt()
        {
            for(int i=0;i<Art.Length;i++)if(Art[i]==null)Art[i]=SpriteTextureLoader.getSprite("aot/campaign/"+Images[i]);
            if(label!=null)return;
            font=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei","SimHei","Arial"},14);
            label=new GUIStyle(GUI.skin.label){font=font,fontSize=14,alignment=TextAnchor.MiddleCenter,richText=false,wordWrap=false};
            pixel=new Texture2D(1,1);pixel.SetPixel(0,0,Color.white);pixel.Apply();
        }
        private static bool Ground(Vector2 p)
        {
            WorldTile tile=World.world.GetTile(Mathf.FloorToInt(p.x),Mathf.FloorToInt(p.y));
            return Titans.Land(tile) && !tile.isOnFire() && tile.building==null;
        }
        private static Vector2 FindGround(Vector2 desired)
        {
            if(Ground(desired))return desired;
            for(int radius=1;radius<=3;radius++)for(int x=-radius;x<=radius;x++)for(int y=-radius;y<=radius;y++)
            {
                if(Mathf.Abs(x)!=radius && Mathf.Abs(y)!=radius)continue;
                Vector2 p=desired+new Vector2(x,y);
                if(Ground(p))return p;
            }
            return new Vector2(-1,-1);
        }
        private static void DrawGround(Sprite sprite,Vector2 ground,float width,Color color)
        {
            if(sprite==null || sprite.bounds.size.x<=0)return;
            float scale=width/sprite.bounds.size.x;
            Vector2 origin=ground-new Vector2(sprite.bounds.center.x*scale,sprite.bounds.min.y*scale);
            EffectCanvas.Sprite(sprite,origin,new Vector2(scale,scale),color);
        }
        private static bool ScreenPoint(Vector2 world,out Vector2 screen)
        {
            Vector3 p=Camera.main.WorldToScreenPoint(world);screen=new Vector2(p.x,Screen.height-p.y);
            return p.z>=0 && p.x>=0 && p.x<=Screen.width && p.y>=0 && p.y<=Screen.height;
        }
        private static void Marker(Vector2 world,Color color,bool selected)
        {
            Vector2 p;if(!ScreenPoint(world,out p))return;
            float ui=Mathf.Clamp(Screen.height/1080f,1,2),size=(selected?8:5)*ui;
            Color before=GUI.color;
            GUI.color=new Color(.10f,.14f,.10f,.9f);GUI.DrawTexture(new Rect(p.x-size-2,p.y-size-2,size*2+4,size*2+4),pixel);
            GUI.color=color;GUI.DrawTexture(new Rect(p.x-size,p.y-size,size*2,size*2),pixel);
            if(selected){GUI.color=new Color(.2f,.25f,.17f);GUI.DrawTexture(new Rect(p.x-size*.45f,p.y-size*.45f,size*.9f,size*.9f),pixel);}
            GUI.color=before;
        }
        private static void Label(Vector2 world,string text,Color color)
        {
            Vector2 p;if(!ScreenPoint(world,out p))return;
            float ui=Mathf.Clamp(Screen.height/1080f,1,2);
            label.fontSize=Mathf.RoundToInt(12*ui);
            Vector2 size=label.CalcSize(new GUIContent(text));
            Rect rect=new Rect(p.x-size.x*.5f-5,p.y-size.y-3,size.x+10,size.y+4);
            Color before=GUI.color;GUI.color=new Color(.08f,.12f,.09f,.80f);GUI.DrawTexture(rect,pixel);GUI.color=before;
            label.normal.textColor=color;GUI.Label(rect,text,label);
        }
    }
}
