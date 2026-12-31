"""Which texture of a resource pack each side of a Minecraft 1.8 block shows.

A texture is written as 'name|older name': packs for 1.13 and later use the first, older packs the second.
Only names are here, no pictures: every player's game takes those from the pack it finds.
"""
import collections
import blocks as B

Tex=collections.namedtuple('Tex','name over tint map flags',defaults=('',(255,255,255),0,0))
HOLES,TURN,DARK=1,2,8          # flags; TURN times 0-3 are quarter turns
GRASS,FOLIAGE=1,2              # colour from the pack's colormap, if it has one
G=dict(tint=(145,189,89),map=GRASS); F=dict(tint=(119,171,47),map=FOLIAGE)

D16=['white','orange','magenta','light_blue','yellow','lime','pink','gray','light_gray','cyan','purple','blue','brown','green','red','black']
OLD16=['silver' if c=='light_gray' else c for c in D16]
WD=['oak','spruce','birch','jungle','acacia','dark_oak']; OLDW=WD[:5]+['big_oak']
def planks(k): k=min(k,5); return f'{WD[k]}_planks|planks_{OLDW[k]}'
STONE=['stone','granite|stone_granite','polished_granite|stone_granite_smooth','diorite|stone_diorite','polished_diorite|stone_diorite_smooth','andesite|stone_andesite','polished_andesite|stone_andesite_smooth']
SBRICK=['stone_bricks|stonebrick','mossy_stone_bricks|stonebrick_mossy','cracked_stone_bricks|stonebrick_cracked','chiseled_stone_bricks|stonebrick_carved']
FLOWER=['poppy|flower_rose','blue_orchid|flower_blue_orchid','allium|flower_allium','azure_bluet|flower_houstonia','red_tulip|flower_tulip_red','orange_tulip|flower_tulip_orange','white_tulip|flower_tulip_white','pink_tulip|flower_tulip_pink','oxeye_daisy|flower_oxeye_daisy']
DOUBLE=['sunflower|double_plant_sunflower','lilac|double_plant_syringa','tall_grass|double_plant_grass','large_fern|double_plant_fern','rose_bush|double_plant_rose','peony|double_plant_paeonia']
SAME={4:'cobblestone',67:'cobblestone',139:'cobblestone',7:'bedrock',13:'gravel',14:'gold_ore',15:'iron_ore',16:'coal_ore',19:'sponge',21:'lapis_ore',22:'lapis_block',25:'note_block|noteblock',41:'gold_block',42:'iron_block',45:'bricks|brick',108:'bricks|brick',
 48:'mossy_cobblestone|cobblestone_mossy',49:'obsidian',52:'spawner|mob_spawner',56:'diamond_ore',57:'diamond_block',73:'redstone_ore',74:'redstone_ore',78:'snow',80:'snow',79:'ice',82:'clay',87:'netherrack',88:'soul_sand',89:'glowstone',103:None,
 112:'nether_bricks|nether_brick',113:'nether_bricks|nether_brick',114:'nether_bricks|nether_brick',109:SBRICK[0],121:'end_stone',122:'dragon_egg',123:'redstone_lamp|redstone_lamp_off',124:'redstone_lamp_on',129:'emerald_ore',133:'emerald_block',137:'command_block_front|command_block',
 138:'beacon',152:'redstone_block',153:'nether_quartz_ore|quartz_ore',165:'slime_block|slime',169:'sea_lantern',172:'terracotta|hardened_clay',173:'coal_block',174:'packed_ice|ice_packed',70:'stone',147:'gold_block',148:'iron_block',54:None,
 145:'anvil|anvil_base',151:'daylight_detector_side',26:'red_wool|wool_colored_red'}
WOODEN={53:0,134:1,135:2,136:3,163:4,164:5,85:0,72:0,143:0,188:1,189:2,190:3,191:5,192:4,107:0}
HOLED={30:'cobweb|web',65:'ladder',52:'spawner|mob_spawner',96:'oak_trapdoor|trapdoor',167:'iron_trapdoor',101:'iron_bars'}
# Crossed sheets instead of boxes.
def plant(i,d,below=None):
    """The texture of a plant, or None."""
    def h(n,**k): return Tex(n,flags=HOLES,**k)
    if i==6: k=min(d&7,5); return h(f'{WD[k]}_sapling|sapling_{["oak","spruce","birch","jungle","acacia","roofed_oak"][k]}')
    if i==30: return h(HOLED[30])
    if i==31: return h('dead_bush|deadbush') if d==0 else h('fern',**G) if d==2 else h('short_grass|grass|tallgrass',**G)
    if i==32: return h('dead_bush|deadbush')
    if i==37: return h('dandelion|flower_dandelion')
    if i==38: return h(FLOWER[min(d,8)])
    if i==39: return h('brown_mushroom|mushroom_brown')
    if i==40: return h('red_mushroom|mushroom_red')
    if i==51: return h('fire_0|fire_layer_0')
    if i==59: return h(f'wheat_stage{d&7}|wheat_stage_{d&7}')
    if i in(141,142):
        n='carrots' if i==141 else 'potatoes'; k=[0,0,1,1,2,2,2,3][d&7]; return h(f'{n}_stage{k}|{n}_stage_{k}')
    if i==83: return h('sugar_cane|reeds',**G)
    if i==175:
        up=d&8; kind=min((below if up and below is not None else d)&7,5); n,o=DOUBLE[kind].split('|'); part='top' if up else 'bottom'
        return h(f'{n}_{part}|{o}_{part}',**(G if kind in(2,3) else {}))
    return None
PLANTS={6,30,31,32,37,38,39,40,51,59,83,141,142,175}

SNOWY=15   # a data value of its own for grass (2), dirt-like (3:2) and mycelium under snow
def sides(i,d):
    """Six Tex or None, towards +x -x +y -y +z -z (z south, as in Minecraft)."""
    def all_(n,**k): t=n if isinstance(n,Tex) else Tex(n,**k); return [t]*6
    def three(t,s,b): t,s,b=[x if isinstance(x,Tex) or x is None else Tex(x) for x in(t,s,b)]; return [s,s,t,b,s,s]
    def front(r,k): r=list(r); r[k]=Tex(r[k].name) if isinstance(k,Tex) else r[k]; return r
    def pillar(end,side,axis):   # axis 0 up, 1 along x, 2 along z
        e,s,t=Tex(end),Tex(side),Tex(side,flags=TURN)
        return [s,s,e,e,s,s] if axis==0 else [e,e,t,t,t,t] if axis==1 else [t,t,s,s,e,e]
    def facing(body,face,k): body=list(body); body[k]=Tex(face); return body
    FACE={2:5,3:4,4:1,5:0}      # block data -> index of the side
    if i==1: return all_(STONE[min(d,6)])
    if i in(2,110):
        if d==SNOWY: return three('snow','grass_block_snow|grass_side_snowed','dirt')
        if i==110: return three('mycelium_top','mycelium_side','dirt')
        return three(Tex('grass_block_top|grass_top',**G),Tex('grass_block_side|grass_side',over='grass_block_side_overlay|grass_side_overlay',**G),'dirt')
    if i==3:
        if d==2: return three('podzol_top|dirt_podzol_top','podzol_side|dirt_podzol_side','dirt')
        return all_('coarse_dirt' if d==1 else 'dirt')
    if i==5: return all_(planks(d))
    if i==12: return all_('red_sand' if d==1 else 'sand')
    if i in(17,162):
        k=(d&3)+(4 if i==162 else 0); k=min(k,5); a=(d>>2)&3; side=f'{WD[k]}_log|log_{OLDW[k]}'
        return all_(side) if a==3 else pillar(f'{WD[k]}_log_top|log_{OLDW[k]}_top',side,a)
    if i in(18,161):
        k=min((d&3)+(4 if i==161 else 0),5); t={1:dict(tint=(97,153,97)),2:dict(tint=(128,167,85))}.get(k,F)
        return all_(f'{WD[k]}_leaves|leaves_{OLDW[k]}',flags=DARK,**t)
    if i in(24,128,179,180):
        r='red_' if i in(179,180) else ''; body=[f'{r}sandstone|{r}sandstone_normal',f'chiseled_{r}sandstone|{r}sandstone_carved',f'cut_{r}sandstone|{r}sandstone_smooth'][min(d,2) if i in(24,179) else 0]
        return three(f'{r}sandstone_top',body,f'{r}sandstone_bottom' if body.startswith(r+'sandstone|') else f'{r}sandstone_top')
    if i==181 or i==182: return three('red_sandstone_top','red_sandstone|red_sandstone_normal','red_sandstone_bottom')
    if i in(43,44):
        k=d&7
        if k==0: return all_('smooth_stone|stone_slab_top') if i==43 and d&8 else three('smooth_stone|stone_slab_top','smooth_stone_slab_side|stone_slab_side','smooth_stone|stone_slab_top')
        if k==1: return three('sandstone_top','sandstone_top' if i==43 and d&8 else 'sandstone|sandstone_normal','sandstone_bottom')
        if k==7: return three('quartz_block_top','quartz_block_side','quartz_block_bottom')
        return all_([None,None,planks(0),SAME[4],SAME[45],SBRICK[0],SAME[112]][k])
    if i in(125,126): return all_(planks(d&7))
    if i in WOODEN: return all_(planks(WOODEN[i]))
    if i==98: return all_(SBRICK[d&3])
    if i==97: return all_([STONE[0],SAME[4]][min(d,1)] if d<2 else SBRICK[min(d-2,3)])
    if i==35 or i==171: return all_(f'{D16[d]}_wool|wool_colored_{OLD16[d]}')
    if i==159: return all_(f'{D16[d]}_terracotta|hardened_clay_stained_{OLD16[d]}')
    if i in(20,102): return all_('glass')
    if i in(95,160): return all_(f'{D16[d]}_stained_glass|glass_{OLD16[d]}')
    if i==155 and d>1: return pillar('quartz_pillar_top|quartz_block_lines_top','quartz_pillar|quartz_block_lines',{3:1,4:2}.get(d,0))
    if i==155 and d==1: return three('chiseled_quartz_block_top|quartz_block_chiseled_top','chiseled_quartz_block|quartz_block_chiseled','chiseled_quartz_block_top|quartz_block_chiseled_top')
    if i in(155,156): return three('quartz_block_top','quartz_block_side','quartz_block_bottom')
    if i==168: return all_(['prismarine|prismarine_rough','prismarine_bricks','dark_prismarine|prismarine_dark'][min(d,2)])
    if i==170: return pillar('hay_block_top','hay_block_side',(d>>2)&3)
    if i==47: return three(planks(0),'bookshelf',planks(0))
    if i==58: return [Tex(n) for n in('crafting_table_side','crafting_table_front','crafting_table_top','oak_planks|planks_oak','crafting_table_side','crafting_table_front')]
    if i==60: return three('farmland_moist|farmland_wet' if d else 'farmland|farmland_dry','dirt','dirt')
    if i in(61,62): return facing(three('furnace_top','furnace_side','furnace_top'),'furnace_front_on' if i==62 else 'furnace_front|furnace_front_off',FACE.get(d,4))
    if i in(23,158):
        n='dispenser' if i==23 else 'dropper'; k=d&7
        if k<2: return facing(three('furnace_top','furnace_top','furnace_top'),n+'_front_vertical',2 if k else 3)
        return facing(three('furnace_top','furnace_side','furnace_top'),f'{n}_front|{n}_front_horizontal',FACE.get(k,4))
    if i in(86,91): return facing(three('pumpkin_top','pumpkin_side','pumpkin_top'),'jack_o_lantern|pumpkin_face_on' if i==91 else 'carved_pumpkin|pumpkin_face_off',[4,1,5,0][d&3])
    if i==103: return three('melon_top','melon_side','melon_top')
    if i==81: return three('cactus_top','cactus_side','cactus_bottom')
    if i==84: return three('jukebox_top','jukebox_side','jukebox_side')
    if i==46: return three('tnt_top','tnt_side','tnt_bottom')
    if i in(29,33):
        k=d&7; r=three('piston_side','piston_side','piston_side'); k={0:3,1:2,**FACE}.get(k,2); r[k]=Tex('piston_top_sticky' if i==29 else 'piston_top|piston_top_normal'); r[k^1]=Tex('piston_bottom'); return r
    if i==34: return all_('piston_top|piston_top_normal')
    if i==116: return three('enchanting_table_top','enchanting_table_side','enchanting_table_bottom')
    if i==118: return three('cauldron_top','cauldron_side','cauldron_bottom')
    if i==154: return three('hopper_top','hopper_outside','hopper_outside')
    if i==145: return three('anvil_top|anvil_top_damaged_0','anvil|anvil_base','anvil|anvil_base')
    if i==151: return three('daylight_detector_top','daylight_detector_side','daylight_detector_side')
    if i==92: return three('cake_top','cake_side','cake_bottom')
    if i in(99,100): return all_('mushroom_block_inside' if d==0 else 'mushroom_stem|mushroom_block_skin_stem' if d in(10,15) else ['brown_mushroom_block|mushroom_block_skin_brown','red_mushroom_block|mushroom_block_skin_red'][i-99])
    if i==111: return all_('lily_pad|waterlily',tint=(32,128,48),flags=HOLES)
    if i==106: return all_('vine',flags=HOLES,**F)
    if i in(50,): return all_('torch|torch_on',flags=HOLES)
    if i in(75,76): return all_('redstone_torch|redstone_torch_on',flags=HOLES)
    if i in(66,27,28,157):
        n={66:'rail|rail_normal',27:'powered_rail|rail_golden',28:'detector_rail|rail_detector',157:'activator_rail|rail_activator'}[i]; q=1 if d in(1,2,3) else 0
        if i==66 and d>5: n,q='rail_corner|rail_normal_turned',[0,1,2,3][(d-6)&3]
        return all_(n,flags=HOLES+TURN*q)
    if i==140: return all_('flower_pot')
    if i in(10,11): return all_('lava_still')
    if i in HOLED: return all_(HOLED[i],flags=HOLES)
    if i==54 or i==146: return chest(FACE.get(d,4))
    n=SAME.get(i)
    return all_(n) if n else [None]*6

def chest(k):
    """A chest's front is on side k."""
    r=[Tex('chest:side')]*6; r[2]=Tex('chest:top'); r[3]=Tex('chest:bottom'); r[k]=Tex('chest:front'); return r
WATER=Tex('water_still',tint=(63,118,228))
