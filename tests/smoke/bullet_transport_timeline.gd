extends SceneTree

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var model: Node3D = load("res://addons/godot_mmd/runtime/MmdModel.cs").new()
	var skeleton := Skeleton3D.new()
	skeleton.name = "Skeleton3D"
	skeleton.add_bone("センター")
	model.add_child(skeleton)
	model.Skeleton = skeleton
	model.Motion = load("res://tests/fixtures/model_motion_import.vmd")
	var definition: Resource = load("res://addons/godot_mmd/resources/MmdPhysicsDefinition.cs").new()
	var base := {"name": "Follow", "bone": 0, "mode": 0, "mass": 1.0,
		"linear_damping": 0.0, "angular_damping": 0.0, "friction": 0.0,
		"restitution": 0.0, "group": 0, "mask": 0, "position": Vector3.ZERO,
		"rotation": Vector3.ZERO, "shape": 0, "size": Vector3(0.1, 0, 0)}
	var falling := base.duplicate()
	falling.name = "Falling"
	falling.bone = -1
	falling.mode = 1
	falling.position = Vector3(0, 2, 0)
	definition.Bodies = [base, falling]
	definition.set_meta("mmd_transport_physics", true)
	var physics: Node3D = load("res://addons/godot_mmd/runtime/MmdPhysicsController.cs").new()
	physics.name = "MmdPhysics"
	physics.Skeleton = skeleton
	physics.Definition = definition
	model.add_child(physics)
	model.Physics = physics
	root.add_child(model)
	var transport: Node = load("res://addons/godot_mmd/runtime/MmdPlaybackController.cs").new()
	transport.Models = [model]
	root.add_child(transport)
	transport.set_process(false)
	transport.Play()
	transport.call("_process", 0.5)
	var bone := skeleton.get_bone_global_pose(0).origin
	var collider: Vector3 = physics.get_child(0).position
	if absf(bone.x - 0.5) > 0.0002 or collider.distance_to(bone) > 0.00001:
		push_error("The collider did not follow the sampled animation timeline: %s vs %s" % [collider, bone])
		quit(1)
		return
	var simulated: Vector3 = physics.get_child(1).position
	physics.call("_physics_process", 1.0 / 120.0)
	if physics.get_child(1).position.distance_to(simulated) > 0.00001:
		push_error("Transport-owned physics was stepped a second time by the engine callback")
		quit(1)
		return
	print("BULLET_TRANSPORT_TIMELINE_OK aligned=true single_owner=true")
	transport.free()
	model.queue_free()
	await process_frame
	quit(0)
