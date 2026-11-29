using System;
using System.IO;
using HarmonyLib;
using UnityEngine;

// ===== 开发用自检与启动报告。只在被显式调用时执行。 =====

namespace AotWings
{
    internal static class Diagnostics
    {
        private static bool tested;
        private static float nextPoll;
        internal static void WriteStartup()
        {
            string report = "AOT " + Main.Version + " startup " + DateTime.Now.ToString("s") + "\n";
            report += "Game: " + Application.version + " | Unity: " + Application.unityVersion + "\n";
            report += "Audio: FMOD loaded="+Sounds.Loaded+"/"+Sounds.CustomClipCount+" errors="+Sounds.Errors+" | cannon: native grenade ExplosionSmall\n";
            foreach (string method in new[] { "getHit", "updateStats", "updateMovement", "u10_checkSmoothMovement", "updatePossessedMovementTowards", "pokeFromAvatarUI" })
            {
                var info = Harmony.GetPatchInfo(AccessTools.Method(typeof(Actor), method));
                report += method + ": " + (info != null && info.Owners.Contains(Main.HarmonyId) ? "PATCHED" : "MISSING") + "\n";
            }
            foreach (System.Type type in new[] { typeof(HotkeyAsset), typeof(ControllableUnit), typeof(Actor) })
                foreach (string name in type == typeof(HotkeyAsset) ? new[] { "isJustPressed", "isHolding" } :
                    type == typeof(ControllableUnit) ? new[] { "isAttackPressedRight", "isAttackJustPressedRight", "isAttackPressedLeft", "isAttackJustPressedLeft" } :
                    new[] { "updateFall", "updateVelocity" })
                {
                    var info = Harmony.GetPatchInfo(AccessTools.Method(type, name));
                    report += type.Name + "." + name + ": " + (info != null && info.Owners.Contains(Main.HarmonyId) ? "PATCHED" : "MISSING") + "\n";
                }
            report += "Controls: " + Controls.Help + "\n";
            var animationPatch = Harmony.GetPatchInfo(AccessTools.Method(typeof(ActorManager), "precalculateRenderDataNormal"));
            report += "ActorManager.precalculateRenderDataNormal: " + (animationPatch != null && animationPatch.Owners.Contains(Main.HarmonyId) ? "PATCHED" : "MISSING") + "\n";
            File.WriteAllText(Path.Combine(Main.Folder, "startup-report.txt"), report);
        }

        internal static void Tick()
        {
            if (Time.unscaledTime < nextPoll) return;
            nextPoll = Time.unscaledTime + 0.5f;
            string steamPreview=Path.Combine(Main.Folder,"steam-preview.flag");
            if(File.Exists(steamPreview))
            {
                File.Delete(steamPreview);
                WorldTile spot=Events.SafeNear(Camera.main.transform.position,10);
                if(spot!=null)
                {
                    Actor test=Titans.Spawn(spot);
                    AccessTools.Method(typeof(Actor),"getHit").Invoke(test,new object[]{test.getMaxHealth()*4f,false,AttackType.Divine,null,false,false,false});
                    test.checkDeath();
                }
            }
            string snapshot = Path.Combine(Main.Folder, "runtime-status.flag");
            if (File.Exists(snapshot))
            {
                File.Delete(snapshot);
                WriteRuntimeStatus();
            }

            string flag = Path.Combine(Main.Folder, "run-self-test.flag");
            if (tested || !File.Exists(flag)) return;
            WorldTile readyTile = World.world.GetTile(0, 0);
            if (readyTile == null || readyTile.data == null || readyTile.Type == null) return;
            tested = true;
            Campaign.Suppress=true;
            File.Delete(flag);
            var report = new System.Text.StringBuilder();
            Actor titan = null, scout = null;
            Actor previousControl = ControllableUnit.getControllableUnit();
            float previousTime = Main.SimulationTime;
            var initialUnits = new System.Collections.Generic.HashSet<long>();
            foreach (Actor a in World.world.units) initialUnits.Add(a.id);
            var terrain = new System.Collections.Generic.Dictionary<WorldTile, TopTileType>();
            try
            {
                WorldTile tile = null;
                for (int x = 10; x < MapBox.width - 10 && tile == null; x += 3)
                    for (int y = 10; y < MapBox.height - 10; y += 3)
                    {
                        var t = World.world.GetTile(x, y);
                        if (Titans.Land(t) && Titans.Land(World.world.GetTile(x, y - 4)) && Titans.Land(World.world.GetTile(x, y + 4))) { tile = t; break; }
                    }
                if (tile == null) { tested = false; return; }
                var frames = SpriteTextureLoader.getSpriteList("aot/titan/main");
                Check(Sounds.Loaded==Sounds.CustomClipCount && Sounds.Errors==0,"all custom WAV/MP3 clips loaded through native FMOD (cannon uses native grenade event)",report);
                Check(frames != null && frames.Length >= 4, "four titan animation frames loaded", report);
                titan = Titans.Spawn(tile);
                scout = Titans.SpawnScout(World.world.GetTile(tile.x, tile.y - 4), false);
                Check(titan.kingdom != null && scout.kingdom != null, "both actors have initialized kingdoms", report);
                Check(titan != null && titan.getMaxHealth() >= Main.Options.TitanHealth, "titan spawned with configured health", report);
                Check(titan.asset.default_clan_traits.Count == 0, "titan asset does not inherit bandit explosive-blood clan defaults", report);
                var healthStats = (BaseStats)AccessTools.Field(typeof(Actor), "stats").GetValue(titan);
                healthStats["health"] = 50;
                Titans.Refresh(titan);
                Check(titan.getMaxHealth() >= Main.Options.TitanHealth, "native stat recalculation preserves titan health minimum", report);
                Check(scout != null && Titans.IsScout(scout), "scout trait applied", report);
                Check(SpriteTextureLoader.getSpriteList("aot/animation/scout").Length == 38, "38 scout action frames loaded", report);
                Check(SpriteTextureLoader.getSpriteList("aot/animation/titan").Length == 30, "30 titan action frames loaded", report);
                Check(Motions.SpriteFor(scout) != null && Motions.SpriteFor(titan) != null, "both actors resolve native-rendered animation poses", report);
                foreach (string kind in new[] { "scout", "titan" })
                    for (int variant = 0; variant < (kind == "titan" ? Titans.LookCount : 3); variant++)
                    {
                        string[] actions = kind == "scout" ? new[] { "idle", "run", "launch", "flight", "boost", "slash1", "slash2", "land" } :
                            new[] { "idle", "walk", "windup", "attack", "recover", "hurt", "fall" };
                        bool complete = true;
                        foreach (string action in actions)
                        {
                            int count = action == "run" || action == "walk" || action.StartsWith("slash") ? 6 : 4;
                            for (int f = 0; f < count; f++)
                            {
                                Sprite frame = Motions.PreviewFrame(kind, variant, action, f);
                                Sprite baseline = Motions.PreviewFrame(kind, 0, action, f);
                                Sprite left = Motions.DirectionFrame(kind,variant,true,action,f);
                                Sprite right = Motions.DirectionFrame(kind,variant,false,action,f);
                                int size = kind == "scout" ? 32 : 40;
                                complete &= frame != null && frame.rect.width == size && frame.rect.height == size &&
                                    frame.texture.filterMode == FilterMode.Point &&
                                    left != null && right != null && left != right && left.name.Contains("_left/") && right.name.Contains("_right/") &&
                                    baseline != null && Mathf.Abs(frame.bounds.size.x-baseline.bounds.size.x) < 0.001f;
                            }
                        }
                        Check(complete, kind + " appearance " + variant + " has every action frame at a consistent world scale", report);
                    }
                HotkeyAsset zoom = AssetManager.hotkey_library.get("zoom_in");
                KeyCode nativeKey = zoom.default_key_1;
                KeyCode modKey = Controls.Hook;
                try
                {
                    zoom.default_key_1 = modKey; Controls.CheckNativeBindings();
                    Check(Controls.Hook != modKey && Controls.Hook != KeyCode.None, "live native key conflict moves ODM to a free key", report);
                }
                finally { zoom.default_key_1 = nativeKey; Controls.Load(); Controls.CheckNativeBindings(); }
                TitanState state = Titans.Track(titan); state.Facing = Vector2.up;
                bool nape;
                scout.position_height=0;
                Check(!Titans.AtNape(state,scout),"a grounded scout cannot strike the nape of a standing titan",report);
                scout.position_height=OdmGeometry.NapeAltitude(state,scout);
                float rear = Titans.ModifyDamage(titan, scout, 100, AttackType.Weapon, out nape);
                Check(nape && rear >= 800, "rear scout hit gets nape multiplier", report);
                scout.current_position = titan.current_position + Vector2.up * 4;
                float front = Titans.ModifyDamage(titan, scout, 100, AttackType.Weapon, out nape);
                Check(!nape && Mathf.Abs(front - 100*Main.Options.BodyDamageMultiplier) < 0.01f, "front hit gets body resistance", report);
                Check(Mathf.Abs(Titans.ModifyDamage(titan, null, 100, AttackType.Divine, out nape) - 100) < 0.01f, "divine damage unchanged", report);
                int before = titan.getHealth();
                Titans.Strike(scout, state, 0);
                Check(titan.getHealth() < before, "Harmony damage patch executes on a real actor", report);
                titan.setHealth(Mathf.Max(1, titan.getMaxHealth() - 200));
                before = titan.getHealth(); state.LastHit = Main.SimulationTime - Main.Options.RegenerationDelay - 1;
                Titans.Tick(1);
                Check(titan.getHealth() > before, "regeneration restores health after delay", report);
                state.LastHit = Main.SimulationTime; before = titan.getHealth();
                Titans.Tick(0.1f);
                Check(titan.getHealth() == before, "regeneration pauses after recent damage", report);

                scout.current_position = titan.current_position + Vector2.down * 4;
                scout.position_height=0;
                ControllableUnit.setControllableCreature(scout);
                Grapple.Tick(0);
                Check(Grapple.Scout == scout, "native possession binds scout supplies", report);
                Grapple.HookAim lowAim,highAim;
                Vector2 highPoint=titan.current_position+Vector2.up*OdmGeometry.AnchorHeight(state,.83f);
                bool lowOk=Grapple.TryAim(titan.current_position,out lowAim);
                bool highOk=Grapple.TryAim(highPoint,out highAim);
                Check(lowOk&&highOk&&lowAim.Titan==state&&highAim.Titan==state&&highAim.Height>lowAim.Height,
                    "lower and upper titan clicks resolve different anchor heights",report);
                Grapple.FireAt(highPoint,titan.current_tile);
                Check(Grapple.Attached && Grapple.Flying && Grapple.Gas < Main.Options.GasCapacity, "titan hook attaches and consumes launch gas", report);
                Check(Grapple.OwnsMovement(scout), "flight takes ownership of native movement", report);
                Grapple.Suspend();
                Check(Grapple.OwnsMovement(scout), "suspension preserves flight ownership against native gravity", report);
                float frozenHeight = scout.position_height;
                AccessTools.Method(typeof(Actor), "updateFall").Invoke(scout, null);
                Check(scout.position_height == frozenHeight, "native fall cannot lower suspended flying scout", report);
                Vector2 position = scout.current_position;
                float gasBefore = Grapple.Gas;
                Grapple.Tick(0.016f);
                Check(Grapple.Attached && scout.current_position != position && Grapple.Gas < gasBefore, "flight updates real position and burns gas", report);
                Check(Vector2.Distance(scout.current_position,position)<=Main.Options.MaxSpeed*.016f+.01f,
                    "rope tension does not move the scout beyond the flight speed budget",report);
                Grapple.Release(); position = scout.current_position;
                Grapple.Tick(0.016f);
                Check(!Grapple.Attached && Grapple.Flying && scout.current_position != position, "release retains short inertial movement", report);
                for (int i = 0; i < 150; i++) { Main.SimulationTime += 0.016f; Grapple.Tick(0.016f); }
                Check(!Grapple.Flying && !Grapple.OwnsMovement(scout), "descent restores native movement", report);
                scout.current_position = titan.current_position + Vector2.up * 4;
                state.Facing = Vector2.up;
                titan.setHealth(titan.getMaxHealth());
                before = titan.getHealth(); int bladesBefore = Grapple.Blades;
                Grapple.SlashAt(titan.current_position);
                Check(titan.getHealth() == before, "slash windup does not deal damage before active frame", report);
                Main.SimulationTime += 0.11f; Grapple.Tick(0);
                int frontLoss = before - titan.getHealth();
                Check(frontLoss > 0 && Grapple.Blades == bladesBefore - 1, "front slash damages real titan and spends one blade", report);
                Grapple.SlashAt(titan.current_position);
                Check(Grapple.Blades == bladesBefore - 1, "slash recovery blocks premature repeat attacks", report);
                scout.current_position = titan.current_position + Vector2.down * 4;
                before = titan.getHealth();
                Main.SimulationTime += 0.5f;
                Grapple.FireAt(highPoint,titan.current_tile);
                Grapple.Altitude=scout.position_height=OdmGeometry.NapeAltitude(state,scout);
                Grapple.SlashAt(titan.current_position);
                Main.SimulationTime += 0.11f; Grapple.Tick(0);
                Check(before - titan.getHealth() > frontLoss * 4, "rear slash delivers greater damage through Harmony", report);
                Grapple.Release();
                Grapple.Gas = 0;
                Grapple.FireAt(titan.current_position, titan.current_tile);
                Check(!Grapple.Attached, "empty gas prevents hook launch", report);
                Grapple.Gas = Main.Options.GasCapacity;
                Grapple.FireAt(titan.current_position, titan.current_tile);
                titan.dieAndDestroy(AttackType.None);
                Grapple.Tick(0.016f);
                Check(!Grapple.Attached, "destroyed titan anchor releases hook safely", report);
                for (int i = 0; i < 150; i++) { Main.SimulationTime += 0.016f; Grapple.Tick(0.016f); }
                Grapple.Refill();
                Check(Grapple.Gas == Main.Options.GasCapacity && Grapple.Blades == 20, "safe landing refills gas and blades", report);
                Main.SimulationTime += 1;
                Grapple.SlashAt(scout.current_position + Vector2.right);
                Grapple.Reset();
                int savedBlades; Titans.Data(scout).get("aot_blades", out savedBlades, 0);
                Check(savedBlades == 20, "cancelled windup refunds reserved blade before saving supplies", report);
                int corpsBefore = Corps.Alive;
                int deployed = Corps.Deploy(tile, 3, 3);
                Check(deployed == 3 && Corps.Alive == corpsBefore + 3, "survey corps deploys three garrison soldiers", report);
                titan = Titans.Spawn(World.world.GetTile(tile.x, tile.y + 4));
                Corps.Member support = Corps.Squad[0];
                Corps.Tick(0.016f);
                Check(support.Flying && Corps.OwnsMovement(support.Actor), "allied scout takes flight and owns native movement", report);
                Vector2 supportPosition = support.Actor.current_position;
                Corps.Tick(0.016f);
                Check(support.Actor.current_position != supportPosition && support.Actor.position_height > 0, "allied ODM visibly moves a real actor", report);
                Check(support.Left.Attached && support.Right.Attached && support.Left.Actor == titan &&
                    support.Right.Id == titan.id, "allied ODM uses two live identity-bound hooks", report);
                TitanState supportTarget = Titans.StateOf(titan); supportTarget.Facing = Vector2.up;
                support.Actor.current_position = titan.current_position + Vector2.up * 6;
                Vector2 flank = Corps.SteerAround(support, supportTarget);
                Check(Mathf.Abs(flank.x) > 5 && flank.y > -4, "front-side approach steers tangentially instead of crossing the titan body", report);
                support.Actor.current_position = titan.current_position - Vector2.up * 5;
                support.Altitude=support.Actor.position_height=OdmGeometry.NapeAltitude(supportTarget,support.Actor);
                support.Velocity = Vector2.zero; support.SlashAt = -100;
                int alliedHealth = titan.getHealth();
                Corps.Tick(0.016f);
                Check(support.StrikePending && titan.getHealth() == alliedHealth, "allied slash windup reserves a strike without immediate damage", report);
                Main.SimulationTime += 0.15f; Corps.Tick(0.016f);
                Check(!support.StrikePending && titan.getHealth() < alliedHealth && support.Blades == 19,
                    "allied active frame deals real rear melee damage and consumes one blade", report);
                support.Actor.current_position = titan.current_position + Vector2.up * 5;
                support.StrikePending = true; alliedHealth = titan.getHealth();
                Check(!Corps.ResolveStrike(support) && titan.getHealth() == alliedHealth,
                    "a titan turning its front into a committed strike makes the slash miss", report);
                support.Actor.current_position = titan.current_position - Vector2.up * 5;
                support.TargetId = titan.id + 1; support.StrikePending = true;
                Check(!Corps.ResolveStrike(support) && titan.getHealth() == alliedHealth,
                    "pooled target identity mismatch cannot receive an allied strike", report);
                support.TargetId = titan.id;
                support.Gas = 17;
                float altitudeBeforeRelease = support.Altitude;
                Corps.Tick(0.016f);
                Check(support.Phase == Corps.FlightPhase.Return && !support.Left.Attached && !support.Right.Attached,
                    "low-gas scout releases both hooks and starts its landing glide", report);
                Check(support.Refitting, "low-gas return latches refit until a substantial refill instead of one-second sorties", report);
                Check(support.Altitude < altitudeBeforeRelease,
                    "the unhooked scout loses altitude before following the ground order", report);
                support.Gas = 37; Titans.Data(support.Actor).set("aot_gas", 37f);
                float supportHeight = support.Actor.position_height;
                AccessTools.Method(typeof(Actor), "updateFall").Invoke(support.Actor, null);
                Check(support.Actor.position_height == supportHeight, "native gravity respects allied ODM ownership", report);
                ControllableUnit.setControllableCreature(support.Actor);
                Check(!Corps.OwnsMovement(support.Actor), "allied AI yields immediately to player possession", report);
                Corps.Tick(0.016f); Grapple.Tick(0);
                Check(Mathf.Abs(Grapple.Gas - 37) < 0.1f && !support.Flying && !support.Left.Attached,
                    "possession transfers allied gas and releases autonomous hooks", report);
                Grapple.Gas = 23; Grapple.Reset();
                ControllableUnit.setControllableCreature(scout); Corps.Tick(0.016f);
                Check(support.Gas <= 23.2f && support.Gas >= 23,
                    "returning from player control preserves spent gas instead of refilling it", report);
                support.Actor.current_position = titan.current_position - Vector2.up * 30;
                support.Gas = Main.Options.GasCapacity; support.Refitting = false; support.NextLaunch = 0;
                Corps.Tick(0.016f);
                Check(support.Flying && support.Target == titan && support.Left.Attached,
                    "garrison intercepts a titan thirty tiles away before it reaches the wall", report);
                titan.dieAndDestroy(AttackType.None);
                foreach (Corps.Member member in Corps.Squad) if (member.Actor != null && member.Actor.exists) member.Actor.dieAndDestroy(AttackType.None);
                Corps.Clear();
                Check(Corps.Alive == 0, "corps roster clears after casualties", report);
                int wallX, wallY;
                Check(Walls.FindFlatSpot(out wallX, out wallY, 6), "wall finds safe biome ground without rejecting all top tiles", report);
                {
                    for (int dx = -6; dx <= 6; dx++)
                        for (int dy = -6; dy <= 6; dy++)
                            if (Mathf.Abs(dx) == 6 || Mathf.Abs(dy) == 6)
                            { WorldTile t = World.world.GetTile(wallX + dx, wallY + dy); terrain[t] = t.top_type; }
                    Walls.Wall wall = Walls.Build(wallX, wallY, 6);
                    Check(wall != null && wall.Tiles == 48, "wall ring builds all 48 unique perimeter tiles", report);
                    Check(Walls.TextureCount == 14, "all 14 monumental wall and district gate textures loaded", report);
                    Check(Walls.SpriteFor(World.world.GetTile(wallX + 6, wallY + 6)).name == "aot_tower", "wall corners resolve reinforced tower texture", report);
                    Check(Walls.SpriteFor(World.world.GetTile(wallX, wallY - 6)).name == "aot_gate_closed", "south gate resolves closed reinforced gate texture", report);
                    WorldTile gate = World.world.GetTile(wallX, wallY - 6);
                    Check(WallHelper.getSprite(gate, gate.top_type) == Walls.DeckSprite(gate), "native wall renderer receives the footprint-confined gate sprite through Harmony", report);
                    Check(Walls.SpriteFor(World.world.GetTile(wallX + 6, wallY)).name.StartsWith("aot_wall_"), "side wall resolves connected masonry texture", report);
                    Check(Walls.SpriteFor(World.world.GetTile(wallX - 6, wallY)).name == "aot_wall_w" &&
                        Walls.SpriteFor(World.world.GetTile(wallX + 6, wallY)).name == "aot_wall_e",
                        "east and west wall columns resolve distinct shaded faces", report);
                    Check(Walls.RenderSprite(World.world.GetTile(wallX + 3, wallY - 6)).name == "aot_gate_slice_7",
                        "gate facade renders one aligned slice per blocking terrain cell", report);
                    Check(Walls.CoveredByGate(World.world.GetTile(wallX + 3, wallY - 6)) &&
                        !Walls.CoveredByGate(World.world.GetTile(wallX + 5, wallY - 6)),
                        "gatehouse suppresses only overlapping wall faces while preserving solid cells", report);
                    WorldTile nativeWall = World.world.GetTile(wallX, wallY);
                    TopTileType oldNative = nativeWall.top_type;
                    nativeWall.setTopTileType(AssetManager.top_tiles.get("wall_order"));
                    Check(Walls.SpriteFor(nativeWall) == null, "native stone walls retain their original textures", report);
                    nativeWall.setTopTileType(oldNative);
                    Vector2 wallAim;
                    Check(Walls.TryAim(new Vector2(wallX+0.5f, wallY-6+0.5f), out wallAim) && Walls.IsWallTile(Ramparts.TileAt(wallAim)), "clicking a wall deck resolves its exact physical terrain anchor", report);
                    Walls.Clear(); Walls.Tick();
                    Check(Walls.Built.Count == 1 && Walls.Built[0].Tiles == 48, "wall layout reconstructs from saved terrain identities", report);
                    WorldTile breach = World.world.GetTile(wallX + 3, wallY - 6);
                    TopTileType savedBreach = breach.top_type;
                    breach.setTopTileType(terrain[breach]);
                    Check(Walls.SpriteFor(breach) == null && Walls.RenderSprite(breach) == null && !Walls.IsWallTile(breach), "destroyed wall segment stops rendering and releases its obstacle identity", report);
                    breach.setTopTileType(savedBreach);
                    WorldTile wallTile = World.world.GetTile(wallX + 6, wallY);
                    Check(Walls.IsWallTile(wallTile) && wallTile.Type.block && !Titans.Land(wallTile), "wall blocks the exact tile predicate used by titan movement", report);
                    Check(Walls.Contains(new Vector2(wallX, wallY), 0), "wall bounds contain their centre", report);
                    scout.current_position = new Vector2(wallX, wallY); Grapple.Reset(); Grapple.Tick(0);
                    Grapple.FireAt(new Vector2(wallTile.x, wallTile.y), wallTile);
                    Check(Grapple.Attached && Grapple.Left.Tile == wallTile, "player ODM can attach both cables to a real wall tile", report);
                    Grapple.Reset();
                    foreach (var saved in terrain) saved.Key.setTopTileType(saved.Value);
                    terrain.Clear();
                    Walls.Clear();
                }
                TitanControlChecks.Run(wallX,wallY,report);
                SiegeChecks.Run(wallX,wallY,report);
                var citadelPlan = WallPlan.Create(100, 100, 32);
                var plannedGates = new int[3];
                foreach (WallPlan.Cell cell in citadelPlan) if (cell.Gate > 0) plannedGates[cell.Ring]++;
                Check(plannedGates[0] == 4 && plannedGates[1] == 4 && plannedGates[2] == 4,
                    "three circular rings each contain four outward district gates", report);
                Sprite pixelScout = Motions.SpriteFor(scout);
                Check(pixelScout != null && pixelScout.rect.width == 32 && pixelScout.rect.height == 32,
                    "first-style pixel scout sprite reaches the native actor renderer", report);
                Sprite smallestTitan = Motions.DirectionFrame("titan", 0, false, "idle", 0);
                Check(smallestTitan != null && Walls.DeckElevation >
                    smallestTitan.bounds.size.y * Main.Options.TitanScale * .1f * Titans.SmallestHeightFactor,
                    "wall deck clears the smallest ordinary titan's standing sprite", report);
                int cityX, cityY, cityRadius;
                Check(Walls.FindCitadelSite(out cityX, out cityY, out cityRadius),
                    "complete three-ring citadel finds continuous safe land", report);
                foreach (WallPlan.Cell cell in WallPlan.Create(cityX,cityY,cityRadius))
                {
                    WorldTile ground=World.world.GetTile(cell.X,cell.Y);
                    terrain[ground]=ground.top_type;
                }
                Check(Walls.BuildCitadel(cityX,cityY,cityRadius) && Walls.Built.Count == 3,
                    "actual terrain receives Maria Rose and Sina as three distinct rings", report);
                int districtGates=0;
                foreach(WallPlan.Cell cell in WallPlan.Create(cityX,cityY,cityRadius))
                    if(cell.Gate>0)
                    {
                        WorldTile g=World.world.GetTile(cell.X,cell.Y);
                        if(g.Type.block && Walls.SpriteFor(g) != null && Walls.RenderSprite(g) != null) districtGates++;
                    }
                Check(districtGates == 12, "all twelve district gates have solid terrain and native world sprites", report);
                Walls.Clear(); Walls.Tick();
                Check(Walls.Built.Count == 3 && Walls.Built[0].Circular && Walls.Built[2].Circular &&
                    Walls.Built[0].CenterX == cityX && Walls.Built[2].CenterY == cityY &&
                    Walls.Built[0].Radius == cityRadius && Walls.Built[2].Radius == WallPlan.Radius(cityRadius,2),
                    "three ring identities recover their individual centers and radii from terrain", report);
                Check(!Walls.BuildCitadel(cityX,cityY,cityRadius),
                    "occupied citadel terrain rejects duplicate construction without partial writes", report);
                RequirementTests.Run(scout,cityX,cityY,cityRadius,report);
                foreach(var saved in terrain) saved.Key.setTopTileType(saved.Value);
                terrain.Clear(); Walls.Clear();
                TacticsChecks(scout, cityX, cityY, report);
                Events.Begin(EventKind.Nightfall);
                Check(Events.Current == EventKind.Nightfall && Events.TitanSpeedMultiplier < 1f, "nightfall slows titan movement", report);
                Events.Clear();
                Check(Events.Current == EventKind.None && Events.TitanSpeedMultiplier == 1f, "event director clears state", report);
                Grapple.Tick(0); Events.Tick(0);
                Check(Events.Phase == DefensePhase.Preparation && Events.Supplies == 3, "defense starts automatically from a possessed scout with preparation supplies", report);
                int initialTitans = Titans.ActiveCount;
                Main.SimulationTime += 30; Events.Tick(0);
                Check(Events.Phase == DefensePhase.Preparation && Titans.ActiveCount == initialTitans, "preparation creates no surprise titan spawns", report);
                Main.SimulationTime += 26; Events.Tick(0);
                Check(Events.Phase == DefensePhase.Assault && Events.Wave == 1, "simulation time automatically advances preparation into first assault", report);
                Main.SimulationTime += 6; Events.Tick(0);
                Check(Events.WaveAlive == 1, "first wave spawns exactly one live perimeter titan", report);
                foreach (TitanState s in Titans.Active) if (Titans.Valid(s) && !initialUnits.Contains(s.Id)) s.Actor.dieAndDestroy(AttackType.None);
                Events.Tick(0);
                Check(Events.Phase == DefensePhase.Rest && Events.PhaseRemaining >= 34, "cleared wave automatically grants a rest and resupply interval", report);
                Grapple.Gas = 10; Grapple.Blades = 2;
                scout.current_position = Events.Center; Grapple.Tick(0); Events.Tick(0);
                Check(Grapple.Gas == Main.Options.GasCapacity && Grapple.Blades == 20, "grounded camp return automatically replenishes gas and blades", report);
                long fallenId = scout.id;
                scout.dieAndDestroy(AttackType.None); Events.Tick(0);
                Main.SimulationTime += 7; Events.Tick(0);
                Actor replacement = ControllableUnit.getControllableUnit();
                Check(Titans.IsScout(replacement) && replacement.id != fallenId && Events.Reserves == 2, "fallen player is automatically replaced by a camp reserve", report);
                scout = replacement;
                Main.SimulationTime = previousTime;
                Main.LogInfo("AOT_SELF_TEST PASS\n" + report);            }
            catch (Exception ex) { report.AppendLine("FAIL: " + ex); Main.LogError("AOT_SELF_TEST FAIL " + ex); }
            finally
            {
                Ramparts.Clear();
                Grapple.Reset();
                foreach (var saved in terrain) saved.Key.setTopTileType(saved.Value);
                var cleanup = new System.Collections.Generic.List<Actor>();
                World.world.units.checkContainer();
                foreach (Actor a in World.world.units)
                    if (!initialUnits.Contains(a.id) && (Titans.IsTitan(a) || Titans.IsScout(a))) cleanup.Add(a);
                foreach (Actor a in cleanup) if (a.exists) a.dieAndDestroy(AttackType.None);
                Events.Clear(); Corps.Clear(); Walls.Clear();
                Main.SimulationTime = previousTime;
                if (scout != null) ControllableUnit.remove(scout);
                if (previousControl != null && previousControl.exists && previousControl.isAlive()) ControllableUnit.setControllableCreature(previousControl);
                if (scout != null && scout.exists) scout.dieAndDestroy(AttackType.None);
                if (titan != null && titan.exists) titan.dieAndDestroy(AttackType.None);
                File.WriteAllText(Path.Combine(Main.Folder, "self-test-report.txt"), report.ToString());
                Campaign.Suppress=false;
            }
        }

        private static void WriteRuntimeStatus()
        {
            var report = new System.Text.StringBuilder();
            report.AppendLine("Screen " + Screen.width + "x" + Screen.height);
            report.AppendLine(Sounds.Status);
            if(Campaign.Enabled)report.AppendLine("Campaign food="+Campaign.Data.Food+" materials="+Campaign.Data.Materials+" tech="+string.Join(",",Campaign.Data.Tech)+" facilities="+string.Join(",",Campaign.Data.Facilities)+" completed="+Campaign.Data.CompletedMissions+" queue="+Campaign.Data.QueueKind+" mission="+Campaign.Data.MissionRegion+" cargo="+Campaign.Save.Cargo+" carrier="+Campaign.Save.CarrierId+" hold="+Campaign.Save.Hold+" objective="+Campaign.Objective);
            if(Campaign.Enabled)report.AppendLine("Director enabled="+CampaignDirector.Enabled+" stance="+CampaignDirector.Stance+" hold="+CampaignDirector.ManualSeconds+" autoMission="+Campaign.Save.AutoMission+" reason="+CampaignDirector.Summary);
            if(Campaign.Enabled)
                for(int i=0;i<5;i++)report.AppendLine("NativeBuilding slot="+i+" id="+Campaign.Save.BuildingIds[i]+" effective="+CampaignBuildings.Level(i)+" status="+CampaignBuildings.Status(i));
            Camera camera = Camera.main;
            if (camera != null) report.AppendLine("Camera " + camera.name + " position=" + camera.transform.position + " zoom=" + camera.orthographicSize + " forward=" + camera.transform.forward);
            Actor scout = ControllableUnit.getControllableUnit();
            if (scout != null) report.AppendLine("Controlled id=" + scout.id + " alive=" + scout.isAlive() + " stunned=" + Titans.HasStatus(scout, "stunned") + " confused=" + Titans.HasStatus(scout, "confused") + " possessed=" + Titans.HasStatus(scout, "possessed") + " position=" + scout.current_position + " projected=" + (camera == null ? Vector3.zero : camera.WorldToScreenPoint(scout.current_position)));
            report.AppendLine("Hook attached=" + Grapple.Attached + " flying=" + Grapple.Flying + " anchor=" + Grapple.Anchor + " gas=" + Grapple.Gas + " velocity=" + Grapple.Velocity + " blades=" + Grapple.Blades + " altitude=" + Grapple.Altitude + " hooks=" + Grapple.HookCount + " radius=" + Grapple.RopeLength);
            report.AppendLine("Scout action=" + Motions.ScoutAction + " simulation=" + Main.SimulationTime);
            if (scout != null && Titans.IsScout(scout)) report.AppendLine("Scout sprite=" + Motions.SpriteFor(scout).name);
            report.AppendLine("Defense phase=" + Events.Phase + " wave=" + Events.Wave + " remaining=" + Events.PhaseRemaining + " alive=" + Events.WaveAlive + " supplies=" + Events.Supplies + " reserves=" + Events.Reserves + " center=" + Events.Center + " practice=" + Titans.PracticeActive);
            foreach (Walls.Wall wall in Walls.Built)
                report.AppendLine("Wall ring=" + wall.Ring + " center=" + wall.CenterX + "," + wall.CenterY + " radius=" + wall.Radius + " tiles=" + wall.Tiles + " renderTileSize=" + Walls.RenderSize);
            report.AppendLine("Wall garrison=" + Ramparts.Count);
            report.AppendLine("Impact bursts="+WallImpact.ActiveBursts+" rocks="+WallImpact.ActiveRocks+" dust="+WallImpact.ActiveDust+" rendered="+WallImpact.DrawnLastFrame);
            report.AppendLine("Steam clouds="+TitanSteam.ActiveClouds+" puffs="+TitanSteam.ActivePuffs+" deaths="+TitanSteam.TotalBursts+" departures="+TitanSteam.Departures+" rendered="+TitanSteam.DrawnLastFrame);
            foreach (Corps.Member m in Corps.Squad)
                report.AppendLine("Corps id=" + m.Id + " role=" + HumanRoles.Of(m.Actor) + " onWall=" + Ramparts.Owns(m.Actor) + " flying=" + m.Flying + " phase=" + m.Phase + " target=" + m.TargetId + " hooks=" + (m.Left.Attached ? 1 : 0) + "/" + (m.Right.Attached ? 1 : 0) + " gas=" + m.Gas + " blades=" + m.Blades + " slashAt=" + m.SlashAt + " position=" + m.Actor.current_position);
            foreach (TitanState s in Titans.Active)
            {
                report.AppendLine("Titan id=" + s.Id + " valid=" + Titans.Valid(s) + " health=" + s.Actor.getHealth() + " position=" + s.Actor.current_position + " projected=" + (camera == null ? Vector3.zero : camera.WorldToScreenPoint(s.Actor.current_position)));
                if (Titans.Valid(s)) report.AppendLine("Titan sprite=" + Motions.SpriteFor(s.Actor).name +
                    " look=" + Titans.LookOf(s.Actor) + " height=" + Titans.HeightOf(s.Actor) + " attackForm="+Shifters.IsForm(s.Actor)+" formSeconds="+Shifters.Remaining(s.Actor)+
                    " armored=" + s.Armored + " colossal="+s.Colossal+" steam="+s.SteamUntil+" kick="+s.KickAt+" siegeTarget=" + (s.SiegeTarget==null?"none":s.SiegeTarget.x+","+s.SiegeTarget.y) + " controlled=" + s.PlayerControlled + " facing=" + s.Facing + " abnormal=" + s.Abnormal + " windup=" + s.RushWindupUntil + " rush=" + s.RushUntil + " exposed=" + s.ExposedUntil);
            }
            File.WriteAllText(Path.Combine(Main.Folder, "runtime-status.txt"), report.ToString());
        }

        private static void TacticsChecks(Actor scout, int x, int y, System.Text.StringBuilder report)
        {
            Actor abnormal = Titans.Spawn(World.world.GetTile(x, y), true);
            TitanState state = Titans.Track(abnormal);
            Vector2 scoutPosition = scout.current_position;
            float previousTime = Main.SimulationTime;
            var displaced = new System.Collections.Generic.Dictionary<Actor, Vector2>();
            WorldTile obstacle = World.world.GetTile(x + 1, y);
            TopTileType originalTop = obstacle.top_type;
            Actor civilian = null;
            var lineup = new System.Collections.Generic.List<Actor>();
            try
            {
                int savedKind; Titans.Data(abnormal).get("aot_titan_kind", out savedKind, 0);
                Check(state.Abnormal && savedKind == 1, "abnormal identity is stored in native actor save data", report);
                float height = Titans.HeightOf(abnormal), savedHeight; int look = Titans.LookOf(abnormal), savedLook;
                Titans.Data(abnormal).get("aot_titan_height", out savedHeight, 0f);
                Titans.Data(abnormal).get("aot_titan_look", out savedLook, -1);
                Check(height == savedHeight && look == savedLook && look >= 0 && look < 6,
                    "titan haircut and height persist in native save data", report);
                Titans.Refresh(abnormal);
                var stats = (BaseStats)AccessTools.Field(typeof(Actor), "stats").GetValue(abnormal);
                float scale = Main.Options.TitanScale * 0.1f * height;
                Check(Mathf.Abs(stats["scale"] - scale) < 0.001f && Mathf.Abs(abnormal.current_scale.y - scale) < 0.001f,
                    "native stat refresh preserves individual titan height in the real actor scale", report);
                var looks = new System.Collections.Generic.HashSet<int>();
                var healthByHeight = new System.Collections.Generic.SortedDictionary<float,int>();
                float shortest = 2, tallest = 0;
                for (int i = 0; i < 6; i++)
                {
                    Actor model = Titans.Spawn(World.world.GetTile(x, y)); lineup.Add(model);
                    looks.Add(Titans.LookOf(model));
                    shortest = Mathf.Min(shortest, Titans.HeightOf(model));
                    tallest = Mathf.Max(tallest, Titans.HeightOf(model));
                    healthByHeight[Titans.HeightOf(model)]=model.getMaxHealth();
                }
                Check(looks.Count == 6 && tallest - shortest > 0.5f,
                    "six consecutive live titans cover six haircuts and visibly different heights", report);
                int previousHealth=0;bool increasing=true;
                foreach(var entry in healthByHeight){increasing &= entry.Value>previousHealth;previousHealth=entry.Value;}
                Check(increasing && healthByHeight.Count==6,"real titan maximum health strictly increases across all six height classes",report);
                foreach (Actor model in lineup) model.dieAndDestroy(AttackType.None);
                lineup.Clear();
                World.world.units.checkContainer();
                foreach (Actor human in World.world.units)
                    if (Titans.HumanPrey(human) && human != scout)
                    { displaced[human] = human.current_position; human.current_position = new Vector2(x - 70, y - 70); }
                scout.current_position = new Vector2(x + 10, y);
                civilian = World.world.units.spawnNewUnit("human", World.world.GetTile(x + 12, y), pSpawnHeight: 0, pAdultAge: true);
                Titans.Refresh(civilian); civilian.setHealth(civilian.getMaxHealth());

                World.world.units.checkContainer();
                Check(Titans.ChoosePrey(state) == civilian, "abnormal bypasses distant scouts to threaten a civilian", report);
                scout.current_position = new Vector2(x + 3, y);
                Check(Titans.ChoosePrey(state) == scout, "close scout can bait abnormal away from civilians", report);
                scout.current_position = new Vector2(x + 20, y);
                civilian.dieAndDestroy(AttackType.None); civilian = null;
                state.Facing = Vector2.right; state.RushReadyAt = Main.SimulationTime;
                Vector2 start = abnormal.current_position;
                Titans.Hunt(state, 0.1f);
                Check(state.RushWindupUntil > Main.SimulationTime && abnormal.current_position == start,
                    "abnormal telegraphs a rush before moving", report);
                Vector2 locked = state.RushDirection;
                scout.current_position = new Vector2(x + 20, y + 6);
                Titans.Hunt(state, 0.1f);
                Check(state.RushDirection == locked && abnormal.current_position == start,
                    "rush direction stays locked when its target dodges sideways", report);
                Main.SimulationTime = state.RushWindupUntil + 0.01f;
                Titans.Hunt(state, 0.1f);
                Check(state.RushUntil > Main.SimulationTime && abnormal.current_position.x > start.x,
                    "telegraphed rush advances the real titan", report);
                abnormal.current_position = start;
                obstacle.setTopTileType(AssetManager.top_tiles.get("aot_wall_maria"));
                bool clear = Titans.Advance(state, Vector2.right, 3);
                Check(!clear && abnormal.current_position.x < x + 0.81f,
                    "rush substeps cannot tunnel through a one-tile wall", report);
                Titans.Hunt(state, 0.1f);
                Check(state.ExposedUntil > Main.SimulationTime && state.RushUntil == 0,
                    "blocked rush creates a visible nape opening", report);
                Vector2 recoveryPosition = abnormal.current_position, recoveryFacing = state.Facing;
                scout.current_position = new Vector2(x - 5, y);
                Titans.Hunt(state, 0.1f);
                Check(abnormal.current_position == recoveryPosition && state.Facing == recoveryFacing,
                    "exposed titan locks movement and facing so flanking stays possible", report);

                Actor ally = Corps.Recruit(World.world.GetTile(x, y + 4), true);
                Corps.Member allyState = Corps.StateOf(ally);
                allyState.Flying = true; allyState.Altitude = 3; allyState.Velocity = Vector2.right * 16;
                Check(!Titans.EvadesSwipe(ally), "fast airborne AI scouts remain vulnerable inside swipe reach", report);
                allyState.Velocity = Vector2.zero;
                Check(!Titans.EvadesSwipe(ally), "stationary AI scouts remain vulnerable to a real swipe", report);
                allyState.Altitude=12;
                Check(Titans.EvadesSwipe(ally),"scout above the actual vertical reach avoids a ground swipe",report);
                allyState.Flying = false;
                ally.dieAndDestroy(AttackType.None);
            }
            finally
            {
                obstacle.setTopTileType(originalTop);
                foreach (var entry in displaced) if (entry.Key.exists) entry.Key.current_position = entry.Value;
                scout.current_position = scoutPosition;
                if (civilian != null && civilian.exists) civilian.dieAndDestroy(AttackType.None);
                if (abnormal != null && abnormal.exists) abnormal.dieAndDestroy(AttackType.None);
                foreach (Actor model in lineup) if (model.exists) model.dieAndDestroy(AttackType.None);
                Main.SimulationTime = previousTime;
            }
        }

        private static void Check(bool ok, string label, System.Text.StringBuilder report)
        {
            report.AppendLine((ok ? "PASS " : "FAIL ") + label);
            if (!ok) throw new InvalidOperationException(label);
        }
    }
}
