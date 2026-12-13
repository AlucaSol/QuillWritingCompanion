namespace TyperMan.Core;

public enum BookGenre { Fantasy, ScienceFiction, Romance, Drama, Mystery, Poetry, Adventure }
public enum GameplayMode { ActiveManuscript, UnassignedWriting }
public static class GameplayConfig
{
    public const int WritingGoalSize = 5000, DefaultManuscriptTarget = 70000;
    public const int CelebrationMilliseconds = CharacterAnimationConfig.DefaultCelebrationDurationMs, SparkleMilliseconds = 1600, CelebrationParticles = 7;
    public static int Target(BookGenre genre) => genre switch
    {
        BookGenre.Fantasy => 95000, BookGenre.ScienceFiction => 70000, BookGenre.Romance => 60000,
        BookGenre.Drama => 70000, BookGenre.Mystery => 75000, BookGenre.Poetry => 50000,
        BookGenre.Adventure => 80000, _ => DefaultManuscriptTarget
    };
    public static string DisplayName(BookGenre genre) => genre == BookGenre.ScienceFiction ? "Science fiction" : genre.ToString();
}
