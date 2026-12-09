extends SceneTree

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var model: Node = load("res://demo/assets/xin/心.pmx").instantiate()
	model.Motion = load("res://demo/assets/iris/IRIS OUT.vmd")
	load("res://demo/xin_physics_profile.gd").apply(model)
	root.add_child(model)
	var transport: Node = load("res://addons/godot_mmd/runtime/MmdPlaybackController.cs").new()
	transport.Models = [model]
	root.add_child(transport)
	var start := Time.get_ticks_usec()
	transport.Seek(3)
	var first_ms := (Time.get_ticks_usec() - start) / 1000.0
	var right_leg: Vector3 = model.Physics.get_child(28).position
	start = Time.get_ticks_usec()
	for attempt in range(2): transport.Seek(3)
	var repeated_ms := (Time.get_ticks_usec() - start) / 1000.0
	if repeated_ms > first_ms * 0.7:
		push_error("Repeated seek rebuilt the whole motion instead of using cached valid states: first=%.1fms two_cached=%.1fms" % [first_ms, repeated_ms])
		quit(1)
		return
	if absf(transport.CurrentTime - 3) > 0.0001 or model.Physics.get_child(28).position.distance_to(right_leg) > 0.0001:
		push_error("Cached seek restored the wrong animation/collider time")
		quit(1)
		return
	print("XIN_SEEK_CACHE_OK first_ms=%.1f two_cached_ms=%.1f pose_aligned=true" % [first_ms, repeated_ms])
	transport.free()
	model.queue_free()
	await process_frame
	quit(0)
