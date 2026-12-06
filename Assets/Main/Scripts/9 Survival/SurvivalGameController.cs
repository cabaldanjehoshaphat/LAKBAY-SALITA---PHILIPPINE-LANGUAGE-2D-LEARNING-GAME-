using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// SurvivalGameController
/// Survival Mode of Lakbay Salita (scene "Survival - Play"). It runs the endless round-after-round loop for whichever of the three categories the player chose on
/// the start screen, keeps the lives, the score, the streak and the stage, and ends the run when the three lives are gone:
///  - Wordle Survival      handled here: a clue, three tries at the hidden word, on the shared clock.
///  - Crossword Survival   handed to SurvivalCrosswordRound: a small crossword each round, on the shared clock (given longer).
///  - Word Search Survival handed to SurvivalTideRound: the water rises and the round keeps its own clock, so the shared one is hidden.
/// A round won sails one round further and scores ScoreRules.SurvivalRound; a round lost costs a life, and a Wordle word that was missed comes back later in the
/// run, which is what the "Second Chance" badge rewards. The stages Luzon, Visayas, Mindanao and the open sea begin at the rounds the stage badges expect.
/// At the end of a run it calls SurvivalRecords.RecordRun, LeaderboardService.SubmitSurvivalRun when signed in, and AchievementTracker.CheckAll.
/// Sounds come from Resources/Audio SFX through SoundEffects; presses on the keys and buttons on screen are already heard by SoundEffects.PlayAt, so this script
/// never plays those twice. The screen is built by SurvivalBuilder (Tools > Survival > "Build Survival screens").
/// </summary>
public class SurvivalGameController : MonoBehaviour
{
    private const int Tries = 3;

    [Header("Top bar")]
    [SerializeField] private Button pauseButton;
    [SerializeField] private TMP_Text languageLabel;
    [SerializeField] private TMP_Text roundLabel;
    [SerializeField] private TMP_Text scoreLabel;
    [SerializeField] private TMP_Text streakLabel;
    [SerializeField] private TMP_Text roundTypeLabel;
    [SerializeField] private Image[] lifeIcons;
    [SerializeField] private GameObject timerRoot;
    [SerializeField] private Image timerFill;
    [SerializeField] private TMP_Text timerLabel;

    [Header("Wordle round")]
    [SerializeField] private RectTransform wordleRoot;
    [SerializeField] private TMP_Text clueLabel;
    [SerializeField] private Button hintButton;
    [SerializeField] private TMP_Text hintLabel;
    [SerializeField] private RectTransform gridRoot;
    [SerializeField] private RectTransform keyRoot;

    [Header("The other two rounds")]
    [SerializeField] private RectTransform tideRoot;
    [SerializeField] private RectTransform crosswordRoot;

    [Header("Stage bar")]
    [SerializeField] private Image stageFill;
    [SerializeField] private RectTransform boat;

    [Tooltip("The streak card, the round kind card and the stage bar. Hidden by the rounds that need the whole width.")]
    [SerializeField] private RectTransform sideRoot;

    [Header("Pause")]
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private Button resumeButton;
    [SerializeField] private Button quitButton;

    [Header("Run over")]
    [SerializeField] private GameObject resultPanel;
    [SerializeField] private TMP_Text resultStage;
    [SerializeField] private Image resultFill;
    [SerializeField] private TMP_Text resultRounds;
    [SerializeField] private TMP_Text resultRoundsBest;
    [SerializeField] private TMP_Text resultScore;
    [SerializeField] private TMP_Text resultScoreBest;
    [SerializeField] private TMP_Text resultStreak;
    [SerializeField] private RectTransform wordsRoot;
    [SerializeField] private Button againButton;
    [SerializeField] private Button backButton;

    private static readonly Color Right = new Color32(93, 160, 42, 255);
    private static readonly Color Moved = new Color32(214, 166, 38, 255);
    private static readonly Color Absent = new Color32(136, 128, 118, 255);
    private static readonly Color Empty = new Color32(255, 253, 248, 255);
    private static readonly Color Ink = new Color32(59, 42, 26, 255);
    private static readonly Color InkSoft = new Color32(107, 82, 55, 255);

    private SurvivalWordPool pool;
    private SurvivalWordPool.Entry current;
    private readonly List<SurvivalWordPool.Entry> missed = new List<SurvivalWordPool.Entry>();
    private readonly List<Image> tiles = new List<Image>();
    private readonly List<TMP_Text> tileLabels = new List<TMP_Text>();
    private readonly Dictionary<char, Image> keyImages = new Dictionary<char, Image>();
    private readonly Dictionary<char, TMP_Text> keyLabels = new Dictionary<char, TMP_Text>();

    private SurvivalTideRound tide;
    private SurvivalCrosswordRound crossword;

    private string category;
    private int rounds, score, streak, longestStreak, lives, row, hintsLeft;
    private bool secondChance, paused, over;
    private bool sharedClock;          // the Wordle and Crossword rounds use the clock in the top bar
    private float secondsLeft, roundSeconds;
    private string typed = string.Empty;
    private int lastTick = -1;

    private void Start()
    {
        category = SurvivalSession.Category;
        lives = SurvivalSession.Lives;
        pool = new SurvivalWordPool(SurvivalSession.Language, Random.Range(1, int.MaxValue));

        if (pauseButton != null) pauseButton.onClick.AddListener(() => ShowPause(true));
        if (resumeButton != null) resumeButton.onClick.AddListener(() => ShowPause(false));
        if (quitButton != null) quitButton.onClick.AddListener(Leave);
        if (backButton != null) backButton.onClick.AddListener(Leave);
        if (againButton != null) againButton.onClick.AddListener(() => SceneManager.LoadScene(SurvivalSession.PlayScene));
        if (hintButton != null) hintButton.onClick.AddListener(UseHint);
        if (pausePanel != null) pausePanel.SetActive(false);
        if (resultPanel != null) resultPanel.SetActive(false);

        WireKeyboard();
        StreakTracker.RecordPlay();
        NextRound();
    }

    // ---------------------------------------------------------------- the keyboard on screen
    private void WireKeyboard()
    {
        if (keyRoot == null)
        {
            return;
        }
        foreach (Button key in keyRoot.GetComponentsInChildren<Button>(true))
        {
            string name = key.gameObject.name;
            if (name == "key_enter")
            {
                key.onClick.AddListener(Submit);
            }
            else if (name == "key_back")
            {
                key.onClick.AddListener(Backspace);
            }
            else if (name.StartsWith("key_") && name.Length == 5)
            {
                char letter = name[4];
                key.onClick.AddListener(() => TypeLetter(letter));
                var img = key.GetComponent<Image>();
                var label = key.GetComponentInChildren<TMP_Text>();
                if (img != null) keyImages[letter] = img;
                if (label != null) keyLabels[letter] = label;
            }
        }
    }

    private void Update()
    {
        if (over || paused)
        {
            return;
        }
        if (sharedClock && roundSeconds > 0f)
        {
            secondsLeft -= Time.deltaTime;
            if (secondsLeft <= 0f)
            {
                secondsLeft = 0f;
                ShowTimer();
                SoundEffects.Play("time_up");
                FailRound();
                return;
            }
            ShowTimer();
            int whole = Mathf.CeilToInt(secondsLeft);
            if (whole <= 10 && whole != lastTick)
            {
                lastTick = whole;
                SoundEffects.Play("timer_tick");
            }
        }
        ReadTyping();
    }

    /// <summary>Typing on the real keyboard. The keys on screen are already heard by SoundEffects.PlayAt, so only this path plays its own sound.</summary>
    private void ReadTyping()
    {
        foreach (char c in Input.inputString)
        {
            if (c == '\b')
            {
                SoundEffects.Play("key_delete");
                Backspace();
            }
            else if (c == '\n' || c == '\r')
            {
                SoundEffects.Play("key_enter");
                Submit();
            }
            else if (char.IsLetter(c))
            {
                SoundEffects.Play("key_tap_" + Random.Range(1, 4));
                TypeLetter(char.ToUpperInvariant(c));
            }
        }
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            ShowPause(!paused);
        }
    }

    // ---------------------------------------------------------------- typing goes to whichever round is running
    private void TypeLetter(char letter)
    {
        if (over || paused)
        {
            return;
        }
        if (category == SurvivalSession.CatCrossword)
        {
            if (crossword != null) crossword.TypeLetter(letter);
            return;
        }
        if (category != SurvivalSession.CatWordle || current == null || typed.Length >= current.Word.Length)
        {
            return;
        }
        typed += letter;
        tileLabels[TileAt(row, typed.Length - 1)].text = letter.ToString();
    }

    private void Backspace()
    {
        if (over || paused)
        {
            return;
        }
        if (category == SurvivalSession.CatCrossword)
        {
            if (crossword != null) crossword.Backspace();
            return;
        }
        if (category != SurvivalSession.CatWordle || typed.Length == 0)
        {
            return;
        }
        tileLabels[TileAt(row, typed.Length - 1)].text = string.Empty;
        typed = typed.Substring(0, typed.Length - 1);
    }

    private void Submit()
    {
        if (over || paused)
        {
            return;
        }
        if (category == SurvivalSession.CatCrossword)
        {
            if (crossword != null) crossword.Submit();
            return;
        }
        if (category != SurvivalSession.CatWordle || current == null)
        {
            return;
        }
        if (typed.Length != current.Word.Length)
        {
            SoundEffects.Play("word_invalid");
            return;
        }
        SoundEffects.Play("tile_flip");
        PaintRow();
        if (typed == current.Word)
        {
            WinRound();
            return;
        }
        row++;
        typed = string.Empty;
        if (row >= Tries)
        {
            SoundEffects.Play("ws_wrong");
            FailRound();
        }
    }

    // ---------------------------------------------------------------- starting a round
    private void NextRound()
    {
        if (category == SurvivalSession.CatCrossword)
        {
            StartCrosswordRound();
        }
        else if (category == SurvivalSession.CatWordSearch)
        {
            StartTideRound();
        }
        else
        {
            StartWordleRound();
        }
    }

    /// <summary>Hides every round root, then shows the one the round needs. The keyboard is shared by the rounds that are typed into.</summary>
    private void ShowRoot(RectTransform wanted, bool withSideCards, bool withClock)
    {
        foreach (RectTransform root in new[] { wordleRoot, tideRoot, crosswordRoot })
        {
            if (root != null) root.gameObject.SetActive(root == wanted);
        }
        if (keyRoot != null) keyRoot.gameObject.SetActive(category != SurvivalSession.CatWordSearch);
        if (sideRoot != null) sideRoot.gameObject.SetActive(withSideCards);
        if (timerRoot != null) timerRoot.SetActive(withClock);
        sharedClock = withClock;
        if (withClock)
        {
            roundSeconds = SurvivalSession.RoundSeconds(rounds, category);
            secondsLeft = roundSeconds;
            lastTick = -1;
        }
        else
        {
            roundSeconds = 0f;
        }
        if (roundTypeLabel != null) roundTypeLabel.text = SurvivalSession.RoundName(category);
    }

    private void StartWordleRound()
    {
        current = pool.Next();
        if (current == null)
        {
            EndRun();
            return;
        }
        ShowRoot(wordleRoot, true, true);
        typed = string.Empty;
        row = 0;
        hintsLeft = 1;

        BuildGrid(current.Word.Length);
        foreach (KeyValuePair<char, Image> pair in keyImages)
        {
            pair.Value.color = Empty;
            if (keyLabels.ContainsKey(pair.Key)) keyLabels[pair.Key].color = Ink;
        }
        if (clueLabel != null) clueLabel.text = current.Clue;
        if (hintLabel != null) hintLabel.text = "Hint · " + hintsLeft;
        if (hintButton != null) hintButton.interactable = true;
        ShowHeader();
        ShowTimer();
    }

    private void StartCrosswordRound()
    {
        current = null;
        ShowRoot(crosswordRoot, false, true);
        if (crossword == null)
        {
            crossword = gameObject.AddComponent<SurvivalCrosswordRound>();
        }
        crossword.Begin(crosswordRoot, SurvivalSession.LanguageOfRound(rounds + 1), Random.Range(1, int.MaxValue), RoundWon);
        ShowHeader();
        ShowTimer();
    }

    private void StartTideRound()
    {
        current = null;
        ShowRoot(tideRoot, false, false);
        if (tide == null)
        {
            tide = gameObject.AddComponent<SurvivalTideRound>();
        }
        tide.Begin(tideRoot, SurvivalSession.LanguageOfRound(rounds + 1), Random.Range(1, int.MaxValue), RoundWon, FailRound);
        ShowHeader();
    }

    // ---------------------------------------------------------------- the Wordle grid
    private void BuildGrid(int length)
    {
        tiles.Clear();
        tileLabels.Clear();
        if (gridRoot == null)
        {
            return;
        }
        for (int i = gridRoot.childCount - 1; i >= 0; i--)
        {
            Destroy(gridRoot.GetChild(i).gameObject);
        }
        const float size = 92f, gap = 10f;
        float width = length * size + (length - 1) * gap;
        float left = (gridRoot.rect.width - width) / 2f;
        for (int r = 0; r < Tries; r++)
        {
            for (int c = 0; c < length; c++)
            {
                Image tile = LibraryUiKit.Box(gridRoot, "tile_" + r + "_" + c, Empty, true);
                LibraryUiKit.Place(tile.rectTransform, left + c * (size + gap), r * (size + gap), size, size);
                TMP_Text label = LibraryUiKit.Label(tile.transform, string.Empty, 54, Ink, FontStyles.Bold, TextAlignmentOptions.Center);
                LibraryUiKit.Fill(label.rectTransform);
                tiles.Add(tile);
                tileLabels.Add(label);
            }
        }
    }

    private int TileAt(int r, int c)
    {
        return r * current.Word.Length + c;
    }

    private void UseHint()
    {
        if (over || paused || category != SurvivalSession.CatWordle || current == null || hintsLeft <= 0)
        {
            return;
        }
        for (int c = 0; c < current.Word.Length; c++)
        {
            if (c >= typed.Length || typed[c] != current.Word[c])
            {
                while (typed.Length > c)
                {
                    Backspace();
                }
                TypeLetter(current.Word[c]);
                break;
            }
        }
        hintsLeft--;
        if (hintLabel != null) hintLabel.text = "Hint · " + hintsLeft;
        if (hintButton != null) hintButton.interactable = hintsLeft > 0;
    }

    /// <summary>Colours the row that was sent: green in the right place, gold in the word but elsewhere, grey not in the word.</summary>
    private void PaintRow()
    {
        string word = current.Word;
        var left = new Dictionary<char, int>();
        for (int i = 0; i < word.Length; i++)
        {
            if (typed[i] != word[i])
            {
                left[word[i]] = (left.ContainsKey(word[i]) ? left[word[i]] : 0) + 1;
            }
        }
        for (int i = 0; i < word.Length; i++)
        {
            Color color = Absent;
            if (typed[i] == word[i])
            {
                color = Right;
            }
            else if (left.ContainsKey(typed[i]) && left[typed[i]] > 0)
            {
                color = Moved;
                left[typed[i]]--;
            }
            int at = TileAt(row, i);
            tiles[at].color = color;
            tileLabels[at].color = Color.white;
            PaintKey(typed[i], color);
        }
    }

    /// <summary>A key never goes back to a weaker colour.</summary>
    private void PaintKey(char letter, Color color)
    {
        if (!keyImages.ContainsKey(letter))
        {
            return;
        }
        Color now = keyImages[letter].color;
        if (now == Right || (now == Moved && color == Absent))
        {
            return;
        }
        keyImages[letter].color = color;
        if (keyLabels.ContainsKey(letter)) keyLabels[letter].color = Color.white;
    }

    // ---------------------------------------------------------------- winning and losing a round
    private void WinRound()
    {
        if (current != null && current.Missed)
        {
            secondChance = true;
        }
        RoundWon();
    }

    /// <summary>Shared by all three categories. The seconds left stand in for how comfortably the round was won.</summary>
    private void RoundWon()
    {
        int stageBefore = SurvivalSession.StageOf(rounds);
        int comfort = sharedClock ? Mathf.RoundToInt(secondsLeft) : (tide != null ? tide.DryRows : 0);
        score += ScoreRules.SurvivalRound(comfort, streak);
        rounds++;
        streak++;
        longestStreak = Mathf.Max(longestStreak, streak);
        SoundEffects.Play(SurvivalSession.StageOf(rounds) > stageBefore ? "win_jingle" : "ws_found", 0.85f);
        ShowHeader();
        NextRound();
    }

    private void FailRound()
    {
        streak = 0;
        lives--;
        if (current != null && !missed.Contains(current))
        {
            missed.Add(current);
            pool.PutBack(current);
        }
        ShowHeader();
        if (lives <= 0)
        {
            EndRun();
            return;
        }
        NextRound();
    }

    // ---------------------------------------------------------------- the screen
    private void ShowHeader()
    {
        int stage = SurvivalSession.StageOf(rounds + 1);
        if (languageLabel != null) languageLabel.text = SurvivalSession.LanguageName(current != null ? current.Language : SurvivalSession.Language);
        if (roundLabel != null)
        {
            roundLabel.text = sideRoot != null && sideRoot.gameObject.activeSelf
                ? "Round " + (rounds + 1) + " · " + SurvivalSession.StageName(stage)
                : SurvivalSession.RoundName(category) + " · Round " + (rounds + 1);
        }
        if (scoreLabel != null) scoreLabel.text = "Score " + score.ToString("N0");
        if (streakLabel != null) streakLabel.text = streak.ToString();
        for (int i = 0; i < lifeIcons.Length; i++)
        {
            if (lifeIcons[i] != null)
            {
                lifeIcons[i].color = i < lives ? new Color32(214, 166, 38, 255) : new Color32(222, 216, 206, 255);
            }
        }
        float through = Mathf.Clamp01(rounds / 30f);
        if (stageFill != null) stageFill.rectTransform.anchorMax = new Vector2(through, 1f);
        if (boat != null) boat.anchorMin = boat.anchorMax = new Vector2(through, 1f);
    }

    private void ShowTimer()
    {
        if (!sharedClock || timerLabel == null)
        {
            return;
        }
        int whole = Mathf.CeilToInt(secondsLeft);
        timerLabel.text = (whole / 60) + ":" + (whole % 60).ToString("00");
        timerLabel.color = whole <= 10 ? new Color32(232, 116, 28, 255) : Ink;
        if (timerFill != null && roundSeconds > 0f)
        {
            timerFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(secondsLeft / roundSeconds), 1f);
        }
    }

    private void ShowPause(bool show)
    {
        if (over)
        {
            return;
        }
        paused = show;
        if (pausePanel != null) pausePanel.SetActive(show);
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            SoundEffects.Play(show ? "ui_open" : "ui_close");
        }
    }

    private void Leave()
    {
        SceneManager.LoadScene(SurvivalSession.StartScene);
    }

    // ---------------------------------------------------------------- the end of the run
    private void EndRun()
    {
        over = true;
        if (tide != null) tide.Stop();
        if (crossword != null) crossword.Stop();
        int stage = SurvivalSession.StageOf(rounds);
        var run = new SurvivalRun
        {
            Rounds = rounds,
            Score = score,
            LongestStreak = longestStreak,
            Stage = stage,
            JourneyLanguage = SurvivalSession.Language == SurvivalSession.Journey,
            SecondChance = secondChance
        };

        SurvivalRecords.Data before = SurvivalRecords.Load();
        SurvivalRecords.RecordRun(run);
        SurvivalSession.RecordBest(category, rounds, score);

        if (CloudSave.SignedIn)
        {
            LeaderboardService.SubmitSurvivalRun(SurvivalSession.OnlineMode, SurvivalSession.Language, run, delegate (LeaderboardService.BoardState state)
            {
                if (state != LeaderboardService.BoardState.Ok)
                {
                    Debug.LogWarning("Survival: the run was not sent to the board (" + state + ")");
                }
            });
        }
        AchievementTracker.CheckAll(true);
        ShowResult(run, before);
    }

    private void ShowResult(SurvivalRun run, SurvivalRecords.Data before)
    {
        if (resultPanel == null)
        {
            Leave();
            return;
        }
        if (sideRoot != null) sideRoot.gameObject.SetActive(true);
        resultPanel.SetActive(true);
        SoundEffects.Play("ui_open");
        if (resultStage != null) resultStage.text = run.Rounds == 0 ? "The run ended at the shore" : "You reached " + Article(run.Stage);
        if (resultFill != null) resultFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(run.Rounds / 30f), 1f);
        if (resultRounds != null) resultRounds.text = run.Rounds.ToString("N0");
        if (resultScore != null) resultScore.text = run.Score.ToString("N0");
        if (resultStreak != null) resultStreak.text = run.LongestStreak.ToString("N0");
        if (resultRoundsBest != null) resultRoundsBest.text = "Best: " + Mathf.Max(before.BestRounds, run.Rounds).ToString("N0");
        if (resultScoreBest != null) resultScoreBest.text = "Best: " + Mathf.Max(before.BestScore, run.Score).ToString("N0");
        BuildReview();
    }

    private static string Article(int stage)
    {
        return stage == 1 ? "the Visayas" : SurvivalSession.StageName(stage);
    }

    /// <summary>The Wordle words the player missed, with their meaning and a star that keeps them in the Library favorites.</summary>
    private void BuildReview()
    {
        if (wordsRoot == null)
        {
            return;
        }
        for (int i = wordsRoot.childCount - 1; i >= 0; i--)
        {
            Destroy(wordsRoot.GetChild(i).gameObject);
        }
        int shown = Mathf.Min(missed.Count, 3);
        for (int i = 0; i < shown; i++)
        {
            SurvivalWordPool.Entry entry = missed[i];
            RectTransform line = LibraryUiKit.NewRect("word_" + i, wordsRoot);
            LibraryUiKit.Place(line, 0, i * 62f, wordsRoot.rect.width, 56f);
            TMP_Text word = LibraryUiKit.Label(line, entry.Word, 34, Ink, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            LibraryUiKit.Place(word.rectTransform, 0, 0, 220, 56);
            TMP_Text meaning = LibraryUiKit.Label(line, entry.Meaning, 32, InkSoft, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
            LibraryUiKit.Place(meaning.rectTransform, 230, 0, 300, 56);
            TMP_Text lang = LibraryUiKit.Label(line, WordleData.LanguageNames[entry.Language], 26, InkSoft, FontStyles.Normal, TextAlignmentOptions.MidlineRight);
            LibraryUiKit.Place(lang.rectTransform, 540, 0, 160, 56);

            Image star = LibraryUiKit.Icon(line, "star", LibraryUiKit.Star, LibraryFavoritesStore.IsFavorite(entry.Language, entry.Word) ? LibraryUiKit.Accent : LibraryUiKit.StarOff);
            LibraryUiKit.Place(star.rectTransform, 716, 10, 38, 38);
            SurvivalWordPool.Entry captured = entry;
            LibraryUiKit.MakeButton(star, delegate
            {
                bool on = LibraryFavoritesStore.Toggle(captured.Language, captured.Word);
                star.color = on ? LibraryUiKit.Accent : LibraryUiKit.StarOff;
            });
        }
    }
}
