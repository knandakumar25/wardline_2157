class_name PalaceOperative
extends CyberShogun
## Player controller for the code-built missions ([CodeLevel]): CyberShogun's combat and gravity,
## drawn by its own AnimatedSprite2D from the operative's SpriteCook atlas through
## [OperativeVisuals]. Operatives whose atlas is not made yet stay invisible (an intentional gap).


## Enlarges the body and sets the mission hurtbox and attack reach without changing operative stats.
func _ready() -> void:
	super._ready()
	external_respawn = true
	scale = Vector2.ONE * 1.35
	var body: CollisionShape2D = get_node("CollisionShape2D")
	var body_shape := RectangleShape2D.new()
	body_shape.size = Vector2(40, 94)
	body.shape = body_shape
	body.position = Vector2(0, -13)
	var attack: Area2D = get_node("AttackArea")
	attack.collision_mask = 2
	var attack_shape := RectangleShape2D.new()
	attack_shape.size = Vector2(86, 86)
	attack.get_node("CollisionShape2D").shape = attack_shape
	var aura: Node = get_node_or_null("OperativeAuraLight")
	if aura != null:
		aura.hide()
	get_node("JumpSound").volume_db = -18
