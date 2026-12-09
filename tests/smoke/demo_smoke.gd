extends SceneTree

func _initialize() -> void:
	var packed: PackedScene = load("res://demo/main.tscn")
	if packed == null:
		push_error("Demo scene could not be loaded")
		quit(1)
		return
	var demo: Node = packed.instantiate()
	root.add_child(demo)
	await process_frame
	if demo.get_node_or_null("Playback") == null or demo.get_node_or_null("Ui/Panel") == null:
		push_error("Demo scene is incomplete")
		quit(1)
		return
	print("GODOT_MMD_DEMO_OK")
	quit(0)
