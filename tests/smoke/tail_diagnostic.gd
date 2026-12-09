extends SceneTree

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var model: Node = load("res://demo/assets/xin/心.pmx").instantiate()
	var physics: Node = model.get_node("MmdPhysics")
	var definition: Resource = physics.Definition.duplicate()
	var selected := [14]
	for index in range(150, 170): selected.append(index)
	var bodies: Array[Dictionary] = []
	for index in selected:
		var body: Dictionary = definition.Bodies[index].duplicate()
		body.mask = 65535
		bodies.append(body)
	var joints: Array[Dictionary] = []
	for joint in definition.Joints:
		if selected.has(joint.body_a) and selected.has(joint.body_b):
			var copy: Dictionary = joint.duplicate()
			copy.body_a = selected.find(joint.body_a)
			copy.body_b = selected.find(joint.body_b)
			joints.append(copy)
	definition.Bodies = bodies
	definition.Joints = joints
	physics.Definition = definition
	physics.EnableSprings = false
	if OS.get_cmdline_user_args().has("--animate"):
		model.Motion = load("res://demo/assets/iris/IRIS OUT.vmd")
	root.add_child(model)
	var transport: Node = load("res://addons/godot_mmd/runtime/MmdPlaybackController.cs").new()
	transport.Models = [model]
	transport.Loop = false
	root.add_child(transport)
	transport.Play()
	var elapsed := 0.0
	var second := -1
	while elapsed < 16:
		await process_frame
		elapsed += root.get_process_delta_time()
		var end: PhysicsBody3D = physics.get_child(20)
		if int(elapsed) != second:
			second = int(elapsed)
			print("TAIL_TRACE t=%.2f end=%s velocity=%s" % [elapsed, end.position, end.linear_velocity])
		if not end.position.is_finite() or end.position.length() > 5:
			push_error("Isolated tail chain diverged")
			quit(1)
			return
	print("ISOLATED_TAIL_OK")
	quit(0)
