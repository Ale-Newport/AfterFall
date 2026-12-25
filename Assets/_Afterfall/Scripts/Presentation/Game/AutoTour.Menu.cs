using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.Survival;
using Afterfall.Domain.World;
using Afterfall.Presentation.UI;
using Afterfall.Services;
using UnityEngine;
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation
{
    // Scene "menu": the living main menu, its pages, its cost, and that nothing of it is left in a game started from it.
    // Scene "screens": bags on the back and in the backpack, the map, messages in a fight, prompts and the signs of the city.
    public sealed partial class AutoTour
    {
        private IEnumerator MenuScene(GameController gc)
        {
            string home = gc.CurrentSlot;
            Check(gc.Save(home), "The run is saved before leaving it");
            int runs = _boot.Saves.Store.Runs().Count;
            _boot.ReturnToMainMenu();
            yield return Seconds(1f);
            Check(!_boot.LivingMenu, "Without the view the menu stands on its dark page");
            yield return Capture("menu_plain");

            _boot.ScriptedMenu = true;
            _boot.RefreshBackdrop();
            float began = Time.realtimeSinceStartup, longest = 0f, at = 0f;
            yield return null;
            Check(_boot.Ui.OnMainMenu, "The menu can be used while the view is made");
            while (!_boot.BackdropReady && Time.realtimeSinceStartup - began < P(60f))
            {
                yield return null;
                if (Time.unscaledDeltaTime <= longest) continue;
                longest = Time.unscaledDeltaTime;
                at = Time.realtimeSinceStartup - began;
            }
            Check(_boot.BackdropReady, $"The view behind the menu is ready after {Time.realtimeSinceStartup - began:0.0} s, its longest frame {longest * 1000f:0} ms at {at:0.0} s: {_boot.BackdropView?.BackdropStages}");
            yield return Seconds(0.7f);
            yield return Capture("menu_fading_in");
            yield return Seconds(2.5f);
            yield return Capture("menu_a");
            CheckFits(_boot.Ui.MenuPage, "The main menu");
            int sync = QualitySettings.vSyncCount, target = Application.targetFrameRate, interval = UnityEngine.Rendering.OnDemandRendering.renderFrameInterval;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            UnityEngine.Rendering.OnDemandRendering.renderFrameInterval = 1;
            yield return MeasureFrames("the main menu", 6f);
            QualitySettings.vSyncCount = sync;
            Application.targetFrameRate = target;
            UnityEngine.Rendering.OnDemandRendering.renderFrameInterval = interval;
            yield return Seconds(24f);
            yield return Capture("menu_b");
            foreach (GameController.MenuView view in OtherMenuViews())
            {
                _boot.ShowBackdrop(view);
                yield return Until(() => _boot.BackdropReady, 60f);
                yield return Seconds(4f);
                yield return Capture($"menu_view_{++_menuViews}");
            }
            _boot.Ui.ReplaceMainMenuContent(MenuScreens.NewGame(_boot.Ui));
            yield return Seconds(1f);
            yield return Capture("menu_new_game");
            _boot.Ui.ReplaceMainMenuContent(MenuScreens.LoadGame(_boot.Ui));
            yield return Seconds(0.6f);
            yield return Capture("menu_load_game");
            _boot.Ui.ShowMainMenu();
            _boot.Ui.OpenSettings();
            yield return Seconds(0.6f);
            yield return Capture("menu_settings");
            _boot.Ui.CloseWindow();
            _boot.Ui.ApplyScale(1.6f);
            yield return Seconds(0.6f);
            CheckFits(_boot.Ui.MenuPage, "The main menu at interface scale 1.6");
            yield return Capture("menu_large");
            _boot.Ui.ApplyScale(_boot.Settings.UiScale);

            GameController shown = _boot.BackdropView;
            _boot.LoadGame(home);
            yield return Seconds(0.15f);
            yield return Capture("menu_leaving");
            yield return RunsUntilPlaying(null);
            yield return Seconds(0.45f);
            yield return Capture("menu_into_the_game");
            yield return Seconds(1.2f);
            CheckMenuGone(shown, home, runs);

            // Somebody quick: the next game starts while the view is still being made.
            _boot.ReturnToMainMenu();
            yield return Until(() => _boot.BackdropView != null, 60f);
            yield return Seconds(0.8f);
            shown = _boot.BackdropView;
            Check(shown != null && !_boot.BackdropReady, "The view is half made when a game is loaded");
            _boot.LoadGame(home);
            yield return RunsUntilPlaying(null);
            yield return Seconds(1f);
            CheckMenuGone(shown, home, runs);

            // And quicker still, while its world is worked out in the background.
            _boot.ReturnToMainMenu();
            yield return null;
            yield return null;
            _boot.LoadGame(home);
            yield return RunsUntilPlaying(null);
            yield return Seconds(1f);
            CheckMenuGone(null, home, runs);
            _boot.ScriptedMenu = false;
            gc = _boot.Game;
            if (gc == null || !gc.Running) yield break;
            gc.Session.Threats.SpawningEnabled = false;
            gc.Session.Weather.Hold(Afterfall.Domain.Weather.WeatherKind.Clear);
            yield return Until(() => gc.NavReady, 30f);
        }

        private int _menuViews;

        // -afterfall-tour-menu-views "fx,fy,fz,tx,ty,tz,lx,ly,lz,sx,sz,yaw,fov,hour,rain;...": other places to photograph the menu from.
        private static IEnumerable<GameController.MenuView> OtherMenuViews()
        {
            string text = ArgumentOf("-afterfall-tour-menu-views");
            if (text == null) yield break;
            foreach (string one in text.Split(';'))
            {
                float[] v = one.Split(',').Select(p => float.Parse(p, CultureInfo.InvariantCulture)).ToArray();
                yield return new GameController.MenuView
                {
                    From = new Vector3(v[0], v[1], v[2]), To = new Vector3(v[3], v[4], v[5]), LookAt = new Vector3(v[6], v[7], v[8]),
                    Survivor = new Vector2(v[9], v[10]), Yaw = v[11], FieldOfView = v[12], Hour = v[13], Rain = v[14]
                };
            }
        }

        private void CheckMenuGone(GameController shown, string slot, int runs)
        {
            GameController gc = _boot.Game;
            Check(gc != null && gc.Running && !gc.Backdrop && gc.CurrentSlot == slot, "The game runs in its own world");
            Check(shown == null && _boot.BackdropView == null && !_boot.LivingMenu, "Nothing is left of the menu's view");
            int controllers = FindObjectsByType<GameController>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
            int cameras = FindObjectsByType<CameraRig>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
            int ears = FindObjectsByType<AudioListener>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
            int suns = FindObjectsByType<DayNightCycle>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
            Check(controllers == 1 && cameras == 1 && ears == 1 && suns == 1, $"One world, one camera, one listener and one sun ({controllers}, {cameras}, {ears}, {suns})");
            Check(_boot.Saves.Store.Runs().Count == runs, "The menu's view has written no save");
            Check(UnityEngine.Rendering.OnDemandRendering.renderFrameInterval == 1, "Every frame is drawn again");
        }

        // ------------------------------------------------------------------ screens

        private IEnumerator ScreensScene(GameController gc)
        {
            GameSession s = gc.Session;
            Inventory bag = s.Player.Inventory;
            SteadyBody(gc);
            SkipTo(gc, 12.5);
            yield return Seconds(1f);

            // Bags, on the back and in the backpack window.
            foreach (string id in new[] { "bag_schoolbag", "bag_field_pack", "bag_hiking_bag_big", "bag_framepack_tarp_large", "bag_duffel_bag", "bag_satchel" })
            {
                Grant(bag, id, 1);
                OpResult worn = s.Wear(SlotOf(bag, id));
                Check(worn.Ok, worn.Message);
                yield return WithoutInterface(gc, BagViews(gc, id));
            }
            OpResult pack = s.Wear(SlotOf(bag, "bag_field_pack"));
            Check(pack.Ok, pack.Message);
            Grant(bag, "cloth", 6);
            Grant(bag, "canned_food", 3);
            Check(s.PutInWornBag(SlotOf(bag, "cloth")).Ok, "Cloth goes into the bag on the back");
            yield return Seconds(4f);
            gc.Ui.OpenInventory(false);
            yield return Seconds(0.6f);
            CheckFits(gc.Ui.CurrentWindow.Root, "The inventory with a bag on the back");
            yield return Capture("screens_inventory");
            gc.Ui.ApplyScale(1.6f);
            yield return Seconds(0.6f);
            yield return Capture("screens_inventory_large");
            gc.Ui.CloseWindow();
            gc.Ui.ApplyScale(_boot.Settings.UiScale);

            // The messages of one fight.
            yield return Seconds(1f);
            void Hurt(WoundKind kind, string words)
            {
                s.Events.Publish(new Notification(words, Severity.Danger, new Wound { Kind = kind, Place = "right forearm", Bleeding = kind != WoundKind.Scratch }));
            }
            Hurt(WoundKind.Scratch, "A scratch on the right forearm.");
            s.Events.Publish(new Notification("Your hatchet is nearly worn out.", Severity.Warning));
            yield return Seconds(0.4f);
            Hurt(WoundKind.Bite, "A bite on the right forearm. Bleeding.");
            s.Events.Publish(new Notification("Picked up 2 cloth.", Severity.Info));
            yield return Seconds(0.4f);
            Hurt(WoundKind.Bite, "A bite on the right forearm. Bleeding.");
            s.Events.Publish(new Notification("Your bag is too heavy to run with.", Severity.Warning));
            s.Events.Publish(new Notification("Fighting has reached level 2.", Severity.Success));
            s.Events.Publish(new Notification("Picked up 1 nails.", Severity.Info));
            yield return Seconds(0.5f);
            Check(gc.Ui.Feed.Shown.Count <= MessageFeed.MostShown, $"{gc.Ui.Feed.Shown.Count} messages on the screen, the first: \"{gc.Ui.Feed.Shown[0].Shown}\"");
            yield return Capture("screens_messages");
            gc.Ui.OpenInventory(false);
            yield return Seconds(0.4f);
            yield return Capture("screens_messages_with_a_window");
            gc.Ui.CloseWindow();
            yield return Seconds(8f);
            gc.Ui.ToggleJournal();
            yield return Seconds(0.6f);
            yield return Capture("screens_journal");
            gc.Ui.CloseWindow();

            // The map at both ends of the interface scale.
            yield return Until(() => gc.Maps.Ready, 60f);
            foreach ((string name, float scale) in new[] { ("", 1f), ("_large", 1.6f) })
            {
                gc.Ui.ApplyScale(scale);
                gc.Ui.ToggleWorldMap();
                yield return Seconds(1f);
                yield return Capture("screens_map" + name);
                gc.Ui.CloseWindow();
            }
            gc.Ui.ApplyScale(_boot.Settings.UiScale);

            yield return WithoutInterface(gc, SignViews(gc));
        }

        private IEnumerator BagViews(GameController gc, string id)
        {
            yield return Seconds(0.3f);
            Transform me = gc.Player.transform;
            Vector3 chest = me.position + Vector3.up * 1.15f;
            Aim(gc, chest - me.forward * 1.9f + me.right * 0.9f + Vector3.up * 0.2f, chest, 42f);
            yield return Seconds(0.4f);
            yield return Capture("screens_worn_" + id);
            if (id != "bag_field_pack") yield break;
            Aim(gc, chest + me.forward * 1.9f + me.right * 0.7f + Vector3.up * 0.15f, chest, 42f);
            yield return Seconds(0.4f);
            yield return Capture("screens_worn_front");
        }

        // The name plate of a block of flats whose address runs over two numbers, and a shop's front.
        private IEnumerator SignViews(GameController gc)
        {
            WorldLayout layout = gc.Session.World.Layout;
            Vec3 centre = NorthbridgeJunction.Centre;
            var plates = new List<PlacedPlan>();
            for (int cx = WorldLayout.ChunkOf(centre.X) - 1; cx <= WorldLayout.ChunkOf(centre.X) + 1; cx++)
                for (int cz = WorldLayout.ChunkOf(centre.Z) - 1; cz <= WorldLayout.ChunkOf(centre.Z) + 1; cz++)
                    foreach (PropPlacement b in layout.EnsureChunk(cx, cz).Blocks)
                        if (BuildingPlans.IsCityBlock(b.Kind) && plates.Count < 3)
                        {
                            PlacedPlan p = BuildingPlans.PlaceCityBlock(b);
                            if (p.Plan.Name.Contains("–")) plates.Add(p);
                        }
            Check(plates.Count > 0, $"Blocks whose address runs over two numbers: {string.Join(", ", plates.Select(p => p.Plan.Name))}");
            int n = 0;
            foreach (PlacedPlan placed in plates)
            {
                float hz = placed.Plan.Depth * 0.5f;
                Vector3 At(float x, float z, float h) => placed.ToWorld(x, z, 0).ToUnity() + Vector3.up * h;
                Vec3 street = placed.ToWorld(2f, hz + 8f, 0);
                yield return Visit(gc, layout.Ground(street.X, street.Z).ToUnity(), placed.Plan.Name);
                Aim(gc, At(1.2f, hz + 4.2f, 1.8f), At(0f, hz, 2.4f), 55f);
                yield return Seconds(1f);
                yield return Capture($"screens_sign_{++n}");
            }
        }
    }
}
