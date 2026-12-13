namespace TyperMan.Core;

public static class BookTitleGenerator
{
    private static readonly string[] Places = ["Willow", "Winter", "Eldermere", "Dawn", "Ash", "Silver", "Moonlight", "Rain", "Summer", "Autumn"];
    private static readonly string[] Qualities = ["Silent", "Forgotten", "Last", "Hidden", "Distant", "Lost", "Quiet", "Secret", "Golden", "Wandering"];
    private static readonly string[][] Nouns =
    [
        ["Kingdom", "Lantern", "Crown", "Ember", "Spell", "Dragon", "Forest", "Tower"],
        ["Orbit", "Signal", "Protocol", "Star", "Voyager", "Planet", "Horizon", "Satellite"],
        ["Promise", "Letter", "Summer", "Kiss", "Heart", "Garden", "Dance", "Wish"],
        ["Memory", "House", "Goodbye", "Yesterday", "Room", "Family", "Return", "Hour"],
        ["Witness", "Alibi", "Secret", "Shadow", "Clue", "Footprint", "Room", "Disappearance"],
        ["Silence", "Morning", "Wildflower", "Rain", "Fragment", "Light", "River", "Breath"],
        ["Coast", "Mountain", "Map", "Voyage", "Road", "Island", "Compass", "Trail"]
    ];
    private static readonly string[] Templates = ["The {0} {1}", "{1} of {2}", "Beyond the {0} {1}", "The {1} Beneath {2}", "A {1} for {2}", "Where the {0} {1} Sleeps"];
    public static string Generate(BookGenre genre) => string.Format(Templates[Random.Shared.Next(Templates.Length)],
        Qualities[Random.Shared.Next(Qualities.Length)], Nouns[(int)genre][Random.Shared.Next(Nouns[(int)genre].Length)], Places[Random.Shared.Next(Places.Length)]);
}
