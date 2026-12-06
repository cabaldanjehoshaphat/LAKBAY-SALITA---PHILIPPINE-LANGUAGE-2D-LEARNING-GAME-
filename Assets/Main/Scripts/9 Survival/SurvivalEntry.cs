using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// SurvivalEntry
/// The Bangka Survival card on the games hub (scene "3 Language_Selection_Menu"). It is the only way into the mode, and it is also the gate:
/// while GameFeatures.SurvivalEnabled is false the card hides itself in Awake, so switching the mode off removes the way in as well as the
/// Survival tab, the My records card and the ten Survival badges. The card shows the furthest run of the three categories (Wordle, Crossword, Word
/// Search) and opens "Survival - Start" when pressed, remembering the hub as the screen to come back to.
/// Built by SurvivalBuilder (Tools > Survival > "Build Survival screens").
/// </summary>
public class SurvivalEntry : MonoBehaviour
{
    [SerializeField] private Button card;
    [SerializeField] private TMP_Text bestLabel;
    [Tooltip("The scene the back arrow of the Survival start screen returns to.")]
    [SerializeField] private string returnScene = "3 Language_Selection_Menu";

    private void Awake()
    {
        if (!GameFeatures.SurvivalEnabled)
        {
            gameObject.SetActive(false);        // the mode is not released yet
        }
    }

    private void Start()
    {
        if (card != null)
        {
            card.onClick.AddListener(Open);
        }
        if (bestLabel != null)
        {
            int rounds = 0;
            foreach (string category in SurvivalSession.Categories)
            {
                rounds = Mathf.Max(rounds, SurvivalSession.BestOf(category).Rounds);     // the best of the three categories
            }
            bestLabel.text = rounds > 0 ? "Best: " + rounds + (rounds == 1 ? " round" : " rounds") : "Not played yet";
        }
    }

    private void Open()
    {
        SurvivalSession.ReturnScene = returnScene;
        SceneManager.LoadScene(SurvivalSession.StartScene);
    }
}
