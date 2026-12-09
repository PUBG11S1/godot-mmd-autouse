@tool
extends SceneTree

const HOME_MENU := "godot-mmd-autouse — paper朱的B站主页"

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	if not Engine.is_editor_hint():
		push_error("Run this smoke test with --editor.")
		quit(1)
		return
	for frame in range(10):
		await process_frame
	while EditorInterface.get_resource_filesystem().is_scanning():
		await process_frame
	var was_enabled := EditorInterface.is_plugin_enabled("godot_mmd")
	if not was_enabled:
		EditorInterface.set_plugin_enabled("godot_mmd", true)
	await process_frame
	var failure := ""
	if _count_home_entries(EditorInterface.get_base_control()) != 1:
		failure = "Expected exactly one paper朱 homepage menu while enabled."
	EditorInterface.set_plugin_enabled("godot_mmd", false)
	await process_frame
	if _count_home_entries(EditorInterface.get_base_control()) != 0:
		failure = "Homepage menu must be removed when the plugin is disabled."
	EditorInterface.set_plugin_enabled("godot_mmd", true)
	await process_frame
	if _count_home_entries(EditorInterface.get_base_control()) != 1:
		failure = "Re-enabling the plugin must register one homepage menu, without duplicates."
	if not was_enabled:
		EditorInterface.set_plugin_enabled("godot_mmd", false)
	await process_frame
	if not failure.is_empty():
		push_error(failure)
		quit(1)
		return
	print("EDITOR_BRANDING_OK enabled=1 disabled=0 reenabled=1")
	quit(0)

func _count_home_entries(node: Node) -> int:
	var count := 0
	if node is PopupMenu:
		for index in range(node.item_count):
			if node.get_item_text(index) == HOME_MENU:
				count += 1
	for child in node.get_children(true):
		count += _count_home_entries(child)
	return count
