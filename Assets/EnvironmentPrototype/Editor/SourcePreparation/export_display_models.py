"""Create static display copies. Original GLB/BLEND assets are never modified."""
import bpy
import json
from pathlib import Path
from mathutils import Vector

ROOT = Path('/Users/ionrain/ChainRush/Assets/EnvironmentPrototype')
SOURCES = [
    ('Tower', '/Users/ionrain/Documents/Codex/Base/Tower.glb'),
    ('Wall', '/Users/ionrain/Documents/Codex/Base/Wall.glb'),
    ('Gate', '/Users/ionrain/Documents/Codex/Base/LockTower.glb'),
    ('SwordsmenBarracks', '/Users/ionrain/Documents/Codex/Base/SwordsmanBarrack.glb'),
    ('ArchersTent', '/Users/ionrain/Documents/Codex/Base/ArcherBarrack.glb'),
    ('Swordsman', '/Users/ionrain/Documents/Codex/HumanSwordsman/blender/kaykit_v03_equipped/HumanSwordsman_kaykit_v03_equipped.blend'),
    ('Archer', '/Users/ionrain/Documents/Codex/HumanArcher/blender/kaykit_v03_equipped/HumanArcher_kaykit_v03_equipped.blend'),
    ('Hero', '/Users/ionrain/Documents/Codex/SwordmanHero/blender/tripo_kaykit_v01/SwordmanHeroTripo_kaykit_v01.blend'),
]

records = []
for label, source in SOURCES:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    if source.endswith('.blend'):
        bpy.ops.wm.open_mainfile(filepath=source)
        if bpy.context.object and bpy.context.object.mode != 'OBJECT':
            bpy.ops.object.mode_set(mode='OBJECT')
        for arm in [o for o in bpy.context.scene.objects if o.type == 'ARMATURE']:
            arm.data.pose_position = 'POSE'
            arm.animation_data_create()
            for track in arm.animation_data.nla_tracks:
                track.mute = True
            idle = next((a for a in bpy.data.actions if a.name == 'Idle_A'), None)
            if idle:
                arm.animation_data.action = idle
                if len(idle.slots):
                    arm.animation_data.action_slot = idle.slots[0]
        bpy.context.scene.frame_set(1)
    else:
        bpy.ops.import_scene.gltf(filepath=source)
    bpy.context.view_layer.update()
    source_meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH' and not o.hide_render]
    depsgraph = bpy.context.evaluated_depsgraph_get()
    copies = []
    for obj in source_meshes:
        evaluated = obj.evaluated_get(depsgraph)
        mesh = bpy.data.meshes.new_from_object(evaluated, preserve_all_data_layers=True, depsgraph=depsgraph)
        mesh.transform(evaluated.matrix_world)
        copy = bpy.data.objects.new(label + '_' + obj.name, mesh)
        bpy.context.scene.collection.objects.link(copy)
        copies.append(copy)
    points = [v.co.copy() for o in copies for v in o.data.vertices]
    low = Vector(tuple(min(p[a] for p in points) for a in range(3)))
    high = Vector(tuple(max(p[a] for p in points) for a in range(3)))
    # One metre high, origin at ground centre; scene instances set the desired size.
    height = high.z - low.z
    offset = Vector(((low.x + high.x) * .5, (low.y + high.y) * .5, low.z))
    for o in copies:
        for v in o.data.vertices:
            v.co = (v.co - offset) / height
    directory = ROOT / 'Models' / label
    directory.mkdir(parents=True, exist_ok=True)
    materials = []
    done = {}
    for obj in copies:
        for slot in obj.material_slots:
            mat = slot.material
            if not mat or mat.as_pointer() in done:
                continue
            original = mat.name
            name = label + '_Material_' + str(len(materials) + 1).zfill(2)
            mat.name = name
            color = [1., 1., 1., 1.]
            texture_path = ''
            if mat.use_nodes:
                bsdf = next((n for n in mat.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'), None)
                if bsdf:
                    base = bsdf.inputs['Base Color']
                    color = list(base.default_value)
                    if base.is_linked:
                        texnode = base.links[0].from_node
                        if texnode.type == 'TEX_IMAGE' and texnode.image:
                            img = texnode.image
                            dest = directory / (name + '_Albedo.png')
                            img.filepath_raw = str(dest)
                            img.file_format = 'PNG'
                            img.save()
                            texture_path = str(dest.relative_to(ROOT))
            materials.append({'name': name, 'original': original, 'texture': texture_path, 'color': color})
            done[mat.as_pointer()] = True
    bpy.ops.object.select_all(action='DESELECT')
    for obj in copies:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = copies[0]
    output = directory / (label + '.fbx')
    bpy.ops.export_scene.fbx(filepath=str(output), use_selection=True, object_types={'MESH'},
        apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
        use_mesh_modifiers=True, mesh_smooth_type='OFF', add_leaf_bones=False,
        bake_anim=False, path_mode='STRIP', use_custom_props=False)
    records.append({'name': label, 'source': source, 'file': str(output.relative_to(ROOT)),
        'materials': materials, 'source_height': height,
        'normalized_size_blender': list((high - low) / height),
        'display_pose': 'Idle_A frame 1' if source.endswith('.blend') else 'source',
        'vertices': sum(len(o.data.vertices) for o in copies)})
    print('EXPORTED ' + label, flush=True)
(ROOT / 'Models' / 'SourceManifest.json').write_text(json.dumps({'models': records}, indent=2, ensure_ascii=False))
print('DISPLAY EXPORT COMPLETE', flush=True)
