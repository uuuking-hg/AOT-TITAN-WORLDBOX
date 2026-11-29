text = ("模组作者：uuu\n"
        "B站 UID：699663756\n"
        "版本：1.0.0\n"
        "适配：WorldBox 0.51.2\n\n"
        "感谢游玩。祝你在三墙世界里守得住每一道防线。")

CARD_WIDTH = 520
USABLE = CARD_WIDTH - 30          # body label width
PER_LINE = max(1, int(USABLE / 17))  # fallback chars per line at size 16
LINE_H = 21

lines = 0
for row in text.split('\n'):
    lines += max(1, -(-len(row) // PER_LINE))
measured = lines * LINE_H
chrome = 56 + 14 + 46
card = measured + chrome

print('usable width   :', USABLE)
print('chars per line :', PER_LINE)
print('rows           :', len(text.split('\n')))
print('wrapped lines  :', lines)
print('body height    :', measured)
print('card height    :', card)
print()
print('old card height: 154  -> body got 154-105 = 49px, clipped')
print('new card height: {}  -> body gets {}px'.format(card, card - 63 - 42))
