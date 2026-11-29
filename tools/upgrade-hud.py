from pathlib import Path
p=Path(r'E:\Attack On Titan MOD\src\AOT_TITAN_GRAPPLE\Code\Hud.cs');s=p.read_text(encoding='utf-8-sig')
a=s.index('            Matrix4x4 matrix = GUI.matrix;',s.index('private static void DrawOdm'))
b=s.index('            if (Main.SimulationTime < Grapple.SlashUntil)',a)
s=s[:a]+s[b:]
s=s.replace('/ 0.24f','/ 0.38f')
lines=s.splitlines()
for i,l in enumerate(lines):
 if 'GUI.Label(new Rect(15, 109' in l: lines[i]='            GUI.Label(new Rect(15, 109, 322, 125), "F6/F7 生成巨人/士兵 · F9 附身\\n" + Controls.Help, text);'
 elif 'GUI.Label(new Rect(15, 241' in l: lines[i]='            GUI.Label(new Rect(15, 241, 320, 38), "金色后颈提示时斩击。连按交替双刀。\\n原版 Q/E 缩放、空格、Shift 保留。", small);'
 elif 'string state = Grapple.Attached' in l: lines[i]='            string state = Grapple.Attached ? Grapple.HookCount + " 索锁定 · 半径 " + Grapple.RopeLength.ToString("0.0") : Grapple.Flying ? "脱索滑翔" : "地面 · " + Controls.Label(Controls.Hook) + " 锁定起飞";'
 elif 'GUI.Label(new Rect(x + 12, y + 46' in l: lines[i]='            GUI.Label(new Rect(x + 12, y + 46, 325, 20), Controls.Label(Controls.Hook) + " 双索 · A/D绕后 · " + Controls.Label(Controls.Boost) + "喷气 · " + Controls.Label(Controls.Slash) + "斩击", small);'
s='\n'.join(lines)+'\n'
s=s.replace('if (Main.Options.ShowNapeMarkers) DrawTitans();','DrawTitans();')
s=s.replace('                Vector2 rear;','                if (!Main.Options.ShowNapeMarkers) continue;\n                Vector2 rear;')
p.write_text(s,encoding='utf-8')
