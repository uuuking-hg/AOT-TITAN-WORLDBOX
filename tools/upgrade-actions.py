from pathlib import Path
p=Path(r'E:\Attack On Titan MOD\src\AOT_TITAN_GRAPPLE\Code\GrappleSystem.cs')
s=p.read_text(encoding='utf-8-sig')
s=s.replace('private static bool suspended, latched, mouseHeld;', 'private static bool suspended;\n        internal static float LaunchAt = -100, LandAt = -100, SlashAtTime = -100;\n        internal static int SlashCombo;\n        private static bool strikePending;')
s=s.replace('Flying = Boosting = latched = mouseHeld = false;', 'Flying = Boosting = false; strikePending = false;')
s=s.replace('Left.Attached = Right.Attached = false; latched = mouseHeld = false;', 'Left.Attached = Right.Attached = false;')
a=s.index('                if (Input.GetKeyDown(KeyCode.G))')
b=s.index('            if (!Flying)',a)
s=s[:a]+'''                if (Input.GetKeyDown(Controls.Hook))
                {
                    if (Attached) Release(); else FireAt(mouse, tile);
                }
                if (Input.GetKeyDown(Controls.Left))
                { if (Left.Attached) Left.Attached = false; else FireHook(Left, mouse, tile, -1); }
                if (Input.GetKeyDown(Controls.Right))
                { if (Right.Attached) Right.Attached = false; else FireHook(Right, mouse, tile, 1); }
                if (Input.GetKeyDown(Controls.Slash) && Main.SimulationTime >= cooldown) SlashAt(mouse);
            }
            if (Input.GetKeyDown(Controls.Release)) { Release(); Velocity *= 0.4f; }
            if (Input.GetKeyDown(Controls.Supply)) Refill();
            if (strikePending && Main.SimulationTime >= SlashAtTime + 0.10f)
            { strikePending = false; ResolveSlash(); }
''' + s[b:]
s=s.replace('(Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))','Input.GetKey(Controls.Boost)')
s=s.replace('if (!Flying)\n            {\n                Vector2 inward', 'if (!Flying)\n            {\n                LaunchAt = Main.SimulationTime;\n                Vector2 inward')
s=s.replace('Flying = Boosting = false; Altitude = 0; Scout.position_height = 0; Velocity = Vector2.zero;', 'LandAt = Main.SimulationTime;\n            Flying = Boosting = false; Altitude = 0; Scout.position_height = 0; Velocity = Vector2.zero;')
a=s.index('            TitanState best = null; float nearest = Main.Options.NapeRange')
b=s.index('            Vector2 aim = ',a)
s=s[:a]+'''            if (Main.SimulationTime < cooldown) return;
            cooldown = Main.SimulationTime + 0.46f; Blades--;
            SlashCombo = SlashCombo == 1 ? 2 : 1;
            SlashAtTime = Main.SimulationTime; SlashUntil = Main.SimulationTime + 0.38f;
            SlashDirection = (mouse - Scout.current_position).normalized;
            strikePending = true;
        }
        internal static void ResolveSlash()
        {
            if (Scout == null || !Scout.isAlive()) return;
            TitanState best = null; float nearest = Main.Options.NapeRange * Main.Options.NapeRange;
''' + s[b:]
s=s.replace('Vector2 aim = (mouse - Scout.current_position).normalized;', 'Vector2 aim = SlashDirection;')
s=s.replace('            cooldown = Main.SimulationTime + 0.42f; Blades--;\n','')
s=s.replace('            SlashUntil = Main.SimulationTime + 0.24f;\n','')
# Replace outdated in-game notifications with binding-aware text.
lines=s.splitlines()
for i,l in enumerate(lines):
 if 'if (Attached) Main.Notify(' in l: lines[i]='            if (Attached) Main.Notify("双索已锁定 · A/D 绕行 · W/S 收放 · " + Controls.Label(Controls.Slash) + " 斩击");'
 elif 'if (Scout == null || Gas < 1)' in l: lines[i]='            if (Scout == null || Gas < 1) { Main.Notify("燃气不足，安全落地后按 " + Controls.Label(Controls.Supply) + " 补给"); return; }'
 elif 'if (Gas <= 0)' in l: lines[i]='                if (Gas <= 0) { Release(); Main.Notify("燃气耗尽，正在滑翔降落；远离巨人后补给"); }'
p.write_text('\n'.join(lines)+'\n',encoding='utf-8')
p=Path(r'E:\Attack On Titan MOD\src\AOT_TITAN_GRAPPLE\Code\Titans.cs');s=p.read_text(encoding='utf-8-sig')
s=s.replace('internal Vector2 AttackDirection;', 'internal Vector2 AttackDirection;\n        internal float SwingAt = -100, HurtAt = -100, WalkCycle;\n        internal bool Moving;')
s=s.replace('                if (a == practiceTitan', '                bool waiting = a == practiceTitan').replace('&& Main.SimulationTime - s.LastHit > 10) { a.stopMovement(); a.clearAttackTarget(); continue; }','&& Main.SimulationTime - s.LastHit > 10;\n                s.Moving = false;\n                if (waiting) { a.stopMovement(); a.clearAttackTarget(); }')
s=s.replace('if (!ControllableUnit.isControllingUnit(a))','if (!waiting && !ControllableUnit.isControllingUnit(a))')
s=s.replace('                            if (prey != null && nearest', '                            s.SwingAt = Main.SimulationTime;\n                            Main.LogInfo("AOT_TITAN_SWING id=" + s.Id);\n                            if (prey != null && nearest')
s=s.replace('                        if (nearest > 4 * 4)', '                        if (Main.SimulationTime < s.NextHunt) { }\n                        else if (nearest > 4 * 4)')
s=s.replace('if (Land(World.world.GetTile(Mathf.RoundToInt(next.x), Mathf.RoundToInt(next.y)))) a.current_position = next;', 'if (Land(World.world.GetTile(Mathf.RoundToInt(next.x), Mathf.RoundToInt(next.y)))) { a.current_position = next; s.Moving = true; s.WalkCycle += dt * 7; }')
s=s.replace('s.LastHit = Main.SimulationTime; s.RegenFraction = 0;', 's.LastHit = Main.SimulationTime; s.HurtAt = Main.SimulationTime; s.RegenFraction = 0;')
s=s.replace('if (nearest > 4 * 4)', 'if (nearest > 4 * 4)')
# Replace any practice instructions containing retired bindings.
ls=s.splitlines()
for i,l in enumerate(ls):
 if '{ Possess(practiceScout); Main.Notify(' in l: ls[i]='            { Possess(practiceScout); Main.Notify("已返回练习调查兵。瞄准巨人按 " + Controls.Label(Controls.Hook) + " 起飞，再按 " + Controls.Label(Controls.Slash) + " 斩击"); return; }'
 elif 'Main.Notify(' in l and 'W ' in l: ls[i]='            Main.Notify("训练已就绪：瞄准巨人按 " + Controls.Label(Controls.Hook) + "，A/D 绕到后颈，" + Controls.Label(Controls.Slash) + " 斩击");'
p.write_text('\n'.join(ls)+'\n',encoding='utf-8')
