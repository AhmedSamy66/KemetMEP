namespace SprinklersCounter.Models
{
    /// <summary>One row of the result table: a sprinkler family type and how many were counted.</summary>
    internal sealed class SprinklerTypeCount
    {
        public SprinklerTypeCount(string typeName, int count)
        {
            TypeName = typeName;
            Count = count;
        }

        /// <summary>"Family : Type" as shown in the Revit Properties palette.</summary>
        public string TypeName { get; private set; }

        public int Count { get; private set; }
    }
}
