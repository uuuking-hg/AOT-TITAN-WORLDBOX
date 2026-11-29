using System.Collections.Generic;
using UnityEngine;

namespace AotWings
{
    // Separate saved terrain identities; visuals use the same pooled world
    // renderer and material as native walls, preserving depth, night and zoom.
    internal static class Walls
    {
        internal sealed class Wall
        {
            internal int CenterX, CenterY, Half;
            internal int Tiles;
            internal int Ring, Radius;
            internal bool Circular;
        }

        internal static readonly List<Wall> Built = new List<Wall>();
        private static float nextCheck;
        private static TopTileType cachedWallTile;
        private static TopTileType cornerTile, gateTile;
        private static readonly TopTileType[] ringTiles = new TopTileType[3];
        private static readonly TopTileType[,] ringGates = new TopTileType[3, 3];
        private static readonly List<TopTileType> allTypes = new List<TopTileType>();
        private static readonly Dictionary<TopTileType, int> ringOf = new Dictionary<TopTileType, int>();
        private static readonly Dictionary<TopTileType, int> gateAxis = new Dictionary<TopTileType, int>();
        private static readonly Dictionary<string, Sprite> art = new Dictionary<string, Sprite>();
        private static readonly Sprite[] gateSlices = new Sprite[9];
        private static readonly Sprite[] portalFrames = new Sprite[33];
        private static Sprite portalBlank;
        // block_height is what stops a body walking through: the native rule is
        // `getHeight() > Type.block_height` means walk through, and getHeight is
        // position_height plus the hitbox bonus. Three was only taller than a
        // standing human, so titans — whose hitbox bonus alone exceeds it — went
        // straight through the masonry. The ring walls are far taller than any
        // titan, so the blocking height has to match that, not a human's.
        internal const float MaximumHeight = 14f;
        private static float deckElevation;
        internal static float DeckElevation
        {
            get
            {
                if (deckElevation > 0) return deckElevation;
                Sprite smallest = Motions.DirectionFrame("titan", 0, false, "idle", 0);
                if (smallest == null) return 3.2f;
                float smallestHeight = smallest.bounds.size.y * (Main.Options.TitanScale * .1f * Titans.SmallestHeightFactor);
                return deckElevation = Mathf.Max(3.2f, Mathf.Ceil((smallestHeight + .45f) * 4) / 4);
            }
        }
        internal static float Height = MaximumHeight;
        private static void SetHeight(float height)
        {
            Height = height;
            foreach (TopTileType type in allTypes) type.block_height = height;
        }
        internal static int TextureCount { get { LoadArt(); return art.Count; } }

        internal static void Register()
        {
            cachedWallTile = RegisterType("aot_wall_maria", "#C5C2A8");
            cornerTile = RegisterType("aot_wall_maria_corner", "#D1CCB2");
            gateTile = RegisterType("aot_wall_maria_gate", "#786C53");
            ringTiles[0] = cachedWallTile; ringGates[0, 0] = gateTile;
            string[] names = { "maria", "rose", "sina" };
            for (int ring = 0; ring < 3; ring++)
            {
                if (ring > 0)
                {
                    ringTiles[ring] = RegisterType("aot_wall_" + names[ring], "#D9D6C7");
                    ringGates[ring, 0] = RegisterType("aot_wall_" + names[ring] + "_gate", "#AEA58F");
                }
                ringGates[ring, 1] = RegisterType("aot_wall_" + names[ring] + "_gate_w", "#D9D6C7");
                ringGates[ring, 2] = RegisterType("aot_wall_" + names[ring] + "_gate_e", "#D9D6C7");
                AddType(ringTiles[ring], ring, 0);
                for (int axis = 0; axis < 3; axis++) AddType(ringGates[ring, axis], ring, axis + 1);
            }
            AddType(cornerTile, 0, 0);
        }

        private static void AddType(TopTileType type, int ring, int axis)
        { allTypes.Add(type); ringOf[type] = ring; if (axis > 0) gateAxis[type] = axis; }

        private static int Axis(WorldTile tile)
        { int axis; return tile != null && tile.top_type != null && gateAxis.TryGetValue(tile.top_type, out axis) ? axis : 0; }

        private static TopTileType RegisterType(string id, string color)
        {
            var tile = AssetManager.top_tiles.clone(id, "wall_order");
            tile.sprites = AssetManager.top_tiles.get("wall_order").sprites;
            Sprite foundation = SpriteTextureLoader.getSprite("aot/walls/foundation");
            if (foundation != null)
            {
                tile.sprites = new TileSprites();
                tile.sprites.addVariation(Sprite.Create(foundation.texture, foundation.rect, new Vector2(0.5f, 0.5f), 8), id);
            }
            tile.block = tile.wall = true; tile.block_height = Height;
            tile.animated_wall = false; tile.color_hex = color;
            tile.color = Toolbox.makeColor(color); tile.strength = 4;
            tile.can_be_frozen = tile.burnable = tile.can_be_set_on_fire = false;
            return tile;
        }

        private static void LoadArt()
        {
            if (art.Count > 0) return;
            foreach (string name in new[] { "wall_h_0", "wall_h_1", "wall_h_2", "wall_h_3", "buttress", "wall_w", "wall_e", "tower", "gate_closed", "end_h_l", "end_h_r", "foundation", "gate_side_w", "gate_side_e" })
            {
                Sprite original = SpriteTextureLoader.getSprite("aot/walls/" + name);
                if (original == null) continue;
                // Four source pixels per world tile; bottom padding is 2 pixels.
                Sprite sprite = Sprite.Create(original.texture, original.rect,
                    new Vector2(0.5f, 4f / original.rect.height), 2);
                sprite.name = "aot_" + name; sprite.texture.filterMode = FilterMode.Point;
                art[name] = sprite;
            }
        }

        internal static bool Custom(WorldTile t)
        { return t != null && t.top_type != null && ringOf.ContainsKey(t.top_type); }

        internal static bool GateType(WorldTile tile) => Custom(tile) && Axis(tile) > 0;

        internal static int RingOf(WorldTile tile)
        {
            int ring;
            return tile!=null && tile.top_type!=null && ringOf.TryGetValue(tile.top_type,out ring)?ring:-1;
        }

        internal static Sprite SpriteFor(WorldTile t)
        {
            if (!Custom(t)) return null;
            LoadArt(); string key;
            if (t.top_type == cornerTile) key = "tower";
            else if (Axis(t) > 0) key = Axis(t) == 1 ? "gate_closed" : Axis(t) == 2 ? "gate_side_w" : "gate_side_e";
            else
            {
                bool l = Custom(t.tile_left), r = Custom(t.tile_right);
                bool u = Custom(t.tile_up), d = Custom(t.tile_down);
                if ((u || d) && !l && !r)
                    key = WestSide(t) ? "wall_w" : "wall_e";
                else if (!l) key = "end_h_l";
                else if (!r) key = "end_h_r";
                else key = t.x % 6 == 0 ? "buttress" : "wall_h_" + (t.x % 4);
            }
            Sprite value; return art.TryGetValue(key, out value) ? value : null;
        }

        private static bool WestSide(WorldTile tile)
        {
            foreach (Wall w in Built)
                if (w.Circular && w.Ring == ringOf[tile.top_type]) return tile.x < w.CenterX;
            // Follow the connected column to its corner, including after load.
            for (int y = tile.y; y <= Mathf.Min(tile.y + 80, MapBox.height - 1); y++)
            {
                WorldTile end = World.world.GetTile(tile.x, y);
                if (!Custom(end)) break;
                if (Custom(end.tile_right)) return true;
                if (Custom(end.tile_left)) return false;
            }
            return false;
        }

        internal static bool CoveredByGate(WorldTile tile)
        {
            if (!Custom(tile) || Axis(tile) > 0 || tile.top_type == cornerTile) return false;
            return GateOffset(tile) != int.MinValue;
        }

        private static int GateOffset(WorldTile tile)
        {
            if (Axis(tile) == 1) return 0;
            if (!Custom(tile) || Axis(tile) > 1) return int.MinValue;
            for (int dx = -4; dx <= 4; dx++)
            {
                WorldTile other = World.world.GetTile(tile.x + dx, tile.y);
                if (Custom(other) && Axis(other) == 1 && ringOf[other.top_type] == ringOf[tile.top_type]) return -dx;
            }
            return int.MinValue;
        }

        internal static Sprite RenderSprite(WorldTile tile)
        {
            if (!Custom(tile)) return null;
            int offset = GateOffset(tile);
            if (offset == int.MinValue || tile.top_type == cornerTile) return SpriteFor(tile);
            // Each solid gate cell draws its own four-pixel slice. Destroying a
            // cell opens a visible breach rather than leaving a phantom facade.
            LoadArt(); int index = offset + 4;
            if (gateSlices[index] == null)
            {
                Sprite gate = art["gate_closed"];
                gateSlices[index] = Sprite.Create(gate.texture,
                    new Rect(gate.rect.x + index * 8, gate.rect.y, 8, gate.rect.height),
                    new Vector2(0.5f, 4f / gate.rect.height), 2);
                gateSlices[index].name = "aot_gate_slice_" + index;
            }
            return gateSlices[index];
        }

        internal static Vector2 RenderSize { get { return Vector2.one; } }
        private static readonly Dictionary<int, Sprite> deckArt = new Dictionary<int, Sprite>();
        internal static Sprite DeckSprite(WorldTile tile)
        {
            if (!Custom(tile)) return null;
            int mask = (Custom(tile.tile_left) ? 1 : 0) | (Custom(tile.tile_right) ? 2 : 0) |
                (Custom(tile.tile_up) ? 4 : 0) | (Custom(tile.tile_down) ? 8 : 0);
            int axis = Axis(tile);
            if (UsesPortal(tile) && PortalComplete(RingOf(tile))) return PortalBlank();
            int key = axis > 0 ? 16 + axis : mask;
            Sprite sprite;
            if (deckArt.TryGetValue(key, out sprite)) return sprite;
            Sprite source = SpriteTextureLoader.getSprite("aot/walls/deck_" + key);
            if (source == null) return null;
            sprite = Sprite.Create(source.texture, source.rect, new Vector2(0.5f, 0.5f), 16);
            sprite.name = "aot_deck_" + key; sprite.texture.filterMode = FilterMode.Point;
            return deckArt[key] = sprite;
        }
        private static bool UsesPortal(WorldTile tile)
        {
            if (!ScenarioGates.Available || !Custom(tile)) return false;
            CampaignSave save = Campaign.Save;
            int dx = Mathf.Abs(tile.x - save.WallX);
            if (dx > ScenarioLayout.GateHalfWidth) return false;
            int ring = RingOf(tile);
            int front = ScenarioLayout.GateY(save.WallY, save.WallRadius, ring);
            return dx <= ScenarioGates.HalfWidth(save, ring) && tile.y >= front && tile.y <= front + 6;
        }

        private static bool PortalComplete(int ring)
        {
            CampaignSave save = Campaign.Save;
            if ((save.WideGates & (1 << ring)) == 0) return false;
            int y = ScenarioLayout.GateY(save.WallY, save.WallRadius, ring);
            bool open = (save.OpenGates & (1 << ring)) != 0;
            int half = ScenarioGates.HalfWidth(save, ring);
            int depth = save.WallRadius >= 64 ? 3 : save.WallRadius >= 40 ? 2 : 1;
            for (int dx = -half; dx <= half; dx++)
                for (int dy = 0; dy < depth; dy++)
                {
                    WorldTile tile = World.world.GetTile(save.WallX + dx, y + dy);
                    if (tile == null || (open ? tile.top_type != TopTileLibrary.road : RingOf(tile) != ring))
                        return false;
                }
            return true;
        }

        private static Sprite PortalBlank()
        {
            if (portalBlank == null) portalBlank = SpriteTextureLoader.getSprite("aot/walls/portal/blank");
            return portalBlank;
        }

        private static Sprite PortalFrame(int frame)
        {
            if (portalFrames[frame] != null) return portalFrames[frame];
            Sprite source = SpriteTextureLoader.getSprite("aot/walls/portal/lift_" + frame);
            if (source == null) return null;
            Sprite sprite = Sprite.Create(source.texture, source.rect, new Vector2(.5f, 4f / source.rect.height), 8);
            sprite.texture.filterMode = FilterMode.Point;
            return portalFrames[frame] = sprite;
        }

        internal static void Draw(QuantumSpriteAsset pool)
        {
            if (!Main.Playing) return;
            float elevation = DeckElevation;
            LoadArt();
            bool scenario = ScenarioGates.Available;
            int portals = 0;
            if (scenario)
                for (int ring = 0; ring < 3; ring++)
                    if (PortalComplete(ring)) portals |= 1 << ring;
            foreach (var type in allTypes)
                foreach (WorldTile tile in type.getCurrentTiles())
                {
                    if (!tile.zone.visible) continue;
                    if (scenario && UsesPortal(tile) && (portals & (1 << ringOf[type])) != 0) continue;
                    if (RingOf(tile.tile_down) != ringOf[type] &&
                        art.TryGetValue("wall_h_" + (tile.x & 3), out Sprite face))
                    {
                        // Stretch the original narrow masonry strip upward from its foot.
                        // Each column uses exactly the width of one wall cell.
                        Vector3 foot = tile.posV3;
                        foot.y -= .5f;
                        DrawPart(pool, face, foot, 1f / face.bounds.size.x, elevation / face.bounds.max.y);
                    }
                    DrawPart(pool, DeckSprite(tile), tile.posV3 + Vector3.up * elevation);
                }
            if (portals == 0) return;
            CampaignSave save = Campaign.Save;
            for (int ring = 0; ring < 3; ring++)
            {
                if ((portals & (1 << ring)) == 0) continue;
                int y = ScenarioLayout.GateY(save.WallY, save.WallRadius, ring);
                WorldTile tile = World.world.GetTile(save.WallX, y);
                if (!tile.zone.visible && !World.world.GetTile(save.WallX - 5, y).zone.visible &&
                    !World.world.GetTile(save.WallX + 5, y).zone.visible) continue;
                float lift = Mathf.SmoothStep(0, 1, ScenarioGates.Lift(ring));
                Sprite portal = PortalFrame(Mathf.RoundToInt(lift * 32));
                // The stone lintel is 46 pixels above the frame pivot.
                DrawPart(pool, portal, tile.posV3, 1, elevation / (46f / 8));
            }
        }

        private static void DrawPart(QuantumSpriteAsset pool, Sprite sprite, Vector3 position,
            float scaleX = 1, float scaleY = 1)
        {
            if (sprite == null) return;
            QuantumSprite item = Next(pool.group_system); item.setSprite(sprite);
            SpriteRenderer renderer = item.GetComponent<SpriteRenderer>();
            renderer.spriteSortPoint = UnityEngine.SpriteSortPoint.Pivot;
            renderer.sortingOrder = 0;
            renderer.sortingLayerName = "Objects";
            Color tint = Color.white; item.setColor(ref tint);
            position.z = 0;
            item.setPosOnly(ref position); item.setScale(scaleX, scaleY);
            item.setSharedMat(LibraryMaterials.instance.mat_world_object);
        }

        private static readonly System.Func<QuantumSpriteGroupSystem, QuantumSprite> Next =
            (System.Func<QuantumSpriteGroupSystem, QuantumSprite>)System.Delegate.CreateDelegate(typeof(System.Func<QuantumSpriteGroupSystem, QuantumSprite>), HarmonyLib.AccessTools.Method(typeof(QuantumSpriteGroupSystem), "getNext"));
        private static readonly System.Reflection.MethodInfo ClearNature = HarmonyLib.AccessTools.Method(typeof(Building), "startDestroyBuilding");

        internal static bool TryAim(Vector2 mouse, out Vector2 anchor)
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

        // Resolve a *blocking* top tile at runtime instead of hard-coding an id:
        // the exact library entry differs between game versions, and a wrong guess
        // would silently produce a walkable "wall".
        private static TopTileType ResolveWallTile()
        {
            if (cachedWallTile != null) return cachedWallTile;
            // Prefer masonry with actual sprites over the first blocking entry (snow).
            TopTileType masonry = AssetManager.top_tiles.get("wall_order");
            if (masonry != null && masonry.block && masonry.sprites != null) return cachedWallTile = masonry;
            foreach (TopTileType tile in AssetManager.top_tiles.list)
            {
                if (tile == null || !tile.block || tile.liquid || tile.lava || tile.sprites == null) continue;
                cachedWallTile = tile;
                break;
            }
            if (cachedWallTile == null)
                foreach (TopTileType tile in AssetManager.top_tiles.list)
                    if (tile != null && tile.mountains && !tile.liquid && !tile.lava) { cachedWallTile = tile; break; }
            return cachedWallTile;
        }

        internal static void Clear()
        {
            Built.Clear();
            SetHeight(MaximumHeight);
            nextCheck = 0;
        }

        internal static bool IsWallTile(WorldTile tile)
        {
            TopTileType wall = ResolveWallTile();
            return Custom(tile) || (tile != null && wall != null && tile.top_type == wall);
        }

        // Prefer flat, dry, unclaimed ground so the ring never cuts a lake or an
        // existing kingdom in half.
        internal static bool FindFlatSpot(out int cx, out int cy, int half)
        {
            int bestX = -1, bestY = -1, bestScore = int.MinValue;
            for (int x = 28 + half; x < MapBox.width - 28 - half; x += 5)
                for (int y = 28 + half; y < MapBox.height - 28 - half; y += 5)
                {
                    bool ok = true;
                    int score = 0;
                    for (int dx = -half; dx <= half && ok; dx += 3)
                        for (int dy = -half; dy <= half; dy += 3)
                        {
                            WorldTile t = World.world.GetTile(x + dx, y + dy);
                            if (!SafeSite(t)) { ok = false; break; }
                            score++;
                        }
                    if (!ok || !PerimeterSafe(x, y, half)) continue;
                    // Penalise walls that would sit on top of a settlement.
                    int distanceToCentre = Mathf.Abs(x - MapBox.width / 2) + Mathf.Abs(y - MapBox.height / 2);
                    score -= distanceToCentre / 8;
                    if (score > bestScore) { bestScore = score; bestX = x; bestY = y; }
                }
            cx = bestX; cy = bestY;
            return bestX >= 0;
        }

        internal static Wall Build(int cx, int cy, int half)
        {
            half = Mathf.Clamp(half, 6, 40);
            if (!PerimeterSafe(cx, cy, half)) return null;
            TopTileType wall = ResolveWallTile();
            if (wall == null) { Main.Notify("缺少山地地块类型，无法筑墙"); return null; }
            int tiles = 0;
            for (int i = -half; i <= half; i++)
            {
                tiles += Place(cx + i, cy - half, wall);
                tiles += Place(cx + i, cy + half, wall);
                if (i > -half && i < half)
                {
                    tiles += Place(cx - half, cy + i, wall);
                    tiles += Place(cx + half, cy + i, wall);
                }
            }
            var built = new Wall { CenterX = cx, CenterY = cy, Half = half, Tiles = tiles };
            foreach (int dx in new[] { -half, half })
                foreach (int dy in new[] { -half, half })
                    World.world.GetTile(cx + dx, cy + dy).setTopTileType(cornerTile);
            World.world.GetTile(cx, cy - half).setTopTileType(gateTile);
            Built.Add(built);
            Main.LogInfo("AOT_WALL center=" + cx + "," + cy + " half=" + half + " tiles=" + tiles);
            return built;
        }

        internal static bool FindCitadelSite(out int cx, out int cy, out int radius)
        {
            cx = cy = -1; radius = 0;
            Vector2 view = Camera.main == null ? new Vector2(MapBox.width/2, MapBox.height/2) : (Vector2)Camera.main.transform.position;
            foreach (int outer in new[] { 128, 112, 96, 80, 72, 64, 56, 48, 40, 32 })
            {
                var relative = WallPlan.Create(0, 0, outer);
                int extent = outer + WallPlan.District(outer) + 2;
                float best = float.MaxValue;
                for (int x = extent; x < MapBox.width-extent; x += 4)
                    for (int y = extent; y < MapBox.height-extent; y += 4)
                    {
                        float distance = (new Vector2(x,y)-view).sqrMagnitude;
                        if (distance >= best || !CampSite(x,y,outer)) continue;
                        bool safe = true;
                        foreach (WallPlan.Cell cell in relative)
                            if (!FoundationSite(World.world.GetTile(x+cell.X,y+cell.Y))) { safe = false; break; }
                        if (!safe) continue;
                        best = distance; cx = x; cy = y; radius = outer;
                    }
                if (cx >= 0) return true;
            }
            return false;
        }

        internal static bool BuildCitadel(int cx, int cy, int outer, bool scenario = false)
        {
            if (outer<24 || outer>(scenario?ScenarioLayout.MaxWallRadius:128))return false;
            var cells = WallPlan.Create(cx,cy,outer);
            // Check the entire plan before writing any tile: no half-built rings.
            foreach (WallPlan.Cell cell in cells)
                if (!FoundationSite(World.world.GetTile(cell.X,cell.Y))) return false;
            SetHeight(MaximumHeight);
            int[] counts = new int[3];
            foreach (WallPlan.Cell cell in cells)
            {
                TopTileType type = cell.Gate == 0 ? ringTiles[cell.Ring] : ringGates[cell.Ring,cell.Gate-1];
                Place(cell.X,cell.Y,type); counts[cell.Ring]++;
            }
            for (int ring = 0; ring < 3; ring++)
            {
                int r = WallPlan.Radius(outer,ring);
                Built.Add(new Wall { CenterX=cx, CenterY=cy, Half=r+WallPlan.District(r), Radius=r,
                    Tiles=counts[ring], Ring=ring, Circular=true });
            }
            Main.LogInfo("AOT_CITADEL center=" + cx + "," + cy + " radius=" + outer + " tiles=" + cells.Count);
            Campaign.RememberWalls(cx,cy,outer);
            return true;
        }

        internal static void Focus()
        {
            if (Built.Count == 0 || Camera.main == null) return;
            if (ControllableUnit.isControllingUnit()) Titans.ReleasePossession();
            Wall outer = Built[0];
            foreach (Wall w in Built) if (w.Half > outer.Half) outer = w;
            Camera camera = Camera.main;
            MoveCamera move = camera.GetComponent<MoveCamera>();
            if (move != null) move.forceZoom(outer.Half + Height + 8);
            camera.transform.position = new Vector3(outer.CenterX-7,outer.CenterY+Height*0.45f,camera.transform.position.z);
        }

        private static bool SafeSite(WorldTile tile)
        {
            return Titans.Land(tile) && !tile.isOnFire() && (tile.building == null || !tile.building.isCiv()) &&
                (tile.zone == null || !tile.zone.hasCity());
        }

        private static bool CampSite(int cx,int cy,int outer)
        {
            // A walkable center alone can be a tiny gap in a mountain. Reserve
            // an actual settlement area before committing any wall tiles.
            int half=Mathf.Min(16,WallPlan.Radius(outer,2)-6);
            if(half<10)return false;
            for(int x=-half;x<=half;x+=2)for(int y=-half;y<=half;y+=2)
                if(!SafeSite(World.world.GetTile(cx+x,cy+y)))return false;
            return true;
        }

        // Replacing a mountain's top tile with masonry keeps the foundation
        // solid. Avoid shrinking a whole city because one wall crosses rock.
        private static bool FoundationSite(WorldTile tile)
        {
            return tile != null && tile.data != null && tile.Type != null && tile.main_type != null &&
                !tile.is_liquid && !tile.Type.lava && !tile.main_type.liquid && !tile.main_type.lava &&
                !Custom(tile) && (Titans.Land(tile) || tile.Type.mountains) && !tile.isOnFire() &&
                (tile.building == null || !tile.building.isCiv()) && (tile.zone == null || !tile.zone.hasCity());
        }

        private static bool PerimeterSafe(int cx, int cy, int half)
        {
            for (int i = -half; i <= half; i++)
                if (!SafeSite(World.world.GetTile(cx + i, cy - half)) || !SafeSite(World.world.GetTile(cx + i, cy + half)) ||
                    !SafeSite(World.world.GetTile(cx - half, cy + i)) || !SafeSite(World.world.GetTile(cx + half, cy + i))) return false;
            return true;
        }

        private static int Place(int x, int y, TopTileType wall)
        {
            WorldTile tile = World.world.GetTile(x, y);
            if (tile == null || tile.Type == null) return 0;
            // Leave water and lava alone: a wall through a lake would strand units.
            if (tile.Type.liquid || tile.Type.lava) return 0;
            if (tile.building != null && !tile.building.isCiv()) ClearNature.Invoke(tile.building, null);
            tile.setTopTileType(wall);
            return 1;
        }

        internal static WorldTile NearestSegment(Vector2 position, int ring, System.Predicate<WorldTile> accept = null)
        {
            WorldTile best=null; float nearest=float.MaxValue;
            foreach(TopTileType type in allTypes)
            {
                if(ring>=0 && ringOf[type]!=ring)continue;
                foreach(WorldTile tile in type.getCurrentTiles())
                {
                    float distance=((Vector2)tile.posV3-position).sqrMagnitude;
                    if (distance < nearest && (accept == null || accept(tile))) { nearest = distance; best = tile; }
                }
            }
            return best;
        }

        internal static WorldTile NearestSegment(Vector2 position)
        { return NearestSegment(position,-1); }

        internal static Wall SiegeBoundary(int ring)
        {
            CampaignSave save=Campaign.Save;
            if(save!=null && save.WallRadius>=24)
            {
                int radius=WallPlan.Radius(save.WallRadius,ring);
                return new Wall
                {
                    CenterX=save.WallX, CenterY=save.WallY, Ring=ring, Radius=radius,
                    Half=radius+WallPlan.District(radius), Circular=true
                };
            }
            foreach(Wall wall in Built)
                if(wall.Ring==ring)return wall;
            return null;
        }

        internal static bool WithinBoundary(Wall wall,Vector2 position,int margin=0)
        {
            int x=Mathf.FloorToInt(position.x)-wall.CenterX;
            int y=Mathf.FloorToInt(position.y)-wall.CenterY;
            return wall.Circular ? WallPlan.Inside(x,y,Mathf.Max(0,wall.Radius+margin)) :
                Mathf.Abs(x)<=wall.Half+margin && Mathf.Abs(y)<=wall.Half+margin;
        }

        private static List<WallPlan.Cell> campaignWallPlan;
        private static int plannedX,plannedY,plannedRadius;

        private static List<WallPlan.Cell> CampaignWallPlan(CampaignSave save)
        {
            if(campaignWallPlan==null || plannedX!=save.WallX || plannedY!=save.WallY || plannedRadius!=save.WallRadius)
            {
                plannedX=save.WallX;
                plannedY=save.WallY;
                plannedRadius=save.WallRadius;
                campaignWallPlan=WallPlan.Create(plannedX,plannedY,plannedRadius);
            }
            return campaignWallPlan;
        }

        internal static int RepairCampaign(bool apply, int limit = int.MaxValue)
        {
            if(Campaign.Save==null||Campaign.Save.WallRadius<24)return 0;
            int count=0;
            CampaignSave save=Campaign.Save;
            foreach(WallPlan.Cell cell in CampaignWallPlan(save))
            {
                if (cell.Ring < SiegeEvents.FrontRing) continue;
                if((save.OpenGates&(1<<cell.Ring))!=0&&ScenarioLayout.GateCell(cell,save.WallX,save.WallY,save.WallRadius,ScenarioGates.HalfWidth(save,cell.Ring)))continue;
                WorldTile t=World.world.GetTile(cell.X,cell.Y);
                if(t==null || Custom(t) || !Titans.Land(t) || t.building!=null || t.isOnFire())continue;
                if(apply)Place(cell.X,cell.Y,cell.Gate==0?ringTiles[cell.Ring]:ringGates[cell.Ring,cell.Gate-1]);
                count++;
                if (count >= limit) break;
            }
            return count;
        }

        internal static void SurveyDamage(Vector2[] breaches, int[] missing)
        {
            CampaignSave save = Campaign.Save;
            if (save == null || save.WallRadius < 24) return;
            foreach (WallPlan.Cell cell in CampaignWallPlan(save))
            {
                if (cell.Ring < SiegeEvents.FrontRing) continue;
                WorldTile tile = World.world.GetTile(cell.X, cell.Y);
                if (tile == null || RingOf(tile) == cell.Ring ||
                    (save.OpenGates & (1 << cell.Ring)) != 0 && ScenarioLayout.GateCell(cell,
                        save.WallX, save.WallY, save.WallRadius, ScenarioGates.HalfWidth(save, cell.Ring))) continue;
                int sector = cell.Ring * 4 + WallDefense.Face(cell.X - save.WallX, cell.Y - save.WallY);
                if (missing[sector] == 0) breaches[sector] = tile.posV3;
                missing[sector]++;
            }
        }

        internal static bool ToggleScenarioGate(WorldTile clicked,GodPower power)
        {
            if (!ScenarioGates.Available || clicked == null) return false;
            CampaignSave save = Campaign.Save;
            for (int ring = 0; ring < 3; ring++)
            {
                if (Mathf.Abs(clicked.x - save.WallX) > 6 ||
                    Mathf.Abs(clicked.y - ScenarioLayout.GateY(save.WallY, save.WallRadius, ring)) > 5) continue;
                bool open = (save.OpenGates & (1 << ring)) == 0;
                if (ScenarioGates.Request(ring, open))
                {
                    ScenarioGates.Manual(ring);
                    Main.Notify(ScenarioLayout.SouthDistricts[ring] + (open ? "正在升起城门。" : "正在落下城门。"));
                    return true;
                }
                Main.Notify("城门正在移动、门洞被占用或已受损。");
                return false;
            }
            Main.Notify("请点选三道城墙的南门。");
            return false;
        }

        internal static void UpgradeScenarioGates()
        {
            CampaignSave save = Campaign.Save;
            for (int ring = 0; ring < 3; ring++)
            {
                int bit = 1 << ring;
                if ((save.WideGates & bit) != 0) continue;
                if ((save.OpenGates & bit) != 0)
                {
                    var flank = new List<WallPlan.Cell>();
                    foreach (WallPlan.Cell cell in CampaignWallPlan(save))
                        if (cell.Ring == ring && ScenarioLayout.GateCell(cell, save.WallX, save.WallY, save.WallRadius) &&
                            Mathf.Abs(cell.X - save.WallX) > 2) flank.Add(cell);
                    if (flank.Exists(cell => !Custom(World.world.GetTile(cell.X, cell.Y)))) continue;
                    foreach (WallPlan.Cell cell in flank)
                        World.world.GetTile(cell.X, cell.Y).setTopTileType(TopTileLibrary.road);
                    TitanNavigation.Clear();
                }
                save.WideGates |= bit;
            }
        }

        internal static bool SetScenarioGates(int openGates, bool requireClear, bool apply = true)
        {
            if (!ScenarioGates.Available) return false;
            CampaignSave save = Campaign.Save;
            int changed = save.OpenGates ^ openGates;
            if (changed == 0) return false;

            var cells = new List<WallPlan.Cell>();
            var closingCells = new HashSet<Vector2Int>();
            foreach (WallPlan.Cell cell in CampaignWallPlan(save))
            {
                int bit = 1 << cell.Ring;
                if ((changed & bit) == 0 ||
                    !ScenarioLayout.GateCell(cell, save.WallX, save.WallY, save.WallRadius, ScenarioGates.HalfWidth(save, cell.Ring))) continue;
                WorldTile tile = World.world.GetTile(cell.X, cell.Y);
                bool opening = (openGates & bit) != 0;
                if (tile == null || tile.isOnFire() || tile.building != null ||
                    (opening ? !Custom(tile) : !Titans.Land(tile) || tile.top_type != TopTileLibrary.road)) return false;
                cells.Add(cell);
                if (!opening) closingCells.Add(new Vector2Int(cell.X, cell.Y));
            }

            if (requireClear && closingCells.Count > 0)
                foreach (Actor actor in World.world.units)
                {
                    if (actor == null || !actor.exists || !actor.isAlive()) continue;
                    // Only hold the gate for people on the ground. A titan
                    // standing in the gateway used to block every closing
                    // attempt, so the gate cycled open and shut forever and let
                    // the whole wave walk in through a door nobody could close.
                    // Soldiers walking the parapet above the gate share the
                    // column with the doorway cell, so height has to be checked
                    // too or the wall patrol holds the gate open for good.
                    if (!Titans.HumanPrey(actor)) continue;
                    if (actor.position_height > 1f) continue;
                    Vector2 p = actor.current_position;
                    if (Mathf.Abs(p.x - save.WallX - .5f) > ScenarioLayout.GateHalfWidth + 1) continue;
                    for (int x = Mathf.FloorToInt(p.x - .22f); x <= Mathf.FloorToInt(p.x + .22f); x++)
                        for (int y = Mathf.FloorToInt(p.y - .22f); y <= Mathf.FloorToInt(p.y + .22f); y++)
                            if (closingCells.Contains(new Vector2Int(x, y))) return false;
                }

            if (!apply) return cells.Count > 0;

            foreach (WallPlan.Cell cell in cells)
            {
                WorldTile tile = World.world.GetTile(cell.X, cell.Y);
                if ((openGates & (1 << cell.Ring)) != 0) tile.setTopTileType(TopTileLibrary.road);
                else Place(cell.X, cell.Y, cell.Gate == 0 ? ringTiles[cell.Ring] : ringGates[cell.Ring, cell.Gate - 1]);
            }
            save.OpenGates = openGates;
            TitanNavigation.Clear();
            Campaign.Persist();
            return true;
        }

        internal static WorldTile FirstSegment(Vector2 start,Vector2 end)
        {
            int steps=Mathf.CeilToInt(Vector2.Distance(start,end)*3);
            for(int i=0;i<=steps;i++)
            {
                Vector2 point=Vector2.Lerp(start,end,steps==0?0:(float)i/steps);
                WorldTile tile=World.world.GetTile(Mathf.FloorToInt(point.x),Mathf.FloorToInt(point.y));
                if(Custom(tile))return tile;
            }
            return null;
        }

        internal static int Breach(WorldTile impact,Vector2 direction,float halfWidth=3.1f,bool protectGate=false)
        {
            if(!Custom(impact))return 0;
            int ring=ringOf[impact.top_type],removed=0;
            if(direction.sqrMagnitude<0.01f)direction=Vector2.up;
            direction.Normalize();Vector2 side=new Vector2(-direction.y,direction.x);
            halfWidth=Mathf.Clamp(halfWidth,3.1f,6.1f);
            int reach=Mathf.CeilToInt(halfWidth+7);
            // Armored: seven tiles wide; Colossal: thirteen. Both cut the deck.
            // Restrict damage to this ring and custom masonry, leaving the
            // next defensive ring and native buildings/terrain intact.
            for(int x=impact.x-reach;x<=impact.x+reach;x++)
                for(int y=impact.y-reach;y<=impact.y+reach;y++)
                {
                    WorldTile tile=World.world.GetTile(x,y);
                    if(!Custom(tile) || ringOf[tile.top_type]!=ring)continue;
                    if (protectGate && (GateType(tile) || ScenarioGates.InGateArea(tile, ring))) continue;
                    Vector2 delta=(Vector2)tile.posV3-(Vector2)impact.posV3;
                    if(Mathf.Abs(Vector2.Dot(delta,side))>halfWidth || Mathf.Abs(Vector2.Dot(delta,direction))>6)continue;
                    tile.setTopTileType(null);
                    if(tile.Type.block || tile.Type.mountains)tile.setTileType("soil_low");
                    removed++;
                }
            return removed;
        }

        internal static bool Contains(Vector2 position, float margin)
        {
            foreach (Wall w in Built)
                if (w.Circular ? WallPlan.Inside(Mathf.RoundToInt(position.x-w.CenterX),Mathf.RoundToInt(position.y-w.CenterY),w.Radius+Mathf.RoundToInt(margin)) :
                    Mathf.Abs(position.x - w.CenterX) <= w.Half + margin && Mathf.Abs(position.y - w.CenterY) <= w.Half + margin) return true;
            return false;
        }

        internal static void Tick()
        {
            if (Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 2;
            // Reconstruct from the three saved tile IDs on world load, rather
            // than storing a second world file or changing native masonry.
            Built.Clear();
            for (int ring = 0; ring < 3; ring++)
            {
                int count=0,minX=int.MaxValue,maxX=0,minY=int.MaxValue,maxY=0; bool legacy=false;
                foreach (TopTileType type in allTypes)
                {
                    if (ringOf[type] != ring) continue;
                    foreach (WorldTile tile in type.getCurrentTiles())
                    {
                        count++; minX=Mathf.Min(minX,tile.x);maxX=Mathf.Max(maxX,tile.x);
                        minY=Mathf.Min(minY,tile.y);maxY=Mathf.Max(maxY,tile.y);
                        if (type == cornerTile) legacy=true;
                    }
                }
                if (count == 0) continue;
                CampaignSave save = Campaign.Save;
                if (!legacy && save != null && save.WallRadius >= 24)
                {
                    Wall boundary = SiegeBoundary(ring);
                    boundary.Tiles = count;
                    Built.Add(boundary);
                    continue;
                }
                bool circular = !legacy;
                int half=Mathf.Max(maxX-minX,maxY-minY)/2,radius=half;
                if (circular)
                    for (int r=8;r<=ScenarioLayout.MaxWallRadius;r++) if (r+WallPlan.District(r)==half) { radius=r;break; }
                Built.Add(new Wall { CenterX=(minX+maxX)/2,CenterY=(minY+maxY)/2,Half=half,Radius=radius,Ring=ring,Circular=circular,Tiles=count });
            }
            float tallest = 0;
            foreach (Wall w in Built)
                tallest = Mathf.Max(tallest, w.Circular
                    ? Mathf.Clamp(w.Radius * 0.25f, MaximumHeight * .75f, MaximumHeight)
                    : MaximumHeight);
            SetHeight(tallest > 0 ? tallest : MaximumHeight);
        }
    }
}
