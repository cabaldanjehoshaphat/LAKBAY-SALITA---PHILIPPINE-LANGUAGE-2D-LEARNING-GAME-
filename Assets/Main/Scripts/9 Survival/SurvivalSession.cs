using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// SurvivalSession
/// Static hand-over for Survival Mode, the endless mode: which of the three categories and which language the player chose on the start screen, read by the play scene.
/// The three categories each play one game, round after round, until the three lives are gone:
///  - Wordle Survival      guess the hidden word from a clue, three tries a round (SurvivalGameController)
///  - Crossword Survival   fill a small crossword of about five words against the clock (SurvivalCrosswordRound)
///  - Word Search Survival find the words before the water covers the grid (SurvivalTideRound)
/// Language index: 0 Cebuano, 1 Ilonggo, 2 Tagalog, and Journey (-1) which moves through all three as the run goes on.
/// Also holds the stage the player has reached (Luzon, Visayas, Mindanao, Open sea), the seconds a round is given, and the best run of each category, which the
/// start screen shows. Six of the Survival badges read their progress from SurvivalRecords and count every category together; the four category badges read the bests kept here.
/// </summary>
public static class SurvivalSession
{
    public const string StartScene = "Survival - Start";
    public const string PlayScene = "Survival - Play";
    public const int Journey = -1;

    public const string CatWordle = "wordle";
    public const string CatCrossword = "crossword";
    public const string CatWordSearch = "wordsearch";
    public static readonly string[] Categories = { CatWordle, CatCrossword, CatWordSearch };

    /// <summary>The round at which each stage begins, fixed by the Survival stage badges: Visayas at 6, Mindanao at 16, Open sea at 31.</summary>
    public static readonly int[] StageStart = { 1, 6, 16, 31 };
    public static readonly string[] StageNames = { "Luzon", "Visayas", "Mindanao", "Open sea" };

    private const string BestKey = "survival.best.";        // + category, holds "rounds,score"

    public static string Category = CatWordle;
    public static int Language = Journey;
    public static string ReturnScene = "3 Language_Selection_Menu";

    /// <summary>Three lives in every category.</summary>
    public const int Lives = 3;

    public static string CategoryName(string category)
    {
        if (category == CatCrossword) return "Crossword Survival";
        if (category == CatWordSearch) return "Word Search Survival";
        return "Wordle Survival";
    }

    /// <summary>The short name shown on the round chip while playing.</summary>
    public static string RoundName(string category)
    {
        if (category == CatCrossword) return "Crossword";
        if (category == CatWordSearch) return "Word Search";
        return "Quick Wordle";
    }

    /// <summary>
    /// Every run is timed and goes to the online board. The database function only accepts "free" or "daily", so each run is sent as "free"; the category is kept
    /// on the device. One board therefore covers all three categories until the database learns about them.
    /// </summary>
    public static string OnlineMode
    {
        get { return "free"; }
    }

    /// <summary>0 Luzon (rounds 1-5), 1 Visayas (6-15), 2 Mindanao (16-30), 3 Open sea (31 and up). Pass the number of rounds finished.</summary>
    public static int StageOf(int rounds)
    {
        for (int s = StageStart.Length - 1; s >= 0; s--)
        {
            if (rounds >= StageStart[s])
            {
                return s;
            }
        }
        return 0;
    }

    public static string StageName(int stage)
    {
        return StageNames[Mathf.Clamp(stage, 0, StageNames.Length - 1)];
    }

    /// <summary>How long one round lasts. It gets shorter the further the player sails, and a crossword round is given longer because it has several words.</summary>
    public static int RoundSeconds(int roundsFinished, string category)
    {
        int seconds;
        switch (StageOf(roundsFinished + 1))
        {
            case 0: seconds = 40; break;
            case 1: seconds = 34; break;
            case 2: seconds = 28; break;
            default: seconds = 22; break;
        }
        return category == CatCrossword ? seconds + 30 : seconds;
    }

    /// <summary>The language of the next round. A Journey run moves through Cebuano, Ilonggo and Tagalog as the run goes on.</summary>
    public static int LanguageOfRound(int roundNumber)
    {
        if (Language != Journey)
        {
            return Language;
        }
        return Mathf.Abs(roundNumber - 1) % 3;
    }

    public static string LanguageName(int language)
    {
        if (language == Journey) return "Journey";
        return WordleData.LanguageNames[Mathf.Clamp(language, 0, WordleData.LanguageNames.Length - 1)];
    }

    // ---------------------------------------------------------------- the best run of each category, shown on the start screen
    public class Best
    {
        public int Rounds;
        public int Score;
    }

    public static Best BestOf(string category)
    {
        var best = new Best();
        string[] parts = SaveStore.GetString(BestKey + category, string.Empty).Split(',');
        if (parts.Length >= 2)
        {
            int.TryParse(parts[0], out best.Rounds);
            int.TryParse(parts[1], out best.Score);
        }
        return best;
    }

    /// <summary>Keeps the better of the two, so a short run never wipes a long one.</summary>
    public static void RecordBest(string category, int rounds, int score)
    {
        Best best = BestOf(category);
        SaveStore.SetString(BestKey + category, Mathf.Max(best.Rounds, rounds) + "," + Mathf.Max(best.Score, score));
        SaveStore.Save();
    }

    /// <summary>Forgets the best run of every category (used when the profile is reset).</summary>
    public static void Reset()
    {
        foreach (string category in Categories)
        {
            SaveStore.DeleteKey(BestKey + category);
        }
        SaveStore.DeleteKey("survival.daily.day");      // left over from the voyages this replaced
        SaveStore.Save();
    }
}

/// <summary>
/// SurvivalWordPool
/// The words a Survival run draws from: every Wordle level of the chosen language, or of all three for a Journey run, shuffled once at the start of the run.
/// A word that the player misses is put back near the end of the queue, which is what the "Second Chance" badge rewards.
/// </summary>
public class SurvivalWordPool
{
    public class Entry
    {
        public string Word;
        public string Meaning;
        public string Clue;
        public int Language;
        public bool Missed;        // true when it comes back after the player failed it
    }

    private readonly List<Entry> queue = new List<Entry>();
    private int at;

    public SurvivalWordPool(int language, int seed)
    {
        var all = new List<Entry>();
        foreach (int lang in language == SurvivalSession.Journey ? new[] { 0, 1, 2 } : new[] { language })
        {
            for (int c = 0; c < WordleData.CategoryCount(lang); c++)
            {
                for (int l = 0; l < WordleData.LevelCount(lang, c); l++)
                {
                    WordleLevelDef def = WordleData.Level(lang, c, l);
                    if (def == null || string.IsNullOrEmpty(def.word))
                    {
                        continue;
                    }
                    all.Add(new Entry { Word = def.word.Trim().ToUpperInvariant(), Meaning = def.meaning, Clue = def.clue, Language = lang });
                }
            }
        }

        var rng = new System.Random(seed);
        for (int i = all.Count - 1; i > 0; i--)                 // Fisher-Yates, so the order is the same for the same seed
        {
            int j = rng.Next(i + 1);
            Entry swap = all[i];
            all[i] = all[j];
            all[j] = swap;
        }
        queue.AddRange(all);
    }

    public int Count
    {
        get { return queue.Count; }
    }

    /// <summary>The next word of the run. Returns null only when the language has no words at all.</summary>
    public Entry Next()
    {
        if (queue.Count == 0)
        {
            return null;
        }
        if (at >= queue.Count)
        {
            at = 0;                                             // a very long run starts the list again
        }
        return queue[at++];
    }

    /// <summary>Puts a missed word back a few places later, so the player meets it again in the same run.</summary>
    public void PutBack(Entry entry)
    {
        if (entry == null || queue.Count == 0)
        {
            return;
        }
        entry.Missed = true;
        int where = Mathf.Min(queue.Count, at + 4);
        queue.Insert(where, entry);
    }
}
