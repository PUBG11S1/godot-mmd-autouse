extends SceneTree

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	if not ResourceLoader.exists("res://demo/xin_physics_profile.gd"):
		push_error("Xin model-specific stable physics profile is missing")
		quit(1)
		return
	var model: Node = load("res://demo/assets/xin/心.pmx").instantiate()
	var physics: Node = model.get_node("MmdPhysics")
	var original: Resource = physics.Definition
	var original_masks: Array[int] = []
	var original_masses: Array[float] = []
	for body in original.Bodies:
		original_masks.append(body.mask)
		original_masses.append(body.mass)
	var report: Dictionary = load("res://demo/xin_physics_profile.gd").apply(model)
	if not report.applied or physics.Definition == original or physics.Definition.Bodies.size() != 686 or physics.Definition.Joints.size() != 947:
		push_error("Profile must copy the definition without removing physics bodies/joints")
		quit(1)
		return
	for i in range(original.Bodies.size()):
		if original.Bodies[i].mask != original_masks[i] or original.Bodies[i].mass != original_masses[i]:
			push_error("Profile mutated the imported original definition")
			quit(1)
			return
		var body: Dictionary = physics.Definition.Bodies[i]
		if body.group == 13 and body.mode == 1 and (body.mask & 1) == 0:
			push_error("The stable garment must still collide with the legs/body")
			quit(1)
			return
		if String(body.name).begins_with("Tail_") and (body.mass > 3.0 or body.mass <= 0):
			push_error("Tail chain mass conditioning was not applied")
			quit(1)
			return
	model.free()
	print("XIN_PROFILE_OK copied=true bodies=686 joints=947 body_contact=true")
	quit(0)
