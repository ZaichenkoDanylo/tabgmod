using System;
using System.Collections.Generic;
using System.Linq;

namespace HungerGames.MinecraftMaps
{
    /// <summary>Names the blocks of Minecraft 1.12 and older, which are numbers, the way newer versions do.</summary>
    internal static class OldBlocks
    {
        private static readonly string[] Dyes = { "white", "orange", "magenta", "light_blue", "yellow", "lime", "pink", "gray", "light_gray", "cyan", "purple", "blue", "brown", "green", "red", "black" };
        private static readonly string[] Woods = { "oak", "spruce", "birch", "jungle", "acacia", "dark_oak" };
        private static readonly string[] Slabs = { "smooth_stone", "sandstone", "petrified_oak", "cobblestone", "brick", "stone_brick", "nether_brick", "quartz" };
        private static readonly string[] Stones = { "stone", "granite", "polished_granite", "diorite", "polished_diorite", "andesite", "polished_andesite" };
        private static readonly string[] Bricks = { "stone_bricks", "mossy_stone_bricks", "cracked_stone_bricks", "chiseled_stone_bricks" };
        private static readonly string[] Flowers = { "poppy", "blue_orchid", "allium", "azure_bluet", "red_tulip", "orange_tulip", "white_tulip", "pink_tulip", "oxeye_daisy" };
        private static readonly string[] Tall = { "sunflower", "lilac", "tall_grass", "large_fern", "rose_bush", "peony" };

        // Those whose data doesn't matter here.
        private static readonly Dictionary<int, string> Plain = Table(
            "4=cobblestone;7=bedrock;8=water;9=water;10=lava;11=lava;13=gravel;14=gold_ore;15=iron_ore;16=coal_ore;19=sponge;20=glass;21=lapis_ore;22=lapis_block;25=note_block;30=cobweb;32=dead_bush;34=air;36=air;37=dandelion;39=brown_mushroom;40=red_mushroom;" +
            "41=gold_block;42=iron_block;45=bricks;46=tnt;47=bookshelf;48=mossy_cobblestone;49=obsidian;51=fire;52=spawner;55=redstone_wire;56=diamond_ore;57=diamond_block;58=crafting_table;73=redstone_ore;74=redstone_ore;78=snow;79=ice;80=snow_block;81=cactus;82=clay;83=sugar_cane;" +
            "84=jukebox;85=oak_fence;87=netherrack;88=soul_sand;89=glowstone;90=nether_portal;92=cake;101=iron_bars;102=glass_pane;103=melon;110=mycelium;111=lily_pad;112=nether_bricks;113=nether_brick_fence;116=enchanting_table;117=brewing_stand;118=cauldron;119=end_portal;" +
            "120=end_portal_frame;121=end_stone;122=dragon_egg;123=redstone_lamp;124=redstone_lamp[lit=true];129=emerald_ore;130=ender_chest;132=tripwire;133=emerald_block;137=command_block;138=beacon;140=flower_pot;144=skeleton_skull;145=anvil;151=daylight_detector;152=redstone_block;" +
            "153=nether_quartz_ore;154=hopper;165=slime_block;166=barrier;169=sea_lantern;172=terracotta;173=coal_block;174=packed_ice;178=daylight_detector;188=spruce_fence;189=birch_fence;190=jungle_fence;191=dark_oak_fence;192=acacia_fence;198=end_rod;199=chorus_plant;200=chorus_flower;" +
            "201=purpur_block;204=purpur_block;206=end_stone_bricks;208=dirt_path;209=end_gateway;210=repeating_command_block;211=chain_command_block;212=frosted_ice;213=magma_block;214=nether_wart_block;215=red_nether_bricks;217=structure_void;218=observer;255=structure_block;" +
            "70=stone_pressure_plate;72=oak_pressure_plate;147=light_weighted_pressure_plate;148=heavy_weighted_pressure_plate;50=torch;75=redstone_torch;76=redstone_torch;26=red_bed");

        private static readonly Dictionary<int, string> StairsOf = Table("53=oak;67=cobblestone;108=brick;109=stone_brick;114=nether_brick;128=sandstone;134=spruce;135=birch;136=jungle;156=quartz;163=acacia;164=dark_oak;180=red_sandstone;203=purpur");

        private static Dictionary<int, string> Table(string s) => s.Split(';').ToDictionary(e => int.Parse(e.Substring(0, e.IndexOf('='))), e => e.Substring(e.IndexOf('=') + 1));

        // Four ways in which data counts directions.
        private static string Facing(int d) => d == 2 ? "north" : d == 3 ? "south" : d == 4 ? "west" : d == 5 ? "east" : d == 0 ? "down" : d == 1 ? "up" : "north";
        private static string Axis(int d) => (d >> 2 & 3) == 1 ? "x" : (d >> 2 & 3) == 2 ? "z" : "y";

        private static string Wooden(string kind, int d) => Woods[Math.Min(d, 5)] + kind;
        private static string Slab(string stone, int d) => stone + "_slab[type=" + ((d & 8) != 0 ? "top" : "bottom") + "]";

        public static string Name(int id, int d)
        {
            if (id == 78)
                return "snow[layers=" + ((d & 7) + 1) + "]";
            if (Plain.TryGetValue(id, out string name))
                return name;
            if (StairsOf.TryGetValue(id, out name))
                return name + "_stairs[facing=" + new[] { "east", "west", "south", "north" }[d & 3] + ",half=" + ((d & 4) != 0 ? "top" : "bottom") + "]";
            switch (id)
            {
                case 1: return Stones[Math.Min(d, 6)];
                case 2: return "grass_block";
                case 3: return d == 1 ? "coarse_dirt" : d == 2 ? "podzol" : "dirt";
                case 5: return Wooden("_planks", d);
                case 6: return Wooden("_sapling", d & 7);
                case 12: return d == 1 ? "red_sand" : "sand";
                case 17: case 162: return Wooden((d & 12) == 12 ? "_wood" : "_log", (d & 3) + (id == 162 ? 4 : 0)) + "[axis=" + Axis(d) + "]";
                case 18: case 161: return Wooden("_leaves", (d & 3) + (id == 161 ? 4 : 0));
                case 23: return "dispenser[facing=" + Facing(d & 7) + "]";
                case 158: return "dropper[facing=" + Facing(d & 7) + "]";
                case 24: return new[] { "sandstone", "chiseled_sandstone", "cut_sandstone" }[Math.Min(d, 2)];
                case 179: return new[] { "red_sandstone", "chiseled_red_sandstone", "cut_red_sandstone" }[Math.Min(d, 2)];
                case 27: return "powered_rail" + Rail(d & 7);
                case 28: return "detector_rail" + Rail(d & 7);
                case 157: return "activator_rail" + Rail(d & 7);
                case 66: return "rail" + Rail(d);
                case 29: return "sticky_piston[facing=" + Facing(d & 7) + "]";
                case 33: return "piston[facing=" + Facing(d & 7) + "]";
                case 31: return d == 0 ? "dead_bush" : d == 2 ? "fern" : "short_grass";
                case 38: return Flowers[Math.Min(d, 8)];
                case 175: return Tall[Math.Min(d & 7, 5)] + "[half=" + ((d & 8) != 0 ? "upper" : "lower") + "]";
                case 35: return Dyes[d] + "_wool";
                case 95: return Dyes[d] + "_stained_glass";
                case 159: return Dyes[d] + "_terracotta";
                case 160: return Dyes[d] + "_stained_glass_pane";
                case 171: return Dyes[d] + "_carpet";
                case 251: return Dyes[d] + "_concrete";
                case 252: return Dyes[d] + "_concrete_powder";
                case 43:
                    if (d == 8) return "smooth_stone";
                    if (d == 9) return "smooth_sandstone";
                    if (d == 15) return "smooth_quartz";
                    return Slabs[d & 7] + "_slab[type=double]";
                case 44: return Slab(Slabs[d & 7], d);
                case 125: return Wooden("_planks", d & 7);
                case 126: return Slab(Woods[Math.Min(d & 7, 5)], d);
                case 181: return (d & 8) != 0 ? "smooth_red_sandstone" : "red_sandstone_slab[type=double]";
                case 182: return Slab("red_sandstone", d);
                case 202: return "purpur_pillar[axis=" + Axis(d) + "]";
                case 205: return Slab("purpur", d);
                case 107: case 183: case 184: case 185: case 186: case 187: return "oak_fence_gate";
                case 54: return "chest[facing=" + Facing(d) + "]";
                case 146: return "trapped_chest[facing=" + Facing(d) + "]";
                case 59: return "wheat[age=" + (d & 7) + "]";
                case 141: return "carrots[age=" + (d & 7) + "]";
                case 142: return "potatoes[age=" + (d & 7) + "]";
                case 207: return "beetroots[age=" + (d & 3) + "]";
                case 115: return "nether_wart[age=" + (d & 3) + "]";
                case 61: return "furnace[facing=" + Facing(d) + "]";
                case 62: return "furnace[facing=" + Facing(d) + ",lit=true]";
                case 65: return "ladder[facing=" + Facing(d) + "]";
                case 86: return "carved_pumpkin[facing=" + new[] { "south", "west", "north", "east" }[d & 3] + "]";
                case 91: return "jack_o_lantern[facing=" + new[] { "south", "west", "north", "east" }[d & 3] + "]";
                case 96: case 167:
                    return (id == 96 ? "oak" : "iron") + "_trapdoor[facing=" + new[] { "north", "south", "west", "east" }[d & 3] + ",half=" + ((d & 8) != 0 ? "top" : "bottom") + ",open=" + ((d & 4) != 0 ? "true" : "false") + "]";
                case 60: return "farmland[moisture=" + (d & 7) + "]";
                case 97: return "infested_" + (d == 0 ? "stone" : d == 1 ? "cobblestone" : Bricks[Math.Min(d - 2, 3)]);
                case 98: return Bricks[d & 3];
                case 99: return d == 0 ? "mushroom_block_inside" : d == 10 || d == 15 ? "mushroom_stem" : "brown_mushroom_block";
                case 100: return d == 0 ? "mushroom_block_inside" : d == 10 || d == 15 ? "mushroom_stem" : "red_mushroom_block";
                case 106: return "vine[east=" + Yes(d & 8) + ",north=" + Yes(d & 4) + ",south=" + Yes(d & 1) + ",west=" + Yes(d & 2) + "]";
                case 127: return "cocoa";
                case 139: return d == 1 ? "mossy_cobblestone_wall" : "cobblestone_wall";
                case 155:
                    return d == 1 ? "chiseled_quartz_block" : d == 2 ? "quartz_pillar[axis=y]" : d == 3 ? "quartz_pillar[axis=x]" : d == 4 ? "quartz_pillar[axis=z]" : "quartz_block";
                case 168: return new[] { "prismarine", "prismarine_bricks", "dark_prismarine" }[Math.Min(d, 2)];
                case 170: return "hay_block[axis=" + Axis(d) + "]";
                case 216: return "bone_block[axis=" + Axis(d) + "]";
                // Doors, gates, signs, buttons, levers, repeaters, banners: open or too small to matter.
                case 63: case 64: case 68: case 69: case 71: case 77: case 93: case 94: case 104: case 105: case 131: case 143: case 149: case 150:
                case 176: case 177: case 193: case 194: case 195: case 196: case 197:
                    return "air";
            }
            if (id >= 219 && id <= 234)
                return Dyes[id - 219] + "_shulker_box";
            if (id >= 235 && id <= 250)
                return Dyes[id - 235] + "_glazed_terracotta";
            return "old_block_" + id;
        }

        private static string Yes(int bit) => bit != 0 ? "true" : "false";
        private static string Rail(int d) => "[shape=" + new[] { "north_south", "east_west", "ascending_east", "ascending_west", "ascending_north", "ascending_south", "south_east", "south_west", "north_west", "north_east" }[Math.Min(d, 9)] + "]";
    }
}
