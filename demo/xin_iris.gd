extends Node3D

var model: Node3D
var transport: Node
var audio: AudioStreamPlayer
var camera: Camera3D
var time_label: Label
var seek_bar: HSlider
var physics_toggle: CheckButton
var duration: float = 15.4666667
var camera_distance: float = 5.0
var orbit: float = 0.0
var initializing := true
var stable_physics := false

func _ready() -> void:
	_setup_stage()
	var packed: PackedScene = load("res://demo/assets/xin/心.pmx")
	if packed == null:
		push_error("Xin PMX was not imported. Open the project in Godot .NET and wait for import.")
		return
	model = packed.instantiate()
	model.name = "Xin"
	model.Motion = load("res://demo/assets/iris/IRIS OUT.vmd")
	if not OS.get_cmdline_user_args().has("--original-physics"):
		var report: Dictionary = load("res://demo/xin_physics_profile.gd").apply(model)
		stable_physics = report.applied
		print("XIN_STABLE_PROFILE %s" % report)
	if OS.get_cmdline_user_args().has("--no-springs"):
		model.get_node("MmdPhysics").EnableSprings = false
	add_child(model)
	audio = AudioStreamPlayer.new()
	audio.name = "Music"
	audio.stream = load("res://demo/assets/iris/IRIS OUT.wav")
	audio.volume_db = -8.0
	add_child(audio)
	var script: Script = load("res://addons/godot_mmd/runtime/MmdPlaybackController.cs")
	transport = script.new()
	transport.name = "Playback"
	transport.Models = [model]
	transport.AudioPlayer = audio
	transport.Loop = true
	add_child(transport)
	duration = maxf(model.Motion.Duration, audio.stream.get_length())
	_setup_ui()
	if not stable_physics:
		model.ApplyAnimationAt(0)
		model.Physics.ResetPhysics()
	# Compile/draw the first frame and settle the authored PMX bodies before audio
	# starts. Do not reset them a second time after warm-up.
	await get_tree().process_frame
	if DisplayServer.get_name() != "headless": await RenderingServer.frame_post_draw
	if not stable_physics:
		for frame in range(int(model.Physics.WarmupSeconds * Engine.physics_ticks_per_second)):
			await get_tree().physics_frame
	initializing = false
	seek_bar.editable = true
	physics_toggle.disabled = false
	transport.Play()
	print("XIN_IRIS_READY bones=%d bodies=%d joints=%d duration=%.3f" % [model.Skeleton.get_bone_count(), model.Physics.BodyCount, model.Physics.JointCount, duration])

func _setup_stage() -> void:
	var env := Environment.new()
	env.background_mode = Environment.BG_COLOR
	env.background_color = Color("111928")
	env.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	env.ambient_light_color = Color("c9d5ee")
	env.ambient_light_energy = 0.3
	env.tonemap_mode = Environment.TONE_MAPPER_LINEAR
	var world := WorldEnvironment.new()
	world.environment = env
	add_child(world)
	var key := DirectionalLight3D.new()
	key.rotation_degrees = Vector3(-35, -25, 0)
	key.light_color = Color("fff0e2")
	key.light_energy = 0.55
	key.shadow_enabled = true
	add_child(key)
	var fill := DirectionalLight3D.new()
	fill.rotation_degrees = Vector3(-20, 145, 0)
	fill.light_color = Color("90b9ff")
	fill.light_energy = 0.12
	add_child(fill)
	var floor_mesh := MeshInstance3D.new()
	var plane := PlaneMesh.new()
	plane.size = Vector2(200, 200)
	floor_mesh.mesh = plane
	floor_mesh.position.y = -0.01
	var material := StandardMaterial3D.new()
	material.albedo_color = Color("222c40")
	material.roughness = 0.8
	floor_mesh.material_override = material
	add_child(floor_mesh)
	var platform := MeshInstance3D.new()
	var disk := CylinderMesh.new()
	disk.top_radius = 1.8
	disk.bottom_radius = 1.8
	disk.height = 0.02
	platform.mesh = disk
	platform.position.y = -0.005
	var platform_material := StandardMaterial3D.new()
	platform_material.albedo_color = Color("364865")
	platform_material.roughness = 0.7
	platform.material_override = platform_material
	add_child(platform)
	camera = Camera3D.new()
	camera.name = "PreviewCamera"
	camera.fov = 35
	camera.near = 0.05
	camera.far = 100
	add_child(camera)
	camera.current = true
	_update_camera()

func _setup_ui() -> void:
	var canvas := CanvasLayer.new()
	canvas.name = "Controls"
	add_child(canvas)
	var panel := PanelContainer.new()
	panel.position = Vector2(20, 20)
	panel.custom_minimum_size = Vector2(330, 0)
	canvas.add_child(panel)
	var margin := MarginContainer.new()
	for side in ["left", "right", "top", "bottom"]:
		margin.add_theme_constant_override("margin_" + side, 16)
	panel.add_child(margin)
	var rows := VBoxContainer.new()
	rows.add_theme_constant_override("separation", 10)
	margin.add_child(rows)
	var title := Label.new()
	title.text = "心 · IRIS OUT"
	title.add_theme_font_size_override("font_size", 26)
	rows.add_child(title)
	var subtitle := Label.new()
	subtitle.text = "Godot MMD / 稳定物理预览" if stable_physics else "Godot MMD / 原始物理参数"
	rows.add_child(subtitle)
	time_label = Label.new()
	rows.add_child(time_label)
	seek_bar = HSlider.new()
	seek_bar.max_value = duration
	seek_bar.step = 1.0 / 30.0
	seek_bar.editable = false
	seek_bar.value_changed.connect(func(value: float):
		# Reconstruct physics once on mouse release, not for every drag event.
		if not stable_physics or not Input.is_mouse_button_pressed(MOUSE_BUTTON_LEFT):
			transport.Seek(minf(value, duration - 0.001)))
	if stable_physics:
		seek_bar.drag_ended.connect(func(changed: bool):
			var target := minf(seek_bar.value, duration - 0.001)
			if changed and absf(transport.CurrentTime - target) > 0.0001: transport.Seek(target))
	rows.add_child(seek_bar)
	var buttons := HBoxContainer.new()
	rows.add_child(buttons)
	for item in [["播放", "Play"], ["暂停", "Pause"], ["重播", "Stop"]]:
		var button := Button.new()
		button.text = item[0]
		var method: String = item[1]
		button.pressed.connect(func():
			if initializing: return
			transport.call(method)
			if method == "Stop": transport.Play())
		buttons.add_child(button)
	physics_toggle = CheckButton.new()
	physics_toggle.text = "头发 / 服饰物理"
	physics_toggle.button_pressed = true
	physics_toggle.disabled = true
	physics_toggle.toggled.connect(func(enabled: bool):
		model.Physics.Enabled = enabled
		if enabled:
			if stable_physics: transport.Seek(transport.CurrentTime)
			else: model.Physics.ResetPhysics())
	rows.add_child(physics_toggle)
	var tips := Label.new()
	tips.text = "空格：播放 / 暂停\n← →：前后 1 秒    R：重播\n鼠标右键拖动：环绕    滚轮：远近"
	rows.add_child(tips)
	var credits := Label.new()
	credits.text = "模型：鸣潮 / 白泽\n动作：Pronxy_迫奈熏"
	rows.add_child(credits)

func _process(_delta: float) -> void:
	if transport == null or time_label == null: return
	if initializing:
		time_label.text = "正在预热物理…"
		return
	time_label.text = "%.2f / %.2f 秒 · %d FPS" % [transport.CurrentTime, duration, Engine.get_frames_per_second()]
	if not seek_bar.has_focus(): seek_bar.set_value_no_signal(transport.CurrentTime)

func _unhandled_input(event: InputEvent) -> void:
	if transport == null or initializing: return
	if event is InputEventKey and event.pressed and not event.echo:
		match event.keycode:
			KEY_SPACE:
				if transport.Playing: transport.Pause()
				else: transport.Play()
			KEY_R:
				transport.Stop()
				transport.Play()
			KEY_LEFT: transport.Seek(maxf(0, transport.CurrentTime - 1))
			KEY_RIGHT: transport.Seek(minf(duration - 0.01, transport.CurrentTime + 1))
	if event is InputEventMouseMotion and Input.is_mouse_button_pressed(MOUSE_BUTTON_RIGHT):
		orbit -= event.relative.x * 0.005
		_update_camera()
	if event is InputEventMouseButton and event.pressed:
		if event.button_index == MOUSE_BUTTON_WHEEL_UP: camera_distance = maxf(2.5, camera_distance - 0.25)
		if event.button_index == MOUSE_BUTTON_WHEEL_DOWN: camera_distance = minf(10, camera_distance + 0.25)
		_update_camera()

func _update_camera() -> void:
	camera.position = Vector3(sin(orbit) * camera_distance, 1.25, cos(orbit) * camera_distance)
	camera.look_at(Vector3(0, 1.15, 0), Vector3.UP)
