import json
from pathlib import Path

root=Path(__file__).resolve().parents[1]
mod=root/'src/AOT_TITAN_GRAPPLE'
for filename in ['Code/Main.cs','Code/Hud.cs','Code/Diagnostics.cs','mod.json']:
    p=mod/filename
    p.write_text(p.read_text(encoding='utf-8-sig').replace('0.8.2','0.8.3'),encoding='utf-8')
p=mod/'settings.json'
settings=json.loads(p.read_text(encoding='utf-8-sig'))
settings.update(EnableSoundEffects=True,SoundVolume=.65)
p.write_text(json.dumps(settings,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
p=root/'README.md'
s=p.read_text(encoding='utf-8-sig').replace('0.8.0','0.8.3',1)
s+='''

## 0.8.3 音效

新增 10 个本地合成音效：钩锁发射、卷索、松索、挥刀、普通命中、后颈斩击、巨人脚步、墙体撞碎、蒸汽和喷气。
玩家和 AI 共用触发；屏幕外不播，拉远镜头减弱，最多 12 路同时播放，重要的破墙/蒸汽优先。
通过游戏 FMOD 音频引擎播放，跟随原版总音量及音效音量；暂停、失焦或打开菜单时暂停。
F8 面板底部增加独立音效开关和音量滑块。永久默认值可在 settings.json 中修改 EnableSoundEffects 和 SoundVolume（0–1）。
音效原始生成脚本：tools/make-sounds.py；无外部音频素材。
'''
p.write_text(s,encoding='utf-8')
print('Version/settings/documentation updated to 0.8.3.')
