using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// SurvivalStartController
/// The start screen of Survival Mode (scene "Survival - Start"): the player picks a language (Journey mixes all three), then presses one of the three category
/// cards, which stores the choice in SurvivalSession and opens "Survival - Play" straight away. There is no separate start button: the card is the start button.
///  - Wordle Survival       guess the hidden word, three tries a round
///  - Crossword Survival    fill a small crossword against the clock
///  - Word Search Survival  find the words before the water covers the grid
/// Each card shows the best run of that category from SurvivalSession.BestOf.
/// The screen is built by SurvivalBuilder (Tools > Survival > "Build Survival screens").
/// </summary>
public class SurvivalStartController : MonoBehaviour
{
    [SerializeField] private Button backButton;
    [Tooltip("Journey, Cebuano, Ilonggo, Tagalog - in that order.")]
    [SerializeField] private Button[] languageButtons;
    [SerializeField] private Image[] languageImages;
    [SerializeField] private TMP_Text[] languageLabels;
    [Tooltip("Wordle, Crossword, Word Search - in that order. Pressing one starts that run at once.")]
    [SerializeField] private Button[] categoryButtons;
    [SerializeField] private TMP_Text[] categoryNotes;

    private static readonly Color Cream = new Color32(253, 248, 238, 255);
    private static readonly Color Ink = new Color32(59, 42, 26, 255);
    private static readonly Color Purple = new Color32(138, 64, 199, 255);
    private static readonly Color Green = new Color32(93, 160, 42, 255);
    private static readonly Color Grey = new Color32(136, 128, 118, 255);

    private static readonly int[] Languages = { SurvivalSession.Journey, 0, 1, 2 };

    private int language;

    private void Start()
    {
        for (int i = 0; i < Languages.Length; i++)
        {
            if (Languages[i] == SurvivalSession.Language) language = i;
        }

        if (backButton != null) backButton.onClick.AddListener(() => SceneManager.LoadScene(SurvivalSession.ReturnScene));
        for (int i = 0; i < languageButtons.Length; i++)
        {
            int at = i;
            if (languageButtons[i] != null) languageButtons[i].onClick.AddListener(() => { language = at; Refresh(); });
        }
        for (int i = 0; i < categoryButtons.Length; i++)
        {
            int at = i;
            if (categoryButtons[i] != null) categoryButtons[i].onClick.AddListener(() => Play(at));
        }
        Refresh();
    }

    private void Refresh()
    {
        for (int i = 0; i < languageImages.Length; i++)
        {
            bool on = i == language;
            if (languageImages[i] != null) languageImages[i].color = on ? Purple : Cream;
            if (i < languageLabels.Length && languageLabels[i] != null) languageLabels[i].color = on ? Color.white : Ink;
        }
        for (int i = 0; i < categoryNotes.Length && i < SurvivalSession.Categories.Length; i++)
        {
            if (categoryNotes[i] == null)
            {
                continue;
            }
            SurvivalSession.Best best = SurvivalSession.BestOf(SurvivalSession.Categories[i]);
            categoryNotes[i].text = best.Rounds > 0 ? "Best: " + best.Rounds + (best.Rounds == 1 ? " round" : " rounds") : "Not played yet";
            categoryNotes[i].color = best.Rounds > 0 ? Green : Grey;
        }
    }

    /// <summary>Pressing a category card keeps the language that is chosen and starts that run at once.</summary>
    private void Play(int category)
    {
        SurvivalSession.Language = Languages[Mathf.Clamp(language, 0, Languages.Length - 1)];
        SurvivalSession.Category = SurvivalSession.Categories[Mathf.Clamp(category, 0, SurvivalSession.Categories.Length - 1)];
        SceneManager.LoadScene(SurvivalSession.PlayScene);
    }
}
