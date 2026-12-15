# Interiors

Every building the world generates is a `BuildingPlan` (Domain/World/BuildingPlan.cs): floors, walls with door and window openings, stairs and the slab holes they rise through, rails, named rooms with floor finishes, interactive fixtures (doors, containers, beds, stoves, workbenches) and decoration. The world generator turns fixtures into structures and the presentation builds walls, slabs and stairs from the same plan, so what is drawn and what is simulated agree.

## Kinds of building
| Kind | Where | Layout |
|---|---|---|
| Millbrook, Ashford and Eastgate Apartments | Valley and region | Stair hall; corner shop and storage room; two flats (living room, bedroom, bathroom; a study on the top floor), locked doors with their keys in the building |
| Kesselmouth city blocks (`cb|…`): terraces, semis, mid-rises, towers, hotels, offices, warehouses, churches | Basin city | Houses with a hall, front room, kitchen-diner and upstairs bedrooms and bathroom; flats off a spine corridor; hotel rooms; office units; lobbies, shops and cafés on the ground floor; a lift from five floors |
| Blocks of flats (`flats|…`, 3–6 floors) and supermarkets | Basin city | Flats per floor around a stair core; a sales floor, storeroom and manager's office |
| Railway stations | Basin rail lines | Ticket hall, ticket office and kiosk beside a platform |

Room names are shown to the player (`BuildingPlan.RoomAt`), and furniture is chosen per room: beds and wardrobes in bedrooms, toilets, baths and cabinets in bathrooms, stoves, fridges and counters in kitchens, desks in offices and studies, sofas and tables in living rooms, shelves and fridges in shops.

## Room graph and architectural checks
`BuildingPlanValidator` (Domain/World/BuildingPlanValidator.cs) treats a plan as a **room graph**: rooms are nodes, and they are linked through a door opening (the rooms either side of it, or the street for a front door), a flight of stairs (the room at its foot to the room where it arrives), or an open-plan gap (two rooms touching along at least 0.9 m that no wall closes). `Check(plan)` returns every problem as a sentence:

- every room can be reached from the street;
- rooms are at least 1.2 m across and 2.5 m², and do not overlap;
- every doorway is at least 1.6 m wide (NavMesh agents and the survivor with a pack pass), lies within its wall, does not overlap another opening, and windows are only in outer walls;
- every door fixture hangs in a doorway;
- every piece of furniture stands in a room, out of every doorway and the clear floor either side of it (0.85 m), and off every stair flight (rugs, pictures and the lift are exempt);
- bedrooms have a bed, bathrooms a toilet, kitchens somewhere to cook or keep food;
- every flight rises through a hole in the floor above, is gentler than 35° and at least 1.4 m wide, and stays inside the building.

`InteriorTests` runs the checks on the three apartment blocks, a supermarket, blocks of flats of every height, every city building in eight basin chunks and the first three stations: 975 buildings of 11 kinds and about 74 000 rooms pass with no problem. The test also checks the apartments' graph (front door → stair hall → stairs → the top flat's bathroom, no open-plan links in a walled building) and that the checks catch a bricked-up doorway (an unreachable bathroom and a door left outside any doorway) and a sofa standing in the entrance.

## Navigation and the camera
Doorways are at least 1.6 m wide and stairs at most 35°, so the baked NavMesh connects every room and floor; roofs and ceilings are marked Not Walkable. Indoors the third-person camera's obstacle avoidance (Cinemachine `AvoidObstacles` against terrain, structures and props, 0.25 m radius) pulls it in front of walls and under ceilings, so the survivor stays in view in small rooms and on stairs.

## Not done yet
Basements, balconies, fire escapes, irregular (non-rectangular) rooms, furniture footprints in the checks (furniture is checked by its position, not its size), and cutting away the floors above the survivor for a higher camera.

## Village cottages and urban homes

The same rural house shell now contains a living room, a kitchen and a bedroom with physical partitions. Kesselmouth residences have glazed windows and a pitched roof shared with their distant shell. [Room layout and inventory compatibility](world/INTERIOR_GENERATION.md)
