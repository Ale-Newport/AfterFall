using System;
using Afterfall.Core;

namespace Afterfall.Domain.Events
{
    /// <summary>A simulation system threw during its tick. The others carry on; this is logged as an error.</summary>
    public sealed class SystemFailed : IGameEvent
    {
        public SystemFailed(string system, Exception error, long failures)
        {
            System = system;
            Error = error;
            Failures = failures;
        }

        public string System { get; }
        public Exception Error { get; }
        public long Failures { get; }
        public override string ToString() => $"SystemFailed {System} ({Failures}): {Error?.Message}";
    }
}
