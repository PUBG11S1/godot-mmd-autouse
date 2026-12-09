extends Node3D

@onready var playback: Node = $Playback
@onready var audio: AudioStreamPlayer = $Audio
@onready var mmd_camera: Camera3D = $MmdCamera
@onready var model_slot: Node3D = $ModelSlot
@onready var time_label: Label = $Ui/Panel/Margin/Rows/Time

func _ready() -> void:
	playback.AudioPlayer = audio
	playback.Camera = mmd_camera
	var models: Array = []
	for child in model_slot.get_children():
		if child.has_method("ApplyAt"):
			models.append(child)
	playback.Models = models
	$Ui/Panel/Margin/Rows/Controls/Play.pressed.connect(playback.Play)
	$Ui/Panel/Margin/Rows/Controls/Pause.pressed.connect(playback.Pause)
	$Ui/Panel/Margin/Rows/Controls/Stop.pressed.connect(playback.Stop)
	$Ui/Panel/Margin/Rows/Seek.value_changed.connect(playback.Seek)

func _process(_delta: float) -> void:
	time_label.text = "时间：%.3f 秒    模型：%d" % [playback.CurrentTime, playback.Models.size()]

