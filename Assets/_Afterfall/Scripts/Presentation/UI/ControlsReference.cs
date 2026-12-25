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
        /// <summary>One row: function, the keys (live), how to use it, and "Creative / dev" when it needs them.</summary>
        public struct Row
        {
            public string Function, Keys, How;
            public bool NeedsTools;
        }

        private static string K(InputAction a, int index = 0) => a == null ? "?" : GameInput.Display(a, index);

        /// <summary>The keys of a 2D composite (W A S D), in the order forward, left, back, right.</summary>
        private static string Composite(InputAction a)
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
            return string.Join(" ", parts);
        }

        private static string Both(InputAction a) => a.bindings.Count > 1 ? $"{K(a, 0)} or {K(a, 1)}" : K(a, 0);

        private static Row R(string function, string keys, string how, bool tools = false) => new Row { Function = function, Keys = keys, How = how, NeedsTools = tools };

        public static List<(string Section, List<Row> Rows)> Sections(GameInput i)
        {
            var foot = new List<Row>
            {
                R("Move", Composite(i.Move), "Camera-relative; on a ladder forward climbs and back climbs down"),
                R("Sprint", K(i.Sprint) + " (hold)", "Uses stamina; loud"),
                R("Walk", K(i.Walk) + " (toggle)", "Slow pace; footsteps carry half as far"),
                R("Crouch", Both(i.Crouch) + " (toggle)", "Silent footsteps; stands only with room above"),
                R("Jump", K(i.Jump), "Uses stamina"),
                R("Interact", K(i.Interact), "Pick up, open, search, get on a ladder; hold on a blueprint to build, on a burnt-out wreck to salvage"),
                R("Attack / harvest / throw / shoot", K(i.Primary), "With the held tool or weapon; a held stone is thrown, a loaded firearm fires at the crosshair (loud; hold it with an automatic one); hold it back with a big weapon for a harder blow; an infected on the ground is finished off"),
                R("Shove / stomp", K(i.Shove), "Throws the infected in front back and may knock them down (most easily from behind); stamps on one that lies there. Empty hands: aim and attack also shoves"),
                R("Take down", K(i.Primary), "Crouched right behind an infected that has not noticed you: a blade kills it, anything else puts it on the ground; almost silent"),
                R("Aim (strafe)", K(i.Secondary) + " (hold)", "Face the view while moving: side steps and backpedalling; with a firearm the view comes in and shots stray less; cancels placement"),
                R("Hotbar", "1 – 8", "Equip the slot"),
                R("Drop held item", K(i.Drop), ""),
                R("Demolish / smash window", K(i.Deconstruct) + " (hold)", "Your structures; at a locked vehicle, a window (loud)"),
                R("Rotate blueprint / vehicle window / reload", K(i.Rotate), "While placing / at a vehicle / holding a firearm (also clears a jam)"),
                R("Carried light", K(i.Lights), "Torch, lantern or candle on and off; a flame light takes a match")
            };
            var car = new List<Row>
            {
                R("Use the part you aim at", K(i.Interact), "Door: open (key if locked); open driver door or seat: get in; passenger door: glovebox; trunk, bed, rack, hood: open and look in; filler: pour a jerrycan"),
                R("Second action on a part", K(i.Engine), "Close a door or the trunk, raise a tailgate, siphon into a jerrycan"),
                R("Stop fuel flowing", K(i.Interact), "While pumping, pouring or siphoning"),
                R("Drive / brake, reverse / steer", Composite(i.Move), ""),
                R("Handbrake", K(i.Jump), ""),
                R("Engine on / off (hold: hotwire)", K(i.Engine), "Hotwiring needs a screwdriver and copper wire"),
                R("Lights", K(i.Lights), "Automatic → on → off"),
                R("Get out", K(i.Interact), "Below 3 m/s")
            };
            var views = new List<Row>
            {
                R("Pause menu", K(i.Pause), "Also closes windows"),
                R("Help and controls", K(i.Help), ""),
                R("Backpack and crafting", K(i.Inventory), ""),
                R("Construction menu", K(i.Build), ""),
                R("Strategic view", K(i.ToggleTactical), $"{Composite(i.TacPan)} pan, {K(i.TacRotate, 1)}/{K(i.TacRotate, 2)} rotate, wheel zoom, {K(i.TacSelect)} select, {K(i.TacCommand)} command"),
                R("World map", K(i.WorldMap), "Left click waypoint, right click marker, drag, wheel zoom"),
                R("Minimap zoom", $"{K(i.MinimapZoomIn)} / {K(i.MinimapZoomOut)}", ""),
                R("Quick save / load", $"{K(i.QuickSave)} / {K(i.QuickLoad)}", ""),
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
                R("Coordinates", K(i.CreativePanel) + " → World, " + K(i.DebugOverlay), "")
            };
            return new List<(string, List<Row>)>
            {
                ("On foot", foot),
                ("Vehicles", car),
                ("Menus and views", views),
                ("Creative and developer tools (need Creative or developer tools: ●)", creative)
            };
        }

        /// <summary>The reference as UI: a section title and a three-column table per section.</summary>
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
                    f.style.width = 260;
                    f.style.flexShrink = 0;
                    Label k = line.Put(UiKit.Text(r.Keys, "controls-key"));
                    k.style.width = 210;
                    k.style.flexShrink = 0;
                    k.style.whiteSpace = WhiteSpace.Normal;
                    k.style.unityFontStyleAndWeight = UnityEngine.FontStyle.Bold;
                    // Long descriptions wrap inside the window instead of widening the table.
                    Label h = line.Put(UiKit.Text(r.How, "wrap", "grow"));
                    h.style.whiteSpace = WhiteSpace.Normal;
                    h.style.flexShrink = 1;
                    h.style.minWidth = 0;
                }
            }
            root.Add(UiKit.Text("Change any key in Settings → Key bindings. A full table, also in Spanish, is in docs/CONTROLS.md and docs/CONTROLES.md.", "muted"));
            return root;
        }
    }
}
