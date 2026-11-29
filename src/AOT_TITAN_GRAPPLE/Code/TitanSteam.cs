using HarmonyLib;
using UnityEngine;

namespace AotWings
{
    // Match native world rendering: Objects sorting layer, z=0 and the game's
    // world-object material. Default-layer standalone sprites hide under terrain.
    internal static class TitanSteam
    {
        internal const int MaxClouds=12,PuffsPerCloud=24;
        private sealed class Puff
        {
            internal Vector2 Origin;
            internal float Age,Life,Size,Drift,Rise;
            internal bool Live;
        }
        private sealed class Cloud
        {
            internal readonly Puff[] Puffs=new Puff[PuffsPerCloud];
            internal Vector2 Origin;
            internal float Width,Height,Age,NextEmission,EmissionDuration,PuffLife;
            internal int Sequence;
            internal bool Live,Departure;
            internal bool BodyRemovalRequested;
            internal Actor Body;
            internal long BodyId;
            internal Sprite Pose;
            internal Vector2 Scale;
        }
        private static readonly Cloud[] Clouds=new Cloud[MaxClouds];
        private static Sprite art;
        private static int nextSlot;
        internal static int TotalBursts {get;private set;}
        internal static int Departures {get;private set;}
        internal static int DrawnLastFrame {get;private set;}
        internal static int ActiveClouds
        {get{int n=0;foreach(Cloud c in Clouds)if(c!=null && c.Live)n++;return n;}}
        internal static int ActivePuffs
        {get{int n=0;foreach(Cloud c in Clouds)if(c!=null)foreach(Puff p in c.Puffs)if(p!=null && p.Live)n++;return n;}}
        internal static bool ShouldEmit(bool titan,bool alive,bool destroy,bool countDeath,AttackType type)
        {return titan && alive && !destroy && countDeath && type!=AttackType.None && type!=AttackType.Metamorphosis;}
        internal static void OnDeath(Actor actor,bool destroy,bool countDeath,AttackType type)
        {
            if(!Main.Playing || !ShouldEmit(Titans.IsTitan(actor),actor!=null && actor.isAlive(),destroy,countDeath,type))return;
            StartBody(actor,false);Main.LogInfo("AOT_STEAM death id="+actor.id);
        }
        internal static void Departure(Actor actor)
        {StartBody(actor,true);Departures++;Main.LogInfo("AOT_STEAM departure id="+actor.id);}
        internal static void Shed(Actor actor)
        {
            Vector2 size=Motions.ModelSize(actor);
            Cloud cloud=Create(actor.current_position,Mathf.Max(2,size.x),Mathf.Max(3,size.y));
            cloud.Pose=Motions.SpriteFor(actor);cloud.Departure=true;
            cloud.Scale=new Vector2(Mathf.Abs(actor.current_scale.x),Mathf.Abs(actor.current_scale.y));
            // Keep Body null: the original living human must never be hidden,
            // queued for corpse removal or destroyed with the visual shell.
        }
        private static void StartBody(Actor actor,bool departure)
        {
            Sounds.Play(Cue.Steam,actor.current_position);
            Vector2 size=Motions.ModelSize(actor);
            Cloud cloud=Create(actor.current_position,Mathf.Max(2,size.x),Mathf.Max(3,size.y));
            cloud.Body=actor;cloud.BodyId=actor.id;cloud.Departure=departure;
            cloud.Pose=Motions.SpriteFor(actor);
            cloud.Scale=new Vector2(Mathf.Abs(actor.current_scale.x),Mathf.Abs(actor.current_scale.y));
        }
        internal static bool HidesNative(Actor actor)
        {
            foreach(Cloud c in Clouds)if(c!=null && c.Live && c.Body==actor && c.BodyId==actor.id)return true;
            return false;
        }
        internal static void Emit(Vector2 origin,float width,float height){Create(origin,width,height);}
        // Short living-combat clouds clear with the attack telegraph; corpse
        // evaporation retains its longer emission and body cleanup lifecycle.
        internal static void CombatBurst(Vector2 origin,float width,float height)
        {Create(origin,width,height,.3f,.75f);}
        private static Cloud Create(Vector2 origin,float width,float height,float duration=6,float puffLife=2.7f)
        {
            EnsureArt();int slot=-1;
            for(int i=0;i<MaxClouds;i++)if(Clouds[i]==null || !Clouds[i].Live){slot=i;break;}
            if(slot<0)slot=nextSlot;
            nextSlot=(slot+1)%MaxClouds;
            Cloud cloud=Clouds[slot];if(cloud==null)Clouds[slot]=cloud=new Cloud();
            Reset(cloud);cloud.Origin=origin;cloud.Width=Mathf.Clamp(width,2,20);cloud.Height=Mathf.Clamp(height,3,24);
            cloud.EmissionDuration=duration;cloud.PuffLife=puffLife;
            cloud.Live=true;TotalBursts++;
            for(int i=0;i<8;i++)AddPuff(cloud);
            cloud.NextEmission=.16f;return cloud;
        }
        private static void EnsureArt()
        {
            if(art!=null)return;
            var texture=new Texture2D(16,16,TextureFormat.RGBA32,false);
            texture.name="aot_dense_steam_pixels";texture.filterMode=FilterMode.Point;texture.wrapMode=TextureWrapMode.Clamp;
            for(int y=0;y<16;y++)for(int x=0;x<16;x++)
            {
                bool body=Disc(x,y,5,6,4)||Disc(x,y,10,7,4)||Disc(x,y,8,11,3);
                float shade=y<5?.77f:y<8?.89f:1;
                texture.SetPixel(x,y,body?new Color(shade,shade,shade,1):Color.clear);
            }
            texture.Apply(false,true);art=Sprite.Create(texture,new Rect(0,0,16,16),new Vector2(.5f,.5f),8);
            art.name="aot_dense_steam";
        }
        private static bool Disc(int x,int y,int cx,int cy,int radius)
        {int dx=x-cx,dy=y-cy;return dx*dx+dy*dy<=radius*radius;}
        private static float Fraction(int n,int salt){return ((n*37+salt*53)%101)/100f;}
        private static void AddPuff(Cloud cloud)
        {
            int seq=cloud.Sequence++,slot=seq%PuffsPerCloud;
            Puff puff=cloud.Puffs[slot];if(puff==null)cloud.Puffs[slot]=puff=new Puff();
            puff.Origin=cloud.Origin+new Vector2((Fraction(seq,1)-.5f)*cloud.Width*.7f,cloud.Height*(.08f+Fraction(seq,2)*.55f));
            puff.Age=0;puff.Life=cloud.PuffLife*(1+Fraction(seq,3)*.2222f);
            puff.Size=Mathf.Max(.8f,cloud.Width*(.23f+Fraction(seq,4)*.13f));
            puff.Drift=(Fraction(seq,5)-.5f)*.9f;puff.Rise=.7f+cloud.Height*.07f;puff.Live=true;
        }
        internal static void Tick(float dt)
        {
            if(dt<=0)return;
            foreach(Cloud cloud in Clouds)
            {
                if(cloud==null || !cloud.Live)continue;
                cloud.Age+=dt;
                float duration=cloud.Departure?4.5f:cloud.EmissionDuration;
                while(cloud.Age>=cloud.NextEmission && cloud.NextEmission<duration)
                {AddPuff(cloud);cloud.NextEmission+=.16f;}
                bool any=false;
                foreach(Puff puff in cloud.Puffs)
                {
                    if(puff==null || !puff.Live)continue;
                    puff.Age+=dt;if(puff.Age>=puff.Life)puff.Live=false;else any=true;
                }
                // Remove the original corpse before the visual cloud expires.
                if(cloud.Age>=4 && !cloud.BodyRemovalRequested && cloud.Body!=null)
                {
                    cloud.BodyRemovalRequested=true;
                    Actor corpse=cloud.Body;
                    if(corpse.exists && corpse.asset!=null && corpse.batch!=null && corpse.id==cloud.BodyId && !corpse.isAlive())
                        RemoveBodyOnce(corpse);
                    cloud.Body=null;
                }
                if(cloud.Age>=duration && !any)cloud.Live=false;
            }
        }
        internal static void Draw(QuantumSpriteAsset pool)
        {
            DrawnLastFrame=0;
            foreach(Cloud cloud in Clouds)
            {
                if(cloud==null || !cloud.Live)continue;
                if(cloud.Pose!=null && cloud.Age<3.2f)
                {
                    Sprite pose=cloud.Departure?cloud.Pose:Motions.DeathPose(cloud.Body,cloud.Age);
                    if(pose==null)pose=cloud.Pose;
                    float alpha=1-Mathf.Clamp01((cloud.Age-.45f)/2.6f);
                    DrawSprite(pool,pose,cloud.Origin,cloud.Scale,alpha,12);
                }
                foreach(Puff puff in cloud.Puffs)
                {
                    if(puff==null || !puff.Live)continue;
                    float t=puff.Age/puff.Life;
                    Vector2 pos=puff.Origin+new Vector2(puff.Drift*puff.Age+Mathf.Sin(puff.Age*2.2f+puff.Origin.x)*.13f,puff.Rise*puff.Age);
                    float size=puff.Size*(.7f+t*.7f);
                    float alpha=Mathf.Clamp01((puff.Age+.15f)/.25f)*Mathf.Pow(1-t,.65f)*.9f;
                    DrawSprite(pool,art,pos,new Vector2(size,size),alpha,25);
                }
            }
        }
        internal static void DrawGUI(){Draw(null);}
        internal static void RemoveBodyOnce(Actor actor)
        {
            if(actor==null || !actor.exists || actor.asset==null || actor.batch==null)return;
            // Never queue an actor again after native batch removal. It keeps
            // exists=true until delayed pool disposal, across queue flushes.
            object pending=AccessTools.Field(typeof(SimSystemManager<Actor,ActorData>),"_to_destroy_objects").GetValue(World.world.units);
            if(((System.Collections.Generic.HashSet<Actor>)pending).Contains(actor))return;
            actor.dieAndDestroy(AttackType.None);
        }
        private static void DrawSprite(QuantumSpriteAsset pool,Sprite sprite,Vector2 position,Vector2 scale,float alpha,int order)
        {
            if(pool==null)
            {if(EffectCanvas.Sprite(sprite,position,scale,new Color(1,1,1,alpha)))DrawnLastFrame++;return;}
            QuantumSprite item=Next(pool.group_system);item.setSprite(sprite);
            Vector3 p=new Vector3(position.x,position.y,0);item.setPosOnly(ref p);item.setScale(scale.x,scale.y);
            item.setSharedMat(LibraryMaterials.instance.mat_world_object);
            Color color=new Color(1,1,1,alpha);item.setColor(ref color);
            SpriteRenderer renderer=item.GetComponent<SpriteRenderer>();
            renderer.sortingLayerName="Objects";renderer.sortingOrder=order;DrawnLastFrame++;
        }
        private static readonly System.Func<QuantumSpriteGroupSystem,QuantumSprite> Next=
            (System.Func<QuantumSpriteGroupSystem,QuantumSprite>)System.Delegate.CreateDelegate(typeof(System.Func<QuantumSpriteGroupSystem,QuantumSprite>),AccessTools.Method(typeof(QuantumSpriteGroupSystem),"getNext"));
        private static void Reset(Cloud cloud)
        {
            cloud.Live=false;cloud.Age=cloud.NextEmission=0;cloud.Sequence=0;cloud.Body=null;cloud.Pose=null;cloud.Departure=false;cloud.BodyRemovalRequested=false;
            foreach(Puff puff in cloud.Puffs)if(puff!=null)puff.Live=false;
        }
        internal static void Clear(){foreach(Cloud cloud in Clouds)if(cloud!=null)Reset(cloud);nextSlot=0;DrawnLastFrame=0;}
    }
    [HarmonyPatch(typeof(Actor),"die")]
    internal static class TitanDeathSteamPatch
    {
        private static void Prefix(Actor __instance,bool pDestroy,AttackType pType,bool pCountDeath)
        {TitanSteam.OnDeath(__instance,pDestroy,pCountDeath,pType);}
    }
}
