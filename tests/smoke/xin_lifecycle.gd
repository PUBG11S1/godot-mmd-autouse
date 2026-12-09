extends SceneTree

func _initialize() -> void:
	call_deferred("_run")

func _check_bodies(demo: Node) -> bool:
	for child in demo.model.Physics.get_children():
		if child is Node3D and String(child.name).begins_with("Body_"):
			if not child.position.is_finite() or child.position.length() > 5:
				push_error("Unstable body in lifecycle test: %s %s" % [child.name, child.position])
				return false
	return true

func _run() -> void:
	var demo: Node = load("res://demo/xin_iris.tscn").instantiate()
	root.add_child(demo)
	while demo.initializing: await process_frame
	await create_timer(2.0).timeout
	demo.transport.Pause()
	await physics_frame
	await physics_frame
	var paused_time: float = demo.transport.CurrentTime
	var positions: Array[Vector3] = []
	for child in demo.model.Physics.get_children(): positions.append(child.position)
	await create_timer(0.5).timeout
	if absf(demo.transport.CurrentTime - paused_time) > 0.001 or not demo.audio.stream_paused:
		push_error("Pause did not stop the audio/animation clock")
		quit(1)
		return
	for index in range(positions.size()):
		if demo.model.Physics.get_child(index).position.distance_to(positions[index]) > 0.001:
			push_error("Physics continued moving while paused")
			quit(1)
			return
	var reset_count: int = demo.model.Physics.ResetCount
	demo.transport.Seek(7)
	if absf(demo.transport.CurrentTime - 7) > 0.001 or demo.model.Physics.ResetCount <= reset_count:
		push_error("Seeking did not reset physics at the target pose")
		quit(1)
		return
	demo.transport.Play()
	await create_timer(1.0).timeout
	var corrected_audio: float = demo.audio.get_playback_position() + AudioServer.get_time_since_last_mix() - AudioServer.get_output_latency()
	if absf(demo.transport.CurrentTime - corrected_audio) > 0.15 or not demo.audio.playing:
		push_error("Animation/audio clocks diverged: %.3f vs %.3f" % [demo.transport.CurrentTime, corrected_audio])
		quit(1)
		return
	print("XIN_AUDIO_SYNC_OK error=%.4f" % absf(demo.transport.CurrentTime - corrected_audio))
	demo.transport.Stop()
	if demo.transport.CurrentTime != 0 or demo.audio.playing:
		push_error("Stop did not reset animation and audio")
		quit(1)
		return
	demo.transport.Play()
	var previous := 0.0
	var loops := 0
	var elapsed := 0.0
	while loops < 2 and elapsed < 50:
		await process_frame
		elapsed += root.get_process_delta_time()
		if not _check_bodies(demo):
			demo.transport.Stop()
			quit(1)
			return
		var current: float = demo.transport.CurrentTime
		if current < previous - 1:
			loops += 1
			print("XIN_LOOP_OK count=%d resets=%d" % [loops, demo.model.Physics.ResetCount])
		previous = current
	demo.transport.Stop()
	if loops != 2:
		push_error("Audio/animation did not complete two loops")
		quit(1)
		return
	print("XIN_LIFECYCLE_OK pause seek stop audio_sync loops=2 physics_bodies=%d" % positions.size())
	# Let the audio mixer retire stopped playback instances before exiting
	# the test process. This also exercises the Bullet world's _ExitTree cleanup.
	demo.queue_free()
	await process_frame
	await create_timer(0.1).timeout
	quit(0)
