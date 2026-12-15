import sys, math, bpy
from mathutils import Vector
blend, out = sys.argv[1], sys.argv[2]
bpy.ops.wm.open_mainfile(filepath=blend)
scene = bpy.context.scene
scene.render.engine = "CYCLES"
scene.cycles.samples = 12
scene.cycles.device = "CPU"
scene.render.resolution_x, scene.render.resolution_y = 360, 480
scene.render.film_transparent = False
world = bpy.data.worlds.new("w"); world.use_nodes = True
world.node_tree.nodes["Background"].inputs[0].default_value = (0.55, 0.62, 0.72, 1)
world.node_tree.nodes["Background"].inputs[1].default_value = 0.8
scene.world = world
sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN")); sun.data.energy = 3.5
sun.rotation_euler = (math.radians(50), 0, math.radians(30)); scene.collection.objects.link(sun)
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); scene.collection.objects.link(cam); scene.camera = cam
cam.data.lens = 50
arm = bpy.data.objects["Rider"]
def shoot(name, action, frame, cam_pos, target=(0, 0, 0.95)):
    if action:
        arm.animation_data.action = bpy.data.actions[action]
    else:
        arm.animation_data.action = None
        for pb in arm.pose.bones: pb.matrix_basis.identity()
    scene.frame_set(frame)
    cam.location = Vector(cam_pos)
    d = Vector(target) - cam.location
    cam.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
    scene.render.filepath = f"{out}/{name}.png"
    bpy.ops.render.render(write_still=True)
shoot("tpose_front", None, 1, (0, -4.6, 1.0), (0, 0, 0.92))
shoot("walk_side", "Walk", 8, (4.6, -0.3, 1.0), (0, 0, 0.92))
shoot("run_side", "Run", 6, (4.6, -0.3, 1.0), (0, 0, 0.92))
shoot("idle_front", "Idle", 60, (1.4, -4.2, 1.1), (0, 0, 0.92))
cam.data.lens = 85
shoot("face", None, 1, (0.25, -1.2, 1.68), (0, 0, 1.62))
