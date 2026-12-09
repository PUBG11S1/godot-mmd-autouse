extends SceneTree

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var definition: Resource = load("res://addons/godot_mmd/resources/MmdPhysicsDefinition.cs").new()
	var base := {"name": "Anchor", "bone": -1, "mode": 0, "mass": 1.0,
		"linear_damping": 0.0, "angular_damping": 0.0, "friction": 0.0,
		"restitution": 0.0, "group": 0, "mask": 65535, "position": Vector3.ZERO,
		"rotation": Vector3.ZERO, "shape": 0, "size": Vector3(0.1, 0, 0)}
	var dynamic := base.duplicate()
	dynamic.name = "Excluded"
	dynamic.mode = 1
	dynamic.group = 1
	dynamic.mask = 65534 # Bit 0 is clear: B excludes A, although A permits B.
	var allow := OS.get_cmdline_user_args().has("--allow")
	if allow: dynamic.mask = 65535
	dynamic.position = Vector3(0.05, 0, 0)
	definition.Bodies = [base, dynamic]
	var skeleton := Skeleton3D.new()
	root.add_child(skeleton)
	var controller: Node3D = load("res://addons/godot_mmd/runtime/MmdPhysicsController.cs").new()
	controller.Skeleton = skeleton
	controller.Definition = definition
	controller.UseBulletPhysics = false
	root.add_child(controller)
	var body: RigidBody3D = controller.get_node("Body_1_Excluded")
	body.gravity_scale = 0
	# Move the follower into the dynamic body after registration, so Jolt cannot
	# discard a pair merely because it started sleeping in overlap.
	controller.get_node("Body_0_Anchor").position = Vector3(0.01, 0, 0)
	for frame in range(120): await physics_frame
	if allow:
		if body.position.distance_to(Vector3(0.05, 0, 0)) < 0.005:
			push_error("Positive collision control did not collide: %s" % body.position)
			quit(1)
			return
		print("PMX_COLLISION_POSITIVE_OK position=%s" % body.position)
		quit(0)
		return
	if body.position.distance_to(Vector3(0.05, 0, 0)) > 0.002:
		push_error("PMX asymmetric exclusion failed: body was pushed to %s" % body.position)
		quit(1)
		return
	print("PMX_COLLISION_OK position=%s" % body.position)
	quit(0)
