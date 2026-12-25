using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using Afterfall.Core;
using Afterfall.Domain.World;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>
    /// The loading page of a chunked world stays until the streets around the survivor stand, and a chunk's streets are laid only
    /// once all its neighbours are there. The game is paused meanwhile, so the wait has to ask for that land itself.
    /// </summary>
    public sealed class OpeningStreetsTests
    {
        // GameController.OpeningSight.
        private const float Sight = 180f;

        [TestCase(GameSettings.HillsideContent, 7043f, 2194f, TestName = "PausedLoad_AtKesselmouth_GetsTheLandItsStreetsNeed")]
        [TestCase("", 40000f, 30600f, TestName = "PausedLoad_InTheOldBasin_GetsTheLandItsStreetsNeed")]
        public void PausedLoad_GetsTheLandItsStreetsNeed(string content, float x, float z)
        {
            GameSettings settings = GameSettings.FromPreset(DifficultyPreset.Survival);
            settings.WorldVersion = 3;
            settings.BasinContent = content;
            GameSession game = NewGameFactory.Create(TestSupport.Content, 20261107, settings);
            WorldLayout layout = game.World.Layout;
            Vec3 at = layout.Ground(x, z);
            game.Player.Position = at;
            game.Streaming.Warm(at); // what loading a save there makes
            game.Paused = true;
            for (int i = 0; i < 120; i++) game.Update(1.0 / 60.0);
            Assert.AreEqual(0, layout.PendingChunks, "A paused game asks for no land");
            Assert.IsNotEmpty(Missing(layout, at), "and what a load makes does not reach round these streets");

            int before = layout.GeneratedChunkCount;
            Wait(layout, at, () => game.Update(1.0 / 60.0));
            Assert.IsEmpty(Missing(layout, at));
            Assert.LessOrEqual(layout.GeneratedChunkCount - before, 16, "Only the chunks in sight and their neighbours are made");
        }

        [TestCase(20)]
        [TestCase(125)]
        public void TheWait_EndsEverywhereOnTheMap(int across)
        {
            float size = across * WorldLayout.ChunkSize;
            var places = new List<Vec3>
            {
                new Vec3(0f, 0f, 0f), new Vec3(size, 0f, size), new Vec3(0f, 0f, size), new Vec3(size * 0.5f, 0f, 0f),
                new Vec3(WorldLayout.ChunkSize * 3f, 0f, WorldLayout.ChunkSize * 5f)
            };
            var rng = new DeterministicRandom(7);
            for (int i = 0; i < 60; i++) places.Add(new Vec3(rng.Range(0f, size), 0f, rng.Range(0f, size)));
            foreach (Vec3 at in places)
            {
                var layout = new WorldLayout { Height = new Flat(across), Chunks = new Empty() };
                Wait(layout, at, () => { });
                Assert.IsEmpty(Missing(layout, at), $"at {at}");
                Assert.LessOrEqual(layout.GeneratedChunkCount, 16, $"at {at}");
                Assert.IsTrue(layout.RequestSurrounded(at, Sight) && layout.PendingChunks == 0, "Nothing more is asked for");
            }
        }

        /// <summary>Asks as the wait does, once a frame, while the views take in what the workers have finished.</summary>
        private static void Wait(WorldLayout layout, Vec3 at, Action frame)
        {
            Stopwatch clock = Stopwatch.StartNew();
            while (!layout.RequestSurrounded(at, Sight))
            {
                Assert.Greater(layout.PendingChunks, 0, "What is missing is being made");
                Assert.Less(clock.Elapsed.TotalSeconds, 120.0);
                frame();
                Thread.Sleep(1);
                layout.IntegrateReady(6);
            }
        }

        /// <summary>Chunks in sight whose streets cannot be laid yet.</summary>
        private static List<string> Missing(WorldLayout layout, Vec3 at)
        {
            var missing = new List<string>();
            for (int z = 0; z < layout.ChunksAcross; z++)
                for (int x = 0; x < layout.ChunksAcross; x++)
                {
                    float nearX = Math.Max(x * WorldLayout.ChunkSize, Math.Min(at.X, (x + 1) * WorldLayout.ChunkSize));
                    float nearZ = Math.Max(z * WorldLayout.ChunkSize, Math.Min(at.Z, (z + 1) * WorldLayout.ChunkSize));
                    if (Vec3.DistanceXZ(at, new Vec3(nearX, 0f, nearZ)) < Sight && !layout.IsSurrounded(x, z)) missing.Add($"{x},{z}");
                }
            return missing;
        }

        private sealed class Flat : HeightSource
        {
            public Flat(int across) => Size = across * WorldLayout.ChunkSize;
            public override int Resolution => 2;
            public override float Size { get; }
            public override float MaxHeight => 1f;
            public override float Get(int x, int z) => 0f;
        }

        private sealed class Empty : IChunkSource
        {
            public float CoarseHeight(float x, float z) => 0f;
            public float MapHeight(float x, float z) => 0f;
            public void BuildTile(int tx, int tz, int res, float cell, float[] heights) { }
            public void Populate(WorldLayout layout, ChunkContent chunk) { }
        }
    }
}
