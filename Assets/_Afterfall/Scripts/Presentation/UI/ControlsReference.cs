using System.Collections.Generic;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    /// <summary>
    /// The controls reference shown by F1 (help) and F6 → Controls: every function with the key it is bound
    /// to right now (read from <see cref="GameInput"/>, so rebinding in Settings shows here at once), how to
    /// use it, and whether it needs Creative or developer tools. docs/CONTROLS.md is the same table.
    /// </summary>
    public static class ControlsReference
    {
        /// <summary>One row: function, the keys and the buttons of the gamepad (live), how to use it, and "Creative / dev" when it needs them.</summary>
        public struct Row
        {
            public string Function, Keys, Pad, How;
            public bool NeedsTools;
        }

        /// <summary>What an action is bound to on the keyboard and mouse and on the gamepad. Text added to it goes to both.</summary>
        public struct Keys
        {
            public string Board, Pad;

            public Keys(string board, string pad)
            {
                Board = board;
                Pad = pad;
            }

            public static implicit operator Keys(string board) => new Keys(board, "");

            public static Keys operator +(Keys keys, string more) => new Keys(keys.Board + more, string.IsNullOrEmpty(keys.Pad) ? keys.Pad : keys.Pad + more);

            public override string ToString() => Board;
        }

        private static Keys K(InputAction a, int index = 0) => a == null ? new Keys("?", "") : new Keys(GameInput.Display(a, index), GameInput.PadName(a) ?? "");

        private static Keys Pair(InputAction a, InputAction b)
        {
            Keys x = K(a), y = K(b);
            return new Keys($"{x.Board} / {y.Board}", x.Pad.Length > 0 && y.Pad.Length > 0 ? $"{x.Pad} / {y.Pad}" : x.Pad + y.Pad);
        }

        /// <summary>The keys of a 2D composite (W A S D), in the order forward, left, back, right.</summary>
        private static Keys Composite(InputAction a)
        {
            var parts = new string[4];
            for (int i = 0; i < a.bindings.Count && i < 5; i++)
            {
                InputBinding b = a.bindings[i];
                if (!b.isPartOfComposite) continue;
                string k = GameInput.Display(a, i);
                switch (b.name.ToLowerInvariant())
                {
                    case "up": parts[0] = k; break;
                    case "left": parts[1] = k; break;
                    case "down": parts[2] = k; break;
                    case "right": parts[3] = k; break;
                }
            }
            return new Keys(string.Join(" ", parts), GameInput.PadName(a) ?? "");
        }

        private static Keys Both(InputAction a) => a.bindings.Count > 1 ? new Keys($"{K(a, 0)} or {K(a, 1)}", GameInput.PadName(a) ?? "") : K(a);

        private static Row R(string function, Keys keys, string how, bool tools = false) =>
            new Row { Function = function, Keys = keys.Board, Pad = keys.Pad, How = how, NeedsTools = tools };

        public static List<(string Section, List<Row> Rows)> Sections(GameInput i)
        {
            var foot = new List<Row>
            {
                R("Move", Composite(i.Move), "Camera-relative; on a ladder forward climbs and back climbs down"),
                R("Look", new Keys("Mouse", "right stick"), "Sensitivity in Settings"),
                R("Camera distance", new Keys("Mouse wheel", GameInput.PadShiftName(i.Build) + " (hold) + right stick"), ""),
                R("Sprint", new Keys(K(i.Sprint).Board + " (hold)", K(i.Sprint).Pad + " (until the stick is let go)"), "Uses stamina; loud"),
                R("Walk", new Keys(K(i.Walk).Board + " (toggle)", "left stick, a little"), "Slow pace; footsteps carry half as far"),
                R("Crouch", Both(i.Crouch) + " (toggle)", "Silent footsteps; stands only with room above"),
                R("Jump", K(i.Jump), "Uses stamina; not possible with a broken leg"),
                R("Interact", K(i.Interact), "Pick up, open, search, rest or sleep on a bed or sofa, get on a ladder; hold on a blueprint to build, on a burnt-out wreck to salvage"),
                R("Attack / harvest / throw / shoot", K(i.Primary), "With the held tool or weapon; a held stone is thrown, a loaded firearm fires at the crosshair (loud; hold it with an automatic one); hold it back with a big weapon for a harder blow; an infected on the ground is finished off"),
                R("Shove / stomp", K(i.Shove), "Throws the infected in front back and may knock them down (most easily from behind); stamps on one that lies there. Empty hands: aim and attack also shoves"),
                R("Take down", K(i.Primary), "Crouched right behind an infected that has not noticed you: a blade kills it, anything else puts it on the ground; almost silent"),
                R("Aim (strafe)", K(i.Secondary) + " (hold)", "Face the view while moving: side steps and backpedalling; with a firearm the view comes in and shots stray less; cancels placement"),
                R("Hotbar", new Keys("1 – 8", $"{GameInput.PadName(i.HotbarPrevious)} / {GameInput.PadName(i.HotbarNext)}"), "Equip the slot"),
                R("Drop held item", K(i.Drop), ""),
                R("Demolish / smash window", K(i.Deconstruct) + " (hold)", "Your structures; at a locked vehicle, a window (loud)"),
                R("Take apart / force a door", K(i.Deconstruct) + " (hold)", "Wooden furniture with a hammer, crowbar or axe; a locked door with a crowbar or your shoulder; planks off a boarded door"),
                R("Board up a door or window", K(i.Engine) + " (hold)", "At a closed door or a window, with a hammer, planks and nails; a plank at a time, up to four"),
                R("Open or climb through a window", K(i.Interact), "Hold it to ease a window open, quietly; press it at one that is open or broken to climb through"),
                R("Break, clear or shut a window", K(i.Deconstruct) + " (hold)", "Breaks the glass (loud; bare hands get cut), picks the splinters out of a broken one, shuts an open one, takes its planks off"),
                R("Curtains or blind", K(i.Rotate), "With no firearm in hand, at a window from inside; behind them nobody sees you"),
                R("Search a body", K(i.Interact) + " (hold)", "What somebody had on them; what you find opens as a container"),
                R("Drag a body", K(i.Rotate), "With no firearm in hand: takes it by the ankles, again to let go; you walk at half pace, and a blow or loading a firearm lets go too"),
                R("Bury a body / mark the grave", K(i.Deconstruct) + " (hold)", $"With a shovel on open ground; {K(i.Interact).Board} at the grave puts up a marker (a plank, 2 nails)"),
                R("Burn a body", K(i.Engine) + " (hold)", "Outdoors, with a flame and half a litre of petrol in a jerrycan or 4 wood; the fire spreads to bodies touching it and burns whoever stands in it"),
                R("Everything within reach", K(i.Search), "The containers around you and the ground in one window; again to close"),
                R("Rotate blueprint / vehicle window / reload", K(i.Rotate), "While placing / at a vehicle / holding a firearm: loading it or clearing a jam comes before anything you stand at"),
                R("Carried light", K(i.Lights), "Torch, lantern or candle on and off; a flame light takes a match")
            };
            var car = new List<Row>
            {
                R("Use the part you aim at", K(i.Interact), "Door: open (key if locked); open driver door or seat: get in; passenger door: glovebox; trunk, bed, rack, hood: open and look in; filler: pour a jerrycan"),
                R("Second action on a part", K(i.Engine), "Close a door or the trunk, raise a tailgate, siphon into a jerrycan"),
                R("Stop fuel flowing", K(i.Interact), "While pumping, pouring or siphoning; a blow or loading a firearm stops it too"),
                R("Drive / brake, reverse / steer", new Keys(Composite(i.Move).Board, $"{GameInput.PadName(i.Throttle)} / {GameInput.PadName(i.Brake)} / {GameInput.PadName(i.Move)}"), ""),
                R("Handbrake", K(i.Jump), ""),
                R("Engine on / off (hold: hotwire)", K(i.Engine), "Hotwiring needs a screwdriver and copper wire"),
                R("View from the driver's seat", new Keys("Mouse wheel", GameInput.PadShiftName(i.Build) + " (hold) + right stick"), "Bring the camera in all the way; move it out again to see the vehicle from behind"),
                R("Lights", K(i.Lights), "Automatic → on → off"),
                R("Horn", K(i.Horn), "Hold it. People get out of the way, and the infected come"),
                R("Car radio", K(i.Radio), "Off, then each station. It uses the battery while the engine is off, and the infected hear it"),
                R("Get out", K(i.Interact), "Below 3 m/s")
            };
            var views = new List<Row>
            {
                R("Pause menu", K(i.Pause), "The key also closes windows"),
                R("Back", new Keys(K(i.Pause).Board, GameInput.PadName(i.Back)), "Out of a question, a window or the strategic view; in New Game, back a page; asleep, it wakes you"),
                R("Move between controls", new Keys("Arrow keys, Enter", $"left stick or D-pad, {GameInput.PadName(i.WindowPick)}"), $"In any window or menu; in a list of recipes or items up and down choose a row and Enter or {GameInput.PadName(i.WindowPick)} goes on with it; the right stick scrolls the list or text in the frame"),
                R("Use or equip / split a stack", new Keys("Right click / Shift + click", $"{GameInput.PadName(i.WindowUse)} / {GameInput.PadName(i.WindowSplit)}"), "On a slot of the backpack"),
                R("Help and controls", K(i.Help), ""),
                R("Backpack and crafting", K(i.Inventory), "Also shows how you feel, and lets you sleep where you are"),
                R("Character", K(i.Character), "Who you are, your skills, traits, wounds and what they come to"),
                R("Journal", K(i.Journal), "What to do next and what it teaches"),
                R("Construction menu", K(i.Build), ""),
                R("Strategic view", K(i.ToggleTactical), $"{Composite(i.TacPan)} pan, {K(i.TacRotate, 1)}/{K(i.TacRotate, 2)} rotate, wheel zoom, {K(i.TacSelect)} select, {K(i.TacCommand)} cancel. Gamepad: left stick pan, right stick turn, triggers zoom, {GameInput.PadName(i.TacSelect)} select what is in the middle, D-pad the panel"),
                R("World map", K(i.WorldMap), $"Left click waypoint, right click marker, drag, wheel zoom. Gamepad: left stick moves, triggers zoom, right stick scrolls the side, {GameInput.PadName(i.WindowPick)} waypoint, {GameInput.PadName(i.WindowUse)} marker, D-pad the buttons"),
                R("Minimap zoom", Pair(i.MinimapZoomIn, i.MinimapZoomOut), ""),
                R("Quick save", K(i.QuickSave), ""),
                R("Quick load", K(i.QuickLoad), "With the gamepad: Load game in the pause menu"),
                R("Diagnostics overlay", K(i.DebugOverlay), "Sections chosen in F6 → Debug")
            };
            var creative = new List<Row>
            {
                R("Creative & developer panel", K(i.CreativePanel), "Items, Vehicles, World, Debug, Controls; does not pause"),
                R("Search every item", K(i.CreativePanel) + " → Items", "Name, id or tag; categories, favourites, recent; to backpack, ground or the last container", true),
                R("Spawn a vehicle", K(i.CreativePanel) + " → Vehicles", "Fuel, condition, paint, locked, its key; repair, refuel, move or delete the nearest", true),
                R("Free flight", K(i.FreeFlight), $"{Composite(i.Move)} along the view, {K(i.Jump)} up, {Both(i.Crouch)} down, {K(i.Sprint)} ×4, wheel cruise speed", true),
                R("Teleport, bookmarks", K(i.CreativePanel) + " → World", "Coordinates, places, waypoint, bookmarks; Back", true),
                R("Time and weather", K(i.CreativePanel) + " → World", "Dawn, noon, dusk, night; clear, overcast, rain, storm, natural", true),
                R("Spawn / clear infected", K(i.CreativePanel) + " → Debug", "Wanderer or Runner ahead; remove all", true),
                R("Coordinates", K(i.CreativePanel) + " → World, " + K(i.DebugOverlay).Board, "")
            };
            return new List<(string, List<Row>)>
            {
                ("On foot", foot),
                ("Vehicles", car),
                ("Menus and views", views),
                ("Creative and developer tools (need Creative or developer tools: ●)", creative)
            };
        }

        /// <summary>The reference as UI: a section title and a table per section: function, keyboard and mouse, gamepad, how.</summary>
        public static VisualElement Build(GameInput input)
        {
            var root = UiKit.Div("col");
            foreach ((string section, List<Row> rows) in Sections(input))
            {
                root.Add(UiKit.Text(section, "subtitle"));
                foreach (Row r in rows)
                {
                    var line = root.Put(UiKit.Div("row"));
                    Label f = line.Put(UiKit.Text(r.Function + (r.NeedsTools ? " ●" : ""), "muted"));
                    f.style.width = Length.Percent(27);
                    f.style.flexShrink = 0;
                    Label k = line.Put(UiKit.Text(r.Keys, "controls-key"));
                    k.style.width = Length.Percent(21);
                    k.style.flexShrink = 0;
                    k.style.whiteSpace = WhiteSpace.Normal;
                    k.style.unityFontStyleAndWeight = UnityEngine.FontStyle.Bold;
                    Label p = line.Put(UiKit.Text(r.Pad ?? "", "wrap"));
                    p.style.width = Length.Percent(20);
                    p.style.flexShrink = 0;
                    p.style.whiteSpace = WhiteSpace.Normal;
                    p.style.unityFontStyleAndWeight = UnityEngine.FontStyle.Bold;
                    // Long descriptions wrap inside the window instead of widening the table.
                    Label h = line.Put(UiKit.Text(r.How, "wrap", "grow"));
                    h.style.whiteSpace = WhiteSpace.Normal;
                    h.style.flexShrink = 1;
                    h.style.minWidth = 0;
                }
            }
            root.Add(UiKit.Text("Change any key or button in Settings → Key bindings. A full table, also in Spanish, is in docs/CONTROLS.md and docs/CONTROLES.md.", "muted"));
            return root;
        }
    }
}
