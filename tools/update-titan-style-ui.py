"""Keep move telegraphs and the existing possession controls in sync."""
from pathlib import Path

ROOT=Path(__file__).resolve().parents[1]/'src/AOT_TITAN_GRAPPLE/Code'
p=ROOT/'ColossalMelee.cs';source=p.read_text(encoding='utf-8-sig')
lines=source.splitlines()
for i,line in enumerate(lines):
    if 'Main.Notify(stomp?' in line:
        lines[i]='''            Main.Notify(s.ColossalMeleeKind==5?"超大型巨人举起双拳：离开落点，或升高躲避！":s.ColossalMeleeKind==6?"超大型巨人抬手拍空：横向转移，避开前方扇形！":stomp?"超大型巨人抬脚践踏：离开红圈，或升高躲避！":"超大型巨人准备横扫：绕到身后，或退出扇形范围！");'''
p.write_text('\n'.join(lines)+'\n',encoding='utf-8')

p=ROOT/'Hud.cs';source=p.read_text(encoding='utf-8-sig')
source=source.replace('bool stomp=s.ColossalMeleeKind==1;','bool stomp=Colossal.GroundMelee(s.ColossalMeleeKind);')
if 'float dot=s.ColossalMeleeKind==6?' not in source:
    source=source.replace('float radius=Colossal.SweepRadius*worldToScreen;',
        'float radius=Colossal.SweepRadius*worldToScreen;\n                            float dot=s.ColossalMeleeKind==6?.55f:.3f;\n                            float side=Mathf.Sqrt(1-dot*dot);')
source=source.replace('angle-1.27f,angle+1.27f','angle-Mathf.Acos(dot),angle+Mathf.Acos(dot)')
source=source.replace('d.x*.3f-d.y*.954f,d.y*.3f+d.x*.954f','d.x*dot-d.y*side,d.y*dot+d.x*side')
source=source.replace('d.x*.3f+d.y*.954f,d.y*.3f-d.x*.954f','d.x*dot+d.y*side,d.y*dot-d.x*side')
source=source.replace('if(s.LastColossalAttack==1&&impactAge>=0',
    'if(Colossal.GroundMelee(s.LastColossalAttack)&&impactAge>=0')
source=source.replace('float radius = Titans.SwipeReach(s.Actor)', 'float radius = Titans.MoveReach(s)')
source=source.replace('Arc(center, radius, -Mathf.Atan2(s.AttackDirection.y, s.AttackDirection.x) - 1.2f,',
    'float halfAngle=Mathf.Acos(Titans.MoveArc(s));\n                    Arc(center, radius, -Mathf.Atan2(s.AttackDirection.y, s.AttackDirection.x) - halfAngle,')
source=source.replace('-Mathf.Atan2(s.AttackDirection.y, s.AttackDirection.x) + 1.2f',
    '-Mathf.Atan2(s.AttackDirection.y, s.AttackDirection.x) + halfAngle')
lines=source.splitlines()
for i,line in enumerate(lines):
    if 'string detail = Titans.IsTitan(' in line:
        # Keep the existing non-possession text exactly as it was.
        at=line.index(' : Events.Enabled')
        lines[i]='''            string detail = Titans.IsTitan(ControllableUnit.getControllableUnit()) ? "巨人 · WASD移动 / "+Controls.Label(Controls.Slash)+"攻击 / "+Controls.Label(Controls.Release)+"防御 / "+Controls.Label(Controls.Boost)+"奔跑"'''+line[at:]
    elif 'stomp?' in line and 'small);' in line:
        lines[i]='''                            s.ColossalMeleeKind==5?"双拳砸地 · 离开落点 / 升高":s.ColossalMeleeKind==6?"对空拍击 · 横移 / 绕背":stomp?"践踏预警 · 离开落脚圈 / 升高":"横扫预警 · 绕背 / 退出扇形",small);'''
    elif 'GUI.Label(new Rect(center.x - 30, center.y + 15, 120, 22)' in line:
        lines[i]='''                    GUI.Label(new Rect(center.x - 65, center.y + 15, 250, 22), Titans.MoveLabel(s.Move)+"预警", small);'''
    elif 'string action=titan.PounceWindupUntil' in line:
        lines[i]='''                string action=Titans.DefenseActive(titan)?Titans.DefenseLabel(titan.Defense):titan.PounceWindupUntil>Main.SimulationTime?"飞扑蓄力":titan.PounceUntil>0?"飞扑":titan.RushWindupUntil>Main.SimulationTime?"冲撞蓄力":titan.RushUntil>Main.SimulationTime?"冲锋":titan.AttackAt>Main.SimulationTime?Titans.MoveLabel(titan.Move)+"准备":titan.ExposedUntil>Main.SimulationTime?"恢复中":titan.Running?"奔跑":"巨人操控";'''
    elif 'GUI.Label(new Rect(px+12,py+31,330,26)' in line:
        lines[i]='''                GUI.Label(new Rect(px+12,py+31,330,26),"WASD · "+Controls.Label(Controls.Slash)+"攻击 · "+Controls.Label(Controls.Release)+"防御 · "+Controls.Label(Controls.Boost)+"奔跑/飞扑",small);'''
source='\n'.join(lines)+'\n'
anchor='                if(s.Captive!=null)\n'
if 'if(Titans.DefenseActive(s))' not in source:
    source=source.replace(anchor,'''                if(Titans.DefenseActive(s))
                    GUI.Label(new Rect(center.x-65,center.y-54,250,24),Titans.DefenseLabel(s.Defense),small);
'''+anchor)
p.write_text(source,encoding='utf-8')

p=ROOT/'Titans.cs';source=p.read_text(encoding='utf-8-sig');lines=source.splitlines()
for i,line in enumerate(lines):
    if 'Main.Notify(' in line and 'Controls.Slash' in line and 'Controls.Boost' in line:
        lines[i]='''                Main.Notify("已附身巨人：WASD移动，鼠标瞄准，"+Controls.Label(Controls.Slash)+"按种类攻击，"+Controls.Label(Controls.Release)+"防御，"+Controls.Label(Controls.Boost)+"奔跑/飞扑");'''
p.write_text('\n'.join(lines)+'\n',encoding='utf-8')
print('Updated colossal warnings, move telegraphs and possession help.')
