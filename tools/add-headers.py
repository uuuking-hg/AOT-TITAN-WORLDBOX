"""Add a short Chinese header to every release source file.

The published copy ships without the working tree's design comments, which
leaves a reader with no orientation at all. A one-paragraph header per file -
what it owns, what it must not do - restores enough context to work on the mod
without handing over the reasoning behind every guard.

Headers are keyed by file name and inserted after the last `using`, so the
scanner in strip-comments.py never has to reason about them.

Run with:  python tools/add-headers.py
Output:    src/AOT_TITAN_GRAPPLE_Release/Code/*.cs  (headers inserted in place)
"""
from pathlib import Path
import re

root = Path(__file__).resolve().parent.parent
release = root / 'src/AOT_TITAN_GRAPPLE_Release/Code'

HEADERS = {
    'ActorMotion.cs': '把单位坐标写回 Unity 变换。所有手工移动（行军、飞行、下马）都必须经过这里同步，否则画面和外挂逻辑会错位。',
    'Armored.cs': '铠之巨人。负责生成、冲撞目标墙段的选择，以及破口后的撤退判断。',
    'Assets.cs': '注册模组用到的原生资产：特质、巨人单位、贴图。只在启动时跑一次。',
    'BattleLogWindow.cs': '兵团日志窗口，以及左上角战报条目的写入。伤亡信息用红色条目。',
    'Campaign.cs': '战役主循环与存档。任务开始/结束、目标点、营地位置都在这里。',
    'CampaignBuildingChecks.cs': '自检：营地建筑是否按预期生成与升级。',
    'CampaignBuildings.cs': '营地建筑的定义与摆放：总部、马厩、农田、工坊、炼气所、学院、医务所。',
    'CampaignChecks.cs': '自检：战役流程的基本不变量。',
    'CampaignDirector.cs': '自动指挥。按当前局势决定建设、研究、招募还是出征。',
    'CampaignFood.cs': '居民进食与粮食消耗。居民储粮不足时从这里扣营地存粮。',
    'CampaignHud.cs': '战役面板五个页签的绘制入口与公共控件。',
    'CampaignHudArt.cs': '战役面板的程序化像素装饰：纸张纹理、印章、丝带。',
    'CampaignHudDesk.cs': '战役面板各页签的具体内容排版。',
    'CampaignMap.cs': '战役地图上的地区标注与选中态。',
    'CampaignModel.cs': '战役数值模型：资源产出、设施与科技等级、出兵人数规则。',
    'CampaignPlanner.cs': '远征计划：选哪个地区、做哪种任务、何时中止。',
    'CampaignStorage.cs': '战役存档的读写。写入失败不能让游戏崩。',
    'Colossal.cs': '超大型巨人主体：移动、蒸汽、踢墙与近战调度。',
    'ColossalCombos.cs': '超大型巨人的连招序列与节奏控制。',
    'ColossalMelee.cs': '超大型巨人的近战判定：践踏、横扫、拍击的范围与命中。',
    'ColossalSiege.cs': '超大型巨人的攻城行为：接近墙段、蓄力踢击、破口生成。',
    'CombatMath.cs': '战斗几何：后颈判定、扇形范围、命中角度。纯函数，不碰状态。',
    'Commanders.cs': '指挥官判定与指派。指挥官在编队里占中心位。',
    'Controls.cs': '按键绑定与原生按键冲突检测。',
    'CoordinatePower.cs': '坐标之力：指定一个生物，让无垢巨人和奇行种去追它。',
    'Corps.cs': '兵团核心。成员状态、步行/飞行切换、地面移动、下马、卡住恢复都在这里。',
    'CorpsDoctrine.cs': '兵团战术判据：什么时候算重伤、什么时候该撤退。',
    'CorpsFlow.cs': '兵团的移动流程：走向目标、巡逻、贴墙行军、局部绕行。',
    'CorpsOrders.cs': '兵团的命令分配：谁守哪道墙、谁去集结、谁在城内巡逻。',
    'CorpsRecruitment.cs': '征兵与兵种分配。统计可用人口、毕业生和训练兵。',
    'Diagnostics.cs': '开发用自检与启动报告。只在被显式调用时执行。',
    'DifficultyHud.cs': '难度面板：袭击间隔、巨人属性倍率。',
    'EffectCanvas.cs': '在世界坐标上画临时贴图特效（烟、闪光、冲击）。',
    'Events.cs': '防御事件的阶段机：和平、备战、交战、重建。',
    'ExpeditionBriefing.cs': '角落对话气泡的队列与绘制。',
    'ExpeditionDialogue.cs': '战斗对话卡片：战报、墙外调查通知、关于窗口。',
    'Fallen.cs': '阵亡名册。记录姓名、兵种、军衔、死因和时间。',
    'FamilyMapIcons.cs': '地图上家族图标的补丁。只做兼容，不改玩法。',
    'GrappleSystem.cs': '玩家的立体机动：钩索、飞行、斩击、燃气消耗。',
    'GuardGroundRoute.cs': '驻屯兵的地面寻路。BFS，会绕开建筑和被占用的格子。',
    'HeadquartersGround.cs': '调查兵团总部的地面处理，让总部周围可以正常通行。',
    'HorseHerd.cs': '马匹系统：认领、骑乘、跟随、受惊逃跑、回到马厩。',
    'HorseLogistics.cs': '马匹后勤：建马厩、把马送到远征队、返程收马。',
    'Horses.cs': '马匹的基础数据与外观，含原生马匹的识别。',
    'Hud.cs': '底栏按钮、附身界面、世界叠加层。所有模组入口从这里注册。',
    'HumanLooks.cs': '人类外观分配。按单位 ID 稳定地分到一张脸，并存档。',
    'HumanRoles.cs': '兵种判定：0 调查、1 驻屯、2 宪兵，以及兵种名称。',
    'HuntChecks.cs': '自检：巨人追击与放弃目标的逻辑。',
    'Integrity.cs': '防篡改校验。启动时比对发布目录里每个源码文件的 SHA-256，被改过就退出游戏。',
    'Levi.cs': '利威尔·阿克曼的特殊处理：外观、速度、斩击节奏。',
    'Main.cs': '模组入口。加载配置、注册资产、打补丁、每帧驱动所有子系统。',
    'Motions.cs': '动画系统。把单位状态翻译成具体的动画帧，并缓存纹理。',
    'OdmGeometry.cs': '立体机动的几何计算：挂点、绳索长度、后颈高度。',
    'OdmTerrain.cs': '立体机动的地形判定：哪些格子能飞过、哪些会撞墙。',
    'Patches.cs': 'Harmony 补丁集合。改原生行为的地方都在这里。',
    'Ramparts.cs': '城墙驻守。驻屯兵上墙、分段巡逻、掉下来之后重新回去。',
    'RequirementsChecks.cs': '自检：模组运行所需的原生接口是否都在。',
    'Residents.cs': '居民系统。营地居民的外观、职业和遇险避难。',
    'ScenarioGates.cs': '三道城墙的城门：开合动画、通行判定、调查队和守军的过门流程。',
    'ScenarioLayout.cs': '三墙世界的布局参数：三道环的半径、城门位置。',
    'ScenarioMap.cs': '三墙世界的地图生成入口与尺寸选择界面。',
    'ScenarioPeace.cs': '和平期的居民行为与地区归属判定。',
    'ScoutCombat.cs': '调查兵的战斗：刀刃计数、接敌、斩击窗口。',
    'ShiftEffects.cs': '变身特效的贴图与播放。',
    'Shifters.cs': '进击的巨人继承者：变身、持续时间、脱离。',
    'ShiftFire.cs': '变身过程中的火焰与烟雾表现。',
    'SiegeChecks.cs': '自检：攻城流程的关键节点。',
    'SiegeEvacuation.cs': '居民疏散与返乡。巨人破墙进城后才启动。',
    'SiegeEvents.cs': '攻城事件主逻辑：备战、破口、守军分批投入、失守判定。',
    'SiegePressure.cs': '攻城压力与进攻规模。援军数量随局势递增。',
    'Sounds.cs': '音效播放。全部走原生 FMOD，不自己解码。',
    'SurveyExpedition.cs': '墙外调查主逻辑：集结、出城、行军、侦察、绕行、撤退、返程。',
    'SurveyFlare.cs': '信号弹。四色语义、多颗并存、发射位置必须落在具体士兵身上。',
    'TitanAllegiance.cs': '巨人的敌我判定：谁是猎物、什么情况下不追。',
    'TitanAssault.cs': '巨人的进攻行为：接近、挥击、连招衔接。',
    'TitanCombos.cs': '巨人的连招组合与每一段的时序。',
    'TitanControlChecks.cs': '自检：巨人朝向与状态切换。',
    'TitanFlow.cs': '巨人的感知与目标选择：多远发现猎物、如何分配追击。',
    'TitanFootwork.cs': '巨人的走位与间距：不重叠、不卡住。',
    'TitanGrab.cs': '巨人抓人。抓住之后的表现、挣脱与吞食。',
    'TitanGrabPatches.cs': '巨人抓人相关的原生补丁。',
    'TitanHeat.cs': '巨人的高温与蒸汽伤害区域。',
    'TitanLooks.cs': '巨人的外观分配：体型、发型、朝向变体。',
    'TitanNavigation.cs': '巨人寻路。A*，带共享路径缓存和时间预算。',
    'TitanQueries.cs': '巨人查询：最近目标、范围内计数、视线判定。',
    'TitanReactions.cs': '巨人受击与失衡的反应动作。',
    'Titans.cs': '巨人系统总入口：生成、驱动、清理，以及巨人状态的索引。',
    'TitanState.cs': '单个巨人的运行时状态结构。字段只增不改，兼容旧存档。',
    'TitanSteam.cs': '巨人蒸汽的视觉表现与伤害。',
    'TitanStyles.cs': '巨人的战斗风格：速度、招式倾向、防守取向。',
    'TitanTactics.cs': '巨人的战术层：围堵、分流、避开城墙。',
    'TitanVitals.cs': '巨人的生命、再生与后颈弱点。',
    'TitanWilderness.cs': '野外巨人的生成节奏与地区清理冷却。',
    'VeteranProgress.cs': '老兵经验的阈值表。',
    'Veterans.cs': '老兵等级：经验、军衔、增减伤、伤员恢复。',
    'WallCannons.cs': '城墙固定炮：安装、炮手、瞄准、开火。',
    'WallImpact.cs': '城墙受击的裂纹与碎块表现。',
    'WallPatrolRoute.cs': '墙顶巡逻路线规划。',
    'WallPlan.cs': '三道环的几何规划：半径、城门、垛口。',
    'Walls.cs': '城墙主体：建造、修复、地形身份、贴图拼接。',
}

USING = re.compile(r'^using [^;]+;\s*$', re.MULTILINE)
MARKER = '【'


def insert(text, header):
    block = '// ===== ' + header.strip() + ' ====='
    # After the last using directive; if none, after the opening brace of the
    # namespace, keeping the file layout conventional.
    matches = list(USING.finditer(text))
    if matches:
        pos = matches[-1].end()
        return text[:pos] + '\n\n' + block + '\n' + text[pos:]
    brace = text.find('{')
    if brace < 0:
        return block + '\n' + text
    line_end = text.find('\n', brace)
    if line_end < 0:
        return text + '\n' + block + '\n'
    return text[:line_end + 1] + block + '\n' + text[line_end + 1:]


def main():
    added = 0
    skipped = 0
    for path in sorted(release.glob('*.cs')):
        text = path.read_text(encoding='utf-8-sig')
        if MARKER in text:
            skipped += 1
            continue
        header = HEADERS.get(path.name)
        if not header:
            header = '（暂无说明）'
        path.write_text(insert(text, header), encoding='utf-8-sig')
        added += 1
    print('headers added :', added)
    print('already had   :', skipped)
    print('missing table :', [p.name for p in sorted(release.glob('*.cs')) if p.name not in HEADERS])


if __name__ == '__main__':
    main()
