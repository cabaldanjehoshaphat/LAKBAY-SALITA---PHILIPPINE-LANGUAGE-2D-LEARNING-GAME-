using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// SurvivalCrosswordRound
/// One round of Crossword Survival: a small crossword of about five short words, made fresh each round by CrosswordBuilder from the Wordle word list of the round's
/// language, and solved against the clock of SurvivalGameController. A whole crossword would take minutes, so the grid is deliberately small.
/// It builds its own screen inside the root it is given (the grid on the left, the clues on the right). Pressing a square picks a word; the letters are typed on the
/// real keyboard or on the keyboard of the play scene, which the controller hands through. A word completed correctly is locked in green; when every word is right
/// the round is won and SurvivalGameController is told through the callback.
/// </summary>
public class SurvivalCrosswordRound : MonoBehaviour
{
    // small enough that the grid and the clues sit above the shared keyboard
    private const float Cell = 62f;

    private static readonly Color Ink = new Color32(59, 42, 26, 255);
    private static readonly Color InkSoft = new Color32(107, 82, 55, 255);
    private static readonly Color Cream = new Color32(253, 248, 238, 255);
    private static readonly Color Block = new Color32(222, 214, 200, 255);
    private static readonly Color Picked = new Color32(252, 238, 198, 255);
    private static readonly Color Current = new Color32(246, 214, 130, 255);
    private static readonly Color Done = new Color32(93, 160, 42, 255);
    private static readonly Color GridLine = new Color32(59, 42, 26, 255);

    private class Square
    {
        public Image Box;
        public TMP_Text Letter;
        public TMP_Text Number;
        public int Row, Col;
        public bool Solved;
    }

    private readonly Dictionary<int, Square> squares = new Dictionary<int, Square>();
    private readonly List<TMP_Text> clueLabels = new List<TMP_Text>();

    private GeneratedPuzzle puzzle;
    private RectTransform gridCard;
    private TMP_Text statusLabel;
    private Action onSolved;

    private int size;
    private int picked = -1;          // index into puzzle.Words
    private int caret;                // which letter of the picked word comes next
    private bool running;

    private int Key(int row, int col)
    {
        return row * 100 + col;
    }

    /// <summary>Builds the round and starts it.</summary>
    public void Begin(RectTransform root, int language, int seed, Action solved)
    {
        onSolved = solved;
        puzzle = MakePuzzle(language, seed);
        if (puzzle == null)
        {
            if (onSolved != null) onSolved();      // nothing to build: do not trap the player
            return;
        }
        size = puzzle.Size;
        Build(root);
        running = true;
        Pick(0);
    }

    public void Stop()
    {
        running = false;
    }

    /// <summary>A small grid from the Wordle words of the language, which are short and already have a child-friendly clue.</summary>
    private static GeneratedPuzzle MakePuzzle(int language, int seed)
    {
        int lang = language < 0 ? Mathf.Abs(seed) % 3 : language;
        var bank = new List<WordEntry>();
        for (int c = 0; c < WordleData.CategoryCount(lang); c++)
        {
            for (int l = 0; l < WordleData.LevelCount(lang, c); l++)
            {
                WordleLevelDef def = WordleData.Level(lang, c, l);
                if (def == null || string.IsNullOrEmpty(def.word))
                {
                    continue;
                }
                string word = def.word.Trim().ToUpperInvariant();
                if (word.Length < 3 || word.Length > 7)
                {
                    continue;
                }
                bank.Add(new WordEntry
                {
                    word = word,
                    translation = def.meaning,
                    definition = def.clue,
                    letters = word.Length,
                    language = WordleData.LanguageNames[lang]
                });
            }
        }
        if (bank.Count < 6)
        {
            return null;
        }
        for (int attempt = 0; attempt < 6; attempt++)
        {
            GeneratedPuzzle made = CrosswordBuilder.Generate(bank, 8, 5, seed + attempt * 37);
            if (made != null && made.Words.Count >= 3)
            {
                return made;
            }
        }
        return null;
    }

    // ---------------------------------------------------------------- the screen
    private void Build(RectTransform root)
    {
        for (int i = root.childCount - 1; i >= 0; i--)
        {
            Destroy(root.GetChild(i).gameObject);
        }
        squares.Clear();
        clueLabels.Clear();

        float side = size * Cell + 40f;
        Image card = LibraryUiKit.Box(root, "crossword_grid", Cream, true);
        LibraryUiKit.Place(card.rectTransform, 170, 160, side, side);
        gridCard = card.rectTransform;

        // the squares that belong to a word
        foreach (PlacedWord w in puzzle.Words)
        {
            for (int k = 0; k < w.Text.Length; k++)
            {
                int row = w.Row + (w.Across ? 0 : k);
                int col = w.Col + (w.Across ? k : 0);
                if (squares.ContainsKey(Key(row, col)))
                {
                    continue;
                }
                // a dark frame behind every square: white squares on the cream card were all but invisible, and the few pixels
                // of frame that show around each face read as the grid lines of a crossword
                // square, not rounded: the rounded sprite's corner radius is fixed, so at this size it turns a square into a circle
                Image frame = LibraryUiKit.Box(card.transform, "sq_" + row + "_" + col, GridLine, false);
                LibraryUiKit.Place(frame.rectTransform, 20 + col * Cell, 20 + row * Cell, Cell, Cell);
                Image box = LibraryUiKit.Box(frame.transform, "face", Color.white, false);
                LibraryUiKit.Place(box.rectTransform, 3, 3, Cell - 6, Cell - 6);
                var sq = new Square
                {
                    Box = box,
                    Row = row,
                    Col = col,
                    Letter = LibraryUiKit.Label(box.transform, string.Empty, 42, Ink, FontStyles.Bold, TextAlignmentOptions.Center),
                    Number = LibraryUiKit.Label(box.transform, string.Empty, 20, InkSoft, FontStyles.Normal, TextAlignmentOptions.TopLeft)
                };
                LibraryUiKit.Fill(sq.Letter.rectTransform);
                LibraryUiKit.Place(sq.Number.rectTransform, 5, 2, 30, 24);
                squares[Key(row, col)] = sq;
            }
        }
        foreach (PlacedWord w in puzzle.Words)
        {
            Square start = squares[Key(w.Row, w.Col)];
            if (string.IsNullOrEmpty(start.Number.text))
            {
                start.Number.text = w.Number.ToString();
            }
        }
        // one click handler for the whole grid, so a square can pick its word
        card.raycastTarget = true;
        card.gameObject.AddComponent<SurvivalCrosswordInput>().round = this;

        // ---- the clues
        Image panel = LibraryUiKit.Box(root, "clue_panel", Cream, true);
        // the panel is sized for the clues, not for the grid: five of them are taller than the grid is
        LibraryUiKit.Place(panel.rectTransform, 900, 160, 920, 580);
        statusLabel = LibraryUiKit.Label(panel.transform, string.Empty, 32, Ink, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
        LibraryUiKit.Place(statusLabel.rectTransform, 32, 20, 780, 50);
        float y = 84f;
        for (int i = 0; i < puzzle.Words.Count; i++)
        {
            PlacedWord w = puzzle.Words[i];
            Image chip = LibraryUiKit.Box(panel.transform, "clue_" + i, new Color32(248, 243, 232, 255), true);
            LibraryUiKit.Place(chip.rectTransform, 28, y, 860, 86);
            string head = w.Number + (w.Across ? " Across" : " Down") + "  ·  " + w.Text.Length + " letters";
            TMP_Text small = LibraryUiKit.Label(chip.transform, head, 21, InkSoft, FontStyles.Normal, TextAlignmentOptions.TopLeft);
            LibraryUiKit.Place(small.rectTransform, 18, 6, 820, 26);
            TMP_Text text = LibraryUiKit.Label(chip.transform, Clue(w), 25, Ink, FontStyles.Normal, TextAlignmentOptions.TopLeft, true);
            LibraryUiKit.Place(text.rectTransform, 18, 32, 820, 48);
            clueLabels.Add(text);
            y += 94f;
        }
        ShowStatus();
    }

    private static string Clue(PlacedWord w)
    {
        string clue = w.Entry != null ? w.Entry.definition : null;
        if (string.IsNullOrEmpty(clue))
        {
            clue = w.Entry != null ? w.Entry.translation : null;
        }
        return string.IsNullOrEmpty(clue) ? "?" : clue;
    }

    private void ShowStatus()
    {
        int done = 0;
        foreach (PlacedWord w in puzzle.Words)
        {
            if (IsRight(w)) done++;
        }
        if (statusLabel != null)
        {
            statusLabel.text = "Solved " + done + " of " + puzzle.Words.Count;
        }
    }

    // ---------------------------------------------------------------- picking and typing
    /// <summary>Called by the input relay when a square is pressed.</summary>
    public void PressAt(Vector2 screenPosition, Camera camera)
    {
        if (!running || gridCard == null)
        {
            return;
        }
        Vector2 local;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(gridCard, screenPosition, camera, out local))
        {
            return;
        }
        int col = Mathf.FloorToInt((local.x - gridCard.rect.xMin - 20f) / Cell);
        int row = Mathf.FloorToInt((gridCard.rect.yMax - 20f - local.y) / Cell);   // rows count downwards
        for (int i = 0; i < puzzle.Words.Count; i++)
        {
            PlacedWord w = puzzle.Words[i];
            for (int k = 0; k < w.Text.Length; k++)
            {
                int r = w.Row + (w.Across ? 0 : k);
                int c = w.Col + (w.Across ? k : 0);
                if (r == row && c == col && !IsRight(w))
                {
                    Pick(i);
                    caret = k;
                    Paint();
                    return;
                }
            }
        }
    }

    private void Pick(int index)
    {
        picked = index;
        caret = 0;
        // if that word is already right, move to the first that is not
        for (int n = 0; n < puzzle.Words.Count && IsRight(puzzle.Words[picked]); n++)
        {
            picked = (picked + 1) % puzzle.Words.Count;
        }
        Paint();
    }

    private void NextWord()
    {
        for (int n = 1; n <= puzzle.Words.Count; n++)
        {
            int at = (picked + n) % puzzle.Words.Count;
            if (!IsRight(puzzle.Words[at]))
            {
                Pick(at);
                return;
            }
        }
    }

    private Square SquareOf(PlacedWord w, int k)
    {
        int row = w.Row + (w.Across ? 0 : k);
        int col = w.Col + (w.Across ? k : 0);
        Square sq;
        return squares.TryGetValue(Key(row, col), out sq) ? sq : null;
    }

    private bool IsRight(PlacedWord w)
    {
        for (int k = 0; k < w.Text.Length; k++)
        {
            Square sq = SquareOf(w, k);
            if (sq == null || sq.Letter.text != w.Text[k].ToString())
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>A letter typed, from the real keyboard or the one on screen.</summary>
    public void TypeLetter(char letter)
    {
        if (!running || picked < 0)
        {
            return;
        }
        PlacedWord w = puzzle.Words[picked];
        if (caret >= w.Text.Length)
        {
            return;
        }
        Square sq = SquareOf(w, caret);
        if (sq != null && !sq.Solved)
        {
            sq.Letter.text = letter.ToString();
        }
        caret = Mathf.Min(caret + 1, w.Text.Length);
        CheckWord(w);
        Paint();
    }

    public void Backspace()
    {
        if (!running || picked < 0)
        {
            return;
        }
        PlacedWord w = puzzle.Words[picked];
        caret = Mathf.Max(0, caret - 1);
        Square sq = SquareOf(w, caret);
        if (sq != null && !sq.Solved)
        {
            sq.Letter.text = string.Empty;
        }
        Paint();
    }

    /// <summary>Enter moves to the next word that is still open.</summary>
    public void Submit()
    {
        if (!running)
        {
            return;
        }
        NextWord();
    }

    private void CheckWord(PlacedWord w)
    {
        if (!IsRight(w))
        {
            return;
        }
        for (int k = 0; k < w.Text.Length; k++)
        {
            Square sq = SquareOf(w, k);
            if (sq != null)
            {
                sq.Solved = true;
            }
        }
        SoundEffects.Play("cw_word_complete");
        ShowStatus();
        foreach (PlacedWord other in puzzle.Words)
        {
            if (!IsRight(other))
            {
                NextWord();
                return;
            }
        }
        running = false;
        if (onSolved != null) onSolved();
    }

    private void Paint()
    {
        foreach (KeyValuePair<int, Square> pair in squares)
        {
            pair.Value.Box.color = pair.Value.Solved ? Done : Color.white;
            pair.Value.Letter.color = pair.Value.Solved ? Color.white : Ink;
        }
        if (picked < 0 || picked >= puzzle.Words.Count)
        {
            return;
        }
        PlacedWord w = puzzle.Words[picked];
        for (int k = 0; k < w.Text.Length; k++)
        {
            Square sq = SquareOf(w, k);
            if (sq != null && !sq.Solved)
            {
                sq.Box.color = k == caret ? Current : Picked;
            }
        }
        for (int i = 0; i < clueLabels.Count && i < puzzle.Words.Count; i++)
        {
            bool right = IsRight(puzzle.Words[i]);
            clueLabels[i].color = right ? Done : (i == picked ? Ink : InkSoft);
            clueLabels[i].fontStyle = i == picked ? FontStyles.Bold : FontStyles.Normal;
        }
    }
}

/// <summary>
/// SurvivalCrosswordInput
/// Sits on the Crossword Survival grid and passes a press to SurvivalCrosswordRound. It has to be a component of the grid itself, because Unity delivers a press to
/// the object the raycast hits and its parents, and the round lives on the controller's object, which is not one of them.
/// </summary>
public class SurvivalCrosswordInput : MonoBehaviour, UnityEngine.EventSystems.IPointerDownHandler
{
    [HideInInspector] public SurvivalCrosswordRound round;

    public void OnPointerDown(UnityEngine.EventSystems.PointerEventData eventData)
    {
        if (round != null) round.PressAt(eventData.position, eventData.pressEventCamera);
    }
}
