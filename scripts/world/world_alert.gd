class_name WorldAlert
extends RefCounted
## The local alert level of the open world, shown by the HUD and set by the encounter controller.
## Holds the C# NeoKyotoWorld.AlertState enum so it can be shared without the world scene.

enum State { NONE, SUSPICION, SEARCH, PURSUIT }
