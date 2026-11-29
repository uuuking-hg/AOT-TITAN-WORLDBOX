from pathlib import Path
from PIL import Image,ImageDraw
ROOT=Path(__file__).resolve().parents[1]
CODE=ROOT/'src/AOT_TITAN_GRAPPLE/Code'
p=CODE/'Walls.cs';s=p.read_text(encoding='utf-8-sig')
start=s.index('        internal static void Draw(QuantumSpriteAsset pool)')
end=s.index('        private static readonly System.Reflection.FieldInfo Quality',start)
s=s[:start]+'''        internal static Vector2 RenderSize { get { return Vector2.one; } }
        private static readonly Dictionary<int, Sprite> deckArt = new Dictionary<int, Sprite>();
        internal static Sprite DeckSprite(WorldTile tile)
        {
            if (!Custom(tile)) return null;
            int mask = (Custom(tile.tile_left) ? 1 : 0) | (Custom(tile.tile_right) ? 2 : 0) |
                (Custom(tile.tile_up) ? 4 : 0) | (Custom(tile.tile_down) ? 8 : 0);
            int key = Axis(tile) > 0 ? 16 + Axis(tile) : mask;
            Sprite sprite;
            if (deckArt.TryGetValue(key, out sprite)) return sprite;
            Sprite source = SpriteTextureLoader.getSprite("aot/walls/deck_" + key);
            if (source == null) return null;
            sprite = Sprite.Create(source.texture, source.rect, new Vector2(0.5f, 0.5f), 16);
            sprite.name = "aot_deck_" + key; sprite.texture.filterMode = FilterMode.Point;
            return deckArt[key] = sprite;
        }
        internal static void Draw(QuantumSpriteAsset pool)
        {
            if (!Main.Playing) return;
            foreach (var type in allTypes)
                foreach (WorldTile tile in type.getCurrentTiles())
                {
                    if (!tile.zone.visible) continue;
                    Sprite sprite = DeckSprite(tile); if (sprite == null) continue;
                    QuantumSprite item = Next(pool.group_system); item.setSprite(sprite);
                    SpriteRenderer renderer = item.GetComponent<SpriteRenderer>();
                    renderer.spriteSortPoint = UnityEngine.SpriteSortPoint.Pivot;
                    renderer.sortingOrder = -1;
                    Vector3 position = tile.posV3; position.z = 0;
                    item.setPosOnly(ref position); item.setScale(1, 1);
                    item.setSharedMat(LibraryMaterials.instance.mat_world_object);
                }
        }

''' + s[end:]
start=s.index('        internal static bool TryAim(');end=s.index('        // Resolve a *blocking*',start)
s=s[:start]+'''        internal static bool TryAim(Vector2 mouse, out Vector2 anchor)
        {
            WorldTile tile = World.world.GetTile(Mathf.FloorToInt(mouse.x), Mathf.FloorToInt(mouse.y));
            anchor = tile == null ? mouse : (Vector2)tile.posV3;
            return Custom(tile);
        }

        internal static bool TryCamp(out WorldTile camp)
        {
            camp = null;
            if (Built.Count == 0) return false;
            Wall inner = Built[0];
            foreach (Wall w in Built) if (w.Half < inner.Half) inner = w;
            for (int r = 0; r <= 6 && camp == null; r++)
                for (int dx = -r; dx <= r && camp == null; dx++)
                    for (int dy = -r; dy <= r; dy++)
                    {
                        WorldTile t = World.world.GetTile(inner.CenterX + dx, inner.CenterY + dy);
                        if (Titans.Land(t) && !t.isOnFire() && t.building == null &&
                            Vector2.Distance(t.posV3, new Vector2(inner.CenterX, inner.CenterY)) < inner.Radius - 3)
                        { camp = t; break; }
                    }
            return camp != null;
        }

        internal static float OuterExtent(Vector2 center)
        {
            float extent = 0;
            foreach (Wall wall in Built)
                extent = Mathf.Max(extent, Vector2.Distance(center, new Vector2(wall.CenterX, wall.CenterY)) + wall.Half);
            return extent;
        }

''' + s[end:]
p.write_text(s,encoding='utf-8')
# Tile-sized top planes: no opacity, shadow or facade extends into another tile.
OUT=ROOT/'src/AOT_TITAN_GRAPPLE/GameResources/aot/walls'
for key in range(20):
    if key==16:continue
    im=Image.new('RGBA',(16,16),'#b9bcaa');d=ImageDraw.Draw(im)
    for y in (4,9,14):
        d.line((0,y,15,y),fill='#999f91')
        for x in range((y//5%2)*4,16,8):d.line((x,y-4,x,y-1),fill='#a0a595')
    if key<16:
        for bit,rect in [(1,(0,0,1,15)),(2,(14,0,15,15)),(4,(0,0,15,1)),(8,(0,14,15,15))]:
            if not key&bit:d.rectangle(rect,fill='#eee8d5')
    else:
        d.rectangle((4,0,11,15),fill='#806e50')
        for y in range(1,16,4):d.line((4,y,11,y),fill='#c8ba96')
    im.save(OUT/f'deck_{key}.png')
print('Updated exact-footprint wall renderer and 19 deck textures')
