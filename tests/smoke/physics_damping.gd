extends SceneTree

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var definition: Resource = load("res://addons/godot_mmd/resources/MmdPhysicsDefinition.cs").new()
	definition.Bodies = [{"name": "Damping", "bone": -1, "mode": 1, "mass": 1.0,
		"linear_damping": 0.9, "angular_damping": 1.5, "friction": 0.0,
		"restitution": 0.0, "group": 0, "mask": 65535, "position": Vector3.ZERO,
		"rotation": Vector3.ZERO, "shape": 0, "size": Vector3(0.1, 0, 0)}]
	var skeleton := Skeleton3D.new()
	root.add_child(skeleton)
	var controller: Node3D = load("res://addons/godot_mmd/runtime/MmdPhysicsController.cs").new()
	controller.Skeleton = skeleton
	controller.Definition = definition
	controller.UseBulletPhysics = false
	root.add_child(controller)
	var body: RigidBody3D = controller.get_node("Body_0_Damping")
	body.gravity_scale = 0
	body.can_sleep = false
	await physics_frame
	body.linear_velocity = Vector3(1, 0, 0)
	body.angular_velocity = Vector3(0, 1, 0)
	for frame in range(Engine.physics_ticks_per_second): await physics_frame
	if absf(body.linear_velocity.x - 0.1) > 0.01 or body.angular_velocity.length() > 0.001:
		push_error("PMX damping mismatch after one second: linear=%s angular=%s" % [body.linear_velocity, body.angular_velocity])
		quit(1)
		return
	print("PMX_DAMPING_OK linear=%s angular=%s" % [body.linear_velocity, body.angular_velocity])
	quit(0)
