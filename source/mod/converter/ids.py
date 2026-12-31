"""Minecraft 1.8 block ids -> my own approximate colours."""
from colors import B,DYE,TERRA,WOOD
D16=['white','orange','magenta','light_blue','yellow','lime','pink','gray','light_gray','cyan','purple','blue','brown','green','red','black']
WD=['oak','spruce','birch','jungle','acacia','dark_oak']
SLAB=['smooth_stone','sandstone','oak','cobblestone','bricks','stone_bricks','nether_brick','quartz']
N={2:'grass_block',4:'cobblestone',7:'bedrock',8:'water',9:'water',10:'lava',11:'lava',13:'gravel',14:'iron_ore',15:'iron_ore',16:'coal_ore',20:'glass',22:'lapis_block',23:'dispenser',26:'red_bed',29:'piston',30:'cobweb',32:'fern',33:'piston',34:'piston_head',42:'iron_block',45:'bricks',47:'bookshelf',48:'mossy_cobblestone',49:'obsidian',51:'fire',54:'chest',57:'diamond_block',58:'crafting_table',59:'wheat',60:'farmland',61:'furnace',62:'furnace',65:'ladder',66:'rail',27:'rail',28:'rail',157:'rail',67:'cobblestone',71:'iron_door',79:'ice',78:'snow',80:'snow',82:'clay',84:'jukebox',86:'carved_pumpkin',91:'carved_pumpkin',87:'netherrack',88:'soul_sand',89:'glowstone',101:'iron_bars',102:'glass',103:'melon',106:'vine',108:'bricks',109:'stone_bricks',111:'lily_pad',112:'nether_brick',113:'nether_brick',114:'nether_brick',116:'enchanting_table',118:'cauldron',123:'redstone_lamp',124:'redstone_lamp',128:'sandstone',129:'emerald_ore',138:'beacon',139:'cobblestone',140:'flower_pot',141:'carrots',144:'player_head',145:'anvil',151:'daylight_detector',152:'redstone_block',154:'hopper',155:'quartz_block',156:'quartz_block',158:'dropper',25:'note_block',168:'prismarine',170:'hay_block',173:'coal_block',50:'torch',76:'torch',75:'torch',70:'stone',147:'glowstone',148:'iron_block'}
W={53:0,134:1,135:2,136:3,163:4,164:5,64:0,85:0,96:0,107:0,63:0,68:0,72:0,143:0,184:2,191:5,193:1}
MORE={19:(195,192,74),21:(107,117,141),41:(246,208,61),46:(180,60,45),52:(36,46,62),56:(121,141,140),73:(133,107,107),74:(133,107,107),81:(85,127,43),83:(148,192,101),92:(240,230,220),
99:(200,174,140),100:(200,46,45),110:(111,99,101),117:(122,100,80),120:(90,130,105),121:(219,222,158),122:(12,9,15),127:(140,90,40),130:(42,58,60),133:(42,203,87),137:(181,136,108),153:(125,85,80),
165:(111,192,91),169:(172,199,190),172:(152,94,67),174:(141,180,250),176:(160,40,40),177:(160,40,40),179:(186,99,29),180:(186,99,29),181:(186,99,29),182:(186,99,29),
188:(114,84,48),189:(192,175,121),190:(160,115,80),191:(66,43,20),192:(168,90,50)}
def look(i,d):
    if i==1:return B[['stone','granite','polished_granite','diorite','polished_diorite','andesite','polished_andesite'][min(d,6)]]
    if i==3:return B[['dirt','coarse_dirt','podzol'][min(d,2)]]
    if i==5:return WOOD[WD[min(d,5)]][0]
    if i==12:return B['red_sand' if d==1 else 'sand']
    if i==17:return WOOD[WD[d&3]][1]
    if i==162:return WOOD[WD[4+(d&1)]][1]
    if i==18:return B[WD[d&3]+'_leaves']
    if i==161:return B['dark_oak_leaves']
    if i==24:return B['sandstone']
    if i in(35,95,160,171):return DYE[D16[d]]
    if i==159:return TERRA[D16[d]]
    if i in(43,44):
        n=SLAB[d&7];return WOOD['oak'][0] if n=='oak' else B[n]
    if i in(125,126):return WOOD[WD[min(d&7,5)]][0]
    if i==98:return B[['stone_bricks','mossy_stone_bricks','cracked_stone_bricks','chiseled_stone_bricks'][d&3]]
    if i in MORE:return MORE[i]
    if i in(31,):return B['grass']
    if i==175:return B['grass']
    if i==37:return (245,220,60)
    if i==38:return [(200,40,35),(60,160,220),(180,100,220),(230,235,240),(200,50,40),(230,120,40),(235,235,235),(235,170,200),(240,240,235)][min(d,8)]
    if i==39:return (150,115,90)
    if i==40:return (200,40,40)
    if i==97:return look(*[(1,0),(4,0),(98,0),(98,1),(98,2),(98,3)][min(d,5)])
    if i in W:return WOOD[WD[W[i]]][0]
    if i in N:return B[N[i]]
    return (120,30,30)
