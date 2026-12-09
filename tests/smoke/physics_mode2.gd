extends SceneTree

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var definition: Resource = load("res://addons/godot_mmd/resources/MmdPhysicsDefinition.cs").new()
	definition.Bodies = [{"name": "Mode2", "bone": 0, "mode": 2, "mass": 1.0,
		"linear_damping": 0.0, "angular_damping": 0.0, "friction": 0.0,
		"restitution": 0.0, "group": 0, "mask": 65535, "position": Vector3(0, 1, 0),
		"rotation": Vector3.ZERO, "shape": 0, "size": Vector3(0.1, 0, 0)}]
	var skeleton := Skeleton3D.new()
	skeleton.add_bone("Bone")
	skeleton.set_bone_rest(0, Transform3D(Basis.IDENTITY, Vector3(0, 1, 0)))
	skeleton.set_bone_pose_position(0, Vector3(0, 1, 0))
	root.add_child(skeleton)
	var controller: Node3D = load("res://addons/godot_mmd/runtime/MmdPhysicsController.cs").new()
	controller.Skeleton = skeleton
	controller.Definition = definition
	controller.UseBulletPhysics = false
	root.add_child(controller)
	var body: RigidBody3D = controller.get_node("Body_0_Mode2")
	body.rotation.z = 0.4
	skeleton.set_bone_pose_position(0, Vector3(1, 1, 0))
	controller.ApplyToSkeleton()
	if body.position.distance_to(Vector3(1, 1, 0)) > 0.001 or absf(body.rotation.z - 0.4) > 0.001:
		push_error("PMX mode 2 must follow bone translation but keep simulated rotation: %s / %s" % [body.position, body.rotation])
		quit(1)
		return
	print("PMX_MODE2_OK position=%s rotation=%s" % [body.position, body.rotation])
	quit(0)
