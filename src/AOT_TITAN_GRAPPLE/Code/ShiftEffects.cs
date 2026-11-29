using System.Collections.Generic;
using UnityEngine;

namespace AotWings
{
    // Disconnected fine arcs surround a brief central golden flash. The two
    // layers have separate opacity so the flash clears before the last arcs.
    internal static class ShiftEffects
    {
        private sealed class BurstState { internal Actor Actor; internal long Id; internal float At; }
        private static readonly List<BurstState> Bursts=new List<BurstState>();
        private const int Frames=12;
        private static readonly Sprite[] Aura=new Sprite[Frames];
        private static Sprite Core;
        private const float Duration=1.65f;

        internal static void Burst(Actor actor)
        {
            Bursts.RemoveAll(b=>b.Actor==actor);
            if(Bursts.Count>=12)Bursts.RemoveAt(0);
            Bursts.Add(new BurstState{Actor=actor,Id=actor.id,At=Main.SimulationTime});
        }
        internal static void Tick()
        {
            Bursts.RemoveAll(b=>b.Actor==null || !b.Actor.exists || b.Actor.id!=b.Id ||
                !b.Actor.isAlive() || !Shifters.IsForm(b.Actor) || Main.SimulationTime-b.At>=Duration);
        }
        internal static void Charge(Actor actor,float progress)
        {
            float energy=Mathf.Clamp01(progress);
            Shell(actor,.28f+energy*.62f,1.12f+energy*.3f,energy*energy*energy*.45f);
        }
        internal static void Draw()
        {
            foreach(BurstState b in Bursts)
            {
                if(!b.Actor.exists || b.Actor.id!=b.Id || !b.Actor.isAlive() || !Shifters.IsForm(b.Actor))continue;
                float t=Mathf.Clamp01((Main.SimulationTime-b.At)/Duration);
                float fade=1-Mathf.Clamp01((t-.3f)/.7f);
                float flash=(1-Mathf.Clamp01(t/.52f))*(.82f+.18f*Mathf.Abs(Mathf.Cos(t*42)));
                Shell(b.Actor,fade,1.45f+t*.12f,flash);
            }
        }
        private static void Shell(Actor actor,float alpha,float expansion,float flash)
        {
            Sprite pose=Motions.SpriteFor(actor);
            if(pose==null)return;
            Vector2 scale=new Vector2(Mathf.Abs(actor.current_scale.x),Mathf.Abs(actor.current_scale.y));
            Vector2 origin=actor.current_position+Vector2.up*actor.position_height;
            Vector2 center=origin+Vector2.Scale(pose.bounds.center,scale);
            Vector2 size=Vector2.Scale(pose.bounds.size,scale);
            if(flash>.01f)
            {
                if(Core==null)
                {
                    Sprite source=SpriteTextureLoader.getSprite("aot/effects/shift_core_flash");
                    if(source!=null)
                    {
                        Core=Sprite.Create(source.texture,source.rect,new Vector2(.5f,.5f),64);
                        Core.texture.filterMode=FilterMode.Point;
                    }
                }
                if(Core!=null)
                {
                    Vector2 coreScale=new Vector2(size.x*.88f/Core.bounds.size.x,size.y*.78f/Core.bounds.size.y);
                    EffectCanvas.Sprite(Core,center+Vector2.up*size.y*.04f,coreScale,new Color(1,1,1,flash));
                }
            }
            int frame=(Mathf.FloorToInt(Main.SimulationTime*12)+(int)(actor.id%Frames))%Frames;
            if(Aura[frame]==null)
            {
                Sprite source=SpriteTextureLoader.getSprite("aot/effects/shift_aura_"+frame);
                if(source==null)return;
                Aura[frame]=Sprite.Create(source.texture,source.rect,new Vector2(.5f,.5f),64);
                Aura[frame].texture.filterMode=FilterMode.Point;
            }
            Sprite aura=Aura[frame];
            Vector2 shellScale=new Vector2(Mathf.Max(.4f,size.x*expansion)/aura.bounds.size.x,
                Mathf.Max(.8f,size.y*1.28f)/aura.bounds.size.y);
            EffectCanvas.Sprite(aura,center,shellScale,new Color(1,1,1,alpha));
        }
        internal static void Clear(){Bursts.Clear();}
    }
}
