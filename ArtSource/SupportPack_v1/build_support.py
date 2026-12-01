"""Build editable Blender models, FBX files, manifest and the visual comparisons."""
import json
from pathlib import Path
import sys

import bpy
from mathutils import Vector

OUT = Path(__file__).resolve().parent
sys.dont_write_bytecode = True
sys.path.insert(0,str(OUT))
sys.path.insert(0,str(OUT.parent/'Stage4Ekranoplan_v1'))

import build as stage4
from blocks import (FIRE, RECON, SHIELD, RELAY, block, fire_support, recon_hangar,
                    shield_emitter, relay_room)
from fleet import drone, fast_boat, supply
from geometry import Mesh, PALETTE, material

stage4.OUT = OUT
PALETTE.update({
    'Medical White': (.757,.801,.789), 'Naval cool grey': (.289,.362,.398),
    'Blue black glazing': (.025,.094,.125), 'MAT_art_navy_grey': (.255,.327,.382),
    'MAT_art_deck_grey': (.208,.251,.267), 'MAT_art_gunmetal': (.077,.099,.124),
    'MAT_art_medical_white': (.757,.801,.789), 'MAT_art_glass': (.028,.092,.118),
    FIRE: (.92,.319,.088), RECON: (.45,.72,.194), SHIELD: (.212,.623,.92),
    RELAY: (.126,.687,.491), 'Review deck': (.043,.078,.094), 'Review grid': (.105,.180,.206),
})

SPECS = [
    ('SUP_SupplyShip_L1','Supply ship / Level 1','ship',lambda a:supply(a,1,11,3.2)),
    ('SUP_SupplyShip_L2','Supply ship / Level 2','ship',lambda a:supply(a,2,15,4)),
    ('SUP_SupplyShip_L3','Supply ship / Level 3','ship',lambda a:supply(a,3,19,4.8)),
    ('SUP_FastBoat','Fleet support fast boat','ship',fast_boat),
    ('BLK_FireSupport','Fire support director','block',lambda a:block(a,fire_support,FIRE)),
    ('BLK_ReconDrone','Recon drone hangar','block',lambda a:block(a,recon_hangar,RECON)),
    ('BLK_EmergencyShield','Emergency shield emitter','block',lambda a:block(a,shield_emitter,SHIELD)),
    ('BLK_FleetRelay','Fleet communications relay','block',lambda a:block(a,relay_room,RELAY)),
    ('SUP_ReconDrone','Recon drone','aircraft',drone),
]


def selected_objects(asset, level):
    for obj in asset.collection.objects:
        if obj.type!='MESH':
            continue
        group = obj.parent.get('part_name','')
        if not group.startswith('Visual_Level') or group==f'Visual_Level{level}':
            yield obj


def display_asset(scene, asset, level, x):
    copies = []
    for obj in selected_objects(asset,level):
        clone = bpy.data.objects.new(f'{obj["part_name"]} / review',obj.data)
        scene.collection.objects.link(clone)
        transform = obj.matrix_world.copy()
        transform.translation += Vector((x,0,0))
        clone.matrix_world = transform
        copies.append(clone)
    return copies


def grid_tile(scene,x):
    mesh = Mesh()
    mesh.box((x,0,-.031),(2,2,.056),'Review deck',bevel=.050)
    for side in (-.97,.97):
        mesh.box((x+side,0,-.004),(.018,1.94,.006),'Review grid')
        mesh.box((x,side,-.004),(1.94,.018,.006),'Review grid')
    return mesh.object('2 m deck cell',scene.collection,None)


def capture(asset, category, top):
    source = bpy.context.window.scene
    scene = bpy.data.scenes.new('Review')
    bpy.context.window.scene = scene
    scene.render.engine = 'BLENDER_WORKBENCH'
    scene.render.resolution_x = 1440
    scene.render.resolution_y = 900
    scene.render.resolution_percentage = 100
    scene.view_settings.view_transform = 'Standard'
    scene.view_settings.exposure = .38
    scene.world = bpy.data.worlds.new('Review background')
    scene.world.color = (.023,.055,.073)
    shading = scene.display.shading
    shading.light = 'STUDIO'
    shading.color_type = 'MATERIAL'
    shading.background_type = 'WORLD'
    shading.show_shadows = True
    shading.show_cavity = True
    shading.cavity_type = 'BOTH'
    shading.cavity_ridge_factor = 1.05
    shading.cavity_valley_factor = 1.0
    shading.curvature_ridge_factor = .65
    shading.curvature_valley_factor = .78
    scene.render.image_settings.file_format = 'PNG'
    scene.render.image_settings.color_mode = 'RGB'
    data = bpy.data.cameras.new('Comparison camera')
    cam = bpy.data.objects.new('Comparison camera',data)
    scene.collection.objects.link(cam)
    scene.camera = cam
    data.type = 'ORTHO'
    body = asset.high-asset.low
    labels = []
    if category=='block':
        objects = []
        for level,x in enumerate((2.6,0,-2.6),1):
            objects.extend(display_asset(scene,asset,level,x))
            objects.append(grid_tile(scene,x))
            labels.append((x,f'LEVEL {level}'))
        direction = Vector((0,.38,1)) if top else Vector((.09,1.05,1))
        detail = 'COMBAT VIEW  /  2 m DECK GRID' if top else 'THREE UPGRADE LEVELS  /  2 m DECK GRID'
    elif category=='ship':
        ship_x, flagship_x = (-3.3,3.8) if top else (3.3,-3.8)
        objects = display_asset(scene,asset,None,ship_x)
        material('MAT_IslandWhite')
        objects.append(stage4.make_reference(scene,'16 m Flagship footprint',flagship_x,16,False))
        labels = [(ship_x,f'{body.y:.1f} m × {body.x:.1f} m'),(flagship_x,'FLAGSHIP  /  16 m')]
        direction = Vector((0,-.30,1)) if top else Vector((.43,1,1.02))
        detail = 'COMBAT VIEW  /  SHARED SCALE' if top else 'THREE-QUARTER VIEW  /  SHARED SCALE'
    else:
        objects = display_asset(scene,asset,None,0)
        direction = Vector((0,-.33,1)) if top else Vector((.64,1,.86))
        detail = 'COMBAT VIEW  /  2.0 m WINGSPAN' if top else 'TWIN-BOOM AIRFRAME  /  2.0 m WINGSPAN'

    bpy.context.view_layer.update()
    cam.rotation_euler = direction.to_track_quat('Z','Y').to_euler()
    inv = cam.rotation_euler.to_matrix().inverted()
    points = [inv @ (obj.matrix_world @ v.co) for obj in objects for v in obj.data.vertices]
    low = Vector(tuple(min(p[i] for p in points) for i in range(3)))
    high = Vector(tuple(max(p[i] for p in points) for i in range(3)))
    span = high-low
    data.ortho_scale = max(span.x/.83,span.y/(.416 if labels else .48))
    center = (high+low)/2
    center.y += data.ortho_scale*.014
    cam.location = cam.rotation_euler.to_matrix() @ (center + Vector((0,0,70)))
    s = data.ortho_scale
    material('MAT_IslandWhite')
    stage4.camera_text(cam,scene,asset.title,-s*.447,s*.246,s*.032)
    stage4.camera_text(cam,scene,detail,-s*.447,s*.213,s*.012)
    if category=='ship':
        label_x = (-s*.194,s*.194)
    else:
        label_x = [((inv@Vector((x,0,0)))-center).x for x,_ in labels]
    for (_,label),x in zip(labels,label_x):
        stage4.camera_text(cam,scene,label,x,-s*.252,s*.019,True)
    suffix = 'Comparison' if top else 'Oblique'
    scene.render.filepath = str(OUT/'Preview'/f'{asset.root.name}_{suffix}.png')
    bpy.ops.render.render(write_still=True)
    bpy.context.window.scene = source
    for obj in list(scene.objects):
        bpy.data.objects.remove(obj,do_unlink=True)
    bpy.data.scenes.remove(scene)


def save_editable(scene, assets):
    view = bpy.context.view_layer
    for asset,_ in assets[1:]:
        view.layer_collection.children[asset.collection.name].exclude = True
    bpy.context.preferences.filepaths.save_version = 0
    for area in bpy.context.screen.areas:
        if area.type=='VIEW_3D':
            space = area.spaces.active
            space.region_3d.view_distance = 19
            space.region_3d.view_location = (0,0,1)
            space.region_3d.view_rotation = Vector((.72,1,.77)).to_track_quat('Z','Y')
            space.shading.color_type = 'MATERIAL'
    for asset,category in assets:
        if category!='block':
            continue
        for obj in asset.collection.objects:
            if obj['part_name'].startswith(('Visual_Level2','Visual_Level3','Level2_','Level3_')):
                obj.hide_viewport = True
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'SupportPack.blend'))
    for asset,_ in assets:
        view.layer_collection.children[asset.collection.name].exclude = False
        for obj in asset.collection.objects:
            obj.hide_viewport = False
    bpy.context.view_layer.update()


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.name = 'Support Pack Models'
    scene.unit_settings.system = 'METRIC'
    scene.unit_settings.scale_length = 1
    for folder in ('Models','Preview'):
        (OUT/folder).mkdir(exist_ok=True)
    assets, manifest = [], {}
    for name,title,category,builder in SPECS:
        asset = stage4.Asset(name,scene)
        asset.title = title
        builder(asset)
        bpy.context.view_layer.update()
        entry = asset.summarize()
        entry['category'] = category
        if category=='block':
            entry['active_tier_triangles'] = [
                sum(len(face.vertices)-2 for obj in selected_objects(asset,level)
                    for face in obj.data.polygons) for level in range(1,4)]
        manifest[name] = entry
        if entry['triangles']>6000:
            raise ValueError(f'{name} exceeds the low-poly budget: {entry["triangles"]}')
        stage4.export(asset)
        assets.append((asset,category))
    (OUT/'manifest.json').write_text(json.dumps(manifest,indent=2)+'\n',encoding='utf-8')
    save_editable(scene,assets)
    if 'no-render' not in sys.argv:
        for asset,category in assets:
            for top in (False,True):
                capture(asset,category,top)


if __name__=='__main__':
    main()
