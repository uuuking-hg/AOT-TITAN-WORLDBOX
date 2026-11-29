using UnityEngine;

namespace AotWings
{
    internal static partial class Titans
    {
        internal static bool Reacting(TitanState s)
        { return s.ReactionUntil>Main.SimulationTime; }
        internal static bool Downed(TitanState s)
        { return s!=null&&s.KnockedDown&&Reacting(s); }
        internal static void NoteDownHit(TitanState s,float loss)
        {
            if(!Downed(s)||loss<=0||Main.SimulationTime-s.DownHitAt<.32f)return;
            // A visual pain response only: health already changed in getHit.
            // Do not restart falling, recovery, poise or the knockdown cooldown.
            s.DownHitAt=Main.SimulationTime;
        }
        internal static float PoiseRatio(TitanState s)
        { return Mathf.Clamp01(s.Poise/(s.Colossal?2.2f:s.Armored?1.6f:1)); }
        internal static string ReactionLabel(TitanState s)
        {
            if(!Reacting(s))return "";
            if(!s.KnockedDown)return "踉跄失衡";
            float remaining=s.ReactionUntil-Main.SimulationTime;
            return remaining<.85f?"撑地起身":Main.SimulationTime-s.DownHitAt<.32f?
                "倒地受击 · 可继续追击":s.Colossal?"跪地挣扎":"倒地挣扎 · 后颈暴露";
        }
        internal static string ReactionAction(TitanState s,out int frame)
        {
            float now=Main.SimulationTime,age=now-s.ReactionStartedAt;
            if(!s.KnockedDown)
            { frame=Mathf.Clamp(Mathf.RoundToInt(age/.65f*15),0,15);return "soft_stagger"; }
            float fall=s.Colossal?.65f:.5f,rise=.85f;
            if(age<fall)
            {frame=Mathf.Clamp(Mathf.RoundToInt(age/fall*23),0,23);return s.Colossal?"soft_kneelfall":"soft_fall";}
            if(now<s.ReactionUntil-rise)
            {
                // Fit complete struggle cycles into the held-down interval,
                // ending in the planted pose used by the first get-up frame.
                float hold=Mathf.Max(.01f,s.ReactionUntil-rise-s.ReactionStartedAt-fall);
                int cycles=Mathf.Max(1,Mathf.FloorToInt(hold/.9f));
                float cycle=Mathf.Clamp01((age-fall)/hold)*cycles;
                int phase=Mathf.Clamp(Mathf.RoundToInt((cycle-Mathf.Floor(cycle))*23),0,23);
                float hitAge=now-s.DownHitAt;
                if(hitAge>=0&&hitAge<.32f)
                {
                    // Pain is baked OVER the current pose, with zero weight
                    // at both ends. The struggle phase never restarts on a hit.
                    float envelope=Mathf.Sin(hitAge/.32f*Mathf.PI);
                    envelope*=Mathf.Clamp01((s.ReactionUntil-rise-now)/.12f);
                    frame=Mathf.Clamp(Mathf.RoundToInt(envelope*envelope*3),0,3);
                    return (s.Colossal?"soft_kneel_hit_":"soft_hit_")+phase;
                }
                frame=phase;
                return s.Colossal?"soft_kneelstruggle":"soft_struggle";
            }
            frame=Mathf.Clamp(Mathf.RoundToInt((1-(s.ReactionUntil-now)/rise)*27),0,27);
            return s.Colossal?"soft_kneelrise":"soft_rise";
        }
        internal static void ImpactReaction(TitanState s,Actor attacker,float loss,bool cannon=false)
        {
            float now=Main.SimulationTime;
            if(!Valid(s)||!s.Actor.hasHealth()||loss<=0||Reacting(s)||now<s.DownReadyAt||now-s.PoiseHitAt<.18f)return;
            bool fist=Shifters.IsForm(attacker),sword=IsScout(attacker);
            if(!cannon&&!fist&&!sword&&!Hostile(attacker))return;
            float ratio=loss/Mathf.Max(1,s.Actor.getMaxHealth());
            // Only a real post-mitigation wound contributes. Tiny body cuts
            // cannot stun-lock a giant; faster nape cuts reward surviving hits.
            float gain=cannon?.65f+ratio*2:fist?.28f+ratio*3:
                sword?(ratio>=.008f?.14f+ratio*2:0):.3f+ratio*2;
            TitanState source=StateOf(attacker);
            if(fist&&source!=null&&(source.Move==TitanMove.Uppercut||source.Move==TitanMove.Hook))gain+=.16f;
            if(gain<=0)return;
            s.PoiseHitAt=now;s.Poise+=Mathf.Min(cannon?.95f:.7f,gain);
            float threshold=s.Colossal?2.2f:s.Armored?1.6f:1;
            // An active steam cast is braced. Pressure can be retained, but
            // it does not cancel the health-costing pulses halfway through.
            if(s.SteamUntil>now){s.Poise=Mathf.Min(s.Poise,threshold*.9f);return;}
            bool down=s.Poise>=threshold;
            if(!down && (now<s.RecoilReadyAt||s.Poise<threshold*.55f||
                s.Armored||s.Colossal||s.RushUntil>0||s.RushWindupUntil>0))return;
            InterruptForReaction(s);
            s.KnockedDown=down;s.ReactionStartedAt=now;s.DownHitAt=-100;
            s.ReactionUntil=now+(down?(s.Colossal?3.1f:s.Armored?2.45f:2.8f):.65f);
            s.ReactionTravel=0;
            Vector2 away=attacker==null?-s.Facing:s.Actor.current_position-attacker.current_position;
            s.ReactionDirection=away.sqrMagnitude>.01f?away.normalized:-s.Facing;
            s.NextHunt=Mathf.Max(s.NextHunt,s.ReactionUntil);
            s.ExposedUntil=Mathf.Max(s.ExposedUntil,s.ReactionUntil);
            s.RecoilReadyAt=now+6;
            if(down){s.Poise=0;s.DownReadyAt=s.ReactionUntil+(s.Colossal?22:s.Armored?16:11);}
            Sounds.Play(Cue.Hit,s.Actor.current_position);
            Main.LogInfo("AOT_REACTION id="+s.Id+" knocked_down="+down+" cannon="+cannon);
        }
        private static void InterruptForReaction(TitanState s)
        {
            TitanGrab.Release(s);CancelFootwork(s);CancelPounce(s);ClearCombo(s);
            ResetFlow(s);
            s.ComboStep=0;s.SwingAnimation=null;
            s.AttackAt=s.RushUntil=s.RushWindupUntil=s.KickAt=s.ColossalMeleeAt=0;
            s.SwingSamples.Clear();s.SwingVictims.Clear();s.Defense=TitanDefense.None;
            float now=Main.SimulationTime;
            // Interrupting preparation still consumes the ability cooldown.
            if(s.SteamWindupUntil>0)
            {s.SteamWindupUntil=0;s.SteamReadyAt=Mathf.Max(s.SteamReadyAt,now+Colossal.SteamCooldown);}
            s.PounceReadyAt=Mathf.Max(s.PounceReadyAt,now+6);
            s.RushReadyAt=Mathf.Max(s.RushReadyAt,now+6);
            s.KickReadyAt=Mathf.Max(s.KickReadyAt,now+8);
            s.ColossalMeleeReadyAt=Mathf.Max(s.ColossalMeleeReadyAt,now+5);
            s.Actor.stopMovement();s.Actor.clearAttackTarget();GroundTitan(s.Actor);
        }
        internal static bool TickReaction(TitanState s,float dt)
        {
            float now=Main.SimulationTime;
            if(now-s.PoiseHitAt>3.5f)s.Poise=Mathf.Max(0,s.Poise-Mathf.Max(0,dt)*.07f);
            if(s.ReactionUntil<=0)return false;
            if(now>=s.ReactionUntil)
            {s.ReactionUntil=0;s.KnockedDown=false;return false;}
            s.Actor.stopMovement();s.Actor.clearAttackTarget();s.Running=false;
            float age=now-s.ReactionStartedAt;
            float progress=Mathf.Clamp01(age/(s.KnockedDown?.5f:.3f));
            float distance=s.Colossal?.25f:s.Armored?.45f:s.KnockedDown?1.1f:.6f;
            float allowed=Mathf.SmoothStep(0,1,progress)*distance;
            if(allowed>s.ReactionTravel)Advance(s,s.ReactionDirection,allowed-s.ReactionTravel);
            s.ReactionTravel=allowed;
            return true;
        }
    }
}
