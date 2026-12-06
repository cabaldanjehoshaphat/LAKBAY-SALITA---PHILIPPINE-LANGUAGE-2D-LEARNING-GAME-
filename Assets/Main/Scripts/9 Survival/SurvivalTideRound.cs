using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// SurvivalTideRound
/// The Rising Tide round of Bangka Survival: a 10 by 10 word search that the sea is swallowing. A countdown runs, and every time it reaches zero the water rises
/// one row and dims the letters under it; every word the player finds pushes the water back down one row. The round is won when all the words are found and lost
/// when the water covers the whole grid. Letters under the water can still be picked - the water is the clock, not a wall - because a word can be submerged and
/// every word has to be found to win.
/// It builds its own screen inside the root it is given (grid on the left, the countdown, the count and the word list on the right), because the grid is the same
/// size every time but the words are not. The puzzle comes from the Word Search data of the chosen language through WordSearchGenerator, so it uses the same words
/// and the same generator as the Word Search game.
/// SurvivalGameController starts it with Begin and hears the result through the two callbacks; it keeps the lives, the score, the stage and the end of the run.
/// </summary>
public class SurvivalTideRound : MonoBehaviour
{
    private const int Size = WordSearchGrid.Size;       // 10
    private const float Cell = 84f;
    private const float RiseSeconds = 8f;

    private static readonly Color Ink = new Color32(59, 42, 26, 255);
    private static readonly Color InkSoft = new Color32(107, 82, 55, 255);
    private static readonly Color Cream = new Color32(253, 248, 238, 255);
    private static readonly Color Water = new Color32(58, 130, 210, 215);
    private static readonly Color Picking = new Color32(226, 170, 44, 255);
    private static readonly Color[] FoundColors =
    {
        new Color32(93, 160, 42, 255), new Color32(58, 110, 196, 255), new Color32(232, 116, 28, 255),
        new Color32(138, 64, 199, 255), new Color32(26, 148, 128, 255), new Color32(196, 62, 48, 255)
    };

    private readonly List<Image> cells = new List<Image>();
    private readonly List<TMP_Text> letters = new List<TMP_Text>();
    private readonly List<Image> wordChips = new List<Image>();
    private readonly List<TMP_Text> wordLabels = new List<TMP_Text>();

    private WordSearchGrid grid;
    private RectTransform gridCard;
    private RectTransform waterBar;
    private TMP_Text countdownLabel, foundLabel;
    private Action onSolved, onDrowned;

    private int waterRows;          // how many rows from the bottom are under water
    private int found;
    private float nextRise;
    private bool running;
    private int startRow = -1, startCol = -1, nowRow = -1, nowCol = -1;

    /// <summary>Builds the round and starts it. The language picks the words; the seed keeps the round repeatable, so a replay of the same round deals the same grid.</summary>
    public void Begin(RectTransform root, int language, int seed, Action solved, Action drowned)
    {
        onSolved = solved;
        onDrowned = drowned;
        grid = MakePuzzle(language, seed);
        if (grid == null)
        {
            if (onDrowned != null) onDrowned();   // no words for this language: end the round rather than hang
            return;
        }
        Build(root);
        waterRows = 0;
        found = 0;
        nextRise = RiseSeconds;
        running = true;
        ShowWater();
        ShowFound();
    }

    public void Stop()
    {
        running = false;
    }

    private static WordSearchGrid MakePuzzle(int language, int seed)
    {
        int lang = language < 0 ? Mathf.Abs(seed) % 3 : language;     // a Journey run takes one of the three
        int categories = WordSearchData.CategoryCount(lang);
        if (categories == 0)
        {
            return null;
        }
        var rng = new System.Random(seed);
        for (int attempt = 0; attempt < 12; attempt++)
        {
            WordSearchCategory category = WordSearchData.Category(lang, rng.Next(categories));
            if (category == null || category.puzzles.Count == 0)
            {
                continue;
            }
            WordSearchPuzzleDef puzzle = category.puzzles[rng.Next(category.puzzles.Count)];
            if (puzzle == null || puzzle.words.Count == 0)
            {
                continue;
            }
            WordSearchGrid made = WordSearchGenerator.Generate(puzzle.words, seed + attempt);
            if (made != null)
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
        cells.Clear();
        letters.Clear();
        wordChips.Clear();
        wordLabels.Clear();

        // ---- the grid
        Image card = LibraryUiKit.Box(root, "tide_grid", Cream, true);
        LibraryUiKit.Place(card.rectTransform, 92, 150, Size * Cell + 40, Size * Cell + 40);
        gridCard = card.rectTransform;
        card.raycastTarget = true;
        // the pointer events go to the object the raycast hits, which is this card, not the object this script sits on
        card.gameObject.AddComponent<SurvivalTideInput>().round = this;
        for (int r = 0; r < Size; r++)
        {
            for (int c = 0; c < Size; c++)
            {
                Image cell = LibraryUiKit.Box(card.transform, "cell_" + r + "_" + c, new Color(1f, 1f, 1f, 0f), true);
                LibraryUiKit.Place(cell.rectTransform, 20 + c * Cell, 20 + r * Cell, Cell - 6, Cell - 6);
                cell.raycastTarget = false;
                TMP_Text label = LibraryUiKit.Label(cell.transform, grid.letters[r, c].ToString(), 44, Ink, FontStyles.Bold, TextAlignmentOptions.Center);
                LibraryUiKit.Fill(label.rectTransform);
                cells.Add(cell);
                letters.Add(label);
            }
        }
        Image water = LibraryUiKit.Box(card.transform, "water", Water, false);
        waterBar = water.rectTransform;
        waterBar.anchorMin = new Vector2(0f, 0f);
        waterBar.anchorMax = new Vector2(1f, 0f);
        waterBar.pivot = new Vector2(0.5f, 0f);
        waterBar.offsetMin = new Vector2(0f, 0f);
        waterBar.offsetMax = new Vector2(0f, 0f);
        water.raycastTarget = false;

        // ---- the side panel
        Image panel = LibraryUiKit.Box(root, "tide_panel", Cream, true);
        LibraryUiKit.Place(panel.rectTransform, 1012, 150, 816, 760);
        LibraryUiKit.Label(panel.transform, "Water rises in", 34, InkSoft, FontStyles.Bold, TextAlignmentOptions.MidlineLeft).rectTransform.anchoredPosition = Vector2.zero;
        TMP_Text riseTitle = panel.transform.GetComponentInChildren<TMP_Text>();
        LibraryUiKit.Place(riseTitle.rectTransform, 36, 24, 420, 48);
        countdownLabel = LibraryUiKit.Label(panel.transform, "0:08", 76, new Color32(58, 130, 210, 255), FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
        LibraryUiKit.Place(countdownLabel.rectTransform, 36, 72, 320, 96);
        Image note = LibraryUiKit.Box(panel.transform, "note", new Color32(222, 237, 252, 255), true);
        LibraryUiKit.Place(note.rectTransform, 390, 40, 390, 128);
        TMP_Text noteText = LibraryUiKit.Label(note.transform, "Each word you find pushes the water down one row", 28, new Color32(32, 84, 150, 255), FontStyles.Bold, TextAlignmentOptions.Center, true);
        LibraryUiKit.Place(noteText.rectTransform, 16, 8, 358, 112);
        foundLabel = LibraryUiKit.Label(panel.transform, "Found 0 of 0", 34, Ink, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
        LibraryUiKit.Place(foundLabel.rectTransform, 36, 192, 420, 50);

        for (int i = 0; i < grid.placements.Count; i++)
        {
            float x = 36 + (i % 2) * 392;
            float y = 258 + (i / 2) * 116;
            Image chip = LibraryUiKit.Box(panel.transform, "word_" + i, new Color32(248, 243, 232, 255), true);
            LibraryUiKit.Place(chip.rectTransform, x, y, 372, 100);
            TMP_Text label = LibraryUiKit.Label(chip.transform, grid.placements[i].word, 38, Ink, FontStyles.Bold, TextAlignmentOptions.Center);
            LibraryUiKit.Fill(label.rectTransform);
            wordChips.Add(chip);
            wordLabels.Add(label);
        }
    }

    private void ShowWater()
    {
        if (waterBar != null)
        {
            waterBar.sizeDelta = new Vector2(0f, 20f + waterRows * Cell);
        }
        for (int r = 0; r < Size; r++)
        {
            for (int c = 0; c < Size; c++)
            {
                letters[At(r, c)].color = Drowned(r) ? new Color32(255, 255, 255, 90) : Ink;
            }
        }
    }

    private void ShowFound()
    {
        if (foundLabel != null)
        {
            foundLabel.text = "Found " + found + " of " + grid.placements.Count;
        }
    }

    /// <summary>Row 0 is the TOP row, the same way the generator counts and the same way the cells are placed, so no row ever has to be flipped.</summary>
    private int At(int row, int col)
    {
        return row * Size + col;
    }

    /// <summary>The water comes up from the bottom, so the last rows are the ones it takes first.</summary>
    private bool Drowned(int row)
    {
        return row >= Size - waterRows;
    }

    // ---------------------------------------------------------------- the water clock
    private void Update()
    {
        if (!running)
        {
            return;
        }
        nextRise -= Time.deltaTime;
        if (countdownLabel != null)
        {
            int whole = Mathf.Max(0, Mathf.CeilToInt(nextRise));
            countdownLabel.text = "0:" + whole.ToString("00");
            countdownLabel.color = whole <= 3 ? new Color32(232, 116, 28, 255) : new Color32(58, 130, 210, 255);
        }
        if (nextRise > 0f)
        {
            return;
        }
        nextRise = RiseSeconds;
        waterRows++;
        SoundEffects.Play("ws_wrong", 0.5f);
        ShowWater();
        if (waterRows >= Size)
        {
            running = false;
            if (onDrowned != null) onDrowned();
        }
    }

    // ---------------------------------------------------------------- dragging over the letters
    public void OnPointerDown(PointerEventData eventData)
    {
        if (!running) return;
        CellUnder(eventData, out startRow, out startCol);
        nowRow = startRow;
        nowCol = startCol;
        Paint();
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!running || startRow < 0) return;
        int r, c;
        CellUnder(eventData, out r, out c);
        if (r != nowRow || c != nowCol)
        {
            nowRow = r;
            nowCol = c;
            SoundEffects.Play("ws_select", 0.5f);
            Paint();
        }
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (!running || startRow < 0)
        {
            return;
        }
        Check();
        startRow = startCol = nowRow = nowCol = -1;
        Paint();
    }

    private void CellUnder(PointerEventData eventData, out int row, out int col)
    {
        row = col = -1;
        Vector2 local;
        if (gridCard == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(gridCard, eventData.position, eventData.pressEventCamera, out local))
        {
            return;
        }
        float x = local.x - gridCard.rect.xMin - 20f;
        float y = local.y - gridCard.rect.yMin - 20f;
        int c = Mathf.FloorToInt(x / Cell);
        int r = Size - 1 - Mathf.FloorToInt(y / Cell);   // local y grows upwards, rows grow downwards
        if (r < 0 || r >= Size || c < 0 || c >= Size)
        {
            return;                                  // outside the grid
        }
        // a letter under the water can still be picked: the water is the clock, not a wall. Blocking it made a
        // round unwinnable whenever a whole word was submerged, because every word has to be found to win.
        row = r;
        col = c;
    }

    /// <summary>The cells of the straight line being dragged, or nothing when the drag is not straight.</summary>
    private List<int> Line()
    {
        var list = new List<int>();
        if (startRow < 0 || nowRow < 0)
        {
            return list;
        }
        int dr = nowRow - startRow, dc = nowCol - startCol;
        int steps = Mathf.Max(Mathf.Abs(dr), Mathf.Abs(dc));
        if (steps > 0 && dr != 0 && dc != 0 && Mathf.Abs(dr) != Mathf.Abs(dc))
        {
            return list;                             // not a row, a column or a true diagonal
        }
        int sr = steps == 0 ? 0 : dr / steps, sc = steps == 0 ? 0 : dc / steps;
        for (int i = 0; i <= steps; i++)
        {
            list.Add(At(startRow + sr * i, startCol + sc * i));
        }
        return list;
    }

    private void Paint()
    {
        for (int i = 0; i < cells.Count; i++)
        {
            if (cells[i].color == Picking)
            {
                cells[i].color = new Color(1f, 1f, 1f, 0f);
            }
        }
        foreach (int at in Line())
        {
            if (cells[at].color.a < 0.1f)
            {
                cells[at].color = Picking;
            }
        }
    }

    private void Check()
    {
        List<int> line = Line();
        if (line.Count < 2)
        {
            return;
        }
        for (int i = 0; i < grid.placements.Count; i++)
        {
            WordSearchPlacement p = grid.placements[i];
            if (p.found)
            {
                continue;
            }
            var forward = new List<int>();
            for (int k = 0; k < p.word.Length; k++)
            {
                forward.Add(At(p.row + p.dRow * k, p.col + p.dCol * k));
            }
            var backward = new List<int>(forward);
            backward.Reverse();
            if (Same(line, forward) || Same(line, backward))
            {
                p.found = true;
                found++;
                Color colour = FoundColors[i % FoundColors.Length];
                foreach (int at in forward)
                {
                    cells[at].color = colour;
                    letters[at].color = Color.white;
                }
                wordChips[i].color = colour;
                wordLabels[i].text = "<s>" + p.word + "</s>";
                wordLabels[i].color = Color.white;
                waterRows = Mathf.Max(0, waterRows - 1);      // the sea gives a row back
                nextRise = RiseSeconds;
                SoundEffects.Play("ws_found");
                ShowWater();
                ShowFound();
                if (found >= grid.placements.Count)
                {
                    running = false;
                    if (onSolved != null) onSolved();
                }
                return;
            }
        }
    }

    private static bool Same(List<int> a, List<int> b)
    {
        if (a.Count != b.Count)
        {
            return false;
        }
        for (int i = 0; i < a.Count; i++)
        {
            if (a[i] != b[i]) return false;
        }
        return true;
    }

    /// <summary>How many rows are still dry, which is what the round scores on.</summary>
    public int DryRows
    {
        get { return Mathf.Max(0, Size - waterRows); }
    }
}

/// <summary>
/// SurvivalTideInput
/// Sits on the Rising Tide grid card and hands the pointer on to SurvivalTideRound. It has to be a component of the card itself, because Unity delivers a press
/// to the object the raycast hits (and its parents), and the round lives on the controller's object, which is not one of them.
/// Added by SurvivalTideRound while it builds the grid; nothing has to place it in a scene.
/// </summary>
public class SurvivalTideInput : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    [HideInInspector] public SurvivalTideRound round;

    public void OnPointerDown(PointerEventData eventData)
    {
        if (round != null) round.OnPointerDown(eventData);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (round != null) round.OnDrag(eventData);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (round != null) round.OnPointerUp(eventData);
    }
}
