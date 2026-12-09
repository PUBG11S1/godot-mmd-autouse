extends RefCounted

# Explicit opt-in for the user's Xin model, never applied by the PMX importer.
static func apply(model: Node) -> Dictionary:
	if model.is_inside_tree():
		push_error("Apply Xin physics profile before adding the model to the scene")
		return {"applied": false}
	var physics: Node = model.get_node("MmdPhysics")
	var skeleton: Skeleton3D = model.get_node("Skeleton3D")
	var source: Resource = physics.Definition
	if source.Bodies.size() != 686 or source.Joints.size() != 947 or skeleton.find_bone("DressE_3_2") < 0 or skeleton.find_bone("Tail_20") < 0:
		push_error("Xin profile does not match this model; original definition retained")
		return {"applied": false}
	var adjusted: Resource = source.duplicate(true)
	var filtered := 0
	var masses := 0
	var normalized := 0
	for body in adjusted.Bodies:
		# Keep contacts with the primary body/legs. Avoid mutually overlapping
		# decorations driving the garment, hair and accessories into each other.
		if body.group != 0:
			var mask: int = body.mask & 1
			if mask != body.mask: filtered += 1
			body.mask = mask
		# Source tail masses span roughly 0.1..299.7. Bound that ratio without
		# turning any dynamic body into an animation-following/static body.
		if String(body.name).begins_with("Tail_"):
			var mass := clampf(body.mass, 0.1, 3.0)
			if not is_equal_approx(mass, body.mass): masses += 1
			body.mass = mass
	# MMD's mixed-mode child of a dynamic parent follows the parent's physical
	# translation instead of being teleported back to the animation each step.
	for joint in adjusted.Joints:
		var a: Dictionary = adjusted.Bodies[joint.body_a]
		var b: Dictionary = adjusted.Bodies[joint.body_b]
		if a.mode != 0 and b.mode == 2 and a.bone >= 0 and b.bone >= 0 and skeleton.get_bone_parent(b.bone) == a.bone:
			b.mode = 1
			normalized += 1
	adjusted.set_meta("mmd_transport_physics", true)
	adjusted.set_meta("mmd_physics_hz", 65)
	adjusted.set_meta("mmd_profile", "xin-stable-v1")
	physics.Definition = adjusted
	return {"applied": true, "filtered": filtered, "conditioned_masses": masses, "normalized_hybrid": normalized}
