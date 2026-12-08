using System.Collections.Generic;
using Afterfall.Domain.Items;
using Afterfall.Presentation.Art;
using Afterfall.Presentation.Art.Items;
using UnityEngine;
using UnityEngine.Rendering;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The Unity side of the item model kit (<see cref="ItemShapes"/>): one mesh per item with a submesh per
    /// <see cref="ItemSurface"/>, and the shared object-space material of each surface. Vertex colours are
    /// authored as sRGB and stored linear, so items vary through vertex colours and share a dozen materials.
    /// </summary>
    public static class ItemModelMeshes
    {
        /// <summary>A built item model: the mesh and the material of each of its submeshes.</summary>
        public sealed class Built
        {
            public Mesh Mesh;
            public Material[] Materials;
            public ItemModel Model;
        }

        private static readonly Dictionary<string, Built> Cache = new Dictionary<string, Built>();

        /// <summary>True when the item has an art description the kit can build (otherwise the older sculpted models apply).</summary>
        public static bool Covers(ItemDefinition item) => item?.Art != null && ItemShapes.Has(item.Art.Shape);

        /// <summary>The kit model of an item (cached per item), or null when <see cref="Covers"/> is false or the shape failed.</summary>
        public static Built For(ItemDefinition item)
        {
            if (!Covers(item)) return null;
            if (Cache.TryGetValue(item.Id, out Built b) && b.Mesh != null) return b;
            ItemModel model = ItemShapes.Build(item);
            if (model.Fallback) return null;
            b = ToUnity(model, "item " + item.Id);
            Cache[item.Id] = b;
            return b;
        }

        /// <summary>
        /// The item drawn as another shape of the kit with its own colours and sizes (an umbrella opened in the hand), cached
        /// per item and shape; null when the item has no art or the shape is unknown or failed.
        /// </summary>
        public static Built As(ItemDefinition item, string shape)
        {
            if (item?.Art == null || !ItemShapes.Has(shape)) return null;
            string key = item.Id + "|" + shape;
            if (Cache.TryGetValue(key, out Built b) && b.Mesh != null) return b;
            var art = new ItemArt { Shape = shape, Colors = item.Art.Colors, P = item.Art.P, Mark = item.Art.Mark };
            ItemModel model = ItemShapes.Build(art);
            if (model.Fallback) return null;
            b = ToUnity(model, "item " + key);
            Cache[key] = b;
            return b;
        }

        /// <summary>A model from an art description alone (gallery), not cached.</summary>
        public static Built For(ItemArt art, string name) => ToUnity(ItemShapes.Build(art), name);

        public static Built ToUnity(ItemModel model, string name)
        {
            ItemMesh m = model.Mesh;
            int n = m.VertexCount;
            var verts = new Vector3[n];
            var normals = new Vector3[n];
            var colors = new Color[n];
            for (int i = 0; i < n; i++)
            {
                P3 p = m.Positions[i], q = m.Normals[i];
                verts[i] = new Vector3(p.X, p.Y, p.Z);
                normals[i] = new Vector3(q.X, q.Y, q.Z);
                Rgba c = m.Colors[i];
                colors[i] = new Color(c.R, c.G, c.B, c.A).linear;
            }
            var mesh = new Mesh { name = name };
            if (n > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.colors = colors;
            var materials = new List<Material>();
            mesh.subMeshCount = m.Triangles.Count;
            int sub = 0;
            foreach (KeyValuePair<ItemSurface, List<int>> g in m.Triangles)
            {
                mesh.SetTriangles(g.Value, sub++, false);
                materials.Add(MaterialOf(g.Key));
            }
            mesh.RecalculateBounds();
            return new Built { Mesh = mesh, Materials = materials.ToArray(), Model = model };
        }

        /// <summary>The shared material of a surface; colour comes from the vertex colours.</summary>
        public static Material MaterialOf(ItemSurface s)
        {
            switch (s)
            {
                case ItemSurface.Wood: return MaterialLibrary.Surface(Art.Surface.Wood, Color.white, objectSpace: true, tileScale: 0.2f);
                case ItemSurface.Metal: return MaterialLibrary.Surface(Art.Surface.Metal, Color.white, objectSpace: true, tileScale: 0.25f);
                case ItemSurface.Painted: return MaterialLibrary.Surface(Art.Surface.PaintedMetal, Color.white, objectSpace: true, tileScale: 0.3f);
                case ItemSurface.Rust: return MaterialLibrary.Surface(Art.Surface.Rust, Color.white, objectSpace: true, tileScale: 0.3f);
                case ItemSurface.Fabric: return MaterialLibrary.Surface(Art.Surface.Fabric, Color.white, objectSpace: true);
                case ItemSurface.Knit: return MaterialLibrary.Surface(Art.CharacterSurfaces.Knit, Color.white, objectSpace: true);
                case ItemSurface.Leather: return MaterialLibrary.Surface(Art.Surface.Leather, Color.white, objectSpace: true, tileScale: 0.4f);
                case ItemSurface.Rubber: return MaterialLibrary.Surface(Art.Surface.Rubber, Color.white, objectSpace: true, tileScale: 0.4f);
                case ItemSurface.Glass: return MaterialLibrary.Surface(Art.Surface.Glass, Color.white, objectSpace: true, tileScale: 0.3f);
                case ItemSurface.Stone: return MaterialLibrary.Surface(Art.Surface.Rock, Color.white, objectSpace: true, tileScale: 0.08f);
                case ItemSurface.Liquid: return MaterialLibrary.Surface(Art.Surface.Plain, Color.white, 0.85f, objectSpace: true);
                case ItemSurface.Matte: return MaterialLibrary.Surface(Art.Surface.Plain, Color.white, 0.06f, objectSpace: true);
                default: return MaterialLibrary.Surface(Art.Surface.Plain, Color.white, 0.35f, objectSpace: true);
            }
        }

        /// <summary>
        /// Where a model sits in the fist, as a local offset: tools and weapons are built around their grip;
        /// everything else is held at the middle of its bounds.
        /// </summary>
        public static Vector3 GripOffset(Built b) =>
            b.Model.Pose == ItemPose.Handled ? Vector3.zero : -b.Mesh.bounds.center;

        /// <summary>
        /// How a model rests on the ground or a shelf: its local rotation and the offset that puts its lowest
        /// point on y = 0 (tools lie on their side, garments lie face up).
        /// </summary>
        public static void RestingPose(Built b, out Quaternion rotation, out Vector3 offset)
        {
            switch (b.Model.Pose)
            {
                case ItemPose.Handled: rotation = Quaternion.Euler(90f, 0f, 0f); break;
                case ItemPose.Garment: rotation = Quaternion.Euler(-90f, 0f, 0f); break;
                default: rotation = Quaternion.identity; break;
            }
            Bounds bounds = b.Mesh.bounds;
            float minY = float.MaxValue;
            Vector3 c = bounds.center, e = bounds.extents;
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3(c.x + ((i & 1) == 0 ? -e.x : e.x), c.y + ((i & 2) == 0 ? -e.y : e.y), c.z + ((i & 4) == 0 ? -e.z : e.z));
                minY = Mathf.Min(minY, (rotation * corner).y);
            }
            Vector3 mid = rotation * c;
            offset = new Vector3(-mid.x, -minY, -mid.z);
        }
    }
}
