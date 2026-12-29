using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using Afterfall.Presentation.Art;
using UnityEngine;
using UnityEngine.Rendering;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The meshes and the two materials of all vehicles and wrecks. They are drawn on worker threads from launch on
    /// (<see cref="CarForge"/>) and uploaded behind the loading screen; every vehicle of a kind shares them, whatever its paint.
    /// </summary>
    public static class VehicleKit
    {
        /// <summary>The levels of detail <see cref="CarForge"/> draws, and one of a few faces for vehicles far off.</summary>
        public const int Levels = CarForge.Levels + 1;

        /// <summary>A part of a vehicle at one level of detail, with the hinge it turns about.</summary>
        public sealed class Piece
        {
            public string Name;
            public CarBlock Block;
            public Vector3 Hinge, Axis;
            public float Swing;
            private Mesh _mesh;

            public Mesh Mesh => _mesh != null ? _mesh : _mesh = Upload(Block);
        }

        /// <summary>A vehicle at one level of detail: all of it shut in one mesh, and near by also piece by piece.</summary>
        public sealed class Level
        {
            /// <summary>The body first, then what opens. Far off, and on a wreck, there is only the body, with the wheels on it.</summary>
            public Piece[] Pieces;
            public Piece WheelLeft, WheelRight;

            /// <summary>The four wheels in their places; null where they belong to the body.</summary>
            public CarBlock Wheels;
            internal CarBlock Joined;
            private Mesh _mesh;

            /// <summary>All of it shut: what is solid, then the panes, then the wheels.</summary>
            public Mesh Mesh
            {
                get
                {
                    if (_mesh != null) return _mesh;
                    _mesh = Upload(Joined);
                    Joined = null; // the pieces keep the shape, for the dents
                    return _mesh;
                }
            }

            public Piece Find(string name) => Array.Find(Pieces, p => p.Name == name);
        }

        /// <summary>A kind of vehicle or a wreck, ready to be put into the scene.</summary>
        public sealed class Kit
        {
            public string Name;

            /// <summary>Burnt out: one of what stands along the roads.</summary>
            public bool Wreck;
            public CarFigures Figures;
            public readonly Level[] Levels = new Level[VehicleKit.Levels];

            /// <summary>The solids of its body for the physics, each a convex mesh.</summary>
            public Mesh[] Solids => _solids ??= Array.ConvertAll(Hulls, Hull);
            private Mesh[] _solids;
            internal (string Name, Vector3[] Points, int[] Faces)[] Hulls;

            /// <summary>The light bar of the vehicles that are built for one.</summary>
            public Piece Bar;

            /// <summary>What turns on its finest level while somebody drives: the steering wheel and the needles of its dials.</summary>
            public Piece[] Turning = Array.Empty<Piece>();
        }

        private static readonly VertexAttributeDescriptor[] Shape =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm16, 4),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.UNorm8, 4)
        };

        private static readonly Dictionary<string, Task<Kit>> Work = new Dictionary<string, Task<Kit>>();
        private const string Burnt = "wreck ", Picked = "picked ";
        private static readonly List<Task> Bending = new List<Task>();
        private static Material _paint, _glass;
        private static Material[] _still, _live, _solid;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Begin()
        {
            foreach (string visual in CarForge.Visuals) Start(visual);
            for (int i = 0; i < CarForge.Wrecks * 2; i++) Start(WreckName(i % CarForge.Wrecks, i >= CarForge.Wrecks));
        }

        internal static Task FinishWarmup()
        {
            var all = new List<Task>(Work.Values);
            all.AddRange(Bending);
            return Task.WhenAll(all);
        }

        /// <summary>Does something with the shape of a vehicle on a worker thread.</summary>
        internal static Task<T> Later<T>(Func<T> work)
        {
            Bending.RemoveAll(t => t.IsCompleted);
            Task<T> task = Task.Run(work);
            Bending.Add(task);
            return task;
        }

        private static Task<Kit> Start(string name)
        {
            if (Work.TryGetValue(name, out Task<Kit> work)) return work;
            return Work[name] = Task.Run(() => Draw(name));
        }

        /// <summary>A vehicle by the name of its look ("sedan", "van"); waits for it when it is not drawn yet.</summary>
        public static Kit Of(string visual) => Start(visual).GetAwaiter().GetResult();

        /// <summary>One of the burnt-out wrecks, as it stands or picked clean.</summary>
        public static Kit Wreck(int number, bool picked = false) => Of(WreckName((number % CarForge.Wrecks + CarForge.Wrecks) % CarForge.Wrecks, picked));

        private static string WreckName(int number, bool picked) => (picked ? Picked : Burnt) + number;

        /// <summary>How long the meshes kept the loading screen, and how much of that the main thread worked on them (ms).</summary>
        internal static double WaitedMs { get; private set; }
        internal static double UploadMs { get; private set; }

        /// <summary>
        /// Uploads what a game will show, a few milliseconds a frame, behind the loading screen. The parts of a vehicle by themselves
        /// follow when the first of its kind is opened, a wreck picked clean when there is one.
        /// </summary>
        public static IEnumerator Ready()
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            double began = clock.Elapsed.TotalMilliseconds, frame = began;
            foreach (KeyValuePair<string, Task<Kit>> work in new List<KeyValuePair<string, Task<Kit>>>(Work))
            {
                if (work.Key.StartsWith(Picked, StringComparison.Ordinal)) continue;
                while (!work.Value.IsCompleted)
                {
                    yield return null;
                    frame = clock.Elapsed.TotalMilliseconds;
                }
                double from = clock.Elapsed.TotalMilliseconds;
                Kit kit = work.Value.Result;
                foreach (Level level in kit.Levels)
                {
                    _ = level.Mesh;
                    _ = level.WheelLeft?.Mesh;
                    _ = level.WheelRight?.Mesh;
                }
                _ = kit.Bar?.Mesh;
                foreach (Piece turning in kit.Turning) _ = turning.Mesh;
                _ = kit.Solids;
                double now = clock.Elapsed.TotalMilliseconds;
                UploadMs += now - from;
                if (now - frame < 12.0) continue;
                yield return null;
                frame = clock.Elapsed.TotalMilliseconds;
            }
            WaitedMs += clock.Elapsed.TotalMilliseconds - began;
        }

        // ---------------------------------------------------------------- materials

        /// <summary>The materials for a mesh: its shell, its panes if it has any, and its standing wheels unless they are drawn apart.</summary>
        public static Material[] MaterialsOf(Mesh mesh, bool wheels = true)
        {
            Materials();
            return mesh.subMeshCount == 1 ? _solid : mesh.subMeshCount == 2 || !wheels ? _live : _still;
        }

        private static void Materials()
        {
            if (_paint != null) return;
            _paint = Make("AfterfallCar", Color.grey);
            _glass = Make("AfterfallCarGlass", new Color(0.1f, 0.12f, 0.12f));
            _still = new[] { _paint, _glass, _paint };
            _live = new[] { _paint, _glass };
            _solid = new[] { _paint };
        }

        private static Material Make(string name, Color otherwise)
        {
            var asset = Resources.Load<Material>("Materials/" + name);
            if (asset != null) return new Material(asset) { name = name };
            Debug.LogWarning($"[Afterfall] Material asset Resources/Materials/{name} missing; vehicles use a plain surface.");
            return MaterialLibrary.Surface(Surface.Plain, otherwise);
        }

        // ---------------------------------------------------------------- drawing (worker threads)

        private static Kit Draw(string name)
        {
            var kit = new Kit { Name = name };
            bool picked = name.StartsWith(Picked, StringComparison.Ordinal), wreck = picked || name.StartsWith(Burnt, StringComparison.Ordinal);
            int number = wreck ? name[name.Length - 1] - '0' : 0;
            kit.Wreck = wreck;
            CarBlock few = null;
            for (int i = 0; i < CarForge.Levels; i++)
            {
                CarModel m = wreck ? CarForge.Wreck(number, i, picked) : CarForge.Make(name, i);
                if (i == CarForge.Levels - 1) few = CarBlock.Of(name + " far", CarForge.Few(m));
                if (i == 0) kit.Figures = m.Figures;
                var level = new Level();
                string title = name + " " + i;
                if (i == CarForge.Levels - 1 || wreck) level.Pieces = new[] { new Piece { Name = m.Body.Name, Block = CarBlock.Of(title, m.Whole(true)) } };
                else
                {
                    var wheels = new CarMesh();
                    foreach (System.Numerics.Vector3 at in m.Figures.Wheels)
                        wheels.Add((at.X < 0f ? m.WheelLeft : m.WheelRight).Mesh.Moved(System.Numerics.Matrix4x4.CreateTranslation(at)));
                    level.Wheels = CarBlock.Of(title + " wheels", wheels);
                    level.WheelLeft = Of(title, m.WheelLeft);
                    level.WheelRight = Of(title, m.WheelRight);
                    var pieces = new List<Piece>();
                    foreach (CarPart p in m.Parts()) pieces.Add(Of(title, p));
                    level.Pieces = pieces.ToArray();
                }
                level.Joined = CarBlock.Join(title, Array.ConvertAll(level.Pieces, p => p.Block), level.Wheels);
                if (i == 0 && m.Bar != null) kit.Bar = Of(title, m.Bar);
                if (i == 0) kit.Turning = Array.ConvertAll(m.Turning.ToArray(), p => Of(title, p));
                kit.Levels[i] = level;
            }
            kit.Hulls = Array.ConvertAll(kit.Figures.Solids.ToArray(), solid => (solid.Name, Array.ConvertAll(solid.Points, Local), solid.Faces()));
            // The roof is what a light bar is mounted on: no aerial above it.
            kit.Levels[CarForge.Levels - 1].Joined.High.Y = kit.Figures.Roof;
            kit.Levels[Levels - 1] = new Level { Pieces = new[] { new Piece { Name = "Body", Block = few } }, Joined = few };
            return kit;
        }

        private static Mesh Hull((string Name, Vector3[] Points, int[] Faces) solid)
        {
            var mesh = new Mesh { name = solid.Name, vertices = solid.Points, triangles = solid.Faces };
            Physics.BakeMesh(mesh.GetInstanceID(), true);
            return mesh;
        }

        private static Piece Of(string title, CarPart p) => new Piece
        {
            Name = p.Name, Block = CarBlock.Of(title + " " + p.Name, p.Mesh), Hinge = p.Hinge.Local(), Axis = p.Axis.Local(), Swing = p.Swing
        };

        /// <summary>A figure of a model, in the frame of its vehicle.</summary>
        public static Vector3 Local(this System.Numerics.Vector3 v) => new Vector3(v.X, v.Y, v.Z);

        /// <summary>The other way round, for what is reckoned without the engine.</summary>
        public static System.Numerics.Vector3 ToNumerics(this Vector3 v) => new System.Numerics.Vector3(v.x, v.y, v.z);

        // ---------------------------------------------------------------- uploading

        /// <summary>A mesh of a block: its solid part, its panes and its wheels, each a part of its own.</summary>
        internal static Mesh Upload(CarBlock b)
        {
            var mesh = new Mesh { name = b.Name };
            const MeshUpdateFlags plain = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;
            mesh.SetVertexBufferParams(b.Corners.Length, Shape);
            mesh.SetVertexBufferData(b.Corners, 0, 0, b.Corners.Length, 0, plain);
            mesh.SetIndexBufferParams(b.Indices.Length, IndexFormat.UInt32);
            mesh.SetIndexBufferData(b.Indices, 0, 0, b.Indices.Length, plain);
            var bounds = new Bounds();
            bounds.SetMinMax(b.Low.Local(), b.High.Local());
            int panes = b.Indices.Length - b.Solid - b.Wheels;
            mesh.subMeshCount = b.Wheels > 0 ? 3 : panes > 0 ? 2 : 1;
            void Part(int i, int from, int count) => mesh.SetSubMesh(i, new SubMeshDescriptor(from, count) { bounds = bounds, vertexCount = b.Corners.Length }, plain);
            Part(0, 0, b.Solid);
            if (mesh.subMeshCount > 1) Part(1, b.Solid, panes);
            if (mesh.subMeshCount > 2) Part(2, b.Solid + panes, b.Wheels);
            mesh.bounds = bounds;
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
