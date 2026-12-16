# Interior generation

City interiors use the existing placed plan, including floor-relative room bounds, wall openings, fixtures and stable inventory keys. A close floor builds in slices and instantiates only the fittings needed nearby. The living-room reference now uses separately shaped sofa cushions, and the kitchen counters have visible cabinet details. Transparent panes show the building across the street while retaining the window collision.

An 8 × 6 m legacy cottage now has an open living and entrance area in front, a kitchen behind the west partition, and a bedroom behind the east partition. Doorway spans exceed 1.6 m. Render geometry and collision come from the same measured divider spans. A bed fits beside the existing wardrobe position. Kitchen cupboards, refrigerator, wardrobe or toolbox retain their original inventory identities.

The cottage bed is static furniture. The city's multi-storey houses use their original stairs, fixture-backed storage and doors. The domain room-graph counts in the survey cover BuildingPlan structures, so they exclude these simpler cottage partitions. [House before](../media/reconstruction/home-before.jpg) · [House after](../media/reconstruction/home-after.jpg) · [Gameplay and persistence](../INTERIORS.md)

The basin player tour found complete NavMesh paths from the Millbrook cottage living room to both the kitchen and bedroom. [Cottage gameplay capture](../media/reconstruction/cottage.jpg) · [City frontage](../media/reconstruction/frontage.jpg)

At 5–7 Lantern Avenue, the packaged player walked between the street entrances, opened both doors independently, and found a complete NavMesh route up each dwelling's own staircase. The garden paths use separate slabs from the two front steps. [Cedar Rise gameplay capture](../media/reconstruction/cedar-rise.jpg)

## Street access and furnishing inspection

PlanDecor.TryVolume owns the local dimensions of twenty solid decoration types formerly declared in PlanBuilder. The Unity collider and the offline floor viewer use these values. A ring in the viewer marks a candidate standing point 50 cm ahead of the front edge. Rings do not certify clearance. Orange points are keyed structures. A decorative oven or a medical bed does not implement additional gameplay beyond the linked definition. Public programmes use the existing storage, rest and door rules. The household simulation, occupied area solver for all fixtures and appliance interactions remain partial.

## Moving loose storage

Containers from suite schedules can expose **Slide left** and **Slide right** in the inventory window. Empty and unlock a supply crate, chest of drawers or locker first. Stand in the same room within 2.5 m. Each move translates 0.65 m along the face, preserves yaw, verifies the room corners and a 0.8 m approach strip, and checks nearby doors and fixtures. The Unity caller checks the swept box before moving the view and marking the local navigation region dirty.

SlideStorage preserves the inventory owner and entity key. It updates StructureGrid and the mutable position. The immutable floor plan retains the original position. A touched floor stays seeded after deactivation. Basin_BaggageRoom_PreservesMovedDamagedStorageAndDoorAcrossReentry tests a blocked move, an accepted move, a 17-point health change, an opened door, eviction, save and reload. This test supplies the collision query and injects damage. Other placed furniture, loose dressing and built-in retail shelves keep their existing interaction rules.
