extends SceneTree

class FixedPose extends Node:
	var model: Node
	func _physics_process(_delta: float) -> void:
		if is_instance_valid(model): model.ApplyAnimationAt(3)

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var demo: Node = load("res://demo/xin_iris.tscn").instantiate()
	root.add_child(demo)
	while demo.initializing: await process_frame
	var definition: Resource = demo.model.Physics.Definition
	for index in range(definition.Bodies.size()):
		var b: Dictionary = definition.Bodies[index]
		if index < 34 or String(b.name).begins_with("Down") or String(b.name).begins_with("ZSpring_Thigh"):
			print("QUALITY_BODY i=%d name=%s bone=%s mode=%d shape=%d size=%s group=%d mask=%04X mass=%.4f damping=%s/%s" % [index, b.name, demo.model.Skeleton.get_bone_name(b.bone) if b.bone >= 0 else "-", b.mode, b.shape, b.size, b.group, b.mask, b.mass, b.linear_damping, b.angular_damping])
	var mesh: ArrayMesh = demo.model.Mesh.mesh
	for index in range(mesh.get_surface_count()): print("QUALITY_MATERIAL i=%d name=%s" % [index, mesh.surface_get_name(index)])
	if OS.get_cmdline_user_args().has("--still"):
		demo.transport.Seek(3)
		demo.transport.Pause()
		demo.model.Physics.SimulationPlaying = true
		if OS.get_cmdline_user_args().has("--resample"):
			var fixed := FixedPose.new()
			fixed.model = demo.model
			fixed.process_physics_priority = -100
			root.add_child(fixed)
	var previous: Array[Vector3] = []
	var peak: Array[float] = []
	for child in demo.model.Physics.get_children():
		previous.append(child.position)
		peak.append(0)
	var elapsed := 0.0
	var sampled := 0
	while elapsed < 6:
		await process_frame
		elapsed += root.get_process_delta_time()
		for i in range(previous.size()):
			var body: Node3D = demo.model.Physics.get_child(i)
			if elapsed > 2: peak[i] = maxf(peak[i], previous[i].distance_to(body.position))
			previous[i] = body.position
		if int(elapsed) > sampled:
			sampled = int(elapsed)
			if DisplayServer.get_name() != "headless":
				await RenderingServer.frame_post_draw
				root.get_texture().get_image().save_png("res://demo/evidence/quality_%d.png" % sampled)
	var ranked := range(peak.size())
	ranked.sort_custom(func(a, b): return peak[a] > peak[b])
	for i in ranked.slice(0, 20): print("QUALITY_MOTION i=%d name=%s peak_frame_delta=%.6f" % [i, definition.Bodies[i].name, peak[i]])
	demo.transport.Stop()
	demo.queue_free()
	await process_frame
	await create_timer(0.1).timeout
	quit(0)
