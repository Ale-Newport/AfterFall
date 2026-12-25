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

## Light in rooms
A room is lit by what its plan has in it. `RoomLight` (Domain/World/RoomLight.cs) works out two maps for each storey, 128 cells a side: **daylight**, from the sky each cell sees through the windows and glazed doors plus what the walls pass on, and **lamplight**, from the ceiling lamps `RoomLight.Lamps` hangs. A cell only takes light it can see: an inner wall stops it and a doorway lets it through. Each cell keeps a strength and the side the light comes from.

`RoomLighting` (Presentation) keeps the maps of the four nearest buildings, three storeys each, in one texture array. They are worked out on a worker once per plan and storey, and the daylight again when a window is drawn, boarded up or freed (`WindowChanged`; the old light stays until then); a few times a second it is decided which are needed, and nothing is searched for per frame. The shaders of surfaces, blood and people (`AfterfallRooms.hlsl`) read them **in place of the sky's ambient light** wherever a point is inside a building; they also take off what the shadows of the sun or the moon let through outdoors (an eighth of the sun at noon, most of it in a storm), but no more than the clouds' cookie leaves of it. The outer 12 cm of an outside wall, with the reveals of its windows, keep the sky's light. Lamps burn where the window is lit from the street (`CityLights.RoomLit`) and go out with the mains, lens and light together. Blood on the floor reads the same maps. People have a shader of their own, `Afterfall/Character`: URP's lit shading with the room's light worked out for every pixel, as on the wall behind them. (They used to get it as a light probe, which cannot take light away exactly and left blue patches on white shirts.) Nothing drawn with these shaders may be given a light probe of its own. The exposure opens by up to 2 stops in a dark room (`SkyRig.Adaptation`), for the storey the camera is on, up to its ceiling. While a lift gets another storey ready, the old one keeps its light and the new ones are worked out beside it (`LitStoreys`), so both are lit when the survivor steps out; the doors stay shut until the light is ready. Rooms without a window by day and without a lamp by night stay dark: bring a light. Buildings that are not made from a plan keep the open air's ambient light.

## Lobbies
On the newest coast (`|5c` plans) `FurnishLobby` furnishes the public ground floor of hotels and office towers after everything else of the building: a reception desk before its pigeonholes with drawers and a cupboard to search behind it, lounges and writing tables between pillars, planters under the front windows, a board that says who is on which floor, and a bench, a plant and a notice board across from the lift. It draws from its own stream and its pieces come last in the plan, because furniture is saved by its number there. What only stands in the way (pillars, planters) has a `PlanDecor.TryBody` but no `TryVolume`, so it blocks a person without offering anything.

## Shop windows
Behind a glazed shopfront the real windows are as wide as the glass seen from the street (`BuildingPlans.DisplayWidth`, 3.1 m, with posts where the front has them). Where a door, a corner or an inner wall is too near, the window stays 1.6 m wide and the front keeps painted glass beside it. `Shopfront.Panes` gives way to them when the ground floor is built.

## Windows that change
- **State.** `WorldState.Windows` holds only windows somebody has changed, by key: the plan, the floor, the side and the place along it in decimetres (`PlanWindows`), so a key stays the same whatever order a plan lists its walls in. A `WindowState` has broken, cleared, open, drawn, the latch, what is left of the glass (50) and of the planks (100 each, as on a door). A window that has none is as its plan drew it, and three in ten are latched, fixed by the key.
- **What is done** (`GameSession.Windows.cs`, numbers in `WindowRules`). Easing one open takes 1.5 s and is heard 2 m away; from outside only one that is not latched. Breaking the glass is heard 20 m away and cuts a bare hand 35 times in 100. Picking the splinters out takes 3 s; a climb over splinters cuts 25 times in 100. Planks follow the rules for doors: a plank, two nails and a hammer, 2.5 s each, up to four; a crowbar or a hammer takes them off. Shop windows and tall ones do not open, only break. A steel shutter cannot be passed or worked at. A pane of the ground floor knocked in from outside sets off the alarm of a building that has one.
- **Climbing** needs a window that is open or broken, no planks, room to stand on the other side, and at most 2.6 m down from the sill. From higher up it is refused with the reason, unless a car, a crate or something else to stand on is under it.
- **Drawing.** An untouched window stays in the batch of its floor. `WindowPane` sits on the collider of each one; when its state changes its vertices in the batch are folded away at once, a window of its own takes its place (`PlanBuilder.BuildWindow`), and the floor is made again without it in the background, as when furniture is taken apart.
- **Light and sight.** Drawn curtains let a sixth of a window's daylight in and each plank takes a quarter of it (`WindowRules.Light`); the maps of that storey are worked out again, and the old ones stay on show until then. Clear glass stops nobody's sight (`GlassSight`); drawn curtains, a lowered blind, a shutter and three planks do (`WindowMap.Hidden`). Behind a sill a crouching survivor is not seen.
- **Home.** The journal and the map can mark the building the survivor is in as home (`Safehouse`): one half of a pair of houses counts on its own. What they say of its street doors and ground floor windows is what the survivor saw when last there. Nothing else in the game goes by it.

## Navigation and the camera
Doorways are at least 1.6 m wide and stairs at most 35°, so the baked NavMesh connects every room and floor; roofs and ceilings are marked Not Walkable. Indoors the third-person camera's obstacle avoidance (Cinemachine `AvoidObstacles` against terrain, structures and props, 0.25 m radius) pulls it in front of walls and under ceilings, so the survivor stays in view in small rooms and on stairs.

## Not done yet
Basements, balconies, fire escapes, irregular (non-rectangular) rooms, furniture footprints in the checks (furniture is checked by its position, not its size), and cutting away the floors above the survivor for a higher camera.

## Village cottages and urban homes

The same rural house shell now contains a living room, a kitchen and a bedroom with physical partitions. Kesselmouth residences have glazed windows and a pitched roof shared with their distant shell. [Room layout and inventory compatibility](world/INTERIOR_GENERATION.md)
