from pathlib import Path
import hashlib
import json
import shutil
import zipfile

root = Path(r'E:\Attack On Titan MOD')
source = root / 'src/AOT_TITAN_GRAPPLE'
installed = Path(r'E:\OWL\gameversion\worldbox-904015500c9d\mods\AOT_TITAN_GRAPPLE')
artifacts = root / 'artifacts'

readme = root / 'README.md'
text = readme.read_text(encoding='utf-8')
anchor = '## 验证状态'
assert anchor in text
text = text[:text.index(anchor)] + '''## 验证状态

最终安装版 0.4.0 已通过本机游戏程序集编译、1807 项战斗几何检查和 **52 项真实游戏实体检查（0 FAIL）**，包括城墙实体和阵亡后备接替。

实机已观察 J 双索起飞绕行、L 后颈击杀（记录 2027 伤害）、训练完成自动转入保卫战、NPC 清除前两波并进入休整；最终安装版另复核了切出游戏后恢复双索飞行，以及 B 松索减速落地，无眩晕或混乱。

详细证据与测试边界见 `artifacts/verification.md`。未完成持续按住 V 的 GUI 验证、长时间压力测试或所有第三方模组组合的兼容验证。

城墙地形与单位按原版世界存档；营地、波次和导演阶段暂不保存，重新进入世界会重新建立保卫战。当前包含无垢巨人、调查兵、动作动画、城墙、兵团、自动防卫和营地补给；九大巨人与变身未实现。双索采用牵引和绕行模型。其他模组直接读取键盘的行为不在原版键位检测范围内。
'''
text = text.replace('整顿阶段只检查残敌，不补员。', '整顿阶段追踪残敌，并提供保底补给和补员。')
readme.write_text(text, encoding='utf-8')

(artifacts / 'verification.md').write_text('''# 0.4.0 验证记录

日期：2026-11-13，Asia/Shanghai。本记录替代旧版 0.1 单索原型记录。

## 环境与自动检查

- WorldBox 0.51.2 / Unity 2022.3.60f1，OWL + BepInEx 5.4.22 + ForceLoadMods + NeoModLoader。
- 最终代码于 22:39 重启加载，startup-report.txt 标识 AOT 0.4.0。其他模组保持原状。
- 对本机实际游戏程序集编译通过；存在 NCMS 兼容 API 的弃用警告，无编译错误。
- 1807 项战斗几何检查通过，覆盖 360 朝向、距离和后颈扇区边界。
- 最终安装版真实游戏实体检查：52 PASS、0 FAIL，Player.log 记录 AOT_SELF_TEST PASS。
- 覆盖调查兵 38 帧与巨人 30 帧动作、原生渲染姿态、最低血量、后颈倍率/身体抗性、Harmony 实际伤害、延迟再生、动态原版键位避让、双索燃气/真实位移/绳长、暂停重力接管、松索惯性/落地、斩击前摇/恢复/取消返刀、安全补给。
- 兵团覆盖部署 3 人、自动起飞/真实位移、重力屏蔽、附身 AI 让权、伤亡清理。
- 城墙覆盖安全选址、48 个不重复墙格、巨人实际通行谓词阻挡、双索挂墙，检查后恢复测试地形。
- 导演覆盖自动准备、不偷刷敌、计时进入第一波、第一波恰好 1 只、清敌自动休整、回营补给、玩家阵亡后消耗后备并自动接替附身。

## GUI 实机观察

- 0.4.0 上一轮完整会话：真实 J 键双索起飞稳定绕行，L 后颈击杀记录 2027 伤害；击杀练习巨人后自动进入保卫战，绿色营地出现并自动补满。
- NPC 自动起飞、绕后挥刀并清除前两波敌人，随后自动休整；第三波期间继续运行。证据为 gameplay-0.4-session.log。
- 最终 22:39 安装版：J 真按键起飞，双绳与动作可见，速度约 20、收绳后半径约 6.2。切换到 DeepSeek 再返回游戏，双索继续运行，高度 3.5，原生控制对象仍为同一调查兵，无 stunned/confused。
- B 真按键松索后惯性减速、落地站立；诊断显示 attached=False、flying=False、altitude=0、velocity=0，角色存活且保持附身。
- focus-before-0.4.txt 与 focus-resumed-0.4.txt 为切换前后快照。诊断轮询也受失焦暂停影响，focus-background-0.4.txt 是切出前快照的副本，不能作为独立后台计时测量。暂停保持高度另由实体检查覆盖。

## 边界

- 未完成长时间压力或所有第三方模组组合兼容验证。环境另有其他模组 FeatureLoadException 与 Discord InternalError，不据此宣称全环境无错误。
- GUI 工具不能持续按住 V，本次没有完整实测长按喷气。
- 当前为双索牵引与绕行模型，九大巨人和变身未实现。
- 城墙地形和单位随原版存档；营地、波次、导演阶段暂不持久化，重进世界会重新建立防卫流程。
- 原版自定义键位会动态避让，其他模组直接读取键盘不在扫描范围内。

源文件与安装目录逐文件 SHA256、交付 ZIP 校验结果见 delivery-manifest.json。ZIP 不包含参考程序集、开发工具、运行标记或用户存档。
''', encoding='utf-8')

(artifacts / 'collaboration/review-resolution.md').write_text('''# DeepSeek 协作复核

用户明确授权通过 Computer Use 操作本机 DeepSeek Harness 协作。技能：[computer-use](C:/Users/uuu/.codex/plugins/cache/openai-bundled/computer-use/26.1013.40934/skills/computer-use/SKILL.md)。

DeepSeek 完成只读审查、限定 Corps.cs 的兵团 AI 实现、README 整理；主代理整合、修复并负责最终编译和实机复核。工作范围限定在本模组工程。

采纳并修复：新波次保留旧波存活巨人的 TitanState，只清理失效条目；整顿期间追踪残敌，显示清理提示，提供保底补给/补员，防止持续叠敌。

主代理另修复城墙材质/选址、兵团落墙回岸、地面回营、落地倾斜残留、玩家阵亡接替，并增加画外敌人方向提示。

未采纳兵团额外倍增伤害建议：实际后颈攻击经 ModifyDamage 乘 8，NPC 真实近战已清除前两波；原建议漏算后颈倍率。

最终编译通过，1807 几何检查通过，52 项实体检查通过。GUI 观察及限制详见 verification.md；不将未完成的长按 V 或长时压力验证写成通过。
''', encoding='utf-8')

for name in ['startup-report.txt', 'self-test-report.txt', 'runtime-status.txt']:
    shutil.copy2(installed / name, artifacts / name)
shutil.copy2(Path(r'C:\Users\uuu\AppData\LocalLow\mkarpenko\WorldBox\Player.log'), artifacts / 'gameplay-final-0.4.log')
report = (installed / 'self-test-report.txt').read_text(encoding='utf-8-sig')
assert sum(line.startswith('PASS ') for line in report.splitlines()) == 52
assert not any(line.startswith('FAIL ') for line in report.splitlines())

def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()

files = sorted(p for p in source.rglob('*') if p.is_file())
assert len(files) == 90, len(files)
entries = []
for p in files:
    rel = p.relative_to(source)
    assert rel.parts[0] in ['Code', 'GameResources', 'mod.json', 'settings.json'], str(rel)
    target = installed / rel
    assert target.is_file() and sha(p) == sha(target), str(rel)
    entries.append({'path': rel.as_posix(), 'sha256': sha(p)})

package = artifacts / 'AOT_TITAN_GRAPPLE-0.4.0.zip'
with zipfile.ZipFile(package, 'w', zipfile.ZIP_DEFLATED) as z:
    for p in files:
        z.write(p, 'AOT_TITAN_GRAPPLE/' + p.relative_to(source).as_posix())
    z.write(readme, 'AOT_TITAN_GRAPPLE/README.md')
with zipfile.ZipFile(package) as z:
    assert z.testzip() is None
    assert len(z.namelist()) == 91
    for p in files:
        member = 'AOT_TITAN_GRAPPLE/' + p.relative_to(source).as_posix()
        assert hashlib.sha256(z.read(member)).hexdigest() == sha(p)

(artifacts / 'delivery-manifest.json').write_text(json.dumps({
    'version': '0.4.0', 'source_files': len(files), 'installed_hash_match': True,
    'entity_checks_passed': 52, 'entity_checks_failed': 0,
    'zip_entries': 91, 'zip_sha256': sha(package), 'files': entries,
}, indent=2), encoding='utf-8')
print('Delivery complete: 90 source/install hashes match; 52 PASS; 91 ZIP entries verified.')
print(str(package))
