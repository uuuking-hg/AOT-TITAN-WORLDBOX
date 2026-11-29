using HarmonyLib;
using UnityEngine;

// ===== 难度面板：袭击间隔、巨人属性倍率。 =====

namespace AotWings
{
    internal static partial class Hud
    {
        private const float DifficultyWidth = 438, DifficultyHeight = 354;
        private static Settings difficultyDraft;
        private static int raidTimerDraft;
        private static string difficultyStatus;
        internal static bool DifficultyOpen => difficultyDraft != null;

        private static bool SiegeTimer => SiegeEvents.Enabled;
        private static bool CanAdjustRaidTimer => SiegeTimer ? SiegeEvents.CanSetRaidTimer : Events.CanSetRaidTimer;
        private static float RaidTimerRemaining => SiegeTimer ? SiegeEvents.RaidTimeRemaining : Events.PhaseRemaining;
        private static int RaidTimerMax => SiegeTimer ? SiegeEvents.MaxRaidTimer : 720;

        private static void OpenDifficulty()
        {
            if (difficultyDraft != null || ScenarioMap.SelectorOpen) return;
            difficultyDraft = Main.Options.Copy();
            raidTimerDraft = CanAdjustRaidTimer ? Mathf.Clamp(Mathf.CeilToInt(RaidTimerRemaining), 1, RaidTimerMax) : 60;
            difficultyStatus = "";
        }

        internal static void CloseDifficulty() => difficultyDraft = null;

        private static void DrawDifficulty()
        {
            if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape)
            {
                Event.current.Use();
                CloseDifficulty();
                return;
            }
            var bounds = new Rect((Width - DifficultyWidth) * .5f, (Height - DifficultyHeight) * .5f,
                DifficultyWidth, DifficultyHeight);
            GUI.ModalWindow(713211, bounds, DrawDifficultyPanel, "");
        }

        private static void DrawDifficultyPanel(int id)
        {
            if (difficultyDraft == null) return;
            Box(new Rect(1, 1, DifficultyWidth - 2, DifficultyHeight - 2), new Color(.045f, .065f, .065f, .98f));
            GUI.Label(new Rect(18, 10, 320, 29), "袭击与巨人难度", title);
            if (GUI.Button(new Rect(DifficultyWidth - 41, 10, 26, 26), "×", button))
            {
                CloseDifficulty();
                return;
            }

            bool canAdjust = CanAdjustRaidTimer;
            GUI.Label(new Rect(18, 46, 400, 22), canAdjust ? "本次袭击倒计时 · 剩余 " +
                Mathf.CeilToInt(RaidTimerRemaining) + " 秒" : "等待下一次袭击时可调整倒计时", small);
            bool wasEnabled = GUI.enabled;
            GUI.enabled = wasEnabled && canAdjust;
            raidTimerDraft = Mathf.Clamp(raidTimerDraft, 1, RaidTimerMax);
            raidTimerDraft = Mathf.RoundToInt(GUI.HorizontalSlider(new Rect(18, 78, 238, 22), raidTimerDraft, 1, RaidTimerMax));
            GUI.Label(new Rect(267, 71, 63, 28), raidTimerDraft + " 秒", small);
            if (GUI.Button(new Rect(331, 72, 89, 25), "设置倒计时", button))
            {
                if (SiegeTimer) SiegeEvents.SetRaidTimer(raidTimerDraft);
                else Events.SetRaidTimer(raidTimerDraft);
                difficultyStatus = "本次倒计时已更新";
            }
            GUI.enabled = wasEnabled;
            Box(new Rect(18, 112, 402, 1), Gold);

            int interval = difficultyDraft.RaidIntervalSeconds;
            difficultyDraft.RaidIntervalSeconds = Mathf.RoundToInt(DifficultySlider(125, "后续袭击间隔", interval, 0, 720,
                interval == 0 ? "自动" : interval + " 秒", 5));
            float spawn = difficultyDraft.TitanSpawnRate;
            difficultyDraft.TitanSpawnRate = DifficultySlider(155, "巨人生成速度", spawn, .25f, 4, spawn.ToString("0.00") + " 倍", .05f);
            int damage = difficultyDraft.TitanDamage;
            difficultyDraft.TitanDamage = Mathf.RoundToInt(DifficultySlider(185, "巨人基础伤害", damage, 1, 1000, damage.ToString(), 1));
            int health = difficultyDraft.TitanHealth;
            float healthPosition = Mathf.Log10(health);
            float newHealthPosition = DifficultySlider(215, "巨人基础生命", healthPosition, 2, 5, health.ToString());
            if (newHealthPosition != healthPosition)
                difficultyDraft.TitanHealth = Mathf.RoundToInt(Mathf.Pow(10, newHealthPosition) / 25) * 25;
            float speed = difficultyDraft.TitanMoveRate;
            difficultyDraft.TitanMoveRate = DifficultySlider(245, "巨人移动速度", speed, .25f, 3, speed.ToString("0.00") + " 倍", .05f);

            GUI.Label(new Rect(18, 278, 400, 22), "选自动时按地图和战况安排后续袭击", small);
            GUI.Label(new Rect(18, 310, 204, 28), difficultyStatus, small);
            if (GUI.Button(new Rect(231, 310, 92, 27), "恢复默认", button))
            {
                var defaults = new Settings();
                difficultyDraft.RaidIntervalSeconds = defaults.RaidIntervalSeconds;
                difficultyDraft.TitanSpawnRate = defaults.TitanSpawnRate;
                difficultyDraft.TitanDamage = defaults.TitanDamage;
                difficultyDraft.TitanHealth = defaults.TitanHealth;
                difficultyDraft.TitanMoveRate = defaults.TitanMoveRate;
                difficultyStatus = "点击应用保存默认值";
            }
            if (GUI.Button(new Rect(331, 310, 89, 27), "应用", button)) ApplyDifficulty();
        }

        private static float DifficultySlider(float y, string name, float value, float min, float max, string display,
            float step = 0)
        {
            GUI.Label(new Rect(18, y, 127, 26), name, text);
            float next = GUI.HorizontalSlider(new Rect(149, y + 8, 193, 20), value, min, max);
            GUI.Label(new Rect(353, y, 67, 26), display, small);
            if (next == value || step <= 0) return next;
            return Mathf.Clamp(Mathf.Round(next / step) * step, min, max);
        }

        private static void ApplyDifficulty()
        {
            Settings settings = Main.Options.Copy();
            bool healthChanged = settings.TitanHealth != difficultyDraft.TitanHealth;
            bool statsChanged = healthChanged || settings.TitanDamage != difficultyDraft.TitanDamage;
            settings.RaidIntervalSeconds = difficultyDraft.RaidIntervalSeconds;
            settings.TitanSpawnRate = difficultyDraft.TitanSpawnRate;
            settings.TitanDamage = difficultyDraft.TitanDamage;
            settings.TitanHealth = difficultyDraft.TitanHealth;
            settings.TitanMoveRate = difficultyDraft.TitanMoveRate;
            if (!Main.TrySaveSettings(settings))
            {
                difficultyStatus = "保存失败，请重试";
                return;
            }
            if (statsChanged) Titans.RefreshDifficulty(healthChanged);
            difficultyStatus = "难度设置已应用";
        }
    }

    [HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.isOverUI))]
    internal static class DifficultyMapInputPatch
    {
        private static bool Prefix(ref bool __result)
        {
            if (!Main.Ready || !Hud.DifficultyOpen) return true;
            __result = true;
            return false;
        }
    }
}
