using System;
using System.Collections.Generic;
using Afterfall.Domain.Items;

namespace Afterfall.Presentation.Art.Items
{
    /// <summary>How a model is built and shown.</summary>
    public enum ItemPose
    {
        /// <summary>Stands on y = 0, centred (bottles, cans, boxes, food). Held at its middle.</summary>
        Upright,

        /// <summary>
        /// A tool or weapon built for the fist: grip at the origin, handle along +X, edge or face towards −Y
        /// (the held-item convention of the character rig). Icons show it diagonally.
        /// </summary>
        Handled,

        /// <summary>Lies flat on y = 0 (books, paper, cloth, boards); icons look down on it.</summary>
        Flat,

        /// <summary>A garment laid out facing +Z (shirts, trousers, shoes); icons look at its front.</summary>
        Garment
    }

    /// <summary>A built item model: its mesh, pose and the archetype it came from.</summary>
    public sealed class ItemModel
    {
        public ItemMesh Mesh;
        public ItemPose Pose;
        public string Shape;

        /// <summary>Where the fist closes on something that hangs from it by a handle or a strap; null for what is held round its middle.</summary>
        public P3? Handle;

        /// <summary>True when the item had no usable art description and got its family's stand-in.</summary>
        public bool Fallback;

        /// <summary>Turn about X (degrees) before the icon view, to show heads that span Z (rakes, brooms, forks).</summary>
        public float IconRoll;

        /// <summary>The icon's picture turn (degrees), or NaN for the pose's default (firearms are shown level).</summary>
        public float IconSpin = float.NaN;
    }

    /// <summary>What a shape builder works from: the item's art description, its definition and a stable seed.</summary>
    public sealed class ShapeArgs
    {
        public readonly ItemArt Art;
        public readonly ItemDefinition Item;
        public readonly int Seed;

        public ShapeArgs(ItemArt art, ItemDefinition item)
        {
            Art = art ?? new ItemArt();
            Item = item;
            Seed = StableHash(item?.Id ?? Art.Shape ?? "");
        }

        /// <summary>Colour <paramref name="index"/> of the art description (sRGB), or the fallback hex.</summary>
        public Rgba C(int index, string fallback) => Rgba.Hex(Art.Color(index, fallback), Rgba.Hex(fallback, new Rgba(0.6f, 0.6f, 0.6f)));

        public float P(string key, float fallback) => Art.Get(key, fallback);

        public bool Flag(string key) => Art.Get(key, 0f) > 0.5f;

        /// <summary>A deterministic value in [0, 1) for small variations (salt keeps uses apart).</summary>
        public float Rand(int salt) => IconCanvas.Hash01(Seed, salt, 17);

        public static int StableHash(string s)
        {
            unchecked
            {
                int h = (int)2166136261;
                foreach (char ch in s) h = (h ^ ch) * 16777619;
                return h & 0x7fffffff;
            }
        }
    }

    /// <summary>Builds the shape into the mesh (in its pose's frame).</summary>
    public delegate void ShapeBuilder(ItemMesh m, ShapeArgs a);

    /// <summary>A registered shape archetype.</summary>
    public sealed class ShapeInfo
    {
        public string Name;
        public ItemPose Pose;
        public ShapeBuilder Build;

        /// <summary>The family file that defines it (for the gallery and the documentation).</summary>
        public string Group;

        /// <summary>See <see cref="ItemModel.IconRoll"/> and <see cref="ItemModel.IconSpin"/>.</summary>
        public float IconRoll;
        public float IconSpin = float.NaN;
    }

    /// <summary>
    /// The item model kit: shape archetypes registered by the family files (<c>ItemShapes.*.cs</c>), and
    /// <see cref="Build"/>, which turns an item's <see cref="ItemArt"/> into a model. The same model gives
    /// the held item, the world drop, the gallery view and the inventory icon (<see cref="ItemIconRenderer"/>).
    /// </summary>
    public static partial class ItemShapes
    {
        private static readonly Dictionary<string, ShapeInfo> Registry = new Dictionary<string, ShapeInfo>(StringComparer.Ordinal);
        private static readonly object Lock = new object();
        private static bool _registered;

        /// <summary>The family files; each adds its archetypes in its <c>Register…</c> method.</summary>
        private static void RegisterAll()
        {
            RegisterContainers();
            RegisterFood();
            RegisterTools();
            RegisterWeapons();
            RegisterClothing();
            RegisterBags();
            RegisterMedical();
            RegisterPaper();
            RegisterElectronics();
            RegisterMaterials();
            RegisterMisc();
            RegisterInstruments();
            RegisterWorkshop();
            RegisterGarden();
            RegisterCrafts();
            RegisterHome();
            RegisterKitchen();
            RegisterOdds();
            RegisterLeftovers();
            RegisterRemains();
            RegisterUtility();
            RegisterFurniture();
            RegisterWallDecor();
            RegisterYard();
            RegisterStorage();
            RegisterLamps();
            RegisterFridges();
            RegisterCookers();
            RegisterWashrooms();
            RegisterAmusements();
            RegisterSickbay();
            RegisterMachines();
            RegisterGlazing();
            RegisterMasks();
            RegisterTow();
        }

        private static void Add(string group, string name, ItemPose pose, ShapeBuilder build, float iconRoll = 0f, float iconSpin = float.NaN)
        {
            if (Registry.ContainsKey(name)) throw new InvalidOperationException($"Item shape '{name}' is registered twice.");
            Registry[name] = new ShapeInfo { Name = name, Pose = pose, Build = build, Group = group, IconRoll = iconRoll, IconSpin = iconSpin };
        }

        private static void Ensure()
        {
            if (_registered) return;
            lock (Lock)
            {
                if (_registered) return;
                RegisterAll();
                _registered = true;
            }
        }

        public static bool Has(string shape)
        {
            Ensure();
            return shape != null && Registry.ContainsKey(shape);
        }

        public static IEnumerable<ShapeInfo> All
        {
            get
            {
                Ensure();
                return Registry.Values;
            }
        }

        /// <summary>
        /// The model of an item: its art description's archetype, or (no art, unknown shape, or a builder error)
        /// the family stand-in, marked <see cref="ItemModel.Fallback"/>.
        /// </summary>
        public static ItemModel Build(ItemDefinition item)
        {
            Ensure();
            ItemArt art = item?.Art;
            if (art != null && !string.IsNullOrEmpty(art.Shape) && Registry.TryGetValue(art.Shape, out ShapeInfo info))
            {
                ItemModel model = TryBuild(info, new ShapeArgs(art, item));
                if (model != null) return model;
            }
            return StandIn(item);
        }

        /// <summary>Builds a shape from an art description alone (gallery and previews).</summary>
        public static ItemModel Build(ItemArt art)
        {
            Ensure();
            if (art != null && Registry.TryGetValue(art.Shape ?? "", out ShapeInfo info))
            {
                ItemModel model = TryBuild(info, new ShapeArgs(art, null));
                if (model != null) return model;
            }
            return StandIn(null);
        }

        private static ItemModel TryBuild(ShapeInfo info, ShapeArgs args)
        {
            var mesh = new ItemMesh();
            try
            {
                info.Build(mesh, args);
            }
            catch (Exception)
            {
                return null;
            }
            if (!mesh.IsWellFormed(out _)) return null;
            return new ItemModel
            {
                Mesh = mesh, Pose = info.Pose, Shape = info.Name, Handle = HandleOf(info.Name, mesh), IconRoll = info.IconRoll, IconSpin = info.IconSpin
            };
        }

        /// <summary>A plain crate in the item's colour: what an item without art looks like (counted as not visualised).</summary>
        private static ItemModel StandIn(ItemDefinition item)
        {
            var mesh = new ItemMesh();
            Rgba c = Rgba.Hex(item?.Color, new Rgba(0.55f, 0.55f, 0.55f));
            mesh.Surface = ItemSurface.Matte;
            Prim.RoundBox(mesh, Xf.Move(0f, 0.06f, 0f), 0.16f, 0.12f, 0.12f, 0.25f, c, 12);
            return new ItemModel { Mesh = mesh, Pose = ItemPose.Upright, Shape = "", Fallback = true };
        }

        // ---------------------------------------------------------------- shared colours and helpers for the family files

        internal static readonly Rgba WoodLight = new Rgba(0.78f, 0.6f, 0.4f);
        internal static readonly Rgba WoodDark = new Rgba(0.52f, 0.36f, 0.22f);
        internal static readonly Rgba Steel = new Rgba(0.72f, 0.74f, 0.77f);
        internal static readonly Rgba DarkSteel = new Rgba(0.34f, 0.35f, 0.37f);
        internal static readonly Rgba Black = new Rgba(0.1f, 0.1f, 0.11f);
        internal static readonly Rgba White = new Rgba(0.95f, 0.94f, 0.91f);
        internal static readonly Rgba RubberBlack = new Rgba(0.13f, 0.13f, 0.14f);
        internal static readonly Rgba Brass = new Rgba(0.78f, 0.63f, 0.3f);
        internal static readonly Rgba Paper = new Rgba(0.93f, 0.91f, 0.85f);
        internal static readonly Rgba Cardboard = new Rgba(0.7f, 0.56f, 0.38f);

        internal static Rgba Mix(Rgba a, Rgba b, float t) => Rgba.Lerp(a, b, t);

        /// <summary>A handle along +X from <paramref name="x0"/> to <paramref name="x1"/>, slightly swelled at the butt.</summary>
        internal static void Handle(ItemMesh m, float x0, float x1, float r, Rgba c, ItemSurface surface = ItemSurface.Wood, float y = 0f)
        {
            m.Surface = surface;
            var path = new P3[6];
            var rad = new float[6];
            for (int i = 0; i < 6; i++)
            {
                float t = i / 5f;
                path[i] = new P3(x0 + (x1 - x0) * t, y, 0f);
                rad[i] = r * (t < 0.12f ? 1.18f : 1f) * (1.06f - 0.12f * t);
            }
            Prim.Tube(m, Xf.Identity, path, rad, 10, c);
        }

        /// <summary>A closed outline in the XY plane from (x, y) pairs, extruded <paramref name="depth"/> thick, centred in Z.</summary>
        internal static void Plate(ItemMesh m, float[] xy, float depth, Rgba face, Rgba? side = null, ItemSurface surface = ItemSurface.Metal, Xf? xf = null)
        {
            m.Surface = surface;
            Prim.Extrude(m, xf ?? Xf.Identity, xy, depth, face, side ?? face);
        }
    }
}
