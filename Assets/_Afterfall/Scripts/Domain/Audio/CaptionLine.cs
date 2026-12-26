using System;
using System.Collections.Generic;

namespace Afterfall.Domain.Audio
{
    /// <summary>What a caption means for the survivor. docs/AUDIO.md has the whole table.</summary>
    public enum CaptionRank
    {
        /// <summary>What goes on and asks for nothing: an infected that has noticed nobody, a car radio, thunder far off.</summary>
        Background,

        /// <summary>Something new that is not after the survivor, and what is still looking for them.</summary>
        News,

        /// <summary>It is after the survivor or on its way to them: a chase, blows at a door, a call, a horde.</summary>
        Threat,

        /// <summary>It is about to hurt the survivor, or has just let in what will.</summary>
        Danger
    }

    /// <summary>
    /// The one line of captions. What is about to hurt the survivor comes first, then what is new, then what goes on. Something
    /// new has the line for as long as it takes to read it twice; what goes on (blow after blow at a door) keeps standing for as
    /// long as nothing else is to be told, and makes room for it otherwise.
    /// </summary>
    public sealed class CaptionLine
    {
        /// <summary>A caption stands this long after it was last said (seconds).</summary>
        public const float StandSeconds = 3f;

        /// <summary>It takes this long to read one: what goes on waits for it.</summary>
        public const float ReadSeconds = 1.5f;

        /// <summary>What goes on and was not told for this long is new again.</summary>
        public const float ForgetSeconds = 10f;

        /// <summary>What happens within this many metres of the survivor is a danger to them, further off it is news.</summary>
        public const float BesideMetres = 18f;

        private readonly Dictionary<string, float> _told = new Dictionary<string, float>(StringComparer.Ordinal);
        private string _subject = "";
        private float _since, _levelSince, _heldUntil;

        public string Text { get; private set; } = "";
        public CaptionRank Rank { get; private set; }

        /// <summary>The caption is gone at this moment.</summary>
        public float Until { get; private set; }

        /// <summary>The rank of something that breaks, bursts or gives way so many metres from the survivor.</summary>
        public static CaptionRank At(float metres, float beside = BesideMetres) => metres <= beside ? CaptionRank.Danger : CaptionRank.News;

        /// <summary>
        /// Offers the line a caption at the time <paramref name="now"/>. <paramref name="goesOn"/> names what happens again and
        /// again (the blows at a door, the calls of a crowd), whatever its words are at the moment; null for what happens once.
        /// False when what stands there matters more.
        /// </summary>
        public bool Offer(string text, CaptionRank rank, string goesOn, float now)
        {
            bool once = string.IsNullOrEmpty(goesOn), stands = now < Until;
            if (stands && !once && goesOn == _subject)
            {
                // The same goes on: its words follow it, but that does not hold the line against anything else.
                Text = text;
                Until = now + StandSeconds;
                _told[goesOn] = now;
                return true;
            }
            bool isNew = once || !_told.TryGetValue(goesOn, out float last) || now - last >= ForgetSeconds;
            if (stands && !MakesRoom(rank, once, isNew, now)) return false;
            if (isNew) _heldUntil = now + StandSeconds;
            else if (!stands) _heldUntil = now + ReadSeconds;
            if (!stands || rank != Rank) _levelSince = now;
            _since = now;
            _subject = once ? "" : goesOn;
            Text = text;
            Rank = rank;
            Until = now + StandSeconds;
            if (!once) _told[goesOn] = now;
            return true;
        }

        private bool MakesRoom(CaptionRank rank, bool once, bool isNew, float now)
        {
            // What matters more is told at once. Told again, it lets what came in between be read, but not one thing after the other.
            if (rank > Rank) return isNew || Rank == CaptionRank.Background || now - _levelSince >= ReadSeconds;
            // Of equals the later one, but what goes on comes again and can wait.
            if (rank == Rank) return once || now - _since >= ReadSeconds;
            // What matters less gets its turn once what stands is only going on.
            return once && rank > CaptionRank.Background && now >= _heldUntil;
        }
    }
}
