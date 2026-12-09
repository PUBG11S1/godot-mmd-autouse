extends SceneTree

func _initialize() -> void:
	var model := load("res://tests/fixtures/basic_import.pmx")
	var model_motion := load("res://tests/fixtures/model_motion_import.vmd")
	var camera_motion := load("res://tests/fixtures/camera_motion_import.vmd")
	if not model is PackedScene:
		push_error("PMX did not import as PackedScene: %s" % [model])
		quit(1)
		return
	if model_motion == null or model_motion.get_script() == null:
		push_error("Model VMD did not import as MmdMotion")
		quit(1)
		return
	if camera_motion == null or camera_motion.get_script() == null:
		push_error("Camera VMD did not import as MmdCameraMotion")
		quit(1)
		return
	var instance: Node = model.instantiate()
	if instance == null or instance.get_node_or_null("Skeleton3D") == null:
		push_error("Imported PMX scene has no Skeleton3D")
		quit(1)
		return
	instance.free()
	print("GODOT_MMD_IMPORT_OK")
	quit(0)
