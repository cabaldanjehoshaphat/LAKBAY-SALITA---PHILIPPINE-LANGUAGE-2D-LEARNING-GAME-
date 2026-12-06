using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// SurvivalSession
/// Static hand-over for Bangka Survival, the endless mode: which language and which voyage the player chose on the start screen, read by the play scene.
/// Language index: 0 Cebuano, 1 Ilonggo, 2 Tagalog, and Journey (-1) which mixes all three. Voyages:
///  - "free"    Sail as far as you can with 3 lives and a timer. Counts on the online board.
///  - "daily"   The same words for everyone today (the day decides the order). Only the first try of the day is sent to the board.
///  - "relaxed" No timer, for learning at your own pace. Kept on the device only, never sent to the board, because it cannot be compared with a timed run.
/// Also holds the stage the player has sailed to (Luzon, Visayas, Mindanao, Open sea), the seconds a round is given, and the best run of each voyage,
/// which the start screen shows. The six Survival badges read their progress from SurvivalRecords, not from here.
/// </summary>
public static class SurvivalSession
{
    public const string StartScene = "Survival - Start";
    public const string PlayScene = "Survival - Play";
    public const int Journey = -1;

    public const string VoyageFree = "free";
    public const string VoyageDaily = "daily";
    public const string VoyageRelaxed = "relaxed";

    /// <summary>The round at which each stage begins, from the badges: Visayas at 6, Mindanao at 16, Open sea at 31.</summary>
    public static readonly int[] StageStart = { 1, 6, 16, 31 };
    public static readonly string[] StageNames = { "Luzon", "Visayas", "Mindanao", "Open sea" };

    private const string BestKey = "survival.best.";        // + voyage, holds "rounds,score"
    private const string DailyKey = "survival.daily.day";   // the last day the Daily Voyage was played, yyyy-MM-dd

    public static int Language = Journey;
    public static string Voyage = VoyageFree;
    public static string ReturnScene = "3 Language_Selection_Menu";

    /// <summary>3 lives in every voyage; the Relaxed one simply never runs out of time.</summary>
    public const int Lives = 3;

    public static bool Timed(string voyage)
    {
        return voyage != VoyageRelaxed;
    }

    /// <summary>Only a timed voyage may be compared with other players, so only those are sent to the online board.</summary>
    public static bool CountsOnline(string voyage)
    {
        return voyage == VoyageFree || voyage == VoyageDaily;
    }

    public static string VoyageName(string voyage)
    {
        if (voyage == VoyageDaily) return "Daily Voyage";
        if (voyage == VoyageRelaxed) return "Relaxed Voyage";
        return "Free Voyage";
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

    /// <summary>How long one round lasts. The sea gets rougher the further the bangka sails; the Relaxed voyage has no clock at all.</summary>
    public static int RoundSeconds(int roundsFinished, string voyage)
    {
        if (!Timed(voyage))
        {
            return 0;
        }
        switch (StageOf(roundsFinished + 1))
        {
            case 0: return 40;
            case 1: return 34;
            case 2: return 28;
            default: return 22;
        }
    }

    /// <summary>The language of the next round. A Journey run moves through Cebuano, Ilonggo and Tagalog as the bangka sails south.</summary>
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

    // ---------------------------------------------------------------- the best run of each voyage, shown on the start screen
    public class Best
    {
        public int Rounds;
        public int Score;
    }

    public static Best BestOf(string voyage)
    {
        var best = new Best();
        string[] parts = SaveStore.GetString(BestKey + voyage, string.Empty).Split(',');
        if (parts.Length >= 2)
        {
            int.TryParse(parts[0], out best.Rounds);
            int.TryParse(parts[1], out best.Score);
        }
        return best;
    }

    /// <summary>Keeps the better of the two, so a short run never wipes a long one.</summary>
    public static void RecordBest(string voyage, int rounds, int score)
    {
        Best best = BestOf(voyage);
        SaveStore.SetString(BestKey + voyage, Mathf.Max(best.Rounds, rounds) + "," + Mathf.Max(best.Score, score));
        SaveStore.Save();
    }

    public static string Today
    {
        get { return DateTime.Now.ToString("yyyy-MM-dd"); }
    }

    /// <summary>True once the Daily Voyage has been played today. The player may sail it again, but only the first try is sent to the board.</summary>
    public static bool DailyPlayed
    {
        get { return SaveStore.GetString(DailyKey, string.Empty) == Today; }
    }

    public static void MarkDailyPlayed()
    {
        SaveStore.SetString(DailyKey, Today);
        SaveStore.Save();
    }

    /// <summary>The seed of a Daily Voyage, so that everyone gets the same words on the same day.</summary>
    public static int DailySeed
    {
        get
        {
            int seed = 0;
            foreach (char c in Today)
            {
                seed = seed * 31 + c;
            }
            return seed == 0 ? 1 : Mathf.Abs(seed);
        }
    }

    /// <summary>Forgets the best runs and the day of the Daily Voyage (used when the profile is reset).</summary>
    public static void Reset()
    {
        foreach (string voyage in new[] { VoyageFree, VoyageDaily, VoyageRelaxed })
        {
            SaveStore.DeleteKey(BestKey + voyage);
        }
        SaveStore.DeleteKey(DailyKey);
        SaveStore.Save();
    }
}

/// <summary>
/// SurvivalWordPool
/// The words a Survival run draws from: every Wordle level of the chosen language, or of all three for a Journey run, shuffled once at the start of the run.
/// A word that the player misses is put back near the end of the queue, which is what the "Second Chance" badge rewards. The Daily Voyage shuffles with the
/// seed of the day (SurvivalSession.DailySeed), so every player gets the same order on the same day.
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
