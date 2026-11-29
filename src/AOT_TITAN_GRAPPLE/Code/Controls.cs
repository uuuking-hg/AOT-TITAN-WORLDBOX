using System;
using UnityEngine;

namespace AotWings
{
    // Keyboard defaults avoid the shipped 0.51.2 HotkeyLibrary, including debug keys.
    // WASD retains its native ground movement meaning and steers ODM only in flight.
    internal static class Controls
    {
        internal static KeyCode Hook = KeyCode.J, Left = KeyCode.I, Right = KeyCode.K;
        private const KeyCode DefaultAttack = KeyCode.Mouse0;
        internal static KeyCode Slash = DefaultAttack, Release = KeyCode.B, Boost = KeyCode.V;
        internal static KeyCode Supply = KeyCode.Semicolon;
        internal static void Load()
        {
            Hook = Parse(Main.Options.HookKey, KeyCode.J);
            Left = Parse(Main.Options.LeftHookKey, KeyCode.I);
            Right = Parse(Main.Options.RightHookKey, KeyCode.K);
            Slash = Parse(Main.Options.SlashKey, DefaultAttack);
            Release = Parse(Main.Options.ReleaseKey, KeyCode.B);
            Boost = Parse(Main.Options.BoostKey, KeyCode.V);
            Supply = Parse(Main.Options.SupplyKey, KeyCode.Semicolon);
            var keys = new[] { Hook, Left, Right, Slash, Release, Boost, Supply };
            for (int i = 0; i < keys.Length; i++)
                for (int j = i + 1; j < keys.Length; j++)
                    if (keys[i] == keys[j])
                    {
                        Hook = KeyCode.J; Left = KeyCode.I; Right = KeyCode.K;
                        Slash = DefaultAttack; Release = KeyCode.B; Boost = KeyCode.V; Supply = KeyCode.Semicolon;
                        Main.LogWarning("Duplicate ODM bindings: restored independent defaults."); return;
                    }
        }
        private static KeyCode Parse(string value, KeyCode fallback)
        {
            KeyCode key;
            if (Enum.TryParse<KeyCode>(value, true, out key) &&
                (key == fallback || key == KeyCode.J || key == KeyCode.I || key == KeyCode.K || key == KeyCode.L ||
                 key == KeyCode.B || key == KeyCode.V || key == KeyCode.Semicolon || key == KeyCode.Quote ||
                 key == KeyCode.LeftBracket || key == KeyCode.RightBracket || key == KeyCode.Comma || key == KeyCode.Period)) return key;
            return fallback;
        }
        internal static string Label(KeyCode key)
        {
            if (key == KeyCode.Mouse0) return "鼠标左键";
            if (key == KeyCode.None) return "未分配";
            return key == KeyCode.Semicolon ? ";" : key.ToString();
        }
        private static bool Modified { get { return Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) ||
            Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt) || Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift); } }
        internal static bool Down(KeyCode key) { return key != KeyCode.None && !Modified && Input.GetKeyDown(key); }
        internal static bool Held(KeyCode key) { return key != KeyCode.None && !Modified && Input.GetKey(key); }
        private static readonly System.Collections.Generic.HashSet<KeyCode> Native = new System.Collections.Generic.HashSet<KeyCode>();
        internal static bool AdminDown(KeyCode key) { return !Native.Contains(key) && Down(key); }
        internal static void CheckNativeBindings()
        {
            Native.Clear();
            foreach (HotkeyAsset hotkey in AssetManager.hotkey_library.list)
            {
                // 0.51.2 input reads default_key_*; also reserve user overrides.
                // Modifier combinations cannot overlap our unmodified actions.
                if (hotkey.ignore_mod_keys || hotkey.default_key_mod_1 == KeyCode.None && hotkey.default_key_mod_2 == KeyCode.None && hotkey.default_key_mod_3 == KeyCode.None)
                { Native.Add(hotkey.default_key_1); Native.Add(hotkey.default_key_2); Native.Add(hotkey.default_key_3); }
                if (hotkey.ignore_mod_keys || hotkey.overridden_key_mod_1 == KeyCode.None && hotkey.overridden_key_mod_2 == KeyCode.None && hotkey.overridden_key_mod_3 == KeyCode.None)
                { Native.Add(hotkey.overridden_key_1); Native.Add(hotkey.overridden_key_2); Native.Add(hotkey.overridden_key_3); }
            }
            var keys = new[] { Hook, Left, Right, Slash, Release, Boost, Supply };
            var reserved = new System.Collections.Generic.HashSet<KeyCode>();
            foreach (KeyCode key in keys) if (key != KeyCode.None && !Native.Contains(key)) reserved.Add(key);
            var candidates = new[] { KeyCode.J, KeyCode.I, KeyCode.K, KeyCode.L, KeyCode.B, KeyCode.V,
                KeyCode.Semicolon, KeyCode.Quote, KeyCode.LeftBracket, KeyCode.RightBracket, KeyCode.Comma, KeyCode.Period, KeyCode.Backslash };
            for (int i = 0; i < keys.Length; i++)
                // The possession patch already suppresses the native left-click attack.
                if (keys[i] == KeyCode.None || (keys[i] != DefaultAttack && Native.Contains(keys[i])))
                {
                    KeyCode old = keys[i]; keys[i] = KeyCode.None;
                    foreach (KeyCode candidate in candidates)
                        if (!Native.Contains(candidate) && !reserved.Contains(candidate))
                        {
                            keys[i] = candidate; reserved.Add(candidate); break;
                        }
                    if (keys[i] != old) Main.LogWarning("ODM binding " + old + " -> " + Label(keys[i]) + " (native key conflict)");
                }
            Hook = keys[0]; Left = keys[1]; Right = keys[2]; Slash = keys[3]; Release = keys[4]; Boost = keys[5]; Supply = keys[6];
        }
        internal static string Help { get { return Label(Hook) + " 双索切换  ·  " + Label(Left) + "/" + Label(Right) + " 单索切换\n" +
            "W/S 收放索  ·  A/D 绕行  ·  " + Label(Boost) + " 按住喷气\n" + Label(Slash) + " 双刀斩击  ·  " + Label(Release) + " 松索减速\n" + Label(Supply) + " 安全落地补给"; } }
    }
}
