using System.Collections.Generic;
using NCMS.Utils;

// ===== 注册模组用到的原生资产：特质、巨人单位、贴图。只在启动时跑一次。 =====

namespace AotWings
{
    internal static class Assets
    {
        internal const string TitanId = "aot_pure_titan";
        internal const string ScoutTrait = "aot_scout_odm";
        internal const string TitanTrait = "aot_titan_body";

        internal static void Register()
        {
            Walls.Register();
            Horses.Register();
            WallCannons.RegisterImpactEffect();
            CampaignBuildings.Register();
            Localization.addLocalization(Residents.Trait, "普通居民");
            Localization.addLocalization(Residents.Trait + "_info", "营地的普通居民，保留原生人类外观与生活行为。遇到巨人或火灾会沿地面避难；没有立体机动装备，不占兵团名额。");
            AssetManager.traits.add(new ActorTrait
            {
                id = Residents.Trait, path_icon = "aot/icons/resident", group_id = "miscellaneous",
                can_be_in_book = false, spawn_random_trait_allowed = false,
                rate_birth = 0, rate_inherit = 0, rate_acquire_grow_up = 0,
                base_stats = new BaseStats()
            });
            Localization.addLocalization(Levi.Trait, "阿克曼兵长");
            Localization.addLocalization(Levi.Trait + "_info", "调查兵团的利威尔·阿克曼。立体机动变向更快，双刀出手迅速，擅长切入后颈再脱离。");
            AssetManager.traits.add(new ActorTrait
            {
                id = Levi.Trait, path_icon = "aot/icons/levi", group_id = "miscellaneous",
                can_be_in_book = false, spawn_random_trait_allowed = false,
                rate_birth = 0, rate_inherit = 0, rate_acquire_grow_up = 0,
                base_stats = new BaseStats()
            });
            Localization.addLocalization(Shifters.Trait, "进击之力继承者");
            Localization.addLocalization(Shifters.Trait + "_info", "特殊的人类继承者。可以变为进击的巨人，保护兵团；持续90秒，脱离后恢复120秒。普通人类不能变身。");
            AssetManager.traits.add(new ActorTrait
            {
                id = Shifters.Trait, path_icon = "aot/icons/attack", group_id = "miscellaneous",
                can_be_in_book = false, spawn_random_trait_allowed = false,
                rate_birth = 0, rate_inherit = 0, rate_acquire_grow_up = 0,
                base_stats = new BaseStats()
            });
            Localization.addLocalization(TitanId, "无垢巨人");
            Localization.addLocalization("aot_pure_titan_description", "吞噬人类的巨人。身体受伤后会再生；调查兵从背面斩击后颈可造成致命伤。");
            Localization.addLocalization(ScoutTrait, "调查兵 · 立体机动");
            Localization.addLocalization(ScoutTrait + "_info", "J 双索，I/K 单索，WASD 收放与绕行，V 喷气，L 双刀，B 松索，分号安全补给。F8 查看当前键位。");
            Localization.addLocalization(TitanTrait, "巨人之躯");
            Localization.addLocalization(TitanTrait + "_info", "身体减伤、延迟再生。后颈是弱点。神力仍然能够消灭巨人。");

            var scout = new ActorTrait
            {
                id = ScoutTrait, path_icon = "aot/icons/wings", group_id = "miscellaneous",
                can_be_in_book = false, spawn_random_trait_allowed = false,
                rate_birth = 0, rate_inherit = 0, rate_acquire_grow_up = 0,
                base_stats = new BaseStats()
            };
            scout.base_stats["health"] = 500;
            scout.base_stats["damage"] = 35;
            scout.base_stats["speed"] = 15;
            AssetManager.traits.add(scout);
            AssetManager.traits.add(new ActorTrait
            {
                id = TitanTrait, path_icon = "aot/icons/titan", group_id = "miscellaneous",
                can_be_in_book = false, spawn_random_trait_allowed = false,
                rate_birth = 0, rate_inherit = 0, rate_acquire_grow_up = 0,
                base_stats = new BaseStats()
            });

            var titan = AssetManager.actor_library.clone(TitanId, "bandit");
            titan.name_locale = TitanId;
            titan.texture_id = TitanId;
            titan.texture_asset = new ActorTextureSubAsset("aot/titan/", false);
            titan.texture_asset.texture_path_main = "aot/titan/main";
            titan.texture_asset.texture_heads = "";
            titan.texture_asset.texture_heads_male = "";
            titan.texture_asset.texture_heads_female = "";
            HarmonyLib.AccessTools.Method(typeof(ActorTextureSubAsset), "loadShadow").Invoke(titan.texture_asset, null);
            titan.has_advanced_textures = false;
            titan.body_separate_part_hands = false;
            titan.has_baby_form = false;
            titan.use_phenotypes = false;
            titan.need_colored_sprite = false;
            titan.dynamic_sprite_zombie = false;
            titan.has_ai_system = false;
            titan.disable_jump_animation = true;
            titan.civ = false;
            titan.unit_other = true;
            titan.default_animal = false;
            titan.unit_zombie = false;
            titan.kingdom_id_wild = "bandit";
            titan.kingdom_id_civilization = "";
            titan.traits = new List<string> { TitanTrait, "immortal" };
            titan.default_subspecies_traits = new List<string>();

            titan.default_clan_traits = new List<string>();
            titan.default_culture_traits = new List<string>();
            titan.default_religion_traits = new List<string>();
            titan.default_language_traits = new List<string>();
            titan.default_kingdom_traits = new List<string>();
            titan.can_turn_into_zombie = false;
            titan.can_turn_into_mush = false;
            titan.can_turn_into_tumor = false;
            titan.can_turn_into_demon_in_age_of_chaos = false;
            titan.use_items = false;
            titan.use_tool_items = false;
            titan.take_items = false;
            titan.default_weapons = new string[0];
            titan.only_melee_attack = true;
            titan.allow_possession = true;
            titan.can_attack_buildings = false;
            titan.can_attack_brains = false;
            titan.animation_walk = new[] { "walk_0", "walk_1", "walk_2", "walk_3" };
            titan.animation_idle = new[] { "walk_0" };
            titan.animation_swim = titan.animation_walk;
            titan.animation_walk_speed = 5;
            titan.base_stats["health"] = Main.Options.TitanHealth;
            titan.base_stats["damage"] = Main.Options.TitanDamage;
            titan.base_stats["speed"] = 20;
            titan.base_stats["scale"] = Main.Options.TitanScale * 0.1f;
            titan.base_stats["armor"] = 0;
            titan.base_stats["range"] = 3;
            titan.base_stats["attack_speed"] = 35;
            titan.base_stats["lifespan"] = 10000;
        }
    }
}
