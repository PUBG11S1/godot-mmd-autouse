extends SceneTree

func _initialize() -> void:
	var packed: PackedScene = load("res://tests/fixtures/basic_import.pmx")
	var model: Node = packed.instantiate()
	model.Motion = load("res://tests/fixtures/model_motion_import.vmd")
	root.add_child(model)
	await process_frame
	if not model.ApplyAt(0.5):
		push_error("Model VMD could not be applied")
		quit(1)
		return
	# The parser fixture deliberately contains a self-joint (body 0 -> body 0).
	# It is valid to parse but unsafe to instantiate in a physics world.
	if model.Physics == null or model.Physics.BodyCount != 1 or model.Physics.JointCount != 0:
		push_error("PMX physics was not created: physics=%s bodies=%s joints=%s children=%s" % [model.Physics, -1 if model.Physics == null else model.Physics.BodyCount, -1 if model.Physics == null else model.Physics.JointCount, model.get_children()])
		quit(1)
		return

	var camera_script: Script = load("res://addons/godot_mmd/runtime/MmdCamera.cs")
	var camera: Camera3D = camera_script.new()
	camera.Motion = load("res://tests/fixtures/camera_motion_import.vmd")
	root.add_child(camera)
	if not camera.ApplyAt(1.0):
		push_error("Camera VMD could not be applied")
		quit(1)
		return

	var playback_script: Script = load("res://addons/godot_mmd/runtime/MmdPlaybackController.cs")
	var playback: Node = playback_script.new()
	playback.Models = [model]
	playback.Camera = camera
	root.add_child(playback)
	playback.Play()
	playback.Seek(0.5)
	playback.Pause()
	playback.Stop()
	if playback.CurrentTime != 0.0:
		push_error("Playback transport did not stop at zero")
		quit(1)
		return

	print("GODOT_MMD_RUNTIME_OK bodies=%d joints=%d" % [model.Physics.BodyCount, model.Physics.JointCount])
	quit(0)
