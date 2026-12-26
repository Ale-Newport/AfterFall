namespace Afterfall.Core
{
    /// <summary>Numbers of things as a player reads them: "1 job", "3 jobs", never "1 job(s)".</summary>
    public static class Counted
    {
        /// <param name="many">The word for any other number; without it an "s" is added.</param>
        public static string Of(int n, string one, string many = null) => $"{n} {(n == 1 ? one : many ?? one + "s")}";
    }
}
