using System;
using UnityEngine;

namespace AotWings
{
    // Finite pixel debris submitted to the game's normal world sprite pool.
    // No persistent renderers or objects survive a blast or a world change.
    internal static class WallImpact
    {
        internal const int MaxBursts=6, RocksPerBurst=40, DustPerBurst=16;
        private sealed class Particle
        {
            internal Vector2 Origin,Velocity;
            internal float Age,Life,Size,Height,UpSpeed;
            internal int Art;
            internal bool Dust,Live;
        }
        private sealed class Burst
        {
            internal readonly Particle[] Particles=new Particle[RocksPerBurst+DustPerBurst];
            internal bool Live;
        }
        private static readonly Burst[] Bursts=new Burst[MaxBursts];
        private static readonly Sprite[] Rocks=new Sprite[3];
        private static Sprite dust;
        private static int nextSlot;
        internal static int TotalBursts {get;private set;}
        internal static int DrawnLastFrame {get;private set;}
        internal static int ActiveBursts
        {get{int n=0;foreach(Burst b in Bursts)if(b!=null && b.Live)n++;return n;}}
        internal static int ActiveRocks {get{return Count(false);}}
        internal static int ActiveDust {get{return Count(true);}}
        private static readonly Func<QuantumSpriteGroupSystem,QuantumSprite> Next=
            (Func<QuantumSpriteGroupSystem,QuantumSprite>)Delegate.CreateDelegate(typeof(Func<QuantumSpriteGroupSystem,QuantumSprite>),HarmonyLib.AccessTools.Method(typeof(QuantumSpriteGroupSystem),"getNext"));

        private static int Count(bool isDust)
        {
            int n=0;foreach(Burst b in Bursts)if(b!=null && b.Live)
                foreach(Particle p in b.Particles)if(p!=null && p.Live && p.Dust==isDust)n++;
            return n;
        }
        private static float Fraction(int n,int salt)
        {return ((n*43+salt*29)%103)/102f;}
        internal static void Emit(Vector2 impact,Vector2 direction,int removed)
        {
            if(removed<=0)return;
            Sounds.Play(Cue.Wall,impact);
            EnsureArt();
            if(direction.sqrMagnitude<0.01f)direction=Vector2.up;
            direction.Normalize();Vector2 side=new Vector2(-direction.y,direction.x);
            int slot=-1;for(int i=0;i<MaxBursts;i++)if(Bursts[i]==null || !Bursts[i].Live){slot=i;break;}
            if(slot<0)slot=nextSlot;nextSlot=(slot+1)%MaxBursts;
            Burst burst=Bursts[slot];if(burst==null)Bursts[slot]=burst=new Burst();
            Reset(burst);burst.Live=true;TotalBursts++;
            int rockCount=Mathf.Clamp(removed*2,12,RocksPerBurst);
            int dustCount=Mathf.Clamp(removed,6,DustPerBurst);
            for(int i=0;i<rockCount+dustCount;i++)
            {
                Particle p=burst.Particles[i];if(p==null)burst.Particles[i]=p=new Particle();
                p.Dust=i>=rockCount;p.Age=0;p.Live=true;p.Art=i%3;
                float across=(Fraction(i,1)-0.5f)*6;
                p.Origin=impact+side*across+direction*((Fraction(i,2)-0.5f)*1.5f);
                if(p.Dust)
                {
                    p.Life=2.5f;p.Size=0.8f+Fraction(i,3)*0.9f;
                    p.Velocity=direction*(0.7f+Fraction(i,4)*1.3f)+side*((Fraction(i,5)-0.5f)*1.8f);
                    p.Height=0.2f+Fraction(i,6)*0.6f;p.UpSpeed=0.5f+Fraction(i,7)*0.7f;
                }
                else
                {
                    p.Life=4;p.Size=0.22f+Fraction(i,3)*0.48f;
                    p.Velocity=direction*(3+Fraction(i,4)*5)+side*((Fraction(i,5)-0.5f)*7);
                    p.Height=0.3f+Fraction(i,6)*1.4f;p.UpSpeed=3+Fraction(i,7)*4;
                }
            }
        }

        internal static void GroundDust(Vector2 impact)
        {
            EnsureArt();
            int slot=-1;for(int i=0;i<MaxBursts;i++)if(Bursts[i]==null||!Bursts[i].Live){slot=i;break;}
            if(slot<0)slot=nextSlot;nextSlot=(slot+1)%MaxBursts;
            Burst burst=Bursts[slot];if(burst==null)Bursts[slot]=burst=new Burst();
            Reset(burst);burst.Live=true;TotalBursts++;
            // Loose dust only: this attack neither creates masonry shards nor
            // edits terrain, ignites fire, or damages a wall.
            for(int i=0;i<12;i++)
            {
                Particle p=burst.Particles[i];if(p==null)burst.Particles[i]=p=new Particle();
                float angle=i*Mathf.PI*2/12;
                Vector2 outward=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                p.Dust=p.Live=true;p.Age=0;p.Art=0;p.Life=1.15f;p.Size=.8f+Fraction(i,3)*.5f;
                p.Origin=impact+outward*.7f;p.Velocity=outward*(2+Fraction(i,4)*1.5f);
                p.Height=.15f;p.UpSpeed=.6f;
            }
        }

        private static void EnsureArt()
        {
            if(dust!=null)return;
            for(int variant=0;variant<3;variant++)
            {
                var texture=new Texture2D(8,8,TextureFormat.RGBA32,false);
                texture.name="aot_wall_shard_"+variant;texture.filterMode=FilterMode.Point;texture.wrapMode=TextureWrapMode.Clamp;
                for(int y=0;y<8;y++)for(int x=0;x<8;x++)
                {
                    bool inside=variant==0?x>=1 && x<=6 && y>=2 && y<=5 && x+y>3 && x+y<12:
                        variant==1?x>=2 && x<=5 && y>=1 && y<=6 && x+y>3 && x-y<4:
                        x>=1 && x<=6 && y>=1 && y<=6 && x+y>=4 && x+y<=10 && Mathf.Abs(x-y)<=3;
                    Color color=Color.clear;
                    if(inside)color=y>=4?new Color(.88f,.84f,.71f):y>=2?new Color(.72f,.69f,.59f):new Color(.48f,.47f,.41f);
                    texture.SetPixel(x,y,color);
                }
                texture.Apply(false,true);
                Rocks[variant]=Sprite.Create(texture,new Rect(0,0,8,8),new Vector2(.5f,.5f),8);
                Rocks[variant].name="aot_wall_shard_"+variant;
            }
            var plume=new Texture2D(16,16,TextureFormat.RGBA32,false);
            plume.name="aot_wall_dust";plume.filterMode=FilterMode.Point;plume.wrapMode=TextureWrapMode.Clamp;
            for(int y=0;y<16;y++)for(int x=0;x<16;x++)
            {
                bool inside=Disc(x,y,5,7,4) || Disc(x,y,10,7,4) || Disc(x,y,8,11,3);
                float tint=y>8?1:y>4?.9f:.78f;
                plume.SetPixel(x,y,inside?new Color(.78f*tint,.69f*tint,.52f*tint,1):Color.clear);
            }
            plume.Apply(false,true);dust=Sprite.Create(plume,new Rect(0,0,16,16),new Vector2(.5f,.5f),8);
            dust.name="aot_wall_dust";
        }
        private static bool Disc(int x,int y,int cx,int cy,int radius)
        {int dx=x-cx,dy=y-cy;return dx*dx+dy*dy<=radius*radius;}

        internal static void Tick(float dt)
        {
            if(dt<=0)return;
            foreach(Burst b in Bursts)
            {
                if(b==null || !b.Live)continue;
                bool live=false;
                foreach(Particle p in b.Particles)if(p!=null && p.Live)
                {p.Age+=dt;if(p.Age>=p.Life)p.Live=false;else live=true;}
                b.Live=live;
            }
        }
        internal static void Draw(QuantumSpriteAsset pool)
        {
            if(!Main.Playing || pool==null || dust==null)return;
            foreach(Burst b in Bursts)
            {
                if(b==null || !b.Live)continue;
                foreach(Particle p in b.Particles)
                {
                    if(p==null || !p.Live)continue;
                    float scale,alpha;Vector2 point;Pose(p,out point,out scale,out alpha);
                    QuantumSprite item=Next(pool.group_system);item.setSprite(p.Dust?dust:Rocks[p.Art]);
                    Vector3 position=new Vector3(point.x,point.y,0);
                    item.setPosOnly(ref position);item.setScale(scale,scale);
                    item.setSharedMat(LibraryMaterials.instance.mat_world_object);
                    SpriteRenderer renderer=item.GetComponent<SpriteRenderer>();
                    renderer.spriteSortPoint=SpriteSortPoint.Pivot;renderer.sortingOrder=25;
                    renderer.sortingLayerName="Objects";
                    renderer.color=new Color(1,1,1,Mathf.Clamp01(alpha));
                }
            }
        }
        // Called before the HUD's UI scaling matrix. The canvas projects world
        // dimensions once, keeping particles attached to the breach at any zoom.
        internal static void DrawGUI()
        {
            DrawnLastFrame=0;
            if(!Main.Playing || dust==null)return;
            foreach(Burst b in Bursts)
            {
                if(b==null || !b.Live)continue;
                foreach(Particle p in b.Particles)
                {
                    if(p==null || !p.Live)continue;
                    float scale,alpha;Vector2 point;Pose(p,out point,out scale,out alpha);
                    EffectCanvas.Sprite(p.Dust?dust:Rocks[p.Art],point,new Vector2(scale,scale),
                        new Color(1,1,1,Mathf.Clamp01(alpha)));
                    DrawnLastFrame++;
                }
            }
        }
        private static void Pose(Particle p,out Vector2 point,out float scale,out float alpha)
        {
            float age=p.Age;
            if(p.Dust)
            {
                point=p.Origin+p.Velocity*age+Vector2.up*(p.Height+p.UpSpeed*age);
                scale=p.Size*(.7f+age*.45f);
                alpha=Mathf.Clamp01((age+.08f)/.2f)*(1-age/p.Life)*.62f;
            }
            else
            {
                const float gravity=8;
                float land=(p.UpSpeed+Mathf.Sqrt(p.UpSpeed*p.UpSpeed+2*gravity*p.Height))/gravity;
                float airborne=Mathf.Min(age,land);
                float drift=airborne+Mathf.Min(Mathf.Max(0,age-land),.35f)*.2f;
                float altitude=Mathf.Max(0,p.Height+p.UpSpeed*airborne-.5f*gravity*airborne*airborne);
                point=p.Origin+p.Velocity*drift+Vector2.up*altitude;
                scale=p.Size;alpha=Mathf.Clamp01((p.Life-age)/1.1f);
            }
        }
        private static void Reset(Burst burst)
        {burst.Live=false;foreach(Particle p in burst.Particles)if(p!=null)p.Live=false;}
        internal static void Clear()
        {foreach(Burst b in Bursts)if(b!=null)Reset(b);nextSlot=0;DrawnLastFrame=0;}
    }
}
