extends SceneTree

func _initialize() -> void:
	var expected := {
		"res://addons/godot_mmd/runtime/MmdModel.cs": "MmdModel",
		"res://addons/godot_mmd/runtime/MmdCamera.cs": "MmdCamera",
		"res://addons/godot_mmd/runtime/MmdPlaybackController.cs": "MmdPlaybackController",
		"res://addons/godot_mmd/runtime/MmdPhysicsController.cs": "MmdPhysicsController",
	}
	var missing: Array[String] = []
	for script_path in expected:
		var script_resource := load(script_path)
		if script_resource == null:
			missing.append(expected[script_path])
			continue
		var instance: Object = script_resource.new()
		if instance == null:
			missing.append(expected[script_path])
		elif instance is Node:
			instance.free()
	if not missing.is_empty():
		push_error("Missing Godot MMD classes: %s" % [missing])
		quit(1)
		return
	print("GODOT_MMD_SMOKE_OK classes=%d" % expected.size())
	quit(0)
