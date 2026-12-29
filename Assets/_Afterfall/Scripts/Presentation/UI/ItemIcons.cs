using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Afterfall.Domain.Items;
using Afterfall.Presentation.Art;
using Afterfall.Presentation.Art.Items;
using UnityEngine;

namespace Afterfall.Presentation.UI
{
    /// <summary>
    /// Item icon textures rendered once per item and cached (<see cref="ItemIconRenderer.IconFor"/>: the hand
    /// drawing, else the item's model, else its category symbol), plus the small
    /// UI textures that go with them (slot shading, glyphs). UI code always asks here and never creates
    /// textures itself, so refreshing a window costs no texture work.
    /// </summary>
    public static class ItemIcons
    {
        private static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<string, Texture2D> Glyphs = new Dictionary<string, Texture2D>();
        // Only one batch can be in flight, even across rapid changes of session or catalogue.
        private const int BatchSize = 4;
        private static readonly HashSet<string> Requested = new HashSet<string>();
        private static readonly Queue<ItemDefinition> Pending = new Queue<ItemDefinition>();
        private static Task<List<KeyValuePair<string, byte[]>>> _batch;

        internal static Task FinishWarmup()
        {
            Task running = _batch;
            _batch = null;
            _batchCatalog = _warmCatalog = null;
            Pending.Clear();
            Requested.Clear();
            return running ?? Task.CompletedTask;
        }
        private static ItemCatalog _batchCatalog;
        private static int _uploaded;
        private static Texture2D _slotShade;
        private static ItemCatalog _warmCatalog;

        public static Texture2D Get(ItemDefinition def)
        {
            if (def == null) return null;
            if (Cache.TryGetValue(def.Id, out Texture2D tex) && tex != null) return tex;
            // Not warmed up yet: render it right here (a few milliseconds, once).
            IconCanvas art = ItemIconRenderer.IconFor(def, ItemIconArt.DefaultSize);
            tex = ToTexture(art.ToRgba32(true), art.Size, "icon " + def.Id);
            Cache[def.Id] = tex;
            return tex;
        }

        /// <summary>Whether the icon of <paramref name="def"/> is ready (warmed up or drawn before), so showing it costs nothing.</summary>
        public static bool IsReady(ItemDefinition def) => def != null && Cache.TryGetValue(def.Id, out Texture2D tex) && tex != null;

        /// <summary>What stands in the place of an icon until it is drawn: the symbol of the kind of thing it is, grey.</summary>
        public static Texture2D Stand(ItemDefinition def)
        {
            string kind = (def?.Category ?? ItemCategory.Natural).ToString(), key = "kind " + kind;
            if (Glyphs.TryGetValue(key, out Texture2D tex) && tex != null) return tex;
            IconCanvas art = ItemIconArt.Render(null, kind, "#6A6860", 64);
            tex = ToTexture(art.ToRgba32(true), art.Size, key);
            Glyphs[key] = tex;
            return tex;
        }

        /// <summary>The icon for an item id, or null when the catalogue does not know it.</summary>
        public static Texture2D Get(ItemCatalog catalog, string itemId) =>
            catalog != null && catalog.TryGet(itemId, out ItemDefinition def) ? Get(def) : null;

        private static void SelectCatalog(ItemCatalog catalog)
        {
            if (_warmCatalog == catalog) return;
            _warmCatalog = catalog;
            Pending.Clear();
            Requested.Clear();
        }

        // All queue and cache access stays on the main thread. The worker only
        // sees a snapshot of definitions, never the live inventory or UI.
        internal static void Request(ItemCatalog catalog, ItemDefinition def)
        {
            SelectCatalog(catalog);
            if (def != null && !IsReady(def) && Requested.Add(def.Id)) Pending.Enqueue(def);
        }

        /// <summary>Drain icon requests and upload the finished pixels a few at a time.</summary>
        public static void WarmUp(ItemCatalog catalog, int uploadsPerFrame)
        {
            if (catalog == null || uploadsPerFrame <= 0) return;
            SelectCatalog(catalog);
            if (_batch != null)
            {
                if (!_batch.IsCompleted) return;
                if (_batch.IsFaulted)
                {
                    Debug.LogWarning("Item icon warm-up stopped: " + _batch.Exception.GetBaseException().Message);
                    // Let visible rows retry their requests after a failed batch.
                    if (_batchCatalog == catalog)
                    {
                        Requested.Clear();
                        foreach (var queued in Pending) Requested.Add(queued.Id);
                    }
                }
                else if (_batchCatalog == catalog && !_batch.IsCanceled)
                {
                    var pixels = _batch.Result;
                    for (int i = 0; i < uploadsPerFrame && _uploaded < pixels.Count; i++)
                    {
                        var done = pixels[_uploaded++];
                        Requested.Remove(done.Key);
                        if (Cache.TryGetValue(done.Key, out Texture2D t) && t != null) continue;
                        Cache[done.Key] = ToTexture(done.Value, ItemIconArt.DefaultSize, "icon " + done.Key);
                    }
                    if (_uploaded < pixels.Count) return;
                }
                _batch = null;
                _batchCatalog = null;
            }
            if (Pending.Count == 0) return;
            var jobs = new List<ItemDefinition>(BatchSize);
            while (jobs.Count < BatchSize && Pending.Count > 0)
            {
                var def = Pending.Dequeue();
                if (!IsReady(def)) jobs.Add(def);
                else Requested.Remove(def.Id);
            }
            if (jobs.Count == 0) return;
            _uploaded = 0;
            _batchCatalog = catalog;
            _batch = Task.Run(() =>
            {
                var rendered = new List<KeyValuePair<string, byte[]>>(jobs.Count);
                foreach (ItemDefinition def in jobs)
                {
                    IconCanvas art = ItemIconRenderer.IconFor(def, ItemIconArt.DefaultSize);
                    rendered.Add(new KeyValuePair<string, byte[]>(def.Id, art.ToRgba32(true)));
                }
                return rendered;
            });
        }

        /// <summary>A UI symbol drawn in the icon style ("arrow", "lock", "hand", "clock").</summary>
        public static Texture2D Glyph(string name)
        {
            if (Glyphs.TryGetValue(name, out Texture2D tex) && tex != null) return tex;
            IconCanvas art = ItemIconArt.RenderGlyph(name, 64);
            tex = ToTexture(art.ToRgba32(true), art.Size, "glyph " + name);
            Glyphs[name] = tex;
            return tex;
        }

        /// <summary>
        /// A soft overlay for item slots: a faint sheen at the top, shade toward the bottom and darker
        /// edges, so a slot reads as a recessed well over whatever background colour its state sets.
        /// </summary>
        public static Texture2D SlotShade
        {
            get
            {
                if (_slotShade != null) return _slotShade;
                const int n = 32;
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                {
                    for (int x = 0; x < n; x++)
                    {
                        float v = (y + 0.5f) / n; // 0 at the bottom row (Unity textures are bottom-up)
                        float u = (x + 0.5f) / n;
                        float edge = Mathf.Max(Mathf.Abs(u - 0.5f), Mathf.Abs(v - 0.5f)) * 2f;
                        float vignette = Mathf.SmoothStep(0.55f, 1f, edge) * 0.22f;
                        float bottom = Mathf.Clamp01(0.45f - v) / 0.45f * 0.3f;
                        float top = Mathf.Clamp01(v - 0.6f) / 0.4f * 0.09f;
                        float dark = Mathf.Clamp01(vignette + bottom);
                        // Premultiplied mix of a white sheen over a black shade, stored straight.
                        float a = Mathf.Clamp01(dark + top);
                        float white = a > 0f ? top / a : 0f;
                        px[y * n + x] = new Color32((byte)(white * 255f), (byte)(white * 255f), (byte)(white * 245f), (byte)(a * 255f));
                    }
                }
                _slotShade = new Texture2D(n, n, TextureFormat.RGBA32, false)
                {
                    name = "slot shade",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
                _slotShade.SetPixels32(px);
                _slotShade.Apply(false, true);
                return _slotShade;
            }
        }

        private static Texture2D ToTexture(byte[] rgba, int size, string name)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 0
            };
            tex.SetPixelData(rgba, 0);
            tex.Apply(true, true);
            return tex;
        }
    }
}
