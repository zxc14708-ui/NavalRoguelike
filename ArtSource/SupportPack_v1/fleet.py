"""Friendly support fleet in the shared Blender convention (+Y bow, +Z up)."""
import math

from mathutils import Vector

from geometry import Mesh, node, wing

NAVY = 'Naval Blue Grey'
DECK = 'Deck Grey'
WHITE = 'Medical White'
DARK = 'Gunmetal'
GLASS = 'Blue black glazing'
STEEL = 'Naval cool grey'
AMBER = 'Warning Yellow'
TEAL = 'Role_FleetRelay'


def harbor_hull(mesh,length,beam,deck,stripe,fast=False):
    stations = (
        (-.50,.70,-.24,0),(-.44,.91,-.35,0),(-.23,.99,-.37,0),
        (.11,1,-.37,0),(.28,.89,-.33,.035),(.39,.65,-.24,.09),
        (.465,.34,-.10,.15),(.50,.038,.12,.21),
    )
    rings=[]
    for fraction,width,keel,sheer in stations:
        y=length*fraction
        w=beam*.5*width
        h=deck+sheer*(.75 if fast else 1)
        rings.append([
            (-w*.51,y,keel),(-w*.89,y,keel*.45),(-w,y,h*.18),
            (-w,y,h*.36),(-w*.99,y,h*.85),(-w*.96,y,h),
            (w*.96,y,h),(w*.99,y,h*.85),(w,y,h*.36),
            (w,y,h*.18),(w*.89,y,keel*.45),(w*.51,y,keel),
        ])
    mesh.loft(rings,NAVY,[DARK,DARK,NAVY,stripe,NAVY,DECK,NAVY,NAVY,stripe,NAVY,DARK,DARK])
    # Put the identification stripe on a broad midsection face so it survives the combat camera.


def cabin(mesh,center,width,length,height):
    x,y,z=center
    outline=[(-.5,-.5),(.5,-.5),(.5,.30),(.34,.5),(-.34,.5),(-.5,.30)]
    rings=[]
    for a,t,slide in ((0,1,0),(.54,1,0),(.78,.83,-.075),(1,.83,-.075)):
        rings.append([(x+u*width*t,y+(v*t+slide)*length,z+a*height) for u,v in outline])
    mesh.loft(rings,WHITE)
    # Forward and angled corner glazing is in the cabin wall itself.
    wall_base=len(mesh.colors)-2-12
    for offset in (2,3,4):
        mesh.colors[wall_base+offset]=GLASS
    for side in (-1,1):
        face_edges=(rings[1][1],rings[1][2],rings[2][1],rings[2][2]) if side==1 else (
            rings[1][0],rings[1][5],rings[2][0],rings[2][5])
        lower_back,lower_front,upper_back,upper_front=map(Vector,face_edges)
        for u in (.24,.63):
            verts=[]
            for t,v in ((u-.14,.18),(u+.14,.18),(u+.14,.84),(u-.14,.84)):
                p=lower_back.lerp(lower_front,t).lerp(upper_back.lerp(upper_front,t),v)
                p.x+=side*.008
                verts.append(p)
            mesh.add(verts,[(0,1,2,3) if side==1 else (3,2,1,0)],GLASS)
    mesh.box((x,y-.068*length,z+height+.021),(width*.87,length*.89,.085),STEEL,bevel=.055)
    mesh.box((x,y-.12*length,z+height+.085),(width*.48,length*.38,.078),WHITE,bevel=.045)


def cleat(mesh,x,y,z):
    mesh.box((x,y,z+.033),(.21,.13,.065),DARK)
    mesh.box((x,y,z+.10),(.166,.067,.092),STEEL)


def bridge_mesh(asset,length,beam,deck,level):
    c,r=asset.collection,asset.root
    position={1:-2.67,2:-3.48,3:-3.85}[level]
    width=beam*(.67 if level<3 else .69)
    depth={1:1.84,2:2.15,3:2.60}[level]
    height={1:1.05,2:1.38,3:1.52}[level]
    mesh=Mesh()
    lower=deck-.025
    if level==3:
        mesh.box((0,position-.22,deck+.39),(width*1.08,depth*1.22,.76),STEEL,bevel=.17)
        for side in (-1,1):
            mesh.box((side*width*.532,position+.16,deck+.43),(.09,.81,.28),WHITE,bevel=.018)
        lower+=.74
    cabin(mesh,(0,position,lower),width,depth,height)
    for x in (-width*.33,width*.33):
        mesh.box((x,position+depth*.41,lower+.23),(.25,.075,.42),STEEL,bevel=.02)
    roof=lower+height+.08
    mast_y=position-.18
    mast=roof+(.72 if level==1 else 1.02 if level==2 else 1.14)
    mesh.beam((0,mast_y,roof),(0,mast_y,mast),.09 if level==1 else .13,DARK)
    mesh.beam((-.31,mast_y,mast-.20),(.31,mast_y,mast-.20),.055,STEEL)
    mesh.box((0,mast_y,mast+.04),(.28,.145,.11),WHITE,bevel=.042)
    mesh.box((0,mast_y+.03,mast+.13),(.53 if level==3 else .34,.11,.09),STEEL,bevel=.034)
    for side,label in ((-1,'Port'),(1,'Starboard')):
        point=(side*width*.43,position+.16,lower+height*.82)
        mesh.box(point,(.135,.14,.15),DARK,bevel=.026)
        node('LampPoint_'+label,c,r,(point[0]+side*.073,point[1],point[2]+.026))
    node('LampPoint_Mast',c,r,(0,mast_y,mast+.188))
    if level==3:
        funnel=(1.11,-5.10)
        mesh.box((funnel[0],funnel[1],deck+.67),(.64,.71,1.22),DARK,bevel=.105)
        mesh.box((funnel[0],funnel[1],deck+1.275),(.68,.74,.075),DARK,bevel=.09)
        mesh.box((funnel[0],funnel[1],deck+.92),(.655,.725,.15),AMBER,bevel=.10)
        node('SmokePoint',c,r,(funnel[0],funnel[1],deck+1.315))
    mesh.object('BridgeAndMast',c,r)


def cargo_bin(mesh,x,y,deck,w,l,h,color):
    mesh.box((x,y,deck+h*.50),(w,l,h),color,bevel=.048)
    for dy in (-l*.37,0,l*.37):
        mesh.box((x,y+dy,deck+h+.019),(w*.96,.035,.040),STEEL)
    mesh.box((x,y-l*.502,deck+h*.43),(w*.65,.028,h*.47),DARK,bevel=.021)
    for dx in (-w*.15,w*.15):
        mesh.box((x+dx,y-l*.524,deck+h*.43),(.025,.025,h*.32),WHITE)


def boom(mesh,side,y,beam,deck):
    tip=side*beam*.479
    height=deck+1.60
    shoulder=side*beam*.285
    mesh.beam((shoulder,y,height+.32),(tip,y,height),.073,AMBER,.10)
    mesh.beam((shoulder,y-.28,height-.31),(tip,y,height),.047,STEEL)
    mesh.tube((tip,y,height), (0,1,0),[(-.071,.063),(.069,.063)],DARK,6)
    return (tip,y,height)


def transfer_gear(asset,level,beam,deck,stations):
    c,r=asset.collection,asset.root
    mesh=Mesh()
    for index,y in enumerate(stations):
        if level==1:
            for side in (-1,1):
                x=side*beam*.286
                mesh.tube((x,y,deck),(0,0,1),[(0,.113),(.12,.151),(.28,.116),(1.80,.085)],STEEL,8)
                if side==-1:
                    mesh.beam((x,y,deck+1.75),(x*.80,y+.87,deck+1.99),.087,AMBER)
                    mesh.beam((x*.80,y+.87,deck+1.99),(x*.80,y+.87,deck+1.49),.024,DARK)
        else:
            for side in (-1,1):
                x=side*beam*.285
                mesh.box((x,y,deck+.088),(.41,.38,.17),DARK,bevel=.055)
                mesh.box((x,y,deck+1.125),(.21,.26,2.22),WHITE,bevel=.038)
                mesh.box((x,y,deck+2.13),(.25,.30,.185),AMBER,bevel=.026)
                mesh.beam((x,y,deck+1.98),(x,y-.54,deck+.48),.061,STEEL)
            mesh.beam((-beam*.34,y,deck+2.22),(beam*.34,y,deck+2.22),.137,AMBER)
            mesh.beam((-beam*.21,y,deck+1.98),(beam*.21,y,deck+1.98),.065,DARK)
        port=boom(mesh,-1,y,beam,deck)
        starboard=boom(mesh,1,y,beam,deck)
        if index==0:
            node('TransferPoint',c,r,port,(-1,0,0))
            node('TransferPoint_Starboard',c,r,starboard,(1,0,0))
    mesh.object('TransferGear',c,r)


def deck_details(mesh,length,beam,deck,level):
    bow_y=length*.329
    mesh.tube((0,bow_y,deck+.075),(0,0,1),[(0,.137),(.15,.13),(.212,.103)],DARK,8)
    for side in (-1,1):
        cleat(mesh,side*beam*.28,length*.36,deck+.068)
        cleat(mesh,side*beam*.26,-length*.456,deck)
        x=side*beam*.424
        run=([(-.41,-.14),(.105,.265)] if level<3 else
             [(-.44,-.345),(-.31,-.12),(.075,.175),(.249,.29)])
        for a,b in run:
            start,end=length*a,length*b
            if b>.23:
                x=side*beam*.375
            mesh.beam((x,start,deck+.25),(x,end,deck+.25),.034,STEEL)
            for u in (0,.50,1):
                y=start+(end-start)*u
                mesh.beam((x,y,deck+.015),(x,y,deck+.254),.048,WHITE)


def landing_circle(mesh,y,deck):
    mesh.box((0,y,deck+.049),(3.45,2.77,.094),DECK,bevel=.16)
    radius=.982
    profile=[(.093,radius),(.102,radius),(.102,radius-.064),(.094,radius-.064)]
    mesh.tube((0,y,deck),(0,0,1),profile,WHITE,16,hollow=True)
    for x in (-.263,.263):
        mesh.box((x,y,deck+.108),(.068,.82,.016),WHITE)
    mesh.box((0,y,deck+.108),(.454,.063,.016),WHITE)
    for x in (-1.44,1.44):
        for a in (-1,1):
            mesh.box((x,y+a*1.14,deck+.108),(.12,.33,.015),AMBER)


def supply(asset,level,length,beam):
    deck=(.93,1.06,1.15)[level-1]
    mesh=Mesh()
    harbor_hull(mesh,length,beam,deck,AMBER)
    mesh.object('Hull',asset.collection,asset.root)
    bridge_mesh(asset,length,beam,deck,level)
    if level==1:
        stations=(-.38,)
    elif level==2:
        stations=(.75,)
    else:
        stations=(-.36,3.28)
    transfer_gear(asset,level,beam,deck,stations)
    mesh=Mesh()
    if level==1:
        cargo_bin(mesh,-.42,1.20,deck,.58,1.18,.53,AMBER)
        cargo_bin(mesh,.39,1.36,deck,.59,1.30,.48,STEEL)
        mesh.box((0,2.32,deck+.16),(1.08,.51,.26),NAVY,bevel=.06)
        mesh.box((0,2.32,deck+.302),(.95,.41,.05),WHITE,bevel=.028)
    elif level==2:
        cargo_bin(mesh,-.60,3.34,deck,.68,1.36,.50,AMBER)
        cargo_bin(mesh,.55,3.47,deck,.74,1.62,.53,STEEL)
        mesh.tube((0,2.10,deck+.49),(0,1,0),[(-.49,.33),(-.43,.42),(.43,.42),(.49,.33)],WHITE,8)
        for y in (1.77,2.43):
            mesh.tube((0,y,deck+.49),(0,1,0),[(-.035,.432),(.035,.432)],DARK,8)
        mesh.box((0,-.70,deck+.21),(1.80,.90,.42),DECK,bevel=.11)
        mesh.box((0,-.70,deck+.433),(1.47,.67,.04),STEEL,bevel=.08)
    else:
        landing_circle(mesh,-7.44,deck)
        for x in (-.65,.65):
            mesh.tube((x,1.49,deck+.54),(0,1,0),[(-.68,.33),(-.59,.415),(.59,.415),(.68,.33)],WHITE,8)
            for y in (1.10,1.92):
                mesh.tube((x,y,deck+.54),(0,1,0),[(-.035,.43),(.035,.43)],DARK,8)
        cargo_bin(mesh,-.51,4.68,deck,.81,1.44,.68,AMBER)
        cargo_bin(mesh,.48,4.62,deck,.74,1.32,.57,STEEL)
        mesh.box((0,-1.74,deck+.24),(2.02,.76,.48),STEEL,bevel=.10)
    deck_details(mesh,length,beam,deck,level)
    mesh.object('DeckEquipment',asset.collection,asset.root)


def fast_boat(asset):
    c,r=asset.collection,asset.root
    deck=.58
    mesh=Mesh()
    harbor_hull(mesh,6.2,1.9,deck,TEAL,True)
    mesh.object('Hull',c,r)
    mesh=Mesh()
    cabin(mesh,(0,-.67,deck-.012),1.29,1.59,.69)
    mesh.box((0,-1.68,deck+.19),(1.08,.52,.32),DECK,bevel=.08)
    mesh.beam((-.38,-1.04,deck+.73),(-.38,-1.04,deck+1.20),.032,DARK)
    mesh.box((0,-.51,deck+.77),(.33,.22,.079),WHITE,bevel=.038)
    mesh.box((0,-1.31,deck+.071),(.71,.12,.064),TEAL)
    for side in (-1,1):
        cleat(mesh,side*.48,-2.47,deck)
        mesh.beam((side*.63,-2.31,deck+.16),(side*.69,-1.65,deck+.16),.037,STEEL)
    mesh.object('Wheelhouse',c,r)
    pivot=node('TurretPivot',c,r,(0,1.34,deck+.052))
    mesh=Mesh()
    mesh.tube((0,0,0),(0,0,1),[(0,.19),(.10,.19),(.129,.146)],DARK,8)
    mesh.box((0,.019,.203),(.264,.28,.22),STEEL,bevel=.052)
    mesh.tube((0,.125,.246),(0,1,0),[(0,.053),(.13,.047),(.51,.033),(.55,.043)],DARK,6)
    mesh.object('Turret',c,pivot)
    node('Muzzle',c,pivot,(0,.675,.246),(0,1,0))
    node('WakePoint',c,r,(0,-3.10,0),(0,-1,0))


def drone(asset):
    c,r=asset.collection,asset.root
    mesh=Mesh()
    outline=[(-.78,.061),(-.54,.120),(-.18,.147),(.37,.145),(.73,.115),(.90,.045),(.94,.014)]
    mesh.tube((0,0,.045),(0,1,0),outline,WHITE,8)
    mesh.box((0,.36,.142),(.15,.27,.085),STEEL,bevel=.034)
    mesh.tube((0,.46,-.076),(0,0,1),[(-.181,.035),(-.148,.092),(-.056,.114),(.026,.080)],GLASS,8)
    mesh.box((0,.22,.200),(.09,.10,.040),TEAL,bevel=.018)
    mesh.object('FuselageAndSensor',c,r)
    mesh=Mesh()
    for side in (-1,1):
        wing(mesh,side,[(.05,-.24,.43,.04,.112),(.46,-.19,.37,.055,.08),
                        (.79,-.175,.16,.079,.057),(1,-.15,.013,.112,.034)],TEAL,WHITE)
        x=side*.41
        mesh.tube((x,-.38,.069),(0,1,0),[(-.60,.039),(-.53,.055),(.44,.055),(.49,.028)],STEEL,6)
        mesh.loft([[(x+dx,y,z) for dx,z in ((-t,a),(t,a),(t,b),(-t,b))]
                    for y,t,a,b in ((-.99,.020,.075,.28),(-.72,.024,.075,.28),(-.58,.025,.075,.105))],WHITE)
    # The entire stabilizer stays aft of the pusher propeller's swept disk.
    wing(mesh,1,[(-.43,-.98,-.862,.177,.034),(0,-.99,-.862,.18,.042),
                 (.43,-.98,-.862,.177,.034)],None,STEEL)
    mesh.object('WingAndTwinBooms',c,r)
    node('LampPoint',c,r,(0,.22,.224))
    pivot=node('PropPivot',c,r,(0,-.811,.044),(0,1,0))
    mesh=Mesh()
    for side in (-1,1):
        mesh.beam((side*.028,0,0),(side*.153,.022,0),.031,DARK,.016)
        mesh.beam((side*.153,.022,0),(side*.179,.031,0),.03,WHITE,.015)
    mesh.tube((0,0,0),(0,0,1),[(-.034,.034),(.033,.039)],DARK,6)
    mesh.object('Propeller',c,pivot)
