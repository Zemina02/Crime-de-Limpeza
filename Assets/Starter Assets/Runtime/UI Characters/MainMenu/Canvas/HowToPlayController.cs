
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class HowToPlayController : MonoBehaviour
{
    [Header("Team Images")]
    [SerializeField] private Sprite[] team1Images;
    [SerializeField] private Sprite[] team2Images;

    [Header("UI References")]
    [SerializeField] private GameObject teamSelection;
    [SerializeField] private GameObject slideshow;

    [SerializeField] private Image instructionImage;
    [SerializeField] private TMP_Text pageNumber;

    [Header("Buttons")]
    [SerializeField] private Button team1Button;
    [SerializeField] private Button team2Button;
    [SerializeField] private Button previousButton;
    [SerializeField] private Button nextButton;
    [SerializeField] private Button changeTeamButton;

    private Sprite[] currentImages;
    private int currentPage = 0;

    private void Start()
    {
        // Connect buttons
        team1Button.onClick.AddListener(ShowTeam1);
        team2Button.onClick.AddListener(ShowTeam2);

        previousButton.onClick.AddListener(PreviousPage);
        nextButton.onClick.AddListener(NextPage);

        changeTeamButton.onClick.AddListener(ReturnToTeamSelection);

        // Initially show team selection
        teamSelection.SetActive(true);
        slideshow.SetActive(false);
    }

    public void ShowTeam1()
    {
        ShowSlideshow(team1Images);
    }

    public void ShowTeam2()
    {
        ShowSlideshow(team2Images);
    }

    private void ShowSlideshow(Sprite[] images)
    {
        if (images == null || images.Length == 0)
        {
            Debug.LogWarning("No instructional images assigned!");
            return;
        }

        currentImages = images;
        currentPage = 0;

        teamSelection.SetActive(false);
        slideshow.SetActive(true);

        UpdateImage();
    }

    private void UpdateImage()
    {
        instructionImage.sprite = currentImages[currentPage];

        /* pageNumber.text =
            (currentPage + 1) + " / " + currentImages.Length;

        previousButton.interactable = currentPage > 0;
        nextButton.interactable =
            currentPage < currentImages.Length - 1; */
    }

    public void NextPage()
    {
        if (currentPage < currentImages.Length - 1)
        {
            currentPage++;
            UpdateImage();
        }
    }

    public void PreviousPage()
    {
        if (currentPage > 0)
        {
            currentPage--;
            UpdateImage();
        }
    }

    public void ReturnToTeamSelection()
    {
        slideshow.SetActive(false);
        teamSelection.SetActive(true);
    }
}
