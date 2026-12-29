using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Content;
using Afterfall.Domain.Corpses;
using Afterfall.Domain.World;

namespace Afterfall.Persistence
{
    public sealed class CorpseDto
    {
        public long Id { get; set; }
        public string Kind { get; set; }
        public string Look { get; set; }
        public string Name { get; set; }
        public Vec3 Position { get; set; }
        public float Yaw { get; set; }
        public BodyFall? Fall { get; set; }
        public bool? OnFace { get; set; }
        public bool? Bitten { get; set; }
        public double DiedAt { get; set; }
        public string Place { get; set; }
        public bool? Searched { get; set; }
        public InventoryDto Contents { get; set; }
        public bool? Held { get; set; }
        public float? FireLeft { get; set; }
    }

    public sealed class GraveDto
    {
        public Vec3 Position { get; set; }
        public float Yaw { get; set; }
        public GraveKind Kind { get; set; }
        public double MadeAt { get; set; }
    }

    public sealed class GasDto
    {
        public Vec3 Position { get; set; }
        public float BurstsIn { get; set; }
        public float Left { get; set; }
        // Absent in saves from before the gas went with its body.
        public long? Body { get; set; }
    }

    public sealed partial class WorldDto
    {
        // The dead and their graves; absent while there are none, and in saves from before bodies stayed.
        public List<CorpseDto> Corpses { get; set; }
        public List<GraveDto> Graves { get; set; }

        // The gas of bloated bodies, and the uncommon infected the survivor knows; absent while there are none.
        public List<GasDto> Gas { get; set; }
        public List<string> KindsMet { get; set; }
    }

    public sealed partial class ZombieDto
    {
        /// <summary>How it last went down; absent for one that only toppled onto its face.</summary>
        public BodyFall? Fall { get; set; }

        public bool? FellBack { get; set; }

        // A screamer's breath and a crawler's length ahead of its feet; absent for all others.
        public float? ScreamIn { get; set; }
        public float? ScreamRest { get; set; }
        public float? Ahead { get; set; }
    }

    public static partial class WorldStateMapper
    {
        static partial void CorpsesToDto(WorldState w, WorldDto dto)
        {
            if (w.Corpses.Count > 0)
            {
                dto.Corpses = new List<CorpseDto>(w.Corpses.Count);
                foreach (CorpseState c in Sorted(w.Corpses))
                    dto.Corpses.Add(new CorpseDto
                    {
                        Id = c.Id.Value, Kind = Said(c.Kind), Look = Said(c.Look), Name = Said(c.Name), Position = c.Position, Yaw = c.Yaw,
                        Fall = c.Fall != BodyFall.Toppled ? c.Fall : (BodyFall?)null, OnFace = c.OnFace ? true : (bool?)null, Bitten = c.Bitten ? true : (bool?)null, DiedAt = c.DiedAt, Place = Said(c.Place),
                        Searched = c.Searched ? true : (bool?)null, Contents = ToDto(c.Contents), Held = c.Held ? true : (bool?)null,
                        FireLeft = c.FireLeft > 0f ? c.FireLeft : (float?)null
                    });
            }
            if (w.KindsMet.Count > 0) dto.KindsMet = new List<string>(w.KindsMet);
            if (w.GasClouds.Count > 0)
            {
                dto.Gas = new List<GasDto>(w.GasClouds.Count);
                foreach (GasCloud g in w.GasClouds) dto.Gas.Add(new GasDto { Position = g.Position, BurstsIn = g.BurstsIn, Left = g.Left, Body = g.Body.IsValid ? g.Body.Value : (long?)null });
            }
            if (w.Graves.Count == 0) return;
            dto.Graves = new List<GraveDto>(w.Graves.Count);
            foreach (GraveState g in w.Graves) dto.Graves.Add(new GraveDto { Position = g.Position, Yaw = g.Yaw, Kind = g.Kind, MadeAt = g.MadeAt });
        }

        static partial void CorpsesFromDto(WorldDto dto, WorldState w, ContentDatabase content, List<string> warnings)
        {
            foreach (CorpseDto c in dto.Corpses ?? new List<CorpseDto>())
                if (c != null)
                    w.AddCorpse(new CorpseState
                    {
                        Id = new EntityId(c.Id), Kind = c.Kind ?? "", Look = c.Look ?? "", Name = c.Name ?? "", Position = c.Position, Yaw = c.Yaw,
                        Fall = c.Fall ?? BodyFall.Toppled, OnFace = c.OnFace ?? false, Bitten = c.Bitten ?? false, DiedAt = c.DiedAt, Place = c.Place ?? "", Searched = c.Searched ?? false,
                        Contents = FromDto(c.Contents, content, null, warnings), Held = c.Held ?? false, FireLeft = c.FireLeft ?? 0f
                    });
            CorpseRules.DressOldDead(w);
            foreach (GraveDto g in dto.Graves ?? new List<GraveDto>())
                if (g != null) w.Graves.Add(new GraveState { Position = g.Position, Yaw = g.Yaw, Kind = g.Kind, MadeAt = g.MadeAt });
            foreach (GasDto g in dto.Gas ?? new List<GasDto>())
                if (g != null) w.GasClouds.Add(new GasCloud { Position = g.Position, BurstsIn = g.BurstsIn, Left = g.Left, Body = new EntityId(g.Body ?? 0) });
            foreach (string kind in dto.KindsMet ?? new List<string>())
                if (!string.IsNullOrEmpty(kind)) w.KindsMet.Add(kind);
        }

        private static string Said(string s) => string.IsNullOrEmpty(s) ? null : s;

        private static void FallToDto(ZombieState z, ZombieDto zd)
        {
            zd.Fall = z.Fall != BodyFall.Toppled ? z.Fall : (BodyFall?)null;
            zd.FellBack = z.FellForward ? (bool?)null : true;
            zd.ScreamIn = z.ScreamIn > 0f ? z.ScreamIn : (float?)null;
            zd.ScreamRest = z.ScreamRest > 0f ? z.ScreamRest : (float?)null;
            zd.Ahead = z.Ahead > 0f ? z.Ahead : (float?)null;
        }

        private static void FallFromDto(ZombieDto zd, ZombieState z)
        {
            z.Fall = zd.Fall ?? BodyFall.Toppled;
            z.FellForward = !(zd.FellBack ?? false);
            z.ScreamIn = zd.ScreamIn ?? 0f;
            z.ScreamRest = zd.ScreamRest ?? 0f;
            z.Ahead = zd.Ahead ?? 0f;
        }
    }
}
