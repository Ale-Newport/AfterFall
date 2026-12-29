namespace Afterfall.Domain.World
{
    /// <summary>What a piece of furniture of a building is called ("dining table"), by its kind in the plan ("dining").</summary>
    public static class FittingNames
    {
        /// <summary>The same over a window: "Dining table".</summary>
        public static string Title(string kind)
        {
            string name = Of(kind);
            return name.Length == 0 ? name : char.ToUpperInvariant(name[0]) + name.Substring(1);
        }

        public static string Of(string kind)
        {
            switch (kind)
            {
                case "tv": return "TV cabinet";
                case "dining": return "dining table";
                case "reading": return "reading table";
                case "prep": return "countertop";
                case "kitchen": return "kitchen cabinets";
                case "display": return "display case";
                case "mailboxes": return "mailboxes";
                case "washer": return "washing machine";
                case "reception": return "reception desk";
                case "luggage": return "luggage cart";
                default: return (kind ?? "").Replace('_', ' ');
            }
        }
    }
}
