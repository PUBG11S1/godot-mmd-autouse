extends SceneTree

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var demo: Node = load("res://demo/xin_iris.tscn").instantiate()
	root.add_child(demo)
	await process_frame
	var last_second := -1
	for frame in range(1800):
		await process_frame
		var current: float = demo.transport.CurrentTime
		if OS.get_cmdline_user_args().has("--still"):
			demo.transport.Seek(0)
		var second := int(current)
		if second != last_second:
			last_second = second
			for index in [14, 149, 150, 162, 169]:
				var body: PhysicsBody3D = demo.model.Physics.get_child(index)
				print("BODY_TRACE t=%.3f %s pos=%s velocity=%s" % [current, body.name, body.position, body.linear_velocity if body is RigidBody3D else Vector3.ZERO])
		for index in [149, 150, 162, 169]:
			var body: PhysicsBody3D = demo.model.Physics.get_child(index)
			if not body.position.is_finite() or body.position.length() > 10:
				demo.transport.Stop()
				quit(1)
				return
		if current > 10:
			demo.transport.Stop()
			quit(0)
			return
	quit(1)
