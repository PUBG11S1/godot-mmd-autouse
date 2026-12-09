extends SceneTree

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var definition: Resource = load("res://addons/godot_mmd/resources/MmdPhysicsDefinition.cs").new()
	definition.Bodies = [{"name": "Dynamic", "bone": -1, "mode": 1, "mass": 1.0,
		"linear_damping": 0.0, "angular_damping": 0.0, "friction": 0.0,
		"restitution": 0.0, "group": 0, "mask": 0, "position": Vector3(0, 1, 0),
		"rotation": Vector3.ZERO, "shape": 0, "size": Vector3(0.1, 0, 0)}]
	var skeleton := Skeleton3D.new()
	root.add_child(skeleton)
	var physics: Node = load("res://addons/godot_mmd/runtime/MmdPhysicsController.cs").new()
	physics.Skeleton = skeleton
	physics.Definition = definition
	root.add_child(physics)
	physics.set_physics_process(false)
	if not physics.has_method("SaveWarmState") or not physics.has_method("RestoreWarmState"):
		push_error("Reusable warmed physics reset state is missing")
		quit(1)
		return
	for i in range(8): physics.AdvanceSimulation(1.0 / 120.0)
	physics.SaveWarmState()
	var position: Vector3 = physics.get_child(0).position
	for i in range(16): physics.AdvanceSimulation(1.0 / 120.0)
	var next: Vector3 = physics.get_child(0).position
	if position.distance_to(next) < 0.01 or not physics.RestoreWarmState():
		push_error("Snapshot test must exercise a moving real rigid body")
		quit(1)
		return
	if physics.get_child(0).position.distance_to(position) > 0.00001:
		push_error("Snapshot did not restore the warmed transform")
		quit(1)
		return
	for i in range(16): physics.AdvanceSimulation(1.0 / 120.0)
	if physics.get_child(0).position.distance_to(next) > 0.00001:
		push_error("Snapshot did not restore velocity/deterministic continuation")
		quit(1)
		return
	print("BULLET_RESET_SNAPSHOT_OK pose_and_velocity=true")
	physics.queue_free()
	await process_frame
	quit(0)
