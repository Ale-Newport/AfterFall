namespace Afterfall.Domain.Colony
{
    /// <summary>What a colonist is doing, on one line.</summary>
    public static class ColonistWords
    {
        /// <summary>
        /// Their status as it is ("Done: Build Workbench", "On guard — all quiet"). Only the name of the job they are on is told
        /// together with how far it is: "On the way: Build Workbench", "Working: Build Workbench".
        /// </summary>
        /// <param name="job">The description of the job they are on; null without one.</param>
        public static string Line(ColonistActivity activity, string status, string job)
        {
            if (string.IsNullOrEmpty(job) || status != job) return status;
            switch (activity)
            {
                case ColonistActivity.Moving: return "On the way: " + status;
                case ColonistActivity.Working: return "Working: " + status;
                default: return status;
            }
        }
    }
}
