extends SceneTree

func _initialize() -> void:
	call_deferred("_run")

func _body(name: String, bone: int, position: Vector3) -> Dictionary:
	return {"name": name, "bone": bone, "mode": 1, "mass": 1.0,
		"linear_damping": 0.0, "angular_damping": 0.0, "friction": 0.0,
		"restitution": 0.0, "group": 0, "mask": 0, "position": position,
		"rotation": Vector3.ZERO, "shape": 0, "size": Vector3(0.1, 0, 0)}

func _run() -> void:
	var definition: Resource = load("res://addons/godot_mmd/resources/MmdPhysicsDefinition.cs").new()
	# PMX rigid bodies need not be in bone hierarchy order.
	definition.Bodies = [_body("Child", 1, Vector3(0, 1, 0)), _body("Parent", 0, Vector3.ZERO)]
	var skeleton := Skeleton3D.new()
	skeleton.add_bone("Parent")
	skeleton.add_bone("Child")
	skeleton.set_bone_parent(1, 0)
	skeleton.set_bone_rest(1, Transform3D(Basis.IDENTITY, Vector3(0, 1, 0)))
	skeleton.set_bone_pose_position(1, Vector3(0, 1, 0))
	root.add_child(skeleton)
	var controller: Node3D = load("res://addons/godot_mmd/runtime/MmdPhysicsController.cs").new()
	controller.Skeleton = skeleton
	controller.Definition = definition
	root.add_child(controller)
	for tick in range(8): await physics_frame
	var expected: Vector3 = controller.get_node("Body_0_Child").position
	var error := skeleton.get_bone_global_pose(1).origin.distance_to(expected)
	if error > 0.00001:
		push_error("Physics child was displaced by a later parent write: %.6f" % error)
		quit(1)
		return
	print("BULLET_BONE_ORDER_OK error=%.8f" % error)
	controller.queue_free()
	await process_frame
	quit(0)
