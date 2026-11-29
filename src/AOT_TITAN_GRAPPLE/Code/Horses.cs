using System.Collections.Generic;
using UnityEngine;

namespace AotWings
{
    internal static partial class Horses
    {
        private const string Id = "aot_horse";
        // Native mount species the herd also accepts. Players place vanilla
        // horses with the vanilla tool, and those were invisible to the herd:
        // a camp could be full of horses the mod would not count, the muster
        // reported herd=1, and the survey never left the gate.
        private static readonly string[] NativeMounts = { "horse", "horse_white", "horse_brown", "horse_black" };
        internal const float SpriteWidth = 39f;
        internal const float RenderScale = .105f;
        private static readonly Dictionary<string, Sprite> Poses = new Dictionary<string, Sprite>();

        internal static void Register()
        {
            NCMS.Utils.Localization.addLocalization(Id, "马");
            var horse = AssetManager.actor_library.clone(Id, "cow");
            horse.name_locale = Id;
            horse.icon = "aot/icons/horse";
            horse.texture_id = Id;
            horse.texture_asset = new ActorTextureSubAsset("aot/horse/", false);
            horse.texture_asset.texture_path_main = "aot/horse/main";
            horse.texture_asset.texture_heads = "";
            horse.texture_asset.texture_heads_male = "";
            horse.texture_asset.texture_heads_female = "";
            HarmonyLib.AccessTools.Method(typeof(ActorTextureSubAsset), "loadShadow").Invoke(horse.texture_asset, null);
            horse.has_advanced_textures = false;
            horse.body_separate_part_hands = false;
            horse.has_baby_form = false;
            horse.animal_breeding_close_units_limit = 0;
            horse.use_phenotypes = false;
            horse.need_colored_sprite = false;
            horse.default_animal = false;
            horse.can_evolve_into_new_species = false;
            horse.base_stats = (BaseStats)horse.base_stats.Clone();
            horse.base_stats["health"] = 145;
            horse.base_stats["speed"] = 19;
            horse.animation_idle = new[] { "idle_0" };
            horse.animation_walk = new[] { "walk_0", "walk_1", "walk_2", "walk_3" };
            horse.animation_swim = horse.animation_walk;
        }

        internal static bool IsHorse(Actor actor)
        {
            if (actor == null || actor.asset == null) return false;
            string id = actor.asset.id;
            if (id == Id) return true;
            foreach (string native in NativeMounts)
                if (id == native) return true;
            return false;
        }

        internal static bool Place(WorldTile tile, GodPower power)
        {
            if (!Safe(tile) || tile.building != null)
            {
                Main.Notify("请在开阔陆地上放置马匹。");
                return false;
            }
            return Spawn(tile) != null;
        }

        internal static Actor Spawn(WorldTile tile)
        {
            if(!Safe(tile) || tile.building!=null)return null;
            Actor horse = World.world.units.spawnNewUnit(Id, tile, pSpawnHeight: 0, pAdultAge: true);
            if (horse == null) return null;
            horse.setName("兵团马匹", false);
            horse.setHealth(horse.getMaxHealth());
            Track(horse);
            return horse;
        }

        internal static Sprite Pose(Actor actor)
        {
            float rotation = actor.updateRotation().y;
            bool left = rotation > 90 && rotation < 270;
            if (actor.is_moving && Mathf.Abs(actor.next_step_position.x - actor.current_position.x) > .05f)
                left = actor.next_step_position.x < actor.current_position.x;
            int coat = Coat(actor.id);
            int phase = actor.is_moving ? 1 + (int)(Main.SimulationTime * 9 + actor.id % 4) % 4 : 0;
            string key = coat + "_" + (left ? "left" : "right") + "_" + phase;
            if (Poses.TryGetValue(key, out Sprite pose)) return pose;
            Sprite source = SpriteTextureLoader.getSprite("aot/horse/poses/" + key);
            if (source == null) return null;
            pose = Sprite.Create(source.texture, source.rect, new Vector2(.5f, 13f / source.rect.height),
                source.pixelsPerUnit * source.rect.width / SpriteWidth);
            pose.texture.filterMode = FilterMode.Point;
            Poses[key] = pose;
            return pose;
        }
    }
}
