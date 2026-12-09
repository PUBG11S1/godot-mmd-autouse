extends SceneTree

func _initialize() -> void:
	call_deferred("_run")

func _body(name_text: String, mode: int, position: Vector3) -> Dictionary:
	return {"name": name_text, "bone": -1, "mode": mode, "mass": 0.1,
		"linear_damping": 0.05, "angular_damping": 0.05, "friction": 0.0,
		"restitution": 0.0, "group": 0, "mask": 65535, "position": position,
		"rotation": Vector3.ZERO, "shape": 1, "size": Vector3(0.05, 0.05, 0.05)}

func _run() -> void:
	var definition: Resource = load("res://addons/godot_mmd/resources/MmdPhysicsDefinition.cs").new()
	definition.Bodies = [_body("Anchor", 0, Vector3.ZERO), _body("Dynamic", 1, Vector3(0, -1, 0))]
	definition.Joints = [{"name": "Spring", "body_a": 0, "body_b": 1,
		"position": Vector3(0, -1, 0), "rotation": Vector3.ZERO,
		"linear_min": Vector3(-1, -1, -1), "linear_max": Vector3(1, 1, 1),
		"angular_min": Vector3.ZERO, "angular_max": Vector3.ZERO,
		"linear_spring": Vector3(100000, 100000, 100000), "angular_spring": Vector3.ZERO}]
	var skeleton := Skeleton3D.new()
	root.add_child(skeleton)
	var controller: Node3D = load("res://addons/godot_mmd/runtime/MmdPhysicsController.cs").new()
	controller.Skeleton = skeleton
	controller.Definition = definition
	controller.UseBulletPhysics = false
	root.add_child(controller)
	var body: RigidBody3D = controller.get_node("Body_1_Dynamic")
	body.gravity_scale = 0
	await physics_frame
	body.position += Vector3(0.25, 0, 0)
	var max_displacement := 0.0
	for frame in range(240):
		await physics_frame
		var displacement := body.position.distance_to(Vector3(0, -1, 0))
		if frame < 12: print("SPRING_TRACE frame=%d position=%s velocity=%s" % [frame, body.position, body.linear_velocity])
		max_displacement = maxf(max_displacement, displacement)
		if not body.position.is_finite() or displacement > 2:
			push_error("High-stiffness anchored PMX spring diverged: %.3f" % displacement)
			quit(1)
			return
	var remaining := body.position.distance_to(Vector3(0, -1, 0))
	if remaining > 0.03:
		push_error("Anchored PMX spring did not restore its joint frame: %.3f" % remaining)
		quit(1)
		return
	print("PMX_SPRING_OK max_displacement=%.3f remaining=%.6f" % [max_displacement, remaining])
	quit(0)
