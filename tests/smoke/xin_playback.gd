extends SceneTree

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var scene: PackedScene = load("res://demo/xin_iris.tscn")
	var demo: Node = scene.instantiate()
	root.add_child(demo)
	await process_frame
	if demo.model.Physics.BodyCount != 686 or demo.model.Physics.JointCount != 947:
		push_error("Full PMX physics was not initialized")
		quit(1)
		return
	var captures := [0.5, 3.0, 7.0, 12.0, 15.0]
	var captured := 0
	var elapsed := 0.0
	var physics_difference := 0.0
	var movement := 0.0
	var worst_body_distance := 0.0
	var skeleton: Skeleton3D = demo.model.Skeleton
	var head := skeleton.find_bone("頭")
	var last_head := skeleton.get_bone_global_pose(head).origin
	while captured < captures.size() and elapsed < 40.0:
		await process_frame
		elapsed += root.get_process_delta_time()
		var position := skeleton.get_bone_global_pose(head).origin
		movement += position.distance_to(last_head)
		last_head = position
		if not position.is_finite():
			push_error("Non-finite skeleton pose")
			quit(1)
			return
		for child in demo.model.Physics.get_children():
			if child is Node3D and String(child.name).begins_with("Body_"):
				worst_body_distance = maxf(worst_body_distance, child.position.length())
				if not child.position.is_finite() or child.position.length() > 10:
					push_error("Unstable PMX body at %.3f: %s radius=%.3f" % [demo.transport.CurrentTime, child.name, child.position.length()])
					quit(1)
					return
		if demo.transport.CurrentTime >= captures[captured]:
			# Compare the simulated tail against animation-only at the same time;
			# frozen/fake physics must not satisfy this full-model playback gate.
			var tail := skeleton.find_bone("Tail_13")
			demo.model.ApplyAnimationAt(demo.transport.CurrentTime)
			var animated_tail := skeleton.get_bone_global_pose(tail).origin
			demo.model.Physics.ApplyToSkeleton()
			physics_difference = maxf(physics_difference, animated_tail.distance_to(skeleton.get_bone_global_pose(tail).origin))
			if DisplayServer.get_name() != "headless":
				await RenderingServer.frame_post_draw
				var image := root.get_texture().get_image()
				image.save_png("res://demo/evidence/xin_%02d.png" % captured)
			print("XIN_CAPTURE t=%.3f head=%s fps=%d" % [demo.transport.CurrentTime, position, Engine.get_frames_per_second()])
			captured += 1
	if captured != captures.size() or movement < 0.2 or worst_body_distance > 5 or physics_difference < 0.01:
		push_error("Playback validation failed: captures=%d movement=%.3f body_radius=%.3f" % [captured, movement, worst_body_distance])
		quit(1)
		return
	print("XIN_PLAYBACK_OK captures=%d movement=%.3f max_body_radius=%.3f physical_tail_delta=%.3f" % [captured, movement, worst_body_distance, physics_difference])
	demo.transport.Stop()
	quit(0)
