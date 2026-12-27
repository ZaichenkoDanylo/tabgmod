using System;
using System.Collections.Generic;
using System.Globalization;

namespace HungerGames.MinecraftMaps
{
    /// <summary>
    /// What a block looks like from afar. The mod draws with these when a texture pack lacks the texture.
    /// The first table holds the average colours of Pixel Perfection (XSSheep and others, CC BY-SA 4.0).
    /// </summary>
    internal static class Colours
    {
        private const string Averages =
            "acacia_bark_top=695b4a;acacia_leaves=72704a;acacia_log=706154;acacia_log_top=895a51;acacia_planks=9e6158;acacia_sapling=705e3e;activator_rail=504038;activator_rail_on=583" +
            "f37;allium=5a5d62;ancient_debris_side=6c362e;ancient_debris_top=66352d;andesite=6c706a;anvil=282828;anvil_base=282828;anvil_side=2d2d2d;anvil_top=323232;attached_melon_st" +
            "em=598862;attached_pumpkin_stem=5a8b63;azure_bluet=4e7386;bamboo_large_leaves=758d46;bamboo_singleleaf=8aa457;bamboo_small_leaves=708846;bamboo_stage0=746f3f;bamboo_stalk" +
            "=8ca656;barrel_bottom=6f5445;barrel_side=5f4b40;barrel_top=6f5345;barrel_top_open=453731;basalt_side=433c39;basalt_top=3a3330;beacon=c3875e;bedrock=5b504c;bee_nest_bottom" +
            "=8e6d46;bee_nest_front=ab8b51;bee_nest_front_honey=ba9754;bee_nest_side=b49254;bee_nest_top=b49656;beehive_end=85634b;beehive_front=725645;beehive_front_honey=826144;beeh" +
            "ive_side=745746;beetroots_stage0=3c8145;beetroots_stage1=3b7f44;beetroots_stage2=397b43;beetroots_stage3=4a6e44;bell_bottom=b3822d;bell_side=dcab36;bell_top=ebc044;birch_" +
            "bark_top=c2b8ae;birch_leaves=b0733f;birch_log=c7bbb1;birch_log_top=9f8975;birch_planks=88705c;birch_sapling=af7e53;black_concrete=2c2929;black_concrete_powder=2b2828;blac" +
            "k_glazed_terracotta=271c1d;black_stained_glass=36353b;black_terracotta=45342e;black_wool=2c2928;blackstone=2a272a;blackstone_top=282528;blast_furnace_front=3d3a38;blast_f" +
            "urnace_front_on=443c38;blast_furnace_side=494441;blast_furnace_top=272727;blue_concrete=324e7c;blue_concrete_powder=35527e;blue_glazed_terracotta=1b2845;blue_ice=8dc3e7;b" +
            "lue_orchid=32656e;blue_stained_glass=2b2b2b;blue_terracotta=445b8f;blue_wool=28497f;bone_block_side=e1cda9;bone_block_top=dcc8a7;bookshelf=58473b;bookshelf_top=775a48;bra" +
            "in_coral=ce5799;brain_coral_block=c85594;brain_coral_fan=ce579a;brewing_stand=5c514f;brewing_stand_base=857972;bricks=7e4439;brown_concrete=5d4235;brown_concrete_powder=6" +
            "04539;brown_glazed_terracotta=77696a;brown_mushroom=8a624b;brown_mushroom_block=82513c;brown_stained_glass=2b2b2b;brown_terracotta=60453d;brown_wool=603d2f;bubble_coral=9" +
            "54dc8;bubble_coral_block=8f4cc3;bubble_coral_fan=8d4bc0;cactus_bottom=b1aa7a;cactus_side=697244;cactus_top=636a40;cake_bottom=9e684a;cake_inner=b88e73;cake_side=cdb19d;ca" +
            "ke_top=eee4d7;campfire_fire=cf6422;campfire_log=453a39;campfire_log_lit=71412e;carrots_stage0=367740;carrots_stage1=367540;carrots_stage2=35733f;carrots_stage3=44703e;car" +
            "tography_table_top=6f5f50;carved_pumpkin=a14f25;cauldron_bottom=232323;cauldron_inner=1d1d1d;cauldron_side=313131;cauldron_top=373737;chain=282828;chipped_anvil_top=30303" +
            "0;chiseled_nether_bricks=3a3530;chiseled_polished_blackstone=393439;chiseled_polished_blackstone_bricks=363136;chiseled_quartz_block=978c86;chiseled_quartz_block_top=9d92" +
            "8d;chiseled_red_sandstone=ca7a68;chiseled_sandstone=c79877;chiseled_stone_bricks=675a56;chorus_flower=5f5079;chorus_flower_dead=564972;chorus_plant=53466f;clay=8e4637;coa" +
            "l_block=342f34;coal_ore=706561;coarse_dirt=755c4c;cobble_mossy_wall_side=58604e;cobble_mossy_wall_top=35603b;cobble_wall_side=71645e;cobble_wall_top=7c6f69;cobblestone=75" +
            "6761;cobweb=d4c1a9;cocoa_stage0=465133;cocoa_stage1=a76b3e;cocoa_stage2=822e25;comparator=80726b;comparator_on=84726c;composter_bottom=8d6f57;composter_compost=4b4c29;com" +
            "poster_ready=6d6b4a;composter_side=755c4a;composter_top=9d8167;conduit=9f8b71;cornflower=2e576d;cracked_nether_bricks=37322e;cracked_polished_blackstone_bricks=383338;cra" +
            "cked_stone_bricks=5f534f;crafting_table_front=7e614d;crafting_table_side=826653;crafting_table_top=967960;crimson_fungus=904843;crimson_nylium=892c2f;crimson_nylium_side=" +
            "84342e;crimson_planks=8d3033;crimson_roots=8f393d;crimson_roots_pot=8f3a3d;crimson_stem=574a3f;crimson_stem_top=aa5045;crying_obsidian=3b2f3c;cut_red_sandstone=c77968;cut" +
            "_sandstone=c09274;cyan_concrete=317079;cyan_concrete_powder=35737a;cyan_glazed_terracotta=4c7284;cyan_stained_glass=2b2b2b;cyan_terracotta=476b7b;cyan_wool=2a6473;damaged" +
            "_anvil_top=2e2e2e;dandelion=6d7236;dark_oak_bark_top=4a3e37;dark_oak_leaves=345439;dark_oak_log=4f443a;dark_oak_log_top=574b40;dark_oak_planks=58483c;dark_oak_sapling=475" +
            "e52;dark_prismarine=5a6469;daylight_detector_inverted_top=816b5e;daylight_detector_side=7b5d49;daylight_detector_top=81695b;dead_brain_coral=86757f;dead_brain_coral_block" +
            "=82727b;dead_brain_coral_fan=86757f;dead_bubble_coral=766c7e;dead_bubble_coral_block=72697a;dead_bubble_coral_fan=716878;dead_bush=715648;dead_fire_coral=856b69;dead_fire" +
            "_coral_block=7f6664;dead_fire_coral_fan=8c716e;dead_horn_coral=9a947f;dead_horn_coral_block=98927d;dead_horn_coral_fan=968f7b;dead_tube_coral=636980;dead_tube_coral_block" +
            "=63687f;dead_tube_coral_fan=62677d;debug=859498;detector_rail=584b43;detector_rail_on=5a4a42;diamond_block=549fc7;diamond_ore=7c7e7e;diorite=aa9781;dirt=6c5346;dispenser_" +
            "front=6a5f5b;dispenser_front_vertical=726863;dragon_egg=372220;dried_kelp_bottom=384739;dried_kelp_side=475043;dried_kelp_top=384739;dropper_front=6f645f;dropper_front_ve" +
            "rtical=766c67;emerald_block=1f8053;emerald_ore=74776a;enchanting_table_bottom=383132;enchanting_table_side=53403d;enchanting_table_top=813f3d;end_portal_frame_eye=872412;" +
            "end_portal_frame_side=6d6051;end_portal_frame_top=5e5347;end_rod=ca9e95;end_stone=695d50;end_stone_bricks=685c4f;farmland=634d41;farmland_moist=554238;fern=8f8473;fire_0=" +
            "ce6222;fire_coral=d04e41;fire_coral_block=c64a3e;fire_coral_fan=cd4d40;fletching_table_front=866e5d;fletching_table_side=947767;fletching_table_top=8e7763;flower_pot=7e3e" +
            "34;furnace_front=695e5a;furnace_front_on=775f54;furnace_side=766a64;furnace_top=938982;gilded_blackstone=3d342b;glass=594131;glowstone=d19b5c;gold_block=c18c2e;gold_ore=8" +
            "a7765;granite=99796e;grass=978d7a;grass_block_side=5a5e3f;grass_block_side_overlay=998e7b;grass_block_snow=6f6f62;grass_block_top=8d8271;grass_block_top_extra=c69646;gras" +
            "s_path_side=71593e;grass_path_top=7d6532;grass_topextra=c69646;gravel=7e6857;gray_concrete=7f7474;gray_concrete_powder=827878;gray_glazed_terracotta=3e3636;gray_stained_g" +
            "lass=2b2b2b;gray_terracotta=6e5c55;gray_wool=585151;green_concrete=336433;green_concrete_powder=386737;green_glazed_terracotta=6f8c61;green_stained_glass=2b2b2b;green_ter" +
            "racotta=4a653f;green_wool=2d5a30;grindstone_pivot=4a362c;grindstone_round=877b74;grindstone_side=857972;hay_block_side=946949;hay_block_top=a1754e;honey_block_bottom=e389" +
            "0f;honey_block_side=edb236;honey_block_top=eeaf31;honeycomb_block=e08911;hopper_inside=323232;hopper_outside=2c2b2b;hopper_top=2b2b2b;horn_coral=e9c345;horn_coral_block=e" +
            "8c145;horn_coral_fan=e6bd44;ice=91dbf2;iron_bars=2d2d2d;iron_bars_hor=313131;iron_block=262626;iron_ore=8a7b73;item_frame=674a46;item_frame_border=755e50;itemframe_border" +
            "=997a5d;jack_o_lantern=bd642d;jigsaw_bottom=221b25;jigsaw_side=3e353f;jigsaw_top=504551;jukebox_side=564133;jukebox_top=5e4d42;jungle_bark_top=563a2d;jungle_leaves=928875" +
            ";jungle_log=593829;jungle_log_top=774e36;jungle_planks=764f39;jungle_sapling=3e5426;kelp=2a6b38;kelp_plant=2a6937;ladder=523c2e;lantern=493c31;lapis_block=1b53a2;lapis_or" +
            "e=6d707b;large_fern_bottom=8c8271;large_fern_top=948a77;lava_flow=b12a10;lava_still=b42d11;lectern_base=7d5846;lectern_front=6d5443;lectern_sides=6d5445;lectern_top=72574" +
            "6;lever=795b48;light_blue_concrete=729bbd;light_blue_concrete_powder=79a0be;light_blue_glazed_terracotta=6c88ac;light_blue_stained_glass=2b2b2b;light_blue_terracotta=5b80" +
            "ab;light_blue_wool=5983b6;light_gray_concrete=a59f9f;light_gray_concrete_powder=aaa6a6;light_gray_glazed_terracotta=5d787a;light_gray_stained_glass=2b2b2b;light_gray_terr" +
            "acotta=958175;light_gray_wool=8d8383;lilac_bottom=40624a;lilac_top=6e5d75;lily_of_the_valley=6a805a;lily_pad=918775;lily_pad_flowers=d49b95;lime_concrete=7da058;lime_conc" +
            "rete_powder=82a45a;lime_glazed_terracotta=99a759;lime_stained_glass=2b2b2b;lime_terracotta=698649;lime_wool=638e4b;lodestone_side=7d7470;lodestone_top=897e7a;loom_bottom=" +
            "6f5445;loom_front=7f6554;loom_side=795b48;loom_top=866f61;magenta_concrete=b165a1;magenta_concrete_powder=b56aa6;magenta_glazed_terracotta=c97da3;magenta_stained_glass=2b" +
            "2b2b;magenta_terracotta=985766;magenta_wool=8d558a;magma=5b251f;melon_side=376124;melon_stem=598762;melon_top=2d5221;mossy_cobblestone=676659;mossy_stone_bricks=55574b;mu" +
            "shroom_block_inside=dcac7f;mushroom_stem=cdb38b;mycelium_side=6b5457;mycelium_top=6c5975;nether_bricks=3a342f;nether_gold_ore=89442f;nether_portal=570abf;nether_quartz_or" +
            "e=86473c;nether_sprouts=705898;nether_wart_block=a54545;nether_wart_stage0=b34b47;nether_wart_stage1=b14b47;nether_wart_stage2=ad4846;netherite_block=3f3a34;netherite_blo" +
            "ck_top=292929;netherrack=833a30;note_block=584234;oak_bark_top=5f4b39;oak_leaves=8b8170;oak_log=5f4b3f;oak_log_top=7a5c48;oak_planks=7c5d49;oak_sapling=3a5627;observer_ba" +
            "ck=494240;observer_back_on=4b4240;observer_front=5e4f53;observer_side=706661;observer_top=8b7f79;obsidian=393133;orange_concrete=c9763e;orange_concrete_powder=ce7c40;oran" +
            "ge_glazed_terracotta=90978d;orange_stained_glass=2b2b2b;orange_terracotta=a66042;orange_tulip=585332;orange_wool=b36639;oxeye_daisy=8f9877;packed_ice=9cdcee;peony_bottom=" +
            "505c58;peony_top=52605a;pink_concrete=bb7a80;pink_concrete_powder=c17d83;pink_glazed_terracotta=e2909d;pink_stained_glass=2b2b2b;pink_terracotta=b76e72;pink_tulip=656860;" +
            "pink_wool=b3717d;piston_bottom=6e6560;piston_inner=70645f;piston_side=7c6b62;piston_top=725746;piston_top_sticky=685945;podzol_side=635541;podzol_top=58532b;polished_ande" +
            "site=70746c;polished_basalt_side=433c38;polished_basalt_top=3f3935;polished_blackstone=343034;polished_blackstone_bricks=3b363b;polished_diorite=b5a286;polished_granite=9" +
            "8796e;poppy=55412c;portal=570abf;potatoes_stage0=33753e;potatoes_stage1=32713d;potatoes_stage2=32713d;potatoes_stage3=3e6b3d;powered_rail=5c4d3c;powered_rail_on=5e4d3c;pr" +
            "ismarine=607878;prismarine_bricks=6a6f72;pumpkin_side=bc672c;pumpkin_stem=598762;pumpkin_top=ab5a2b;purple_concrete=664977;purple_concrete_powder=6b4c7b;purple_glazed_ter" +
            "racotta=463a75;purple_stained_glass=2b2b2b;purple_terracotta=51477b;purple_wool=5a3d74;purpur_block=7f5661;purpur_pillar=845963;purpur_pillar_top=855963;quartz_block_bott" +
            "om=9d928d;quartz_block_side=968b85;quartz_block_top=988d88;quartz_bricks=9d8f89;quartz_pillar=948983;quartz_pillar_top=978c86;rail=56473d;rail_corner=4d433d;red_concrete=" +
            "963536;red_concrete_powder=9b3737;red_glazed_terracotta=9c5146;red_mushroom=ac5143;red_mushroom_block=89241a;red_nether_bricks=562c24;red_sand=e0896f;red_sandstone=c67868" +
            ";red_sandstone_bottom=cf7c6a;red_sandstone_top=d47e6c;red_stained_glass=2b2b2b;red_terracotta=9f5142;red_tulip=524c34;red_wool=8b2b2e;redstone_block=932926;redstone_dust_" +
            "dot=a8a8a8;redstone_lamp=3e2f2b;redstone_lamp_on=5f362a;redstone_ore=835e59;redstone_torch=5b433b;redstone_torch_off=53423a;reeds=527239;reeds_extra=58763a;repeater=80726" +
            "b;repeater_on=83726c;respawn_anchor_bottom=3b2f3c;respawn_anchor_top=653b82;respawn_anchor_top_off=594a4c;rose_bush_bottom=4d3d30;rose_bush_top=404b32;sand=dcaa7f;sandsto" +
            "ne=c39575;sandstone_bottom=ca9b79;sandstone_top=c99a79;scaffolding_bottom=8e7159;scaffolding_side=8e7159;scaffolding_top=8b6f57;sea_lantern=839592;sea_pickle=4b6828;seagr" +
            "ass=307d3c;shroomlight=feb977;slime_block=47814b;smithing_table_bottom=3e2f27;smithing_table_front=38302e;smithing_table_side=382f2c;smithing_table_top=343434;smoker_bott" +
            "om=736661;smoker_front=5d4d45;smoker_front_on=654f45;smoker_side=716058;smoker_top=7b726d;smooth_stone=7a6d66;smooth_stone_slab_side=7d706a;snow=d9ebf6;soul_campfire_fire" +
            "=13babf;soul_campfire_log_lit=346161;soul_fire_0=12b9be;soul_lantern=344545;soul_sand=5b4530;soul_soil=57422e;soul_torch=414d4b;spawner=282828;sponge=caa06b;spruce_bark_t" +
            "op=42332c;spruce_leaves=547c61;spruce_log=402f29;spruce_log_top=5e4332;spruce_planks=543e2f;spruce_sapling=384d35;stone=857871;stone_bricks=635753;stone_slab_side=7d706a;" +
            "stone_slab_top=7a6d66;stonecutter_bottom=938982;stonecutter_saw=c2c0ba;stonecutter_side=796a61;stonecutter_top=877b74;stripped_acacia_log=a6655b;stripped_acacia_log_top=9" +
            "a5f57;stripped_birch_log=aa8d70;stripped_birch_log_top=8e7560;stripped_crimson_stem=913c3a;stripped_crimson_stem_top=bc4f46;stripped_dark_oak_log=665749;stripped_dark_oak" +
            "_log_top=5e5145;stripped_jungle_log=8e5f3d;stripped_jungle_log_top=81563b;stripped_oak_log=805f4a;stripped_oak_log_top=7e5e4a;stripped_spruce_log=77533a;stripped_spruce_l" +
            "og_top=6c4c36;stripped_warped_stem=483c61;stripped_warped_stem_top=5e4c7f;sugar_cane=628045;sugar_cane_extra=6b8348;sunflower_back=ab923e;sunflower_bottom=285831;sunflowe" +
            "r_front=cb9e42;sunflower_top=285731;sweet_berry_bush_stage0=548752;sweet_berry_bush_stage1=558953;sweet_berry_bush_stage2=608150;sweet_berry_bush_stage3=67794c;tall_grass" +
            "_bottom=978c79;tall_grass_top=9c917d;tall_seagrass_bottom=2f793b;tall_seagrass_top=338a3f;target_side=a86e59;target_top=af745c;terracotta=8f6857;tnt_bottom=a1363a;tnt_sid" +
            "e=b26962;tnt_top=7d3639;torch=574639;trip_wire=818181;trip_wire_source=3f3934;tripwire=818181;tripwire_hook=493f39;tube_coral=3958d1;tube_coral_block=3a58cf;tube_coral_fa" +
            "n=3b55cb;turtle_egg=cddfcd;turtle_egg_not_cracked=e1e1b8;turtle_egg_slightly_cracked=cadbc9;turtle_egg_very_cracked=c6d7c6;twisting_vines=69548b;twisting_vines_plant=6552" +
            "86;vine=6c6557;warped_fungus=5a4b70;warped_nylium=554873;warped_nylium_side=703f4a;warped_planks=544672;warped_roots=604e7f;warped_roots_pot=604e7f;warped_stem=322b3c;war" +
            "ped_stem_top=584675;warped_wart_block=5c4c7d;water_flow=266581;water_overlay=266281;water_still=256281;waterlily_flowers=e7b69e;weeping_vines=a04445;weeping_vines_plant=9" +
            "b4345;wet_sponge=a38966;wheat_stage0=416743;wheat_stage1=4a7b4b;wheat_stage2=4c7c4a;wheat_stage3=588b4f;wheat_stage4=628f52;wheat_stage5=728f50;wheat_stage6=7e8547;wheat_" +
            "stage7=a97b50;white_concrete=ddd0c4;white_concrete_powder=dfd3ca;white_glazed_terracotta=bbc5c7;white_stained_glass=2b2b2b;white_terracotta=d5c5b8;white_tulip=6e8561;whit" +
            "e_wool=daccba;wither_rose=292c17;yellow_concrete=debc58;yellow_concrete_powder=e2c15a;yellow_glazed_terracotta=c18a3e;yellow_stained_glass=2b2b2b;yellow_terracotta=b18033" +
            ";yellow_wool=c6a74b";

        // Blocks newer than that pack: roughly, by a part of the name. The first that fits counts.
        private const string Newer =
            "dark_prismarine=335b4b;pale_oak_log=57504d;pale_oak=e3d9d6;pale_moss=6b7069;pale=787c74;stripped_mangrove=77362f;mangrove_log=54432b;mangrove_roots=4a3b26;mangrove=753630;stripped_cherry=d6918f;cherry_log=36202c;cherry_leaves=e5adc2;cherry=e2b2ac;" +
            "stripped_bamboo=c1ad50;bamboo_block=7f8f3a;bamboo=c1ad50;azalea=5a7330;moss=596d2d;cobbled_deepslate=4d4d50;deepslate=505052;tuff=6c6d66;calcite=dfe0dc;dripstone=866b5c;amethyst=8561bf;" +
            "oxidized=52a284;weathered=6c996e;exposed=a17d67;cut_copper=bf6a50;copper=c06b4f;raw_iron=a6876b;raw_gold=dda92e;packed_mud=8e6a4f;mud_brick=89674f;muddy=443a30;mud=3c393c;sculk=0c1d24;" +
            "ochre_froglight=f5e9b5;verdant_froglight=e5f4e4;pearlescent_froglight=f5f0ef;resin=d9631c;powder_snow=f8fdfd;rooted_dirt=90674c;suspicious_sand=d9cb9c;suspicious_gravel=817c79;reinforced=505254;" +
            "smooth_basalt=48484e;frosted_ice=91b7fd;chiseled_bookshelf=b28e58;creaking_heart=5b4a45;repeating_command=80708f;chain_command=849f91;command_block=b17f61;structure_block=5a4a5c;jigsaw=50455a;tinted_glass=2b262e;crafter=706262;vault=36454c;trial_spawner=394a52;heavy_core=52545c;hay=b69426;";

        private static readonly Dictionary<string, int> Exact = Read(Averages);
        private static readonly List<KeyValuePair<string, int>> Parts = new List<KeyValuePair<string, int>>(Read(Newer));

        private static Dictionary<string, int> Read(string table)
        {
            var map = new Dictionary<string, int>();
            foreach (string entry in table.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
                map[entry.Substring(0, entry.IndexOf('='))] = int.Parse(entry.Substring(entry.IndexOf('=') + 1), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            return map;
        }

        /// <param name="texture">"name|older name".</param>
        /// <returns>0xRRGGBB, or -1 for something unheard of.</returns>
        public static int Of(string texture)
        {
            foreach (string name in texture.Split('|'))
                if (Exact.TryGetValue(name, out int colour))
                    return colour;
            foreach (KeyValuePair<string, int> part in Parts)
                if (texture.Contains(part.Key))
                    return part.Value;
            return -1;
        }
    }
}
