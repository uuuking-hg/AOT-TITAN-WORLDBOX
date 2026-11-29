using System;
using System.IO;
using FMOD;
using FMODUnity;
using UnityEngine;

// ===== 音效播放。全部走原生 FMOD，不自己解码。 =====

namespace AotWings
{
    internal enum Cue { Hook, Reel, Release, Slash, Hit, Nape, Step, Wall, Steam, Gas, Cannon, CannonImpact, Transform, TitanSwing, TitanImpact, HeavyStep, SteamCharge, SteamJet, Warning, Flare }

    internal static class Sounds
    {
        private const int VoiceLimit = 16;
        internal const int CustomClipCount = 41;
        private const string CannonEvent = "event:/SFX/EXPLOSIONS/ExplosionSmall";

        private sealed class Effect
        {
            internal readonly string Name;
            internal readonly Sound[] Clips;
            internal readonly float Interval, Level;
            internal readonly int Priority;
            internal float Last = -100;
            internal int PreviousClip = -1;

            internal Effect(string name, int variations, float interval, float level, int priority)
            {
                Name = name;
                Clips = new Sound[variations];
                Interval = interval;
                Level = level;
                Priority = priority;
            }
        }

        private static readonly Effect[] Effects =
        {
            new Effect("hook",         3, .065f, .71f, 2),
            new Effect("reel",         3, .32f,  .28f, 0),
            new Effect("release",      2, .09f,  .45f, 1),
            new Effect("slash",        3, .065f, .57f, 1),
            new Effect("hit",          3, .075f, .59f, 2),
            new Effect("nape",         3, .12f,  .86f, 3),
            new Effect("step",         3, .19f,  .43f, 0),
            new Effect("wall",         2, .45f,  .96f, 4),
            new Effect("steam",        2, .38f,  .47f, 1),
            new Effect("gas",          3, .36f,  .40f, 0),
            new Effect("cannon",       0, .13f,  .81f, 3),
            new Effect("cannon_impact",0, .10f,  .91f, 3),
            new Effect("transform",    1, .35f, 1.00f, 5),
            new Effect("titan_swing",  3, .12f,  .57f, 1),
            new Effect("titan_impact", 3, .10f,  .76f, 2),
            new Effect("heavy_step",   3, .23f,  .74f, 2),
            new Effect("steam_charge", 1, .48f,  .79f, 3),
            new Effect("steam_jet",    1, .66f,  .83f, 4),
            new Effect("warning",      1,   3f,  .62f, 4),
            new Effect("flare",        1, .09f,  .82f, 3),
        };

        private static readonly System.Random Variations = new System.Random();
        private static readonly Channel[] Voices = new Channel[VoiceLimit];
        private static readonly float[] Levels = new float[VoiceLimit];
        private static readonly float[] Started = new float[VoiceLimit];
        private static readonly int[] Priorities = new int[VoiceLimit];
        private static readonly Cue[] PlayingCue = new Cue[VoiceLimit];
        private static readonly Vector2[] Positions = new Vector2[VoiceLimit];
        private static float foregroundUntil, backgroundGain = 1;
        private static readonly int[] Counts = new int[Effects.Length];
        private static readonly FMOD.Studio.EventInstance[] NativeVoices = new FMOD.Studio.EventInstance[6];
        private static readonly float[] NativeGains = new float[6];
        private static float nextNativeError;
        internal static string Status
        {
            get
            {
                string result="FMOD loaded="+Loaded+" played="+Played+" errors="+Errors;
                for(int i=0;i<Effects.Length;i++)result+=" "+Effects[i].Name+"="+Counts[i];
                return result;
            }
        }
        internal static int Loaded { get; private set; }
        internal static int Played { get; private set; }
        internal static int Errors { get; private set; }
        private static bool initialized;

        internal static void Init()
        {
            if (initialized) return;
            initialized = true;
            try
            {
                for (int i = 0; i < Effects.Length; i++)
                {
                    Effect effect = Effects[i];
                    for (int variant = 0; variant < effect.Clips.Length; variant++)
                    {
                        string suffix = variant == 0 ? "" : "_" + (variant + 1);
                        string extension = i == (int)Cue.Transform ? ".mp3" : ".wav";
                        string path = Path.Combine(Main.Folder, "GameResources/aot/audio", effect.Name + suffix + extension);
                        RESULT result = RuntimeManager.CoreSystem.createSound(path, MODE._2D | MODE.CREATESAMPLE,
                            out effect.Clips[variant]);
                        if (result == RESULT.OK) Loaded++;
                        else { Errors++; Main.LogWarning("AOT audio " + effect.Name + suffix + ": " + result); }
                    }
                }
                Main.LogInfo("AOT_AUDIO loaded="+Loaded+"/"+CustomClipCount+" voices="+VoiceLimit+" cannon=native grenade ExplosionSmall");
            }
            catch(Exception ex) { Errors++; Main.LogWarning("AOT audio unavailable: "+ex.Message); }
        }

        private static float Volume()
        {
            if (!Main.Options.EnableSoundEffects || !MusicBox.sounds_on) return 0;
            return Main.Options.SoundVolume * Mathf.Clamp01(PlayerConfig.getIntValue("volume_master_sound")/100f)
                * Mathf.Clamp01(PlayerConfig.getIntValue("volume_sound_effects")/100f);
        }

        private static float SpatialGain(Camera camera, Cue cue, Vector2 position, out float pan)
        {
            pan = 0;
            if (cue == Cue.Warning) return 1;
            if (camera == null) return 0;
            Vector3 viewport = camera.WorldToViewportPoint(new Vector3(position.x, position.y, 0));
            if (viewport.z < 0) return 0;
            float edge = Mathf.Max(Mathf.Abs(viewport.x - .5f), Mathf.Abs(viewport.y - .5f));
            bool flare = cue == Cue.Flare;
            float limit = cue == Cue.Wall || cue == Cue.SteamJet ? .84f : flare ? .76f : .63f;
            float fullGainEdge = flare ? .38f : .19f;
            float falloff = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(fullGainEdge, limit, edge));
            float zoom = Mathf.Clamp(37f / Mathf.Max(24f, camera.orthographicSize), flare ? .48f : .11f, 1);
            pan = Mathf.Clamp((viewport.x - .5f) * 1.5f, -.78f, .78f);
            return falloff * zoom;
        }

        internal static void Play(Cue cue, Vector2 position)
        {
            if (!Main.Playing || Main.Paused || Main.Typing || !Application.isFocused) return;
            float volume = Volume();
            if (volume <= 0) return;
            Effect effect = Effects[(int)cue];
            float now = Time.unscaledTime;
            if (now - effect.Last < effect.Interval) return;

            if (effect.Clips.Length == 0)
            {
                WorldTile tile = Ramparts.TileAt(position);
                if (tile == null || tile.zone == null || !tile.zone.visible ||
                    SpatialGain(Camera.main, cue, position, out _) <= .015f) return;
                effect.Last = now;
                PlayGrenade(position, (int)cue);
                return;
            }

            Camera camera = Camera.main;
            float gain = SpatialGain(camera, cue, position, out float pan) * effect.Level;
            if (gain < .015f) return;
            Init();

            bool avoidRepeat = effect.Clips.Length > 1 && effect.PreviousClip >= 0;
            int variant = Variations.Next(effect.Clips.Length - (avoidRepeat ? 1 : 0));
            if (avoidRepeat && variant >= effect.PreviousClip) variant++;
            for (int attempts = 0; attempts < effect.Clips.Length && !effect.Clips[variant].hasHandle(); attempts++)
                variant = (variant + 1) % effect.Clips.Length;
            if (!effect.Clips[variant].hasHandle()) return;

            int slot = -1;
            float bestToReplace = float.PositiveInfinity;
            for (int i = 0; i < VoiceLimit; i++)
            {
                if (!Voices[i].hasHandle() || Voices[i].isPlaying(out bool active) != RESULT.OK || !active)
                { slot = i; break; }
                if (Priorities[i] > effect.Priority) continue;
                float oldGain = SpatialGain(camera, PlayingCue[i], Positions[i], out _) * Levels[i];
                if (Priorities[i] == effect.Priority && gain <= oldGain * 1.5f) continue;
                float score = Priorities[i] * 2f + oldGain - Mathf.Clamp01(now - Started[i]) * .25f;
                if (score >= bestToReplace) continue;
                bestToReplace = score;
                slot = i;
            }
            if (slot < 0) return;

            try
            {
                if (Voices[slot].hasHandle()) Voices[slot].stop();
                RESULT result = RuntimeManager.CoreSystem.playSound(effect.Clips[variant], default(ChannelGroup),
                    true, out Voices[slot]);
                if (result != RESULT.OK) { Errors++; return; }
                Priorities[slot] = effect.Priority;
                Started[slot] = now;
                PlayingCue[slot] = cue;
                Positions[slot] = position;
                Levels[slot] = effect.Level;
                Voices[slot].setVolume(gain * volume * (effect.Priority <= 1 ? backgroundGain : 1));
                Voices[slot].setPan(pan);
                Voices[slot].setPitch(effect.Clips.Length == 1 ? 1 : .972f + (float)Variations.NextDouble() * .056f);
                Voices[slot].setPaused(false);
                effect.Last = now;
                effect.PreviousClip = variant;
                Played++;
                if (effect.Priority >= 3 && gain >= .13f) foregroundUntil = Mathf.Max(foregroundUntil, now + .36f);
                if (Counts[(int)cue]++ == 0) Main.LogInfo("AOT_AUDIO first playback " + effect.Name);
            }
            catch (Exception ex) { Errors++; Main.LogWarning("AOT sound playback: " + ex.Message); }
        }

        private static void NativeError(string stage,RESULT result)
        {
            Errors++;
            if(Time.unscaledTime<nextNativeError)return;
            nextNativeError=Time.unscaledTime+10;
            Main.LogWarning("AOT grenade audio "+stage+": "+result+" event="+CannonEvent);
        }
        private static void PlayGrenade(Vector2 position,int cue)
        {
            FMOD.Studio.EventInstance instance=default(FMOD.Studio.EventInstance);
            try
            {

                FMOD.Studio.EventDescription description;
                RESULT result=RuntimeManager.StudioSystem.getEvent(CannonEvent,out description);
                if(result!=RESULT.OK){NativeError("getEvent",result);return;}
                int slot=-1;
                for(int i=0;i<NativeVoices.Length;i++)
                {
                    if(!NativeVoices[i].isValid()){slot=i;break;}
                    FMOD.Studio.PLAYBACK_STATE state;
                    NativeVoices[i].getPlaybackState(out state);
                    if(state==FMOD.Studio.PLAYBACK_STATE.STOPPED)
                    {NativeVoices[i].release();NativeVoices[i]=default(FMOD.Studio.EventInstance);slot=i;break;}
                }
                if(slot<0)return;
                result=description.createInstance(out instance);
                if(result!=RESULT.OK){NativeError("createInstance",result);return;}
                result=instance.set3DAttributes(new Vector3(position.x,position.y,0).To3DAttributes());
                if(result==RESULT.OK)result=instance.setVolume(Main.Options.SoundVolume*Effects[cue].Level);
                if(result==RESULT.OK)result=instance.start();
                if(result!=RESULT.OK){NativeError("start",result);instance.release();return;}
                NativeVoices[slot]=instance;NativeGains[slot]=Effects[cue].Level;Played++;
                foregroundUntil = Mathf.Max(foregroundUntil, Time.unscaledTime + .32f);
                if(Counts[cue]++==0)Main.LogInfo("AOT_AUDIO native grenade started OK cue="+Effects[cue].Name+" event="+CannonEvent);
            }
            catch(Exception ex)
            {
                if(instance.isValid())instance.release();
                Errors++;
                if(Time.unscaledTime>=nextNativeError)
                {nextNativeError=Time.unscaledTime+10;Main.LogWarning("AOT grenade playback: "+ex.Message);}
            }
        }

        internal static void Tick()
        {
            bool paused = !Main.Playing || Main.Paused || Main.Typing || !Application.isFocused;
            float volume = Volume();
            Camera camera = Camera.main;
            float target = Time.unscaledTime < foregroundUntil ? .56f : 1;
            backgroundGain = Mathf.MoveTowards(backgroundGain, target, Time.unscaledDeltaTime * (target < 1 ? 12 : 2.4f));
            for (int i = 0; i < VoiceLimit; i++)
            {
                if (!Voices[i].hasHandle()) continue;
                if (Voices[i].isPlaying(out bool playing) != RESULT.OK || !playing)
                { Voices[i] = default(Channel); continue; }
                float gain = SpatialGain(camera, PlayingCue[i], Positions[i], out float pan) * Levels[i];
                Voices[i].setVolume(gain * volume * (Priorities[i] <= 1 ? backgroundGain : 1));
                Voices[i].setPan(pan);
                Voices[i].setPaused(paused);
            }
            for(int i=0;i<NativeVoices.Length;i++)if(NativeVoices[i].isValid())
            {
                FMOD.Studio.PLAYBACK_STATE state;
                NativeVoices[i].getPlaybackState(out state);
                if(state==FMOD.Studio.PLAYBACK_STATE.STOPPED)
                {NativeVoices[i].release();NativeVoices[i]=default(FMOD.Studio.EventInstance);continue;}

                NativeVoices[i].setVolume(volume<=0?0:Main.Options.SoundVolume*NativeGains[i]);
                NativeVoices[i].setPaused(paused);
            }
            if(paused)return;
            if(Grapple.Flying && Grapple.Scout!=null)
            {
                if(Grapple.Boosting)Play(Cue.Gas,Grapple.Scout.current_position);
                else if(Grapple.Attached && (Controls.Held(KeyCode.W)||Controls.Held(KeyCode.S)))Play(Cue.Reel,Grapple.Scout.current_position);
            }
        }

        internal static void Clear()
        {
            for(int i=0;i<VoiceLimit;i++)if(Voices[i].hasHandle()){Voices[i].stop();Voices[i]=default(Channel);}
            for(int i=0;i<NativeVoices.Length;i++)if(NativeVoices[i].isValid())
            {NativeVoices[i].stop(FMOD.Studio.STOP_MODE.IMMEDIATE);NativeVoices[i].release();NativeVoices[i]=default(FMOD.Studio.EventInstance);}
            foreach (Effect effect in Effects) { effect.Last = -100; effect.PreviousClip = -1; }
            foregroundUntil = 0;
            backgroundGain = 1;
        }
        internal static void Dispose()
        {
            Clear();
            foreach (Effect effect in Effects)
                for (int i = 0; i < effect.Clips.Length; i++)
                    if (effect.Clips[i].hasHandle())
                    { effect.Clips[i].release(); effect.Clips[i] = default(Sound); }
            initialized=false;Loaded=0;
        }
    }
}
