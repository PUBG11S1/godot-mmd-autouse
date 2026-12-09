extends SceneTree

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var definition: Resource = load("res://addons/godot_mmd/resources/MmdPhysicsDefinition.cs").new()
	definition.Bodies = [{"name": "Mixed", "bone": 0, "mode": 2, "mass": 1.0,
		"linear_damping": 0.0, "angular_damping": 0.0, "friction": 0.0,
		"restitution": 0.0, "group": 0, "mask": 0, "position": Vector3(0, 1, 0),
		"rotation": Vector3.ZERO, "shape": 0, "size": Vector3(0.1, 0, 0)}]
	var skeleton := Skeleton3D.new()
	skeleton.add_bone("Mixed")
	skeleton.set_bone_rest(0, Transform3D(Basis.IDENTITY, Vector3(0, 1, 0)))
	skeleton.set_bone_pose_position(0, Vector3(0, 1, 0))
	root.add_child(skeleton)
	var physics: Node3D = load("res://addons/godot_mmd/runtime/MmdPhysicsController.cs").new()
	physics.Skeleton = skeleton
	physics.Definition = definition
	root.add_child(physics)
	physics.set_physics_process(false)
	var body: Node3D = physics.get_child(0)
	var before := body.position
	skeleton.set_bone_pose_position(0, Vector3(1, 1, 0))
	physics.ApplyToSkeleton()
	if body.position.distance_to(before) > 0.00001:
		push_error("Rendering must not teleport a mixed-mode Bullet collider")
		quit(1)
		return
	if not physics.has_method("AdvanceSimulation"):
		push_error("Explicit physics stepping required for one transport-owned timeline")
		quit(1)
		return
	physics.AdvanceSimulation(1.0 / 120.0)
	if absf(body.position.x - 1) > 0.001:
		push_error("Mixed collider must synchronize translation during simulation")
		quit(1)
		return
	print("BULLET_RENDER_READONLY_OK simulation_follow=true")
	physics.queue_free()
	await process_frame
	quit(0)
