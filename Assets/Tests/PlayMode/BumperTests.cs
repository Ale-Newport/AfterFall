using System.Collections;
using System.IO;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;
using Afterfall.Presentation;
using Afterfall.Services;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Afterfall.Tests.PlayMode
{
    /// <summary>
    /// A driven car against bodies in the running scene. The colliders of the infected and of people hang on different objects,
    /// so only a real car finds out whether the bumper meets both (VehicleView.Impacts).
    /// </summary>
    public class BumperTests : SimulatedInput
    {
        private const string MainScene = "Assets/_Afterfall/Scenes/Main.unity";

        /// <summary>Metres per second at the bumper: enough to bring somebody down, not to throw them.</summary>
        private const float Speed = 5f;

        public override void Setup()
        {
            base.Setup();
#if UNITY_EDITOR
            GameBootstrap.PlayModeSaveRoot = Path.Combine(Application.temporaryCachePath, "AfterfallBumper", System.Guid.NewGuid().ToString("N"));
#endif
            InputSystem.AddDevice<Keyboard>();
            InputSystem.AddDevice<Mouse>();
        }

        public override void TearDown()
        {
#if UNITY_EDITOR
            GameBootstrap.PlayModeSaveRoot = null;
#endif
            base.TearDown();
        }

        [UnityTest]
        [Timeout(240000)]
        public IEnumerator ADrivenCar_StrikesAnInfectedAndAColonist()
        {
            SceneManager.LoadScene(MainScene);
            yield return null;
            GameBootstrap boot = Object.FindAnyObjectByType<GameBootstrap>();
            boot.StartNewGame(DifficultyPreset.Exploration, 20261107, worldVersion: 1, coast: false);
            yield return Until(() => boot.Game != null && boot.Game.Running && boot.Game.NavReady, 90f);
            GameController gc = boot.Game;
            Assert.IsTrue(gc != null && gc.Running, "world finished building");
            GameSession s = gc.Session;
            s.Threats.SpawningEnabled = false;
            s.World.Zombies.Clear();
            s.World.MarkChanged();

            // A sedan ahead of the survivor, the way with the most open ground, and at the wheel.
            Vector3 me = gc.Player.transform.position;
            Quaternion way = OpenWay(me);
            VehicleDefinition def = s.Content.Vehicle("sedan");
            VehicleState v = VehicleService.Create(s.World, s.Content, def, Ahead(gc, me, way, 4.5f).ToSim(), way.eulerAngles.y);
            v.Locked = false;
            v.KeyInIgnition = true;
            s.World.AddVehicle(v);
            VehicleView car = null;
            yield return Until(() => (car = gc.Sync.VehicleViewOf(v.Id)) != null, 10f);
            Assert.IsNotNull(car, "the car stands there");
            // Beside the driver's door, once the car has come to rest on its wheels.
            yield return new WaitForSeconds(0.5f);
            Vector3 door = car.transform.position - car.transform.right * 2.2f;
            door.y = gc.GroundHeight(door) + 0.05f;
            gc.Player.Teleport(door);
            yield return new WaitForSeconds(0.3f);
            string why = s.Vehicles.EnterProblem(v.Id);
            Assert.AreEqual("", why, "nothing keeps the survivor out");
            gc.EnterVehicle(car);
            yield return Until(() => gc.Player.Vehicle == car, 10f);
            Assert.IsTrue(car.Driven, $"at the wheel (time runs at {Time.timeScale}, paused {s.Paused}, {Vector3.Distance(gc.Player.transform.position, car.transform.position):0.0} m from the car, now: '{s.Vehicles.EnterProblem(v.Id)}')");

            // What the keys do now is written above the hotbar: each beside its words, none of it hidden.
            yield return new WaitForSeconds(0.3f);
            string wrong = AutoTour.KeysOutOfRow(gc, out int keys);
            Assert.Greater(keys, 4, "keys shown at the wheel");
            Assert.AreEqual("", wrong);

            ZombieState infected = s.Zombies.Spawn(Ahead(gc, car.transform.position, way, 7f).ToSim(), "wanderer", s.Rng);
            s.Zombies.Hold(infected.Id, 60f);
            float health = infected.Health;
            yield return Until(() => gc.Sync.ZombieViewOf(infected.Id) != null, 10f);
            yield return RollInto(car, way, 1);
            Assert.AreEqual(1, car.BodiesStruck, "the bumper finds the infected");
            Assert.IsTrue(infected.IsDown || infected.IsDead);
            Assert.Less(infected.Health, health);

            s.World.Zombies.Remove(infected.Id);
            // Not recruited yet, so they stay where they are.
            ColonistState someone = s.Colony.CreateSurvivor("Somebody", Ahead(gc, car.transform.position, way, 7f).ToSim(), null);
            float whole = someone.Vitals.Health;
            yield return Until(() => gc.Sync.ColonistViewOf(someone.Id) != null, 10f);
            yield return RollInto(car, way, 2);
            Assert.AreEqual(2, car.BodiesStruck, "and somebody who stands there");
            Assert.Less(someone.Vitals.Health, whole);
        }

        /// <summary>Rolls straight on at a steady speed until so many bodies have been struck, for three seconds at the most.</summary>
        private static IEnumerator RollInto(VehicleView car, Quaternion way, int struck)
        {
            var body = car.GetComponent<Rigidbody>();
            float until = Time.time + 3f;
            while (car.BodiesStruck < struck && Time.time < until)
            {
                Vector3 velocity = way * Vector3.forward * Speed;
                velocity.y = body.linearVelocity.y;
                body.linearVelocity = velocity;
                yield return new WaitForFixedUpdate();
            }
            body.linearVelocity = Vector3.zero;
            yield return null;
        }

        /// <summary>Which way from <paramref name="at"/> a car has the longest run before it meets something solid.</summary>
        private static Quaternion OpenWay(Vector3 at)
        {
            Quaternion best = Quaternion.identity;
            float most = -1f;
            int solid = (Layers.SolidMask | Layers.Mask(Layers.Vehicle)) & ~(1 << Layers.Terrain);
            for (int angle = 0; angle < 360; angle += 15)
            {
                Quaternion way = Quaternion.Euler(0f, angle, 0f);
                bool met = Physics.BoxCast(at + Vector3.up * 1.2f, new Vector3(1.3f, 0.7f, 0.2f), way * Vector3.forward, out RaycastHit hit, way, 40f, solid, QueryTriggerInteraction.Ignore);
                float free = met ? hit.distance : 40f;
                if (free <= most) continue;
                most = free;
                best = way;
            }
            Assert.Greater(most, 22f, "room for the car and both of them");
            return best;
        }

        private static Vector3 Ahead(GameController gc, Vector3 from, Quaternion way, float metres)
        {
            Vector3 p = from + way * Vector3.forward * metres;
            p.y = gc.GroundHeight(p);
            return p;
        }

        private static IEnumerator Until(System.Func<bool> done, float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < until) yield return null;
        }
    }
}
