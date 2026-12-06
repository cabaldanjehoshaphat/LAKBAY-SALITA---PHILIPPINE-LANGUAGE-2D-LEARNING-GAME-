using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static LearnSceneBuilder;

/// <summary>
/// SurvivalBuilder
/// Editor tool that builds the two screens of Bangka Survival. Menu: Tools > Survival > "Build Survival screens". It makes
///  - "Survival - Start" (Assets/Main/Scenes/9 Survival): back arrow, title, the four language chips, the three category cards with their best run, the stage map
///    panel and the Set sail button, driven by SurvivalStartController,
///  - "Survival - Play": the top bar (pause, language, round and stage, timer, lives, score), the clue card with the hint button, the tile grid root, the stage bar
///    with the bangka, the on-screen keyboard, the pause window and the Voyage over card, driven by SurvivalGameController,
/// and adds both to Build Settings after "6 Trophies". The tile grid and the review list are left empty here: the controller builds them while playing, because
/// their size depends on the word.
/// Safe to run again: both scenes are written from scratch. All coordinates are in the 1920x1080 layout, measured from the top left.
/// </summary>
public static class SurvivalBuilder
{
    private const string Folder = "Assets/Main/Scenes/9 Survival";
    private const string StartPath = Folder + "/Survival - Start.unity";
    private const string PlayPath = Folder + "/Survival - Play.unity";
    private const string HubPath = "Assets/Main/Scenes/1 Menu/3 Language_Selection_Menu.unity";
    private const string BackSprite = "Assets/Main/Sprites/1 Menu/back_button.png";

    private static readonly Color Cream = new Color32(253, 248, 238, 255);
    private static readonly Color Ink = new Color32(59, 42, 26, 255);
    private static readonly Color InkSoft = new Color32(107, 82, 55, 255);
    private static readonly Color Green = new Color32(93, 160, 42, 255);
    private static readonly Color Orange = new Color32(232, 116, 28, 255);
    private static readonly Color Teal = new Color32(26, 148, 128, 255);
    private static readonly Color Sea = new Color32(214, 229, 243, 255);
    private static readonly Color Track = new Color32(228, 221, 208, 255);

    [MenuItem("Tools/Survival/Build Survival screens")]
    public static void BuildMenu()
    {
        Debug.Log(BuildAll());
    }

    public static string BuildAll()
    {
        if (!AssetDatabase.IsValidFolder(Folder))
        {
            AssetDatabase.CreateFolder("Assets/Main/Scenes", "9 Survival");
        }
        string a = BuildStart();
        string b = BuildPlay();
        AddToBuildSettings();
        string c = AddToHub();
        AssetDatabase.SaveAssets();
        return a + " | " + b + " | " + c;
    }

    /// <summary>Adds the Bangka Survival card to the games hub, under Word Search, in the same shape as the other three. The card hides itself while the mode is switched off.</summary>
    private static string AddToHub()
    {
        var scene = EditorSceneManager.OpenScene(HubPath, OpenSceneMode.Single);
        GameObject wordSearch = GameObject.Find("word_search_card");
        if (wordSearch == null)
        {
            return "SKIPPED the hub (word_search_card was not found)";
        }
        Transform ui = wordSearch.transform.parent;
        Transform old = ui.Find("survival_card");
        if (old != null)
        {
            Object.DestroyImmediate(old.gameObject);
        }

        Image card = LibraryUiKit.Box(ui, "survival_card", Cream, true);
        LibraryUiKit.Place(card.rectTransform, 96, 840, 998, 178);
        Image icon = LibraryUiKit.Box(card.transform, "Icon", new Color32(58, 110, 196, 255), true);
        LibraryUiKit.Place(icon.rectTransform, 28, 27, 124, 124);
        Lab(icon.transform, "S", 86, Color.white, true, TextAlignmentOptions.Center, 0, 0, 124, 124);
        Lab(card.transform, "Survival Mode", 54, Ink, true, TextAlignmentOptions.MidlineLeft, 184, 26, 560, 70);
        Lab(card.transform, "Endless mode · 3 lives", 31, InkSoft, false, TextAlignmentOptions.MidlineLeft, 184, 100, 640, 44);
        Image pill = LibraryUiKit.Box(card.transform, "Pill", new Color32(245, 237, 219, 255), true);
        LibraryUiKit.Place(pill.rectTransform, 670, 60, 300, 58);
        TextMeshProUGUI best = Lab(pill.transform, "Not sailed yet", 28, InkSoft, false, TextAlignmentOptions.Center, 0, 0, 300, 58);
        Button button = MakeButton(card);
        card.transform.SetSiblingIndex(wordSearch.transform.GetSiblingIndex() + 1);

        var entry = card.gameObject.AddComponent<SurvivalEntry>();
        var so = new SerializedObject(entry);
        SetRef(so, "card", button);
        SetRef(so, "bestLabel", best);
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return "Survival card added to the games hub";
    }

    // ---------------------------------------------------------------- helpers
    /// <summary>Makes an image stretch over its parent so the controller can shorten it by moving anchorMax.x (used for the timer and the stage bars).</summary>
    private static void Stretch(Image img)
    {
        RectTransform r = img.rectTransform;
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
    }

    private static Image Card(Transform parent, string name, float x, float y, float w, float h, Color color)
    {
        Image img = LibraryUiKit.Box(parent, name, color, true);
        LibraryUiKit.Place(img.rectTransform, x, y, w, h);
        return img;
    }

    private static Button BackArrow(Transform ui)
    {
        Sprite arrow = AssetDatabase.LoadAssetAtPath<Sprite>(BackSprite);
        Image back;
        if (arrow != null)
        {
            back = LibraryUiKit.Icon(ui, "back_button", arrow, Color.white);
            back.preserveAspect = true;
            LibraryUiKit.Place(back.rectTransform, 42, 36, 138, 128);
        }
        else
        {
            back = LibraryUiKit.Icon(ui, "back_button", LibraryUiKit.Circle, Cream);
            LibraryUiKit.Place(back.rectTransform, 48, 40, 112, 112);
        }
        return MakeButton(back);
    }

    // ---------------------------------------------------------------- the start screen
    private static string BuildStart()
    {
        Image bg;
        Transform canvas = NewScene(out bg);
        RectTransform ui = LibraryUiKit.NewRect("SurvivalStartUI", canvas);
        LibraryUiKit.Fill(ui);
        BuildSky(canvas, ui, bg, "SurvivalTheme");

        Button back = BackArrow(ui);
        TextMeshProUGUI title;
        Pill(ui, "title_chip", "Survival Mode", 216, 56, 520, 96, Cream, Ink, 52, true, out title);

        // ---- the stages, on the left where the map sits in the design
        Image map = Card(ui, "stage_card", 160, 230, 620, 690, new Color(1f, 1f, 1f, 0.55f));
        Lab(map.transform, "How far you get", 38, Ink, true, TextAlignmentOptions.MidlineLeft, 40, 24, 540, 60);
        string[] stages = { "Luzon", "Visayas", "Mindanao", "Open sea" };
        string[] ranges = { "Rounds 1 – 5", "Rounds 6 – 15", "Rounds 16 – 30", "Round 31 and on" };
        Color[] colors = { new Color32(58, 110, 196, 255), new Color32(226, 170, 44, 255), new Color32(196, 62, 48, 255), new Color32(26, 148, 128, 255) };
        for (int i = 0; i < stages.Length; i++)
        {
            float y = 108 + i * 124;
            Image dot = LibraryUiKit.Icon(map.transform, "dot_" + i, LibraryUiKit.Circle, colors[i]);
            LibraryUiKit.Place(dot.rectTransform, 44, y + 22, 44, 44);
            Lab(map.transform, stages[i], 36, Ink, true, TextAlignmentOptions.MidlineLeft, 110, y, 420, 50);
            Lab(map.transform, ranges[i], 28, InkSoft, false, TextAlignmentOptions.MidlineLeft, 110, y + 46, 420, 44);
        }
        TextMeshProUGUI mapNote = Lab(map.transform, "Three lives. A wrong word costs one, and the word comes back later in the run.",
                                      26, InkSoft, false, TextAlignmentOptions.TopLeft, 44, 586, 536, 86);
        mapNote.enableWordWrapping = true;

        // ---- language chips
        Lab(ui, "Language", 34, Ink, true, TextAlignmentOptions.MidlineLeft, 860, 168, 400, 48);
        string[] langNames = { "Journey (all 3)", "Cebuano", "Ilonggo", "Tagalog" };
        float[] langWidths = { 262, 196, 176, 186 };
        var langButtons = new List<Button>();
        var langImages = new List<Image>();
        var langLabels = new List<TMP_Text>();
        float x = 860;
        for (int i = 0; i < langNames.Length; i++)
        {
            TextMeshProUGUI label;
            Image chip = Pill(ui, "lang_" + i, langNames[i], x, 222, langWidths[i], 76, Cream, Ink, 30, true, out label);
            langButtons.Add(MakeButton(chip));
            langImages.Add(chip);
            langLabels.Add(label);
            x += langWidths[i] + 12;
        }

        // ---- the three categories
        string[] names = { "Wordle Survival", "Crossword Survival", "Word Search Survival" };
        string[] notes = { "Guess the hidden word, three tries a round", "Fill a small crossword against the clock", "Find the words before the water rises" };
        string[] marks = { "W", "C", "S" };
        Color[] markColors = { Green, new Color32(58, 110, 196, 255), Orange };
        var categoryCards = new List<Button>();
        var categoryCardNotes = new List<TMP_Text>();
        for (int i = 0; i < names.Length; i++)
        {
            float y = 336 + i * 190;                      // the cards take the room the Set sail button used to need
            Image card = Card(ui, "category_" + i, 860, y, 980, 166, Cream);
            Image mark = LibraryUiKit.Box(card.transform, "mark", markColors[i], true);
            LibraryUiKit.Place(mark.rectTransform, 34, 41, 84, 84);
            Lab(mark.transform, marks[i], 48, Color.white, true, TextAlignmentOptions.Center, 0, 0, 84, 84);
            Lab(card.transform, names[i], 42, Ink, true, TextAlignmentOptions.MidlineLeft, 146, 32, 560, 56);
            Lab(card.transform, notes[i], 28, InkSoft, false, TextAlignmentOptions.MidlineLeft, 146, 88, 620, 44);
            TextMeshProUGUI note = Lab(card.transform, string.Empty, 30, Green, true, TextAlignmentOptions.MidlineRight, 660, 59, 290, 48);
            categoryCards.Add(MakeButton(card));
            categoryCardNotes.Add(note);
        }
        Lab(ui, "Pick a language, then press a game to start.", 28, InkSoft, false, TextAlignmentOptions.MidlineLeft, 860, 900, 980, 44);

        RectTransform controllerRect = LibraryUiKit.NewRect("SurvivalStartController", canvas);
        LibraryUiKit.Fill(controllerRect);
        var controller = controllerRect.gameObject.AddComponent<SurvivalStartController>();
        var so = new SerializedObject(controller);
        SetRef(so, "backButton", back);
        SetArray(so, "languageButtons", langButtons);
        SetArray(so, "languageImages", langImages);
        SetArray(so, "languageLabels", langLabels);
        SetArray(so, "categoryButtons", categoryCards);
        SetArray(so, "categoryNotes", categoryCardNotes);
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), StartPath);
        return "built " + StartPath;
    }

    // ---------------------------------------------------------------- the play screen
    private static string BuildPlay()
    {
        Image bg;
        Transform canvas = NewScene(out bg);
        RectTransform ui = LibraryUiKit.NewRect("SurvivalPlayUI", canvas);
        LibraryUiKit.Fill(ui);
        BuildSky(canvas, ui, bg, "SurvivalTheme");

        // ---- top bar
        Image pause = LibraryUiKit.Icon(ui, "pause_button", LibraryUiKit.Circle, Cream);
        LibraryUiKit.Place(pause.rectTransform, 44, 38, 112, 112);
        Lab(pause.transform, "II", 44, Orange, true, TextAlignmentOptions.Center, 0, 0, 112, 112);
        Button pauseButton = MakeButton(pause);

        TextMeshProUGUI languageLabel, roundLabel, scoreLabel;
        Pill(ui, "language_chip", "Cebuano", 196, 46, 236, 92, Cream, Ink, 34, false, out languageLabel);
        Pill(ui, "round_chip", "Round 1 · Luzon", 452, 46, 430, 92, Cream, Ink, 36, true, out roundLabel);
        roundLabel.enableAutoSizing = true;          // "Word Search · Round 1" is longer than "Round 1 · Luzon"
        roundLabel.fontSizeMin = 25;
        roundLabel.fontSizeMax = 36;
        Pill(ui, "score_chip", "Score 0", 1560, 46, 316, 92, Cream, Ink, 36, true, out scoreLabel);

        Image timerCard = Card(ui, "timer_chip", 902, 46, 330, 92, Cream);
        Image timerTrack = LibraryUiKit.Box(timerCard.transform, "track", Track, true);
        LibraryUiKit.Place(timerTrack.rectTransform, 24, 34, 172, 24);
        Image timerFill = LibraryUiKit.Box(timerTrack.transform, "fill", Green, true);
        Stretch(timerFill);
        TextMeshProUGUI timerLabel = Lab(timerCard.transform, "0:40", 40, Ink, true, TextAlignmentOptions.MidlineRight, 196, 0, 112, 92);

        Image livesCard = Card(ui, "lives_chip", 1252, 46, 288, 92, Cream);
        Lab(livesCard.transform, "Lives", 30, InkSoft, false, TextAlignmentOptions.MidlineLeft, 24, 0, 110, 92);
        var lifeIcons = new List<Image>();
        for (int i = 0; i < 3; i++)
        {
            Image life = LibraryUiKit.Icon(livesCard.transform, "life_" + i, LibraryUiKit.Circle, new Color32(214, 166, 38, 255));
            LibraryUiKit.Place(life.rectTransform, 136 + i * 50, 28, 38, 38);
            lifeIcons.Add(life);
        }

        // ---- the two round kinds live in their own roots; the controller shows one at a time
        RectTransform wordleRoot = LibraryUiKit.NewRect("wordle_root", ui);
        LibraryUiKit.Fill(wordleRoot);
        RectTransform tideRoot = LibraryUiKit.NewRect("tide_root", ui);
        LibraryUiKit.Fill(tideRoot);
        RectTransform crosswordRoot = LibraryUiKit.NewRect("crossword_root", ui);
        LibraryUiKit.Fill(crosswordRoot);

        // ---- clue card and the hint
        Image clueCard = Card(wordleRoot, "clue_card", 380, 168, 1160, 118, Cream);
        TextMeshProUGUI clueLabel = Lab(clueCard.transform, string.Empty, 36, Ink, false, TextAlignmentOptions.MidlineLeft, 38, 0, 870, 118);
        clueLabel.enableWordWrapping = true;
        TextMeshProUGUI hintLabel;
        Image hint = Pill(clueCard.transform, "hint_button", "Hint · 1", 930, 26, 200, 66, new Color32(226, 170, 44, 255), Color.white, 32, true, out hintLabel);
        Button hintButton = MakeButton(hint);

        // ---- the side cards and the stage bar: hidden during a Rising Tide round, which needs the whole width
        RectTransform sideRoot = LibraryUiKit.NewRect("side_root", ui);
        LibraryUiKit.Fill(sideRoot);

        Image streakCard = Card(sideRoot, "streak_card", 92, 318, 280, 150, Cream);
        Lab(streakCard.transform, "Correct in a row", 26, InkSoft, false, TextAlignmentOptions.Center, 0, 18, 280, 40);
        TextMeshProUGUI streakLabel = Lab(streakCard.transform, "0", 64, Orange, true, TextAlignmentOptions.Center, 0, 58, 280, 80);

        Image typeCard = Card(sideRoot, "round_type_card", 1548, 318, 280, 150, Cream);
        Lab(typeCard.transform, "This round", 26, InkSoft, false, TextAlignmentOptions.Center, 0, 18, 280, 40);
        TextMeshProUGUI roundTypeLabel = Lab(typeCard.transform, "Quick Wordle", 34, Green, true, TextAlignmentOptions.Center, 0, 60, 280, 70);

        // ---- the tile grid is filled while playing
        RectTransform gridRoot = LibraryUiKit.NewRect("grid_root", wordleRoot);
        LibraryUiKit.Place(gridRoot, 560, 310, 800, 320);

        // ---- the stage bar with the bangka
        Image stageTrack = LibraryUiKit.Box(sideRoot, "stage_track", Track, true);
        LibraryUiKit.Place(stageTrack.rectTransform, 540, 672, 840, 14);
        Image stageFill = LibraryUiKit.Box(stageTrack.transform, "fill", new Color32(58, 110, 196, 255), true);
        Stretch(stageFill);
        RectTransform boat = LibraryUiKit.NewRect("boat", stageTrack.transform);
        boat.anchorMin = boat.anchorMax = new Vector2(0f, 1f);
        boat.pivot = new Vector2(0.5f, 0.5f);
        boat.sizeDelta = new Vector2(44f, 44f);
        boat.anchoredPosition = new Vector2(0f, -7f);
        Image boatIcon = LibraryUiKit.Icon(boat, "icon", LibraryUiKit.Circle, Orange);
        LibraryUiKit.Fill(boatIcon.rectTransform);
        string[] stops = { "Luzon", "Visayas", "Mindanao" };
        for (int i = 0; i < stops.Length; i++)
        {
            Lab(sideRoot, stops[i], 26, Ink, true, TextAlignmentOptions.Center, 440 + i * 400, 694, 200, 40);
        }

        // ---- the on-screen keyboard
        // the keyboard is shared: the Wordle and the Crossword rounds both type on it, so it is not inside wordle_root
        RectTransform keyRoot = LibraryUiKit.NewRect("key_root", ui);
        LibraryUiKit.Place(keyRoot, 420, 760, 1080, 300);
        string[] rows = { "QWERTYUIOP", "ASDFGHJKL", "ZXCVBNM" };
        const float keyW = 94f, keyH = 86f, keyGap = 8f;
        for (int r = 0; r < rows.Length; r++)
        {
            float width = rows[r].Length * keyW + (rows[r].Length - 1) * keyGap;
            float extra = r == 2 ? 2f * (keyW + keyGap) : 0f;     // Enter and Backspace sit on the last row
            float startX = (1080f - (width + extra)) / 2f;
            float y = r * (keyH + keyGap);
            if (r == 2)
            {
                TextMeshProUGUI enterLabel;
                Image enter = Pill(keyRoot, "key_enter", "Enter", startX, y, keyW + 44, keyH, Green, Color.white, 28, true, out enterLabel);
                MakeButton(enter);
                startX += keyW + 44 + keyGap;
            }
            for (int c = 0; c < rows[r].Length; c++)
            {
                TextMeshProUGUI keyLabel;
                Image key = Pill(keyRoot, "key_" + rows[r][c], rows[r][c].ToString(), startX + c * (keyW + keyGap), y, keyW, keyH, Cream, Ink, 36, true, out keyLabel);
                MakeButton(key);
            }
            if (r == 2)
            {
                TextMeshProUGUI deleteLabel;
                Image del = Pill(keyRoot, "key_back", "←", startX + rows[r].Length * (keyW + keyGap), y, keyW + 44, keyH, Cream, Ink, 36, true, out deleteLabel);
                MakeButton(del);
            }
        }

        // ---- the pause window
        Image pauseDim = LibraryUiKit.Box(ui, "pause_panel", new Color(0.07f, 0.16f, 0.36f, 0.55f), false);
        LibraryUiKit.Fill(pauseDim.rectTransform);
        pauseDim.raycastTarget = true;
        Image pauseCard = Card(pauseDim.transform, "card", 660, 340, 600, 400, Cream);
        Lab(pauseCard.transform, "Paused", 52, Ink, true, TextAlignmentOptions.Center, 0, 40, 600, 70);
        TextMeshProUGUI resumeLabel, quitLabel;
        Image resume = Pill(pauseCard.transform, "resume_button", "Resume", 80, 150, 440, 92, Green, Color.white, 38, true, out resumeLabel);
        Image quit = Pill(pauseCard.transform, "quit_button", "Back to the start screen", 80, 262, 440, 86, Cream, Ink, 30, false, out quitLabel);
        Button resumeButton = MakeButton(resume);
        Button quitButton = MakeButton(quit);

        // ---- the Voyage over card
        Image resultDim = LibraryUiKit.Box(ui, "result_panel", new Color(0.07f, 0.16f, 0.36f, 0.55f), false);
        LibraryUiKit.Fill(resultDim.rectTransform);
        resultDim.raycastTarget = true;
        Image resultCard = Card(resultDim.transform, "card", 520, 120, 880, 840, Cream);
        Image ribbon = LibraryUiKit.Box(resultCard.transform, "ribbon", new Color32(58, 130, 210, 255), true);
        LibraryUiKit.Place(ribbon.rectTransform, 0, 0, 880, 104);
        Lab(ribbon.transform, "Voyage over", 52, Color.white, true, TextAlignmentOptions.Center, 0, 0, 880, 104);
        TextMeshProUGUI resultStage = Lab(resultCard.transform, string.Empty, 38, Ink, true, TextAlignmentOptions.Center, 40, 126, 800, 56);

        Image resultTrack = LibraryUiKit.Box(resultCard.transform, "track", Track, true);
        LibraryUiKit.Place(resultTrack.rectTransform, 80, 200, 720, 16);
        Image resultFill = LibraryUiKit.Box(resultTrack.transform, "fill", Green, true);
        Stretch(resultFill);

        string[] statNames = { "rounds", "score", "best in a row" };
        var statValues = new List<TextMeshProUGUI>();
        var statBests = new List<TextMeshProUGUI>();
        for (int i = 0; i < 3; i++)
        {
            Image box = Card(resultCard.transform, "stat_" + i, 80 + i * 250, 250, 220, 170, new Color32(248, 243, 232, 255));
            statValues.Add(Lab(box.transform, "0", 56, Ink, true, TextAlignmentOptions.Center, 0, 18, 220, 70));
            Lab(box.transform, statNames[i], 26, InkSoft, false, TextAlignmentOptions.Center, 0, 92, 220, 38);
            statBests.Add(Lab(box.transform, string.Empty, 24, InkSoft, false, TextAlignmentOptions.Center, 0, 126, 220, 34));
        }

        Lab(resultCard.transform, "Words to review", 32, Ink, true, TextAlignmentOptions.MidlineLeft, 80, 440, 500, 50);
        RectTransform wordsRoot = LibraryUiKit.NewRect("words_root", resultCard.transform);
        LibraryUiKit.Place(wordsRoot, 80, 496, 760, 200);

        TextMeshProUGUI backLabel, againLabel;
        Image backCard = Pill(resultCard.transform, "back_button", "Back", 80, 712, 340, 96, Cream, Ink, 38, true, out backLabel);
        Image againCard = Pill(resultCard.transform, "again_button", "Sail again", 460, 712, 340, 96, Green, Color.white, 38, true, out againLabel);
        Button backButton = MakeButton(backCard);
        Button againButton = MakeButton(againCard);

        // ---- the logic
        RectTransform controllerRect = LibraryUiKit.NewRect("SurvivalController", canvas);
        LibraryUiKit.Fill(controllerRect);
        var controller = controllerRect.gameObject.AddComponent<SurvivalGameController>();
        var so = new SerializedObject(controller);
        SetRef(so, "pauseButton", pauseButton);
        SetRef(so, "languageLabel", languageLabel);
        SetRef(so, "roundLabel", roundLabel);
        SetRef(so, "scoreLabel", scoreLabel);
        SetRef(so, "streakLabel", streakLabel);
        SetRef(so, "roundTypeLabel", roundTypeLabel);
        SetArray(so, "lifeIcons", lifeIcons);
        SetRef(so, "timerRoot", timerCard.gameObject);
        SetRef(so, "timerFill", timerFill);
        SetRef(so, "timerLabel", timerLabel);
        SetRef(so, "wordleRoot", wordleRoot);
        SetRef(so, "clueLabel", clueLabel);
        SetRef(so, "hintButton", hintButton);
        SetRef(so, "hintLabel", hintLabel);
        SetRef(so, "gridRoot", gridRoot);
        SetRef(so, "keyRoot", keyRoot);
        SetRef(so, "tideRoot", tideRoot);
        SetRef(so, "crosswordRoot", crosswordRoot);
        SetRef(so, "sideRoot", sideRoot);
        SetRef(so, "stageFill", stageFill);
        SetRef(so, "boat", boat);
        SetRef(so, "pausePanel", pauseDim.gameObject);
        SetRef(so, "resumeButton", resumeButton);
        SetRef(so, "quitButton", quitButton);
        SetRef(so, "resultPanel", resultDim.gameObject);
        SetRef(so, "resultStage", resultStage);
        SetRef(so, "resultFill", resultFill);
        SetRef(so, "resultRounds", statValues[0]);
        SetRef(so, "resultRoundsBest", statBests[0]);
        SetRef(so, "resultScore", statValues[1]);
        SetRef(so, "resultScoreBest", statBests[1]);
        SetRef(so, "resultStreak", statValues[2]);
        SetRef(so, "wordsRoot", wordsRoot);
        SetRef(so, "againButton", againButton);
        SetRef(so, "backButton", backButton);
        so.ApplyModifiedPropertiesWithoutUndo();

        pauseDim.gameObject.SetActive(false);
        resultDim.gameObject.SetActive(false);
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), PlayPath);
        return "built " + PlayPath;
    }

    private static void AddToBuildSettings()
    {
        var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        int at = scenes.FindIndex(s => s.path.EndsWith("6 Trophies.unity"));
        foreach (string path in new[] { StartPath, PlayPath })
        {
            if (scenes.Exists(s => s.path == path))
            {
                continue;
            }
            at = at >= 0 ? at + 1 : scenes.Count;
            scenes.Insert(at, new EditorBuildSettingsScene(path, true));
        }
        EditorBuildSettings.scenes = scenes.ToArray();
    }
}
