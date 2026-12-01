"""Deck modules. Each tier fits the same 2 m ship grid cell."""
from geometry import Mesh, node, wing

FRAME = 'MAT_art_navy_grey'
DECK = 'MAT_art_deck_grey'
METAL = 'MAT_art_gunmetal'
LIGHT = 'MAT_art_medical_white'
WINDOW = 'MAT_art_glass'
CORE = 'Blue black glazing'

FIRE = 'Role_FireSupport'
RECON = 'Role_ReconDrone'
SHIELD = 'Role_Shield'
RELAY = 'Role_FleetRelay'


def base(asset, role):
    mesh = Mesh()
    mesh.box((0,0,.071),(1.78,1.78,.142),FRAME,bevel=.10)
    mesh.box((0,0,.15),(1.72,1.72,.052),DECK,bevel=.07)
    for x in (-.72,.72):
        for y in (-.72,.72):
            mesh.tube((x,y,.177),(0,0,1),[(0,.045),(.026,.038)],METAL,6)
    mesh.object('DeckBase',asset.collection,asset.root)
    mesh = Mesh()
    mesh.box((.891,0,.080),(.022,.92,.064),role,bevel=.008)
    mesh.object('RoleMark',asset.collection,asset.root)


def tapered_box(mesh, x, y, low, high, size, scale, material, top=None):
    w, d = (v/2 for v in size)
    cut = min(w,d)*.24
    outline = [(-w+cut,-d),(w-cut,-d),(w,-d+cut),(w,d-cut),
               (w-cut,d),(-w+cut,d),(-w,d-cut),(-w,-d+cut)]
    mesh.loft([[(x+a*k,y+b*k,z) for a,b in outline]
               for z,k in ((low,1),(high,scale))],material)
    mesh.colors[-1] = top or material


def window_band(mesh, width, front, low, high):
    for side in (-1,1):
        mesh.box((side*width*.251,front,(low+high)*.5),
                 (width*.419,.031,high-low),WINDOW,bevel=.015)


def fire_support(mesh, level):
    height = (.60,.66,.74)[level-1]
    tapered_box(mesh,0,.10,.176,height,(1.23,1.02),.92,FRAME)
    tapered_box(mesh,0,.10,height,height+.067,(1.16,.98),.90,LIGHT)
    window_band(mesh,1.02,.58,.38,height-.07)
    mesh.box((0,.15,height+.163),(.32,.31,.20),METAL,bevel=.052)
    optics = (.63,.72,1.06)[level-1]
    z = height+.323
    mesh.box((0,.17,z),(optics,.30,.195),FRAME,bevel=.088)
    mesh.box((0,.16,z+.102),(optics*.57,.16,.029),FIRE,bevel=.014)
    for x in (-.37*optics,.37*optics):
        mesh.tube((x,.30,z),(0,1,0),[(0,.079),(.065,.079),(.083,.065)],METAL,8)
        mesh.tube((x,.30,z),(0,1,0),[(.082,.051),(.086,.05)],WINDOW,8)
    for index,x in enumerate((-.50,.50)[:min(level,2)]):
        end = (x*.96,-.61,1.29+level*.10-index*.09)
        mesh.box((x,-.48,.245),(.25,.28,.144),DECK,bevel=.035)
        mesh.beam((x,-.51,.31),end,.031,METAL)
        mesh.beam((end[0],end[1],end[2]-.079),end,.044,FIRE)
    mesh.box((0,-.57,.276),(.45,.27,.185),LIGHT,bevel=.043)


def miniature_drone(mesh, x, y, z, span):
    mesh.loft([[(x+u*s,y+dy,z+v*s) for u,v in
                 ((-1,-.45),(1,-.45),(1,.45),(-1,.45))]
               for dy,s in ((-.196,.021),(-.092,.043),(.166,.041),(.233,.014))],LIGHT)
    for side in (-1,1):
        for a,b in (((x,y+.096,z),(x+side*span/2,y+.025,z)),
                    ((x+side*span*.27,y-.004,z),(x+side*span*.27,y-.197,z+.030))):
            mesh.beam(a,b,.045,RECON if a[0]==x else FRAME,.075)
        xx = x+side*span*.27
        mesh.beam((xx,y-.195,z+.026),(xx,y-.174,z+.100),.025,LIGHT,.046)
        mesh.beam((xx,y-.11,z+.054),(x,y-.17,z+.067),.024,FRAME,.047)


def recon_hangar(mesh, level):
    roof = (.67,.72,.76)[level-1]
    tapered_box(mesh,0,-.01,.176,roof,(1.57,1.25),.96,FRAME)
    tapered_box(mesh,0,-.01,roof,roof+.08,(1.58,1.27),.92,DECK)
    mesh.box((0,.619,.412),(1.15,.042,.415),METAL,bevel=.030)
    for n in range(6):
        mesh.box((0,.650,.247+.061*n),(1.04,.026,.046),LIGHT,bevel=.010)
    for x in (-.652,.652):
        mesh.box((x,.582,.419),(.095,.115,.48),LIGHT,bevel=.011)
        mesh.box((x,.649,.582),(.067,.034,.10),RECON,bevel=.009)
    dome_x,dome_y = (.53,-.47)
    mesh.tube((dome_x,dome_y,roof+.071),(0,0,1),
              [(0,.159),(.071,.153),(.186,.121),(.239,.055),(.245,.012)],LIGHT,10)
    launches = ((0,.17),) if level==1 else ((-.39,.17),(.39,.17))
    if level==3:
        launches = (*launches, (0,-.38))
    for x,y in launches:
        for offset in (-.074,.074):
            p = x+offset
            mesh.beam((p,y-.24,roof+.106),(p,y+.264,roof+.224),.048,METAL)
            mesh.beam((p,y+.123,roof+.195),(p,y+.262,roof+.228),.041,RECON)
        mesh.box((x,y+.001,roof+.148),(.19,.26,.131),FRAME,bevel=.022)
        miniature_drone(mesh,x,y+.011,roof+.245,.59 if level==1 else .55)
    mesh.beam((-.56,-.47,roof+.073),(-.58,-.48,1.16+level*.068),.029,METAL)


def shield_emitter(mesh, level):
    size = (.79,.91,1)[level-1]
    tapered_box(mesh,0,0,.176,.36,(1.53,1.53),.93,FRAME)
    mesh.tube((0,0,.35),(0,0,1),
              [(0,.52*size),(.145,.53*size),(.271,.48*size)],METAL,12)
    mesh.tube((0,0,.35),(0,0,1),
              [(.145,.535*size),(.194,.537*size),(.211,.527*size)],SHIELD,12)
    mesh.tube((0,0,.573),(0,0,1),
              [(0,.435*size),(.188*size,.425*size),(.479*size,.304*size),
               (.663*size,.146*size),(.692*size,.055*size)],CORE,12)
    for ux,uy in ((1,1),(-1,1),(-1,-1),(1,-1)):
        x,y = ux*.562,uy*.562
        height = .81+level*.137
        tapered_box(mesh,x,y,.33,height,(.214+.025*level,.214+.025*level),.73,FRAME)
        mesh.box((x,y,height+.036),(.22,.22,.079),SHIELD,bevel=.022)
        mesh.beam((x,y,height-.055),(x*.59,y*.59,height-.151),.065,SHIELD)
        mesh.box((x,y,.423),(.30,.30,.123),METAL,bevel=.032)


def relay_room(mesh, level):
    height = (.62,.67,.71)[level-1]
    tapered_box(mesh,-.26,.02,.176,height,(.94,1.23),.91,FRAME)
    tapered_box(mesh,-.26,.02,height,height+.07,(.98,1.25),.90,LIGHT)
    for x in (-.51,-.22):
        mesh.box((x,.586,.458),(.216,.036,.173),WINDOW,bevel=.014)
    mast_top = (.947,1.22,1.60)[level-1]
    mesh.box((-.42,-.36,height+.126),(.25,.23,.15),METAL,bevel=.030)
    mesh.beam((-.42,-.36,height+.10),(-.42,-.36,mast_top),.071,METAL)
    yard = mast_top-.061
    mesh.beam((-.774,-.36,yard),(.03,-.36,yard),.045,LIGHT)
    positions = ((-.68,),(-.68,-.14),(-.69,-.26,-.079))[level-1]
    for i,x in enumerate(positions):
        mesh.loft([[(x,y,yard-.030),(x+.134,y+.018,yard-.078),
                    (x,y+.006,yard-.186)] for y in (-.372,-.358)],
                  (RELAY,LIGHT,RELAY)[i])
    # The miniature tender lies fore-aft in the cradle on the starboard side.
    rings = []
    for y,half in ((-.38,.132),(-.271,.146),(.18,.138),(.36,.019)):
        rings.append([(x+.548,y,z) for x,z in
                      ((-half,.24),(-half,.386),(half,.386),(half,.24))])
    mesh.loft(rings,FRAME,bands=[LIGHT,DECK,LIGHT,FRAME])
    mesh.box((.548,-.110,.420),(.225,.20,.079),LIGHT,bevel=.035)
    for y in (-.425,.377):
        mesh.beam((.294,y,.177),(.294,y,.607),.074,FRAME)
        mesh.beam((.294,y,.607),(.59,y,.687),.064,RELAY)
        mesh.beam((.59,y,.684),(.59,y,.421),.019,METAL)


def relay_dish(asset):
    mesh = Mesh()
    mesh.tube((0,0,0),(0,0,1),[(-.274,.108),(-.199,.102),(-.058,.054),(.017,.054)],METAL,8)
    mesh.tube((0,0,.058),(0,.81,.586),
              [(-.095,.062),(-.041,.148),(.067,.267),(.104,.267),(.070,.223),
               (.014,.140),(-.007,.024)],RELAY,12,hollow=True,
              bands=[FRAME,FRAME,LIGHT,RELAY,RELAY,RELAY,FRAME])
    mesh.beam((0,.015,.072),(0,.248,.211),.039,METAL)
    mesh.tube((0,.248,.211),(0,.81,.586),[(0,.055),(.04,.048)],LIGHT,8)
    pivot = node('SpinPivot',asset.collection,asset.root,(-.26,.23,.953))
    mesh.object('Dish',asset.collection,pivot)


def block(asset, design, role):
    base(asset,role)
    for level in range(1,4):
        group = node(f'Visual_Level{level}',asset.collection,asset.root)
        mesh = Mesh()
        design(mesh,level)
        mesh.object(f'Level{level}_Equipment',asset.collection,group)
    if role==RELAY:
        relay_dish(asset)
