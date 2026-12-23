class_name CampaignProjectile
extends Area2D
## Base of the boss-owned projectiles that the player can reflect (C# had the interface
## ICampaignProjectile; GDScript has no interfaces, so this base class plays that part). Its lifetime
## ends when the arena attempt is abandoned.


## Redirects the existing projectile back at its owner rather than applying an instant hitscan counter.
func reflect() -> void:
	pass


## Disables processing immediately and defers safe deletion.
func cancel() -> void:
	pass
