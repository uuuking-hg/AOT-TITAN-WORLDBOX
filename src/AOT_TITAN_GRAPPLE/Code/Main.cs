using System;
using System.IO;
using HarmonyLib;
using NeoModLoader.api;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AotWings
{
    [Serializable]
    public sealed class Settings
    {
        // A new survey scout spends 2 gas on the standard double hook and burns gas at 80% of this rate.
        private const float DefaultGasPerSecond = 2.0416667f;
        // Titan health is the per-body baseline; individual titans scale it by
        // their height factor. Lowered 25% from 2400 so a clean nape kill lands
        // before the squad is worn down, which the 0.10.x balance pass had
        // drifted away from.
        public int TitanHealth = 1800;
        public int TitanDamage = 280;
        public int RaidIntervalSeconds;
        public float TitanSpawnRate = 1;
        public float TitanMoveRate = 1;
        public float TitanScale = 2.8f;
        public float BodyDamageMultiplier = 0.035f;
        public float RegenerationPerSecond = 45;
        public float RegenerationDelay = 6;
        public float NapeHalfAngle = 55;
        public float NapeRange = 7;
        public float ScoutNapeMultiplier = 8;
        public float HookRange = 65;
        public float MaxSpeed = 48;
        public float GasCapacity = 100;
        public float GasPerSecond = DefaultGasPerSecond;
        public float BoostGasPerSecond = 5;
        public bool ShowNapeMarkers = true;
        public bool EnableSoundEffects = true;
        public float SoundVolume = 0.65f;
        public string HookKey = "J", LeftHookKey = "I", RightHookKey = "K", SlashKey = nameof(KeyCode.Mouse0);
        public string ReleaseKey = "B", BoostKey = "V", SupplyKey = "Semicolon";

        public void Validate()
        {
            SoundVolume = Clamp(SoundVolume, 0, 1, 0.65f);
            TitanHealth = Mathf.Clamp(TitanHealth, 100, 100000);
            TitanDamage = Mathf.Clamp(TitanDamage, 1, 1000);
            RaidIntervalSeconds = Mathf.Clamp(RaidIntervalSeconds, 0, 720);
            TitanSpawnRate = Clamp(TitanSpawnRate > 0 ? TitanSpawnRate : 1, .25f, 4, 1);
            TitanMoveRate = Clamp(TitanMoveRate > 0 ? TitanMoveRate : 1, .25f, 3, 1);
            TitanScale = Clamp(TitanScale, 1.5f, 6, 2.8f);
            BodyDamageMultiplier = Clamp(BodyDamageMultiplier, 0.01f, 1, 0.12f);
            RegenerationPerSecond = Clamp(RegenerationPerSecond, 0, 5000, 45);
            RegenerationDelay = Clamp(RegenerationDelay, 0, 60, 6);
            NapeHalfAngle = Clamp(NapeHalfAngle, 10, 85, 55);
            NapeRange = Clamp(NapeRange, 2, 15, 7);
            ScoutNapeMultiplier = Clamp(ScoutNapeMultiplier, 1, 50, 8);
            HookRange = Clamp(HookRange, 10, 100, 65);
            MaxSpeed = Clamp(MaxSpeed, 10, 90, 48);
            GasCapacity = Clamp(GasCapacity, 10, 1000, 100);
            GasPerSecond = Clamp(GasPerSecond, 0.1f, 50, DefaultGasPerSecond);
            BoostGasPerSecond = Clamp(BoostGasPerSecond, 0, 100, 12);
        }

        private static float Clamp(float x, float min, float max, float fallback)
        {
            return float.IsNaN(x) || float.IsInfinity(x) ? fallback : Mathf.Clamp(x, min, max);
        }

        internal Settings Copy() => (Settings)MemberwiseClone();
    }

    public sealed class Main : BasicMod<Main>
    {
        internal const string HarmonyId = "local.aot.titan.grapple";
        internal const string Version = "1.0.0";
        internal static Settings Options = new Settings();
        internal static string Folder;
        internal static bool Ready;
        // Gameplay time advances only while the world accepts mod simulation updates.
        internal static float SimulationTime;
        private bool tabReady;
        private float nextTabAttempt;
        private bool disabled;
        private bool worldBound;
        private float nextErrorLog;

        protected override void OnModLoad()
        {
            Folder = GetDeclaration().FolderPath;
            // 防篡改校验放在最前面。发布版里源码带着指纹，任何改动都会在这里被拦下，
            // 不再继续注册资产和打补丁。开发版没有清单，这一步直接放行。
            if (!Integrity.Check())
            {
                Integrity.Abort();
                return;
            }
            try
            {
                string file = Path.Combine(Folder, "settings.json");
                if (File.Exists(file)) Options = JsonUtility.FromJson<Settings>(File.ReadAllText(file)) ?? new Settings();
            }
            catch (Exception ex) { LogWarning("Settings: " + ex.Message); }
            Options.Validate();
            Controls.Load();
            Assets.Register();
            BattleLogWindow.RegisterNotice();
            Sounds.Init();
            var harmony = new Harmony(HarmonyId);
            harmony.PatchAll(typeof(Main).Assembly);
            Ready = true;
            LogInfo("AOT_READY v" + Version + " | F8 controls");
            Diagnostics.WriteStartup();
        }

        internal static bool TrySaveSettings(Settings settings)
        {
            try
            {
                settings.Validate();
                string path = Path.Combine(Folder, "settings.json");
                string temp = path + ".tmp";
                File.WriteAllText(temp, JsonUtility.ToJson(settings, true));
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
                Options = settings;
                return true;
            }
            catch (Exception ex)
            {
                LogWarning("Settings: " + ex.Message);
                return false;
            }
        }

        internal static bool Playing
        {
            get { return Ready && global::Config.game_loaded && !global::Config.worldLoading && World.world != null && MapBox.width > 0 && MapBox.height > 0; }
        }

        internal static bool Paused
        {
            get { return global::Config.paused || ScrollWindow.isWindowActive() || !Application.isFocused; }
        }

        internal static bool Typing
        {
            get
            {
                var selected = EventSystem.current == null ? null : EventSystem.current.currentSelectedGameObject;
                return selected != null && (selected.GetComponent<InputField>() != null || selected.GetComponent("TMP_InputField") != null);
            }
        }

        internal static bool PointerBlocked
        {
            get { return Hud.ContainsMouse() || (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) || ScrollWindow.isWindowActive(); }
        }

        internal static void Notify(string text)
        {
            BattleLogWindow.Record(text);
        }

        /// <summary>Battle notice shown in the top-left feed as a casualty (red).</summary>
        internal static void NotifyCasualty(string text)
        {
            BattleLogWindow.Record(text, casualty: true);
        }

        private void Update()
        {
            if (!Ready || disabled) return;
            try
            {
                Controls.CheckNativeBindings();
                Sounds.Tick();
                if (!Typing && Application.isFocused && Controls.AdminDown(KeyCode.F8)) Hud.Visible = !Hud.Visible;
                if (!Playing)
                {
                    if (worldBound)
                    {
                        WallCannons.Clear(); Grapple.Reset(); Titans.Clear(); Commanders.Clear(); Campaign.Unbind();
                        BattleLogWindow.Clear();
                        ExpeditionBriefing.Reset();
                        Hud.CloseDifficulty();
                        worldBound = false;
                    }
                    return;
                }
                worldBound = true;
                if (!tabReady && Time.unscaledTime>=nextTabAttempt)
                { nextTabAttempt=Time.unscaledTime+5;Hud.CreateTab();tabReady=true; }
                Titans.Discover();
                Campaign.EnsureWorld();
                ScenarioMap.PopulateIfReady();
                ExpeditionBriefing.TickDialogue(Time.unscaledDeltaTime);
                ScenarioGates.UpdateMotion();
                if (Paused || Typing) { Grapple.Suspend(); return; }
                if (!PointerBlocked)
                {
                    WorldTile mouse = World.world.getMouseTilePos();
                    if (Controls.AdminDown(KeyCode.F6)) Titans.Spawn(mouse);
                    if (Controls.AdminDown(KeyCode.F7)) Titans.SpawnScout(mouse, false);
                    if (Controls.AdminDown(KeyCode.F9)) Titans.PossessNearMouse();
                    if (Controls.AdminDown(KeyCode.F10)) Hud.BuildWall();
                    if (Controls.AdminDown(KeyCode.F11)) Hud.DeployCorps();
                    if (Controls.AdminDown(KeyCode.F12)) Hud.TriggerEvent();
                }
                float dt = Mathf.Min(Time.deltaTime, 0.1f);
                SimulationTime += dt;
                Walls.Tick();
                Campaign.Tick(dt);
                Residents.Tick(dt);
                Shifters.Tick(dt);
                Horses.Tick(dt);
                Titans.Tick(dt);
                TitanSteam.Tick(dt);
                WallImpact.Tick(dt);
                WallCannons.Tick(dt);
                Corps.Tick(dt);
                Commanders.Tick();
                Events.Tick(dt);
                Grapple.Tick(dt);
                Ramparts.Tick(dt);
                Motions.Tick(dt);
                Diagnostics.Tick();
                CampaignChecks.Poll();
                CampaignBuildingChecks.Poll();
                HuntChecks.Poll();
            }
            catch (Exception ex)
            {
                Grapple.Reset();
                if (Time.unscaledTime > nextErrorLog)
                {
                    nextErrorLog = Time.unscaledTime + 10;
                    LogError("AOT runtime: " + ex);
                    Notify("AOT 出错：" + ex.GetType().Name + "，请查看 Player.log");
                }
            }
        }

        private void OnGUI() { if (Ready && Playing && !disabled) Hud.Draw(); }
        private void OnDestroy()
        {
            disabled = true;
            WallCannons.Save();
            WallCannons.Clear();
            TitanGrab.Clear();
            Grapple.Reset();
            Titans.Clear();
            Sounds.Dispose();
            new Harmony(HarmonyId).UnpatchSelf();
            Ready = false;
        }
    }
}
