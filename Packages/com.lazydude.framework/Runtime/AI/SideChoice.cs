namespace LazyDude.AI
{
    /// <summary>To which side a character goes that has the choice, seen from itself.</summary>
    public enum SideChoice
    {
        /// <summary>By luck, and to the other one when this one is not free.</summary>
        Either,
        /// <summary>To its own left.</summary>
        Left,
        /// <summary>To its own right.</summary>
        Right,
        /// <summary>On to the side that it went to last in this fight, to get all the way around its target. By luck when it did not go to any yet.</summary>
        SameAsBefore,
        /// <summary>Back to the other side than last in this fight. By luck when it did not go to any yet.</summary>
        OtherThanBefore,
    }

    /// <summary>What a <see cref="SideChoice"/> comes to.</summary>
    public static class SideChoiceExtensions
    {
        /// <summary>The side that is meant: 1 its own right, -1 its left, 0 either of them.</summary>
        /// <param name="choice">What was chosen.</param>
        /// <param name="before">Where it went last, see <see cref="MovesetInstance.LastSide"/>; 0 nowhere yet.</param>
        public static int After(this SideChoice choice, int before) => choice switch
        {
            SideChoice.Left => -1,
            SideChoice.Right => 1,
            SideChoice.SameAsBefore => before,
            SideChoice.OtherThanBefore => -before,
            _ => 0,
        };

        /// <summary>In words, for the description of a move; empty for either side.</summary>
        public static string InWords(this SideChoice choice) => choice switch
        {
            SideChoice.Left => "to its left",
            SideChoice.Right => "to its right",
            SideChoice.SameAsBefore => "to the same side as before",
            SideChoice.OtherThanBefore => "to the other side than before",
            _ => "",
        };
    }
}
