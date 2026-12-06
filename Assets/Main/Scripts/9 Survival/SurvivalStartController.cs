using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// SurvivalStartController
/// The start screen of Bangka Survival (scene "Survival - Start"): the player picks a language (Journey mixes all three), then presses one of the three voyage
/// cards, which stores the choice in SurvivalSession and opens "Survival - Play" straight away. There is no separate start button: the card is the start button.
///  - Free Voyage     sail as far as you can with 3 lives and a timer; counts on the online board.
///  - Daily Voyage    the same words for everyone today; only the first try of the day is sent to the board.
///  - Relaxed Voyage  no timer, for learning at your own pace; kept on the device only.
/// Each card shows the best run of that voyage from SurvivalSession.BestOf, and the Daily card says whether today's try has been used.
/// The screen is built by SurvivalBuilder (Tools > Survival > "Build Survival screens").
/// </summary>
public class SurvivalStartController : MonoBehaviour
{
    [SerializeField] private Button backButton;
    [Tooltip("Journey, Cebuano, Ilonggo, Tagalog - in that order.")]
    [SerializeField] private Button[] languageButtons;
    [SerializeField] private Image[] languageImages;
    [SerializeField] private TMP_Text[] languageLabels;
    [Tooltip("Free, Daily, Relaxed - in that order. Pressing one starts that voyage at once.")]
    [SerializeField] private Button[] voyageButtons;
    [SerializeField] private TMP_Text[] voyageNotes;

    private static readonly Color Cream = new Color32(253, 248, 238, 255);
    private static readonly Color Ink = new Color32(59, 42, 26, 255);
    private static readonly Color Purple = new Color32(138, 64, 199, 255);
    private static readonly Color Green = new Color32(93, 160, 42, 255);
    private static readonly Color Grey = new Color32(136, 128, 118, 255);

    private static readonly int[] Languages = { SurvivalSession.Journey, 0, 1, 2 };
    private static readonly string[] Voyages = { SurvivalSession.VoyageFree, SurvivalSession.VoyageDaily, SurvivalSession.VoyageRelaxed };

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
        for (int i = 0; i < voyageButtons.Length; i++)
        {
            int at = i;
            if (voyageButtons[i] != null) voyageButtons[i].onClick.AddListener(() => SetSail(at));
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
        for (int i = 0; i < voyageNotes.Length && i < Voyages.Length; i++)
        {
            if (voyageNotes[i] == null)
            {
                continue;
            }
            SurvivalSession.Best best = SurvivalSession.BestOf(Voyages[i]);
            if (Voyages[i] == SurvivalSession.VoyageDaily)
            {
                voyageNotes[i].text = SurvivalSession.DailyPlayed ? "Today's try is used" : "1 scored try";
                voyageNotes[i].color = SurvivalSession.DailyPlayed ? Grey : new Color32(232, 116, 28, 255);
            }
            else
            {
                voyageNotes[i].text = best.Rounds > 0 ? "Best: " + best.Rounds + (best.Rounds == 1 ? " round" : " rounds") : "Not sailed yet";
                voyageNotes[i].color = best.Rounds > 0 ? Green : Grey;
            }
        }
    }

    /// <summary>Pressing a voyage card keeps the language that is chosen and sails at once.</summary>
    private void SetSail(int voyage)
    {
        SurvivalSession.Language = Languages[Mathf.Clamp(language, 0, Languages.Length - 1)];
        SurvivalSession.Voyage = Voyages[Mathf.Clamp(voyage, 0, Voyages.Length - 1)];
        SceneManager.LoadScene(SurvivalSession.PlayScene);
    }
}
