using System;
using System.Collections.Generic;
using System.Linq;

namespace HungerGames.MinecraftMaps
{
    /// <summary>What every block of Minecraft becomes in the mod. Blocks are named as in the newest versions.</summary>
    public static class Catalogue
    {
        // Packs for Minecraft 1.12 and older call many textures something else.
        private static readonly Dictionary<string, string> OldTextures = (
            "acacia_leaves=leaves_acacia;acacia_log=log_acacia;acacia_log_top=log_acacia_top;acacia_planks=planks_acacia;acacia_sapling=sapling_acacia;activator_rail=rail_activator;al" +
            "lium=flower_allium;andesite=stone_andesite;anvil=anvil_base;anvil_top=anvil_top_damaged_0;azure_bluet=flower_houstonia;birch_leaves=leaves_birch;birch_log=log_birch;birch" +
            "_log_top=log_birch_top;birch_planks=planks_birch;birch_sapling=sapling_birch;black_stained_glass=glass_black;black_terracotta=hardened_clay_stained_black;black_wool=wool_" +
            "colored_black;blue_orchid=flower_blue_orchid;blue_stained_glass=glass_blue;blue_terracotta=hardened_clay_stained_blue;blue_wool=wool_colored_blue;bricks=brick;brown_mushr" +
            "oom=mushroom_brown;brown_mushroom_block=mushroom_block_skin_brown;brown_stained_glass=glass_brown;brown_terracotta=hardened_clay_stained_brown;brown_wool=wool_colored_bro" +
            "wn;carrots_stage0=carrots_stage_0;carrots_stage1=carrots_stage_1;carrots_stage2=carrots_stage_2;carrots_stage3=carrots_stage_3;carved_pumpkin=pumpkin_face_off;chiseled_qu" +
            "artz_block=quartz_block_chiseled;chiseled_quartz_block_top=quartz_block_chiseled_top;chiseled_red_sandstone=red_sandstone_carved;chiseled_sandstone=sandstone_carved;chise" +
            "led_stone_bricks=stonebrick_carved;cobweb=web;command_block_front=command_block;cracked_stone_bricks=stonebrick_cracked;cut_red_sandstone=red_sandstone_smooth;cut_sandsto" +
            "ne=sandstone_smooth;cyan_stained_glass=glass_cyan;cyan_terracotta=hardened_clay_stained_cyan;cyan_wool=wool_colored_cyan;dandelion=flower_dandelion;dark_oak_leaves=leaves" +
            "_big_oak;dark_oak_log=log_big_oak;dark_oak_log_top=log_big_oak_top;dark_oak_planks=planks_big_oak;dark_oak_sapling=sapling_roofed_oak;dark_prismarine=prismarine_dark;dead" +
            "_bush=deadbush;detector_rail=rail_detector;diorite=stone_diorite;dispenser_front=dispenser_front_horizontal;dropper_front=dropper_front_horizontal;farmland=farmland_dry;f" +
            "armland_moist=farmland_wet;fire_0=fire_layer_0;furnace_front=furnace_front_off;granite=stone_granite;grass_block_side=grass_side;grass_block_side_overlay=grass_side_overl" +
            "ay;grass_block_snow=grass_side_snowed;grass_block_top=grass_top;gray_stained_glass=glass_gray;gray_terracotta=hardened_clay_stained_gray;gray_wool=wool_colored_gray;green" +
            "_stained_glass=glass_green;green_terracotta=hardened_clay_stained_green;green_wool=wool_colored_green;jack_o_lantern=pumpkin_face_on;jungle_leaves=leaves_jungle;jungle_lo" +
            "g=log_jungle;jungle_log_top=log_jungle_top;jungle_planks=planks_jungle;jungle_sapling=sapling_jungle;large_fern_bottom=double_plant_fern_bottom;large_fern_top=double_plan" +
            "t_fern_top;light_blue_stained_glass=glass_light_blue;light_blue_terracotta=hardened_clay_stained_light_blue;light_blue_wool=wool_colored_light_blue;light_gray_stained_gla" +
            "ss=glass_silver;light_gray_terracotta=hardened_clay_stained_silver;light_gray_wool=wool_colored_silver;lilac_bottom=double_plant_syringa_bottom;lilac_top=double_plant_syr" +
            "inga_top;lily_pad=waterlily;lime_stained_glass=glass_lime;lime_terracotta=hardened_clay_stained_lime;lime_wool=wool_colored_lime;magenta_stained_glass=glass_magenta;magen" +
            "ta_terracotta=hardened_clay_stained_magenta;magenta_wool=wool_colored_magenta;mossy_cobblestone=cobblestone_mossy;mossy_stone_bricks=stonebrick_mossy;mushroom_stem=mushro" +
            "om_block_skin_stem;nether_bricks=nether_brick;nether_quartz_ore=quartz_ore;note_block=noteblock;oak_leaves=leaves_oak;oak_log=log_oak;oak_log_top=log_oak_top;oak_planks=p" +
            "lanks_oak;oak_sapling=sapling_oak;oak_trapdoor=trapdoor;orange_stained_glass=glass_orange;orange_terracotta=hardened_clay_stained_orange;orange_tulip=flower_tulip_orange;" +
            "orange_wool=wool_colored_orange;oxeye_daisy=flower_oxeye_daisy;packed_ice=ice_packed;peony_bottom=double_plant_paeonia_bottom;peony_top=double_plant_paeonia_top;pink_stai" +
            "ned_glass=glass_pink;pink_terracotta=hardened_clay_stained_pink;pink_tulip=flower_tulip_pink;pink_wool=wool_colored_pink;piston_top=piston_top_normal;podzol_side=dirt_pod" +
            "zol_side;podzol_top=dirt_podzol_top;polished_andesite=stone_andesite_smooth;polished_diorite=stone_diorite_smooth;polished_granite=stone_granite_smooth;poppy=flower_rose;" +
            "potatoes_stage0=potatoes_stage_0;potatoes_stage1=potatoes_stage_1;potatoes_stage2=potatoes_stage_2;potatoes_stage3=potatoes_stage_3;powered_rail=rail_golden;prismarine=pr" +
            "ismarine_rough;purple_stained_glass=glass_purple;purple_terracotta=hardened_clay_stained_purple;purple_wool=wool_colored_purple;quartz_pillar=quartz_block_lines;quartz_pi" +
            "llar_top=quartz_block_lines_top;rail=rail_normal;rail_corner=rail_normal_turned;red_mushroom=mushroom_red;red_mushroom_block=mushroom_block_skin_red;red_sandstone=red_san" +
            "dstone_normal;red_stained_glass=glass_red;red_terracotta=hardened_clay_stained_red;red_tulip=flower_tulip_red;red_wool=wool_colored_red;redstone_lamp=redstone_lamp_off;re" +
            "dstone_torch=redstone_torch_on;rose_bush_bottom=double_plant_rose_bottom;rose_bush_top=double_plant_rose_top;sandstone=sandstone_normal;short_grass=grass|tallgrass;slime_" +
            "block=slime;smooth_stone=stone_slab_top;smooth_stone_slab_side=stone_slab_side;spawner=mob_spawner;spruce_leaves=leaves_spruce;spruce_log=log_spruce;spruce_log_top=log_sp" +
            "ruce_top;spruce_planks=planks_spruce;spruce_sapling=sapling_spruce;stone_bricks=stonebrick;sugar_cane=reeds;sunflower_bottom=double_plant_sunflower_bottom;sunflower_top=d" +
            "ouble_plant_sunflower_top;tall_grass_bottom=double_plant_grass_bottom;tall_grass_top=double_plant_grass_top;terracotta=hardened_clay;torch=torch_on;wheat_stage0=wheat_sta" +
            "ge_0;wheat_stage1=wheat_stage_1;wheat_stage2=wheat_stage_2;wheat_stage3=wheat_stage_3;wheat_stage4=wheat_stage_4;wheat_stage5=wheat_stage_5;wheat_stage6=wheat_stage_6;whe" +
            "at_stage7=wheat_stage_7;white_stained_glass=glass_white;white_terracotta=hardened_clay_stained_white;white_tulip=flower_tulip_white;white_wool=wool_colored_white;yellow_s" +
            "tained_glass=glass_yellow;yellow_terracotta=hardened_clay_stained_yellow;yellow_wool=wool_colored_yellow").Split(';').ToDictionary(e => e.Substring(0, e.IndexOf('=')), e => e.Substring(e.IndexOf('=') + 1));

        private static readonly string[] Woods = { "oak", "spruce", "birch", "jungle", "acacia", "dark_oak", "mangrove", "cherry", "bamboo", "pale_oak", "crimson", "warped" };

        private static HashSet<string> Set(string names) => new HashSet<string>(names.Split(' '));

        private static readonly HashSet<string> Nothing = Set(
            "air cave_air void_air structure_void light moving_piston redstone_wire tripwire tripwire_hook lever repeater comparator nether_portal end_portal end_gateway chain iron_chain pink_petals wildflowers leaf_litter frogspawn sculk_vein " +
            "glow_lichen resin_clump spore_blossom big_dripleaf big_dripleaf_stem small_dripleaf pointed_dripstone string turtle_egg sniffer_egg sea_pickle conduit candle hanging_moss pale_hanging_moss");

        private static readonly HashSet<string> Plants = Set(
            "dandelion golden_dandelion poppy blue_orchid allium azure_bluet red_tulip orange_tulip white_tulip pink_tulip oxeye_daisy cornflower lily_of_the_valley wither_rose torchflower dead_bush fern short_grass grass bush firefly_bush short_dry_grass tall_dry_grass " +
            "brown_mushroom red_mushroom crimson_fungus warped_fungus crimson_roots warped_roots nether_sprouts sugar_cane cobweb fire soul_fire twisting_vines twisting_vines_plant weeping_vines weeping_vines_plant cave_vines cave_vines_plant hanging_roots " +
            "tall_grass large_fern sunflower lilac rose_bush peony pitcher_plant pitcher_crop torchflower_crop wheat carrots potatoes beetroots nether_wart sweet_berry_bush bamboo bamboo_sapling mangrove_propagule melon_stem pumpkin_stem attached_melon_stem attached_pumpkin_stem " +
            "open_eyeblossom closed_eyeblossom cactus_flower");

        private static readonly HashSet<string> WaterLike = Set("water flowing_water bubble_column kelp kelp_plant seagrass tall_seagrass");

        private static readonly HashSet<string> Ground = Set(
            "stone granite polished_granite diorite polished_diorite andesite polished_andesite grass_block dirt coarse_dirt podzol rooted_dirt sand red_sand gravel clay farmland dirt_path sandstone chiseled_sandstone cut_sandstone red_sandstone chiseled_red_sandstone cut_red_sandstone " +
            "cobblestone mossy_cobblestone ice packed_ice blue_ice snow_block powder_snow soul_sand soul_soil mycelium end_stone netherrack deepslate cobbled_deepslate tuff calcite dripstone_block moss_block pale_moss_block mud basalt blackstone crimson_nylium warped_nylium magma_block");

        // Textures that aren't named after the block: "side" for all, "end side" or "top side bottom".
        private static readonly Dictionary<string, string> Faces = (
            "podzol=podzol_top podzol_side dirt;mycelium=mycelium_top mycelium_side dirt;crimson_nylium=crimson_nylium crimson_nylium_side netherrack;warped_nylium=warped_nylium warped_nylium_side netherrack;dirt_path=dirt_path_top|grass_path_top dirt_path_side|grass_path_side dirt;" +
            "farmland=farmland dirt dirt;sandstone=sandstone_top sandstone sandstone_bottom;chiseled_sandstone=sandstone_top chiseled_sandstone;cut_sandstone=sandstone_top cut_sandstone;smooth_sandstone=sandstone_top;" +
            "red_sandstone=red_sandstone_top red_sandstone red_sandstone_bottom;chiseled_red_sandstone=red_sandstone_top chiseled_red_sandstone;cut_red_sandstone=red_sandstone_top cut_red_sandstone;smooth_red_sandstone=red_sandstone_top;" +
            "quartz_block=quartz_block_top quartz_block_side quartz_block_bottom;smooth_quartz=quartz_block_bottom;chiseled_quartz_block=chiseled_quartz_block_top chiseled_quartz_block;bookshelf=oak_planks bookshelf;chiseled_bookshelf=chiseled_bookshelf_top chiseled_bookshelf_occupied;" +
            "smooth_stone_slab=smooth_stone smooth_stone_slab_side;melon=melon_top melon_side;pumpkin=pumpkin_top pumpkin_side;cactus=cactus_top cactus_side cactus_bottom;jukebox=jukebox_top jukebox_side jukebox_side;tnt=tnt_top tnt_side tnt_bottom;hay_block=hay_block_top hay_block_side;" +
            "enchanting_table=enchanting_table_top enchanting_table_side enchanting_table_bottom;cauldron=cauldron_top cauldron_side cauldron_bottom;hopper=hopper_top hopper_outside hopper_outside;anvil=anvil_top anvil anvil;chipped_anvil=chipped_anvil_top anvil anvil;damaged_anvil=damaged_anvil_top anvil anvil;" +
            "daylight_detector=daylight_detector_top daylight_detector_side daylight_detector_side;cake=cake_top cake_side cake_bottom;barrel=barrel_top barrel_side barrel_bottom;composter=composter_top composter_side composter_bottom;lodestone=lodestone_top lodestone_side;" +
            "respawn_anchor=respawn_anchor_top_off respawn_anchor_side0 respawn_anchor_bottom;target=target_top target_side;bone_block=bone_block_top bone_block_side;purpur_pillar=purpur_pillar_top purpur_pillar;quartz_pillar=quartz_pillar_top quartz_pillar;basalt=basalt_top basalt_side;" +
            "polished_basalt=polished_basalt_top polished_basalt_side;smooth_basalt=smooth_basalt;ancient_debris=ancient_debris_top ancient_debris_side;dried_kelp_block=dried_kelp_top dried_kelp_side dried_kelp_bottom;honey_block=honey_block_top honey_block_side honey_block_bottom;" +
            "bee_nest=bee_nest_top bee_nest_side bee_nest_bottom;beehive=beehive_end beehive_side;cartography_table=cartography_table_top cartography_table_side2 dark_oak_planks;fletching_table=fletching_table_top fletching_table_side birch_planks;smithing_table=smithing_table_top smithing_table_side smithing_table_bottom;" +
            "loom=loom_top loom_side loom_bottom;stonecutter=stonecutter_top stonecutter_side stonecutter_bottom;lectern=lectern_top lectern_sides oak_planks;deepslate=deepslate_top deepslate;reinforced_deepslate=reinforced_deepslate_top reinforced_deepslate_side reinforced_deepslate_bottom;" +
            "blackstone=blackstone_top blackstone;ochre_froglight=ochre_froglight_top ochre_froglight_side;verdant_froglight=verdant_froglight_top verdant_froglight_side;pearlescent_froglight=pearlescent_froglight_top pearlescent_froglight_side;muddy_mangrove_roots=muddy_mangrove_roots_top muddy_mangrove_roots_side;" +
            "mangrove_roots=mangrove_roots_top mangrove_roots_side;chiseled_tuff=chiseled_tuff_top chiseled_tuff;chiseled_tuff_bricks=chiseled_tuff_bricks_top chiseled_tuff_bricks;sculk_catalyst=sculk_catalyst_top sculk_catalyst_side sculk_catalyst_bottom;sculk_shrieker=sculk_shrieker_top sculk_shrieker_side sculk_shrieker_bottom;" +
            "sculk_sensor=sculk_sensor_top sculk_sensor_side sculk_sensor_bottom;crafter=crafter_top crafter_west crafter_bottom;end_portal_frame=end_portal_frame_top end_portal_frame_side end_stone;azalea=azalea_top azalea_side;flowering_azalea=flowering_azalea_top flowering_azalea_side;" +
            "bamboo_block=bamboo_block_top bamboo_block;stripped_bamboo_block=stripped_bamboo_block_top stripped_bamboo_block;snow_block=snow;magma_block=magma;frosted_ice=frosted_ice_0;command_block=command_block_front;chain_command_block=chain_command_block_front;repeating_command_block=repeating_command_block_front;" +
            "jigsaw=jigsaw_top jigsaw_side jigsaw_bottom;powered_rail=powered_rail;campfire=campfire_log;soul_campfire=campfire_log;lava=lava_still;flowing_lava=lava_still;flower_pot=flower_pot;moss_carpet=moss_block;pale_moss_carpet=pale_moss_block;scaffolding=scaffolding_top scaffolding_side scaffolding_bottom;" +
            "smooth_stone=smooth_stone;heavy_weighted_pressure_plate=iron_block;light_weighted_pressure_plate=gold_block;brewing_stand=brewing_stand_base;grindstone=grindstone_side;bell=bell_side;creaking_heart=creaking_heart_top creaking_heart;suspicious_sand=suspicious_sand_0;suspicious_gravel=suspicious_gravel_0;" +
            "decorated_pot=terracotta;dried_ghast=bone_block_side;test_instance_block=structure_block;test_block=structure_block;light=glowstone;dragon_egg=dragon_egg;skeleton_skull=bone_block_side;piston_head=piston_top;glass_pane=glass;nether_brick_fence=nether_bricks;ender_chest=obsidian;vault=vault_top vault_side_off vault_bottom;trial_spawner=trial_spawner_top_inactive trial_spawner_side_inactive trial_spawner_bottom")
            .Split(';').ToDictionary(e => e.Substring(0, e.IndexOf('=')), e => e.Substring(e.IndexOf('=') + 1));

        private static readonly int[] Whole = { 0, 0, 0, 16, 16, 16 };

        /// <param name="key">As <see cref="Palette"/> writes it.</param>
        public static Block Of(string key)
        {
            string text = key;
            if (key[0] == '#')
            {
                int colon = key.IndexOf(':');
                text = OldBlocks.Name(int.Parse(key.Substring(1, colon - 1)), int.Parse(key.Substring(colon + 1)));
            }
            var state = new Dictionary<string, string>();
            int bracket = text.IndexOf('[');
            string name = bracket < 0 ? text : text.Substring(0, bracket);
            if (bracket >= 0)
                foreach (string p in text.Substring(bracket + 1).TrimEnd(']').Split(','))
                    if (p.IndexOf('=') is int e && e > 0)
                        state[p.Substring(0, e)] = p.Substring(e + 1);
            Block b = Make(name, state);
            b.Key = key;
            b.Unknown = b.Form == Form.Cube && Colours.Of(b.Sides[2].Texture) < 0;
            return b;
        }

        private static bool Ends(string name, params string[] ends) => Array.Exists(ends, e => name.EndsWith(e, StringComparison.Ordinal));

        private static Block Make(string name, Dictionary<string, string> state)
        {
            string Is(string property, string otherwise = "") => state.TryGetValue(property, out string v) ? v : otherwise;
            if (name.StartsWith("waxed_", StringComparison.Ordinal)) name = name.Substring(6);
            if (name.StartsWith("infested_", StringComparison.Ordinal)) name = name.Substring(9);
            // Copper greens in steps, but its small things keep one shape.
            if (Ends(name, "_lightning_rod")) name = "lightning_rod";
            if (Ends(name, "_copper_lantern")) name = "copper_lantern";
            if (Ends(name, "_cauldron")) name = "cauldron";
            var b = new Block { Direction = Direction(Is("facing")), Upper = Is("half") == "top" || Is("type") == "top", Open = Is("open") == "true" };

            if (Nothing.Contains(name) || Ends(name, "_button", "_sign", "_banner", "_door", "_candle", "_shelf", "_chain") && !Ends(name, "bookshelf"))
            {
                b.Form = Form.None;
                b.Passable = true;
                return b;
            }
            if (Ends(name, "fence_gate"))
            {
                // Open, but fences and walls still end at it.
                b.Form = Form.None;
                b.Passable = b.Joins = true;
                return b;
            }
            if (name == "barrier")
            {
                b.Form = Form.Barrier;
                return b;
            }
            if (WaterLike.Contains(name))
            {
                b.Form = Form.Water;
                b.Passable = true;
                All(b, new Side { Colour = 0x345ac8, Pattern = Pattern.Water, Texture = "water_still", Tint = 0x3f76e4 });
                return b;
            }
            if (Plants.Contains(name) || Ends(name, "_sapling", "_coral", "_coral_fan", "_coral_wall_fan", "_amethyst_bud", "amethyst_cluster") && !name.StartsWith("potted", StringComparison.Ordinal))
                return Plant(b, name, Is);
            if (Ends(name, "_leaves"))
            {
                b.Form = Form.Leaves;
                b.Passable = true;
                (int tint, int map) = name == "birch_leaves" ? (0x80a755, 0) : name == "spruce_leaves" ? (0x619961, 0) : Ends(name, "cherry_leaves", "azalea_leaves", "pale_oak_leaves") ? (0xffffff, 0) : (0x77ab2f, 2);
                All(b, Picture(name, tint, map, Side.Filled));
                return b;
            }
            if (name == "azalea" || name == "flowering_azalea" || name == "mangrove_roots")
            {
                b.Form = Form.Leaves;
                b.Passable = true;
                Paint(b, name, Side.Filled);
                return b;
            }
            if (Ends(name, "glass", "copper_grate"))
            {
                b.Form = Form.Glass;
                b.Built = true;
                All(b, Ends(name, "glass") ? Picture(name) : Picture(name, 0xffffff, 0, Side.Holes));
                return b;
            }
            if (Shaped(b, name, Is))
            {
                b.Built = !(name == "snow" || name == "vine" || name == "lily_pad" || name == "cocoa" || name.Contains("lava") || name.EndsWith("rail", StringComparison.Ordinal));
                return b;
            }

            // What is left are cubes, and unknown blocks are taken for one.
            b.Form = Form.Cube;
            b.Natural = Ground.Contains(name) || Ends(name, "_ore");
            b.Built = !b.Natural && !Ends(name, "bedrock", "_log", "_stem", "_wood", "_hyphae", "mushroom_block", "mushroom_stem", "obsidian", "spawner", "pumpkin", "melon", "cactus", "_coral_block", "terracotta", "raw_iron_block", "raw_copper_block") || name.StartsWith("stripped_", StringComparison.Ordinal) || Ends(name, "glazed_terracotta");
            if (name == "grass_block")
            {
                bool snowy = Is("snowy") == "true";
                Three(b, snowy ? Picture("snow") : Picture("grass_block_top", 0x91bd59, 1), snowy ? Picture("grass_block_snow") : new Side { Colour = 0x767040, Texture = Named("grass_block_side"), Over = Named("grass_block_side_overlay"), Tint = 0x91bd59, Map = 1 }, Picture("dirt"));
                return b;
            }
            if ((name == "podzol" || name == "mycelium") && Is("snowy") == "true")
            {
                Three(b, Picture("snow"), Picture("grass_block_snow"), Picture("dirt"));
                return b;
            }
            if (Ends(name, "_wood", "_hyphae"))
            {
                All(b, Picture(name.Replace("_wood", "_log").Replace("_hyphae", "_stem")));
                return b;
            }
            if (Ends(name, "_log") || Ends(name, "_stem") && name != "mushroom_stem")
            {
                Pillar(b, Picture(name + "_top"), Picture(name), Is("axis", "y"));
                return b;
            }
            if (Ends(name, "shulker_box"))
            {
                All(b, Picture(name == "shulker_box" ? "purple_terracotta" : name.Replace("_shulker_box", "_concrete")));
                return b;
            }
            Paint(b, name, 0);
            string axis = Is("axis");
            if (axis == "x" || axis == "z")
                Pillar(b, b.Sides[2], b.Sides[0], axis);
            string face = Is("facing"), lit = Is("lit");
            int front = Array.IndexOf(new[] { "east", "west", "up", "down", "south", "north" }, face);
            switch (name)
            {
                case "furnace": case "blast_furnace": case "smoker":
                    Three(b, Picture(name + "_top"), Picture(name + "_side"), Picture(name == "smoker" ? "smoker_bottom" : name + "_top"));
                    Front(b, front < 0 ? 5 : front, Picture(name + (lit == "true" ? "_front_on" : "_front")));
                    break;
                case "dispenser": case "dropper":
                    bool upright = front == 2 || front == 3;
                    Three(b, Picture("furnace_top"), Picture(upright ? "furnace_top" : "furnace_side"), Picture("furnace_top"));
                    Front(b, front < 0 ? 5 : front, Picture(name + (upright ? "_front_vertical" : "_front")));
                    break;
                case "piston": case "sticky_piston":
                    if (front < 0) front = 2;
                    All(b, Picture("piston_side"));
                    Front(b, front, Picture(name == "piston" ? "piston_top" : "piston_top_sticky"));
                    Front(b, front ^ 1, Picture("piston_bottom"));
                    break;
                case "observer":
                    if (front < 0) front = 4;
                    Three(b, Picture("observer_top"), Picture("observer_side"), Picture("observer_top"));
                    Front(b, front, Picture("observer_front"));
                    Front(b, front ^ 1, Picture("observer_back"));
                    break;
                case "carved_pumpkin": case "jack_o_lantern":
                    Three(b, Picture("pumpkin_top"), Picture("pumpkin_side"), Picture("pumpkin_top"));
                    Front(b, front < 0 ? 4 : front, Picture(name));
                    break;
                case "barrel":
                    if (front >= 0 && front != 2)
                    {
                        All(b, Picture("barrel_side"));
                        Front(b, front, Picture("barrel_top"));
                        Front(b, front ^ 1, Picture("barrel_bottom"));
                    }
                    break;
                case "loom": case "bee_nest": case "beehive": case "lectern": case "chiseled_bookshelf": case "vault":
                    if (front >= 0)
                        Front(b, front, Picture(name == "chiseled_bookshelf" ? "chiseled_bookshelf_empty" : name == "vault" ? "vault_front_off" : name + "_front"));
                    break;
                case "crafting_table":
                    Three(b, Picture("crafting_table_top"), Picture("crafting_table_side"), Picture("oak_planks"));
                    b.Sides[1] = b.Sides[5] = Picture("crafting_table_front");
                    break;
                case "farmland":
                    if (Is("moisture", "0") != "0") b.Sides[2] = Picture("farmland_moist");
                    break;
                case "redstone_lamp":
                    if (lit == "true") All(b, Picture("redstone_lamp_on"));
                    break;
            }
            return b;
        }

        private static Block Plant(Block b, string name, Func<string, string, string> Is)
        {
            b.Form = Form.Plant;
            b.Passable = true;
            string texture = name;
            int tint = 0xffffff, map = 0, age = int.TryParse(Is("age", "0"), out int a) ? a : 0;
            bool upper = Is("half", "") == "upper";
            switch (name)
            {
                case "short_grass": case "grass": texture = "short_grass"; goto case "fern";
                case "fern": case "sugar_cane": case "bush": tint = 0x91bd59; map = 1; break;
                case "tall_grass": case "large_fern": tint = 0x91bd59; map = 1; goto case "lilac";
                case "sunflower": case "lilac": case "rose_bush": case "peony": case "pitcher_plant": texture = name + (upper ? "_top" : "_bottom"); break;
                case "fire": case "soul_fire": texture = name + "_0"; break;
                case "wheat": texture = "wheat_stage" + Math.Min(age, 7); break;
                case "carrots": case "potatoes": texture = name + "_stage" + (age >= 7 ? 3 : age / 2 > 2 ? 2 : age / 2); break;
                case "beetroots": case "sweet_berry_bush": texture = name + "_stage" + Math.Min(age, 3); break;
                case "nether_wart": texture = "nether_wart_stage" + (age >= 3 ? 2 : age > 0 ? 1 : 0); break;
                case "bamboo": texture = "bamboo_stalk"; break;
                case "bamboo_sapling": texture = "bamboo_stage0"; break;
            }
            if (Ends(name, "_wall_fan")) texture = name.Replace("_wall_fan", "_fan");
            Side s = Picture(texture, tint, map, Side.Holes);
            s.Pattern = Pattern.Leaf;
            All(b, s);
            return b;
        }

        /// <summary>Blocks that fill only a part of their place.</summary>
        private static bool Shaped(Block b, string name, Func<string, string, string> Is)
        {
            void Small(string look, byte flags, bool solid, params int[][] boxes)
            {
                b.Form = Form.Boxes; b.Boxes = boxes; b.Solid = solid; b.Passable = !solid;
                Paint(b, look, flags);
            }
            int[] Box(int x0, int y0, int z0, int x1, int y1, int z1) => new[] { x0, y0, z0, x1, y1, z1 };

            if (Ends(name, "_stairs"))
            {
                b.Form = Form.Stairs; b.Solid = true;
                Material(b, name.Substring(0, name.Length - 7));
                return true;
            }
            if (Ends(name, "_slab"))
            {
                b.Solid = true;
                Material(b, name.Substring(0, name.Length - 5));
                if (name == "smooth_stone_slab" || name == "stone_slab" && Is("type", "") == "") Paint(b, "smooth_stone_slab", 0);
                b.Form = Is("type", "") == "double" ? Form.Cube : Form.Slab;
                return true;
            }
            if (Ends(name, "_fence"))
            {
                b.Form = Form.Fence; b.Solid = true; b.Joins = true;
                Material(b, name.Substring(0, name.Length - 6));
                return true;
            }
            if (Ends(name, "_wall") && !Ends(name, "_fan"))
            {
                b.Form = Form.Wall; b.Solid = true; b.Joins = true;
                Material(b, name.Substring(0, name.Length - 5));
                return true;
            }
            if (Ends(name, "_pane", "_bars"))
            {
                b.Form = Form.Pane; b.Solid = true; b.Joins = true;
                All(b, Ends(name, "_pane") ? Picture(name == "glass_pane" ? "glass" : name.Substring(0, name.Length - 5)) : Picture(name, 0xffffff, 0, Side.Holes));
                return true;
            }
            if (Ends(name, "_trapdoor"))
            {
                b.Form = Form.Trapdoor;
                All(b, Picture(name == "trapdoor" ? "oak_trapdoor" : name, 0xffffff, 0, Side.Holes));
                return true;
            }
            if (Ends(name, "_carpet"))
            {
                Small(name.Contains("moss") ? name : name.Replace("_carpet", "_wool"), 0, false, Box(0, 0, 0, 16, 1, 16));
                return true;
            }
            if (Ends(name, "_pressure_plate"))
            {
                Small(name, 0, false, Box(1, 0, 1, 15, 1, 15));
                if (!Faces.ContainsKey(name)) Material(b, name.Substring(0, name.Length - 15));
                return true;
            }
            if (Ends(name, "_bed"))
            {
                Small(name.Replace("_bed", "_wool"), 0, true, Box(0, 0, 0, 16, 9, 16));
                return true;
            }
            if (Ends(name, "_skull", "_head") && name != "piston_head")
            {
                bool wall = name.Contains("_wall_");
                Small("skeleton_skull", 0, false, !wall ? Box(4, 0, 4, 12, 8, 12) : b.Direction == 0 ? Box(0, 4, 4, 8, 12, 12) : b.Direction == 1 ? Box(8, 4, 4, 16, 12, 12) : b.Direction == 2 ? Box(4, 4, 0, 12, 12, 8) : Box(4, 4, 8, 12, 12, 16));
                return true;
            }
            if (Ends(name, "rail"))
            {
                Small(name, Side.Holes, false, Box(0, 0, 0, 16, 1, 16));
                string shape = Is("shape", "north_south");
                int corner = Array.IndexOf(new[] { "south_east", "south_west", "north_west", "north_east" }, shape);
                bool across = shape == "east_west" || shape == "ascending_east" || shape == "ascending_west";
                All(b, Picture(corner >= 0 ? "rail_corner" : name, 0xffffff, 0, (byte)(Side.Holes + Side.Turn * (corner >= 0 ? corner : across ? 1 : 0))));
                return true;
            }
            if (Ends(name, "golem_statue"))
            {
                Small("copper_block", 0, false, Box(4, 0, 4, 12, 14, 12));
                return true;
            }
            if (name.StartsWith("potted_", StringComparison.Ordinal)) name = "flower_pot";
            if (Ends(name, "_cake")) name = "cake";
            if (Ends(name, "chest"))
            {
                b.Form = Form.Chest; b.Solid = true;
                Side Part(string part) => new Side { Colour = 0xa27226, Pattern = Pattern.Planks, Texture = "chest:" + part, Tint = 0xffffff };
                Three(b, Part("top"), Part("side"), Part("bottom"));
                b.Sides[new[] { 0, 1, 4, 5 }[b.Direction]] = Part("front");
                return true;
            }
            switch (name)
            {
                case "ladder":
                    b.Form = Form.Ladder; b.Passable = true;
                    All(b, Picture("ladder", 0xffffff, 0, Side.Holes));
                    return true;
                case "vine":
                    var sheets = new List<int[]>();
                    if (Is("south", "") == "true") sheets.Add(Box(0, 0, 15, 16, 16, 16));
                    if (Is("west", "") == "true") sheets.Add(Box(0, 0, 0, 1, 16, 16));
                    if (Is("north", "") == "true") sheets.Add(Box(0, 0, 0, 16, 16, 1));
                    if (Is("east", "") == "true") sheets.Add(Box(15, 0, 0, 16, 16, 16));
                    Small("vine", Side.Holes, false, sheets.ToArray());
                    All(b, Picture("vine", 0x77ab2f, 2, Side.Holes));
                    return true;
                case "snow":
                    int layers = int.TryParse(Is("layers", "1"), out int n) ? Math.Max(1, Math.Min(n, 8)) : 1;
                    Small("snow_block", 0, layers > 2, Box(0, 0, 0, 16, layers * 2, 16));
                    // However deep, it doesn't stop anyone from walking on.
                    b.Passable = true;
                    return true;
                case "lily_pad":
                    Small("lily_pad", Side.Holes, false, Box(0, 0, 0, 16, 1, 16));
                    All(b, Picture("lily_pad", 0x208030, 0, Side.Holes));
                    return true;
                case "torch": case "soul_torch": case "redstone_torch": case "copper_torch": Small(name, Side.Holes, false, Box(7, 0, 7, 9, 10, 9)); return true;
                case "wall_torch": case "soul_wall_torch": case "redstone_wall_torch": case "copper_wall_torch":
                    int tx = 7 - Block.StepX[b.Direction] * 6, tz = 7 - Block.StepZ[b.Direction] * 6;
                    Small(name.Replace("wall_", ""), Side.Holes, false, Box(tx, 3, tz, tx + 2, 13, tz + 2));
                    return true;
                case "lantern": case "soul_lantern": case "copper_lantern": int up = Is("hanging", "") == "true" ? 1 : 0; Small("lantern", 0, false, Box(5, up, 5, 11, up + 9, 11)); return true;
                case "end_rod": case "lightning_rod": Small(name, 0, false, Box(7, 0, 7, 9, 16, 9)); return true;
                case "flower_pot": Small(name, 0, false, Box(5, 0, 5, 11, 6, 11)); return true;
                case "brewing_stand": Small(name, 0, false, Box(7, 0, 7, 9, 14, 9), Box(3, 0, 3, 13, 2, 13)); return true;
                case "cocoa": Small("cocoa_stage2", 0, false, Box(5, 5, 5, 11, 12, 11)); return true;
                case "cake": Small(name, 0, false, Box(1, 0, 1, 15, 8, 15)); return true;
                case "campfire": case "soul_campfire": Small(name, 0, false, Box(1, 0, 1, 15, 5, 15)); return true;
                case "bell": Small(name, 0, false, Box(4, 4, 4, 12, 13, 12)); return true;
                case "chorus_plant": Small(name, 0, true, Box(3, 0, 3, 13, 16, 13)); return true;
                case "chorus_flower": Small(name, 0, true, Box(1, 0, 1, 15, 15, 15)); return true;
                case "dragon_egg": Small(name, 0, true, Box(2, 0, 2, 14, 15, 14)); return true;
                case "heavy_core": Small(name, 0, true, Box(4, 0, 4, 12, 8, 12)); return true;
                case "anvil": case "chipped_anvil": case "damaged_anvil":
                    bool turned = b.Direction > 1;
                    Small(name, 0, true, Box(2, 0, 2, 14, 4, 14), Box(5, 4, 5, 11, 10, 11), turned ? Box(3, 10, 0, 13, 16, 16) : Box(0, 10, 3, 16, 16, 13));
                    return true;
                case "enchanting_table": Small(name, 0, true, Box(0, 0, 0, 16, 12, 16)); return true;
                case "end_portal_frame": Small(name, 0, true, Box(0, 0, 0, 16, 13, 16)); return true;
                case "daylight_detector": Small(name, 0, true, Box(0, 0, 0, 16, 6, 16)); return true;
                case "sculk_sensor": case "calibrated_sculk_sensor": case "sculk_shrieker": Small(name, 0, true, Box(0, 0, 0, 16, 8, 16)); return true;
                case "stonecutter": Small(name, 0, true, Box(0, 0, 0, 16, 9, 16)); return true;
                case "grindstone": Small(name, 0, true, Box(2, 0, 2, 14, 16, 14)); return true;
                case "decorated_pot": Small(name, 0, true, Box(1, 0, 1, 15, 16, 15)); return true;
                case "dried_ghast": Small(name, 0, true, Box(3, 0, 3, 13, 10, 13)); return true;
                case "hopper": Small(name, 0, true, Box(0, 10, 0, 16, 16, 16), Box(4, 4, 4, 12, 10, 12)); return true;
                case "scaffolding": Small(name, Side.Holes, true, Box(0, 14, 0, 16, 16, 16)); return true;
                case "piston_head": Small(name, 0, true, Whole); return true;
                case "lava": case "flowing_lava": Small(name, 0, true, Box(0, 0, 0, 16, 14, 16)); return true;
            }
            return false;
        }

        /// <summary>The block that stairs, slabs, fences and walls are made of.</summary>
        private static void Material(Block b, string name)
        {
            if (name == "petrified_oak") name = "oak";
            if (name == "" || name == "bamboo") name = "bamboo_planks";
            else if (Array.IndexOf(Woods, name) >= 0) name += "_planks";
            else if (Ends(name, "brick", "tile")) name += "s";
            else if (name == "quartz" || name == "purpur" || name == "copper" || Ends(name, "_copper") && !Ends(name, "cut_copper")) name += "_block";
            Paint(b, name, 0);
        }

        // ------------------------------------------------------------------ sides

        private static void Paint(Block b, string name, byte flags)
        {
            if (!Faces.TryGetValue(name, out string faces))
                faces = name;
            string[] f = faces.Split(' ');
            Side S(string texture) => Picture(texture, 0xffffff, 0, flags);
            Three(b, S(f[0]), S(f[f.Length > 1 ? 1 : 0]), S(f[f.Length > 2 ? 2 : 0]));
        }

        private static string Named(string texture) => texture.Contains("|") || !OldTextures.TryGetValue(texture, out string old) ? texture : texture + "|" + old;

        private static Side Picture(string texture, int tint = 0xffffff, int map = 0, byte flags = 0)
        {
            string name = Named(texture);
            int colour = Colours.Of(name);
            if (tint != 0xffffff)
            {
                // Those pictures are grey, and the grey is lighter than the leaf will be.
                int Mix(int shift) => Math.Min(255, (tint >> shift & 255) * Math.Max(150, colour < 0 ? 200 : colour >> shift & 255) / 255);
                colour = Mix(16) << 16 | Mix(8) << 8 | Mix(0);
            }
            return new Side { Colour = colour < 0 ? 0x8a8a8a : colour, Pattern = Pattern.Of(texture), Texture = name, Tint = tint, Map = (byte)map, Flags = flags };
        }

        private static void All(Block b, Side s) => Three(b, s, s, s);

        private static void Three(Block b, Side top, Side side, Side bottom)
        {
            b.Sides[0] = b.Sides[1] = b.Sides[4] = b.Sides[5] = side;
            b.Sides[2] = top;
            b.Sides[3] = bottom;
        }

        private static void Front(Block b, int side, Side front) => b.Sides[side] = front;

        private static void Pillar(Block b, Side end, Side side, string axis)
        {
            Side turned = side;
            turned.Flags |= Side.Turn;
            b.Sides = axis == "x" ? new[] { end, end, turned, turned, turned, turned } : axis == "z" ? new[] { turned, turned, side, side, end, end } : new[] { side, side, end, end, side, side };
        }

        private static int Direction(string facing) => facing == "east" ? 0 : facing == "west" ? 1 : facing == "south" ? 2 : 3;
    }
}
