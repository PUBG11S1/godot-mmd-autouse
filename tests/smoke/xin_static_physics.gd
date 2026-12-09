extends SceneTree

class SamplePose extends Node:
	var model: Node
	var seconds := 3.0
	func _physics_process(_delta: float) -> void:
		if is_instance_valid(model): model.ApplyAnimationAt(seconds)

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var args := OS.get_cmdline_user_args()
	if args.has("--hz65"): Engine.physics_ticks_per_second = 65
	var model: Node = load("res://demo/assets/xin/心.pmx").instantiate()
	model.Motion = load("res://demo/assets/iris/IRIS OUT.vmd")
	var physics: Node = model.get_node("MmdPhysics")
	var definition: Resource = physics.Definition.duplicate(true)
	var measurement_scale := 1.0
	if args.has("--unscaled"):
		measurement_scale = 0.1
		model.ModelScale = 1.0
		physics.ModelScale = 1.0
		var skeleton: Skeleton3D = model.get_node("Skeleton3D")
		for bone in range(skeleton.get_bone_count()):
			var rest := skeleton.get_bone_rest(bone)
			rest.origin *= 10
			skeleton.set_bone_rest(bone, rest)
			skeleton.set_bone_pose_position(bone, skeleton.get_bone_pose_position(bone) * 10)
		for body in definition.Bodies:
			body.position *= 10
			body.size *= 10
		for joint in definition.Joints:
			joint.position *= 10
			joint.linear_min *= 10
			joint.linear_max *= 10
	if args.has("--no-collisions"):
		for body in definition.Bodies: body.mask = 0
	if args.has("--angular-cap"):
		for body in definition.Bodies: body.angular_damping = minf(body.angular_damping, 0.999)
	# Diagnostic-only single-variable probes, not the production model profile.
	if args.has("--wide-skirt"):
		for joint in definition.Joints:
			if String(joint.name).begins_with("Dress"):
				joint.angular_min = Vector3(-0.8, joint.angular_min.y, -0.8)
				joint.angular_max = Vector3(0.8, joint.angular_max.y, 0.8)
	if args.has("--cloth-damping"):
		for body in definition.Bodies:
			if String(body.name).contains("Dress"): body.angular_damping = 0.9
	if args.has("--cloth-body-only"):
		for body in definition.Bodies:
			if body.group in [8, 13]: body.mask = 1
	if args.has("--body-only"):
		for body in definition.Bodies:
			if body.group != 0: body.mask &= 1
	if args.has("--tail-mass"):
		for body in definition.Bodies:
			if String(body.name).begins_with("Tail_"): body.mass = clampf(body.mass, 0.1, 3.0)
	if args.has("--normalize-hybrid"):
		var skeleton: Skeleton3D = model.get_node("Skeleton3D")
		for joint in definition.Joints:
			var a: Dictionary = definition.Bodies[joint.body_a]
			var b: Dictionary = definition.Bodies[joint.body_b]
			if a.mode != 0 and b.mode == 2 and a.bone >= 0 and b.bone >= 0 and skeleton.get_bone_parent(b.bone) == a.bone:
				b.mode = 1
	if args.has("--soft-seams"):
		for joint in definition.Joints:
			if String(joint.name).begins_with("DressEH") or String(joint.name).begins_with("DressFH"):
				joint.linear_min.y = -0.02
				joint.linear_max.y = 0.02
	if args.has("--leg-radius"):
		for body in definition.Bodies:
			if body.name in ["右足", "左足"]: body.size.x *= 0.65
	if args.has("--free-skirt"):
		for joint in definition.Joints:
			if String(joint.name).contains("Dress"):
				joint.angular_min = Vector3.ONE
				joint.angular_max = -Vector3.ONE
	if args.has("--vertical-skirt"):
		for joint in definition.Joints:
			if String(joint.name).begins_with("DressEH") or String(joint.name).begins_with("DressFH"):
				joint.linear_min = Vector3.ONE
				joint.linear_max = -Vector3.ONE
				joint.angular_min = Vector3.ONE
				joint.angular_max = -Vector3.ONE
				joint.linear_spring = Vector3.ZERO
				joint.angular_spring = Vector3.ZERO
	physics.Definition = definition
	if args.has("--profile"):
		var report: Dictionary = load("res://demo/xin_physics_profile.gd").apply(model)
		if not report.applied:
			quit(1)
			return
		definition = physics.Definition
		Engine.physics_ticks_per_second = definition.get_meta("mmd_physics_hz", 120)
	if args.has("--no-springs"): physics.EnableSprings = false
	root.add_child(model)
	model.ApplyAnimationAt(0 if args.has("--preroll") else 3)
	physics.ResetPhysics()
	if args.has("--profile"):
		var transport: Node = load("res://addons/godot_mmd/runtime/MmdPlaybackController.cs").new()
		transport.Models = [model]
		root.add_child(transport)
		var start := Time.get_ticks_usec()
		transport.Seek(3)
		print("PROFILE_SEEK_REBUILD ms=%.1f" % ((Time.get_ticks_usec() - start) / 1000.0))
		transport.free()
		physics.SimulationPlaying = true
	var sampler: SamplePose
	if args.has("--resample"):
		sampler = SamplePose.new()
		sampler.model = model
		sampler.process_physics_priority = -100
		if args.has("--preroll"): sampler.seconds = 0
		root.add_child(sampler)
	if args.has("--preroll"):
		for tick in range(Engine.physics_ticks_per_second / 2): await physics_frame
		for tick in range(Engine.physics_ticks_per_second * 3):
			sampler.seconds = float(tick + 1) / Engine.physics_ticks_per_second
			await physics_frame
	var previous: Array[Vector3] = []
	var peaks: Array[float] = []
	for body in physics.get_children():
		previous.append(body.position)
		peaks.append(0)
	var total_ticks := Engine.physics_ticks_per_second * 8
	for tick in range(total_ticks):
		await physics_frame
		for i in range(previous.size()):
			var body: Node3D = physics.get_child(i)
			if tick >= Engine.physics_ticks_per_second * 5: peaks[i] = maxf(peaks[i], body.position.distance_to(previous[i]) * measurement_scale * Engine.physics_ticks_per_second / 120.0)
			previous[i] = body.position
	var ranked := range(peaks.size())
	ranked.sort_custom(func(a, b): return peaks[a] > peaks[b])
	for i in ranked.slice(0, 10): print("STATIC_BODY %s delta=%.6f" % [definition.Bodies[i].name, peaks[i]])
	var thigh_max := 0.0
	var cloth_max := 0.0
	for i in range(peaks.size()):
		if String(definition.Bodies[i].name).contains("Thigh"): thigh_max = maxf(thigh_max, peaks[i])
		if String(definition.Bodies[i].name).contains("Dress"): cloth_max = maxf(cloth_max, peaks[i])
	print("STATIC_RESULT flags=%s worst=%.6f thigh=%.6f cloth=%.6f" % [args, peaks[ranked[0]], thigh_max, cloth_max])
	if args.has("--contacts"):
		var probe: Node = load("res://tests/RuntimeDiagnostics/PhysicsContactProbe.cs").new()
		probe.Snapshot(physics)
		if args.has("--timing"): probe.Measure(physics)
		probe.free()
	if args.has("--assert-quality") and (thigh_max > 0.002 or cloth_max > 0.003 or peaks[ranked[0]] > 0.005):
		push_error("Stationary PMX physics did not settle within the 2/3/5mm per-tick limits")
		model.queue_free()
		await process_frame
		quit(1)
		return
	model.queue_free()
	await process_frame
	quit(0)
