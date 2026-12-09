extends SceneTree

func _initialize() -> void:
	call_deferred("_run")

func _body(name: String, mode: int, position: Vector3) -> Dictionary:
	return {"name": name, "bone": -1, "mode": mode, "mass": 1.0,
		"linear_damping": 0.9, "angular_damping": 0.9, "friction": 0.0,
		"restitution": 0.0, "group": 0, "mask": 65535, "position": position,
		"rotation": Vector3.ZERO, "shape": 0, "size": Vector3(0.1, 0, 0)}

func _run() -> void:
	var definition: Resource = load("res://addons/godot_mmd/resources/MmdPhysicsDefinition.cs").new()
	definition.Bodies = [_body("Fixed", 0, Vector3.ZERO), _body("Dynamic", 1, Vector3(0.15, 0, 0))]
	var excluded := OS.get_cmdline_user_args().has("--exclude")
	if excluded: definition.Bodies[1].mask = 0
	var skeleton := Skeleton3D.new()
	root.add_child(skeleton)
	var controller: Node3D = load("res://addons/godot_mmd/runtime/MmdPhysicsController.cs").new()
	controller.Skeleton = skeleton
	controller.Definition = definition
	root.add_child(controller)
	# The centres start 15cm apart, with 10cm radii: contact must push the
	# moving centre sideways, even while gravity carries it down the sphere.
	for i in range(12): await physics_frame
	var x: float = controller.get_node("Body_1_Dynamic").position.x
	if (not excluded and x < 0.185) or (excluded and absf(x - 0.15) > 0.001):
		push_error("Raw PMX allowed-group mask produced wrong contact: excluded=%s separation_x=%.6f" % [excluded, x])
		quit(1)
		return
	print("BULLET_COLLISION_FILTER_OK excluded=%s separation_x=%.6f" % [excluded, x])
	controller.queue_free()
	await process_frame
	quit(0)
