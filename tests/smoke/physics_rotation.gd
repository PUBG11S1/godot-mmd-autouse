extends SceneTree

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var definition: Resource = load("res://addons/godot_mmd/resources/MmdPhysicsDefinition.cs").new()
	definition.Bodies = [{"name": "Rotation", "bone": -1, "mode": 0, "mass": 1.0,
		"linear_damping": 0.0, "angular_damping": 0.0, "friction": 0.0,
		"restitution": 0.0, "group": 0, "mask": 65535, "position": Vector3.ZERO,
		"rotation": Vector3(-PI / 2, -PI / 2, 0), "shape": 0, "size": Vector3(0.1, 0, 0)}]
	var skeleton := Skeleton3D.new()
	root.add_child(skeleton)
	var controller: Node3D = load("res://addons/godot_mmd/runtime/MmdPhysicsController.cs").new()
	controller.Skeleton = skeleton
	controller.Definition = definition
	controller.UseBulletPhysics = false
	root.add_child(controller)
	var body: PhysicsBody3D = controller.get_node("Body_0_Rotation")
	var direction := body.basis * Vector3.BACK
	if direction.distance_to(Vector3.LEFT) > 0.001:
		push_error("PMX XYZ Euler composition is wrong: %s" % direction)
		quit(1)
		return
	print("PMX_ROTATION_OK direction=%s" % direction)
	quit(0)
