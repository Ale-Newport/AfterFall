using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Afterfall.Presentation
{
    // The tour's own safety: the report is written line by line, so a crash leaves what was seen, and a chapter that
    // throws or never ends is failed by name and left, so the tour always goes on and always quits.
    public sealed partial class AutoTour
    {
        /// <summary>Seconds (times the patience) without a line in the report before a chapter is given up (longer than a focused scene may take).</summary>
        private const float QuietBudget = 480f;

        /// <summary>After this many chapters given up, the rest would only say the same.</summary>
        private const int MostGivenUp = 4;

        private float _spokeAt;
        private int _givenUp;
        private bool _finished;

        private string ReportPath => Path.Combine(_dir, "tour-report.txt");

        private IEnumerator Start()
        {
            Directory.CreateDirectory(_dir);
            File.WriteAllText(ReportPath, "");
            _spokeAt = Time.realtimeSinceStartup;
            yield return Stepped(Tour(), QuietTooLong, LeaveChapter);
            if (!_finished) Finish();
        }

        /// <summary>Adds to the report on disk at once.</summary>
        private void Append(string text)
        {
            try
            {
                File.AppendAllText(ReportPath, text + "\n");
            }
            catch (IOException)
            {
                // Finish writes the whole report again.
            }
        }

        private string QuietTooLong() =>
            Time.realtimeSinceStartup - _spokeAt > P(QuietBudget) ? $"reported nothing for {P(QuietBudget):0} s" : null;

        /// <summary>Leaves the chapter that went wrong; false when there is nothing left to go on with.</summary>
        private bool LeaveChapter(Stack<IEnumerator> steps, string wrong)
        {
            IEnumerator left = steps.Peek();
            while (steps.Count > 1)
            {
                left = steps.Pop();
                Abandon(left);
                if (ListsChapters(steps.Peek())) break;
            }
            Line($"FAIL: {NameOf(left)} {wrong}");
            Time.timeScale = 1f;
            // The tour itself is what went wrong when it is the only step left.
            return left != steps.Peek() && ++_givenUp < MostGivenUp;
        }

        private static bool ListsChapters(IEnumerator step) => NameOf(step) == nameof(Tour) || NameOf(step) == nameof(ExpansionScenes);

        /// <summary>The method an iterator was written as ("WeatherScene").</summary>
        private static string NameOf(IEnumerator step)
        {
            string type = step.GetType().Name;
            int from = type.IndexOf('<'), to = type.IndexOf('>');
            return from >= 0 && to > from + 1 ? type.Substring(from + 1, to - from - 1) : type;
        }

        /// <summary>Runs what the iterator promised to put back.</summary>
        private static void Abandon(IEnumerator step)
        {
            try
            {
                (step as IDisposable)?.Dispose();
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
        }

        /// <summary>
        /// Steps an iterator and everything it waits on. When <paramref name="late"/> gives a reason, or a step throws,
        /// <paramref name="recover"/> takes off the steps that are given up and says whether to go on.
        /// </summary>
        private IEnumerator Stepped(IEnumerator root, Func<string> late, Func<Stack<IEnumerator>, string, bool> recover)
        {
            var steps = new Stack<IEnumerator>();
            steps.Push(root);
            while (steps.Count > 0)
            {
                string wrong = late();
                bool more = false;
                if (wrong == null)
                {
                    try
                    {
                        more = steps.Peek().MoveNext();
                    }
                    catch (Exception ex)
                    {
                        wrong = "threw " + ex;
                    }
                }
                if (wrong != null)
                {
                    if (recover(steps, wrong)) continue;
                    while (steps.Count > 0) Abandon(steps.Pop());
                    yield break;
                }
                if (!more)
                {
                    steps.Pop();
                    continue;
                }
                object wait = steps.Peek().Current;
                if (wait is IEnumerator inner) steps.Push(inner);
                else if (wait is Coroutine other) steps.Push(Outlast(other));
                else yield return wait;
            }
        }

        /// <summary>Waits for a coroutine of the game without being stuck with it: it never ends when its game is destroyed.</summary>
        private IEnumerator Outlast(Coroutine other)
        {
            bool done = false;
            IEnumerator Await()
            {
                yield return other;
                done = true;
            }
            StartCoroutine(Await());
            while (!done) yield return null;
        }
    }
}
