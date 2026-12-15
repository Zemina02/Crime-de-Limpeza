
using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections.Generic;
using UnityEngine.UI;

public class MainMenuManager : MonoBehaviour
{
    [Header("Menu Prefabs")]
    [SerializeField] private GameObject mainMenu;
    [SerializeField] private GameObject mapChoiceMenu;
    [SerializeField] private GameObject howToPlayMenu;

    [Header("Menu Container")]
    [SerializeField] private Transform menuContainer;

    // Keeps track of menu navigation
    private Stack<GameObject> menuHistory = new Stack<GameObject>();

    private void Awake()
    {
        if (menuContainer == null)
        {
            Debug.LogError("Menu container is not assigned! POE NA SCENE O MENUBOX");
            return;
        }
        // Start with the main menu
        GameObject menu = Instantiate(
            mainMenu,
            menuContainer,
            false
        );
        MenuButton[] buttons =
        menu.GetComponentsInChildren<MenuButton>(true);

        foreach (MenuButton button in buttons)
        {
            button.Initialize(this);
        }



        menuHistory.Push(menu);
    }

    // Opens a new menu
    public void OpenMenu(GameObject menuPrefab)
{
    Debug.Log("Opening menu...");

    if (menuContainer == null)
    {
        Debug.LogError("MenuContainer is NULL!");
        return;
    }

    if (menuPrefab == null)
    {
        Debug.LogError("MenuPrefab is NULL!");
        return;
    }

    if (menuHistory.Count > 0)
    {
        menuHistory.Peek().SetActive(false);
    }

    GameObject newMenu = Instantiate(
        menuPrefab,
        menuContainer,
        false
    );

        MenuButton[] buttons =
        newMenu.GetComponentsInChildren<MenuButton>(true);

        foreach (MenuButton button in buttons)
        {
            button.Initialize(this);
        }

        GameAudioManager.RegisterButtons(newMenu);

        menuHistory.Push(newMenu);

}
    public void GoBack()
    {
        // Don't go back if we're already at the main menu
        if (menuHistory.Count <= 1)
            return;

        // Remove current menu
        GameObject currentMenu = menuHistory.Pop();
        Destroy(currentMenu);

        // Reactivate previous menu
        GameObject previousMenu = menuHistory.Peek();
        previousMenu.SetActive(true);
    }


    public void LoadMapChoice()
    {
        OpenMenu(mapChoiceMenu);
    }

    public void LoadHowToPlay()
    {
        OpenMenu(howToPlayMenu);
    }

    public void LoadMap1()
    {
        SceneManager.LoadScene("House");
    }

    public void LoadMap2()
    {
        SceneManager.LoadScene("House_Backyard_final");
    }

    public void QuitGame()
    {
        Application.Quit();
        Debug.Log("Game Closed");
    }
}

public static class GameAudioManager
{
    private static readonly HashSet<Button> registeredButtons = new HashSet<Button>();

    private static AudioSource musicSource;
    private static AudioSource uiSource;
    private static AudioSource effectsSource;
    private static AudioSource broomSource;
    private static AudioClip menuMusic;
    private static AudioClip gameMusic;
    private static AudioClip menuClick;
    private static AudioClip broomSweep;
    private static AudioClip drawerOpen;
    private static AudioClip drawerClose;
    private static AudioClip cabinetOpen;
    private static AudioClip cabinetClose;
    private static AudioClip flashlightOn;
    private static AudioClip flashlightOff;
    private static AudioClip evidenceReveal;
    private static AudioClip dismemberCut;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize()
    {
        if (musicSource != null)
            return;

        GameObject audioObject = new GameObject(nameof(GameAudioManager));
        Object.DontDestroyOnLoad(audioObject);

        musicSource = audioObject.AddComponent<AudioSource>();
        musicSource.playOnAwake = false;
        musicSource.loop = true;
        musicSource.spatialBlend = 0f;
        musicSource.volume = 0.25f;

        uiSource = audioObject.AddComponent<AudioSource>();
        uiSource.playOnAwake = false;
        uiSource.spatialBlend = 0f;
        uiSource.volume = 0.7f;

        effectsSource = audioObject.AddComponent<AudioSource>();
        effectsSource.playOnAwake = false;
        effectsSource.spatialBlend = 0f;
        effectsSource.volume = 0.8f;

        broomSource = audioObject.AddComponent<AudioSource>();
        broomSource.playOnAwake = false;
        broomSource.loop = true;
        broomSource.spatialBlend = 0f;
        broomSource.volume = 1f;

        menuMusic = LoadClip("Audio/MenuMusic");
        gameMusic = LoadClip("Audio/GameMusic");
        menuClick = LoadClip("Audio/MenuClick");
        broomSweep = LoadClip("Audio/BroomSweep");
        drawerOpen = LoadClip("Audio/DrawerOpen");
        drawerClose = LoadClip("Audio/DrawerClose");
        cabinetOpen = LoadClip("Audio/CabinetOpen");
        cabinetClose = LoadClip("Audio/CabinetClose");
        flashlightOn = LoadClip("Audio/FlashlightOn");
        flashlightOff = LoadClip("Audio/FlashlightOff");
        evidenceReveal = LoadClip("Audio/EvidenceReveal");
        dismemberCut = LoadClip("Audio/CutTool");

        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static AudioClip LoadClip(string resourcePath)
    {
        AudioClip clip = Resources.Load<AudioClip>(resourcePath);
        if (clip == null)
            Debug.LogError("GameAudioManager: audio clip not found at Resources/" + resourcePath + ".");

        return clip;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        registeredButtons.Clear();

        if (scene.name == "MainMenu")
            PlayMusic(menuMusic);
        else if (scene.name == "House" || scene.name == "House_Backyard_final")
            PlayMusic(gameMusic);
        else
            musicSource.Stop();

        Button[] buttons = Object.FindObjectsByType<Button>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None
        );

        foreach (Button button in buttons)
            RegisterButton(button);
    }

    private static void PlayMusic(AudioClip clip)
    {
        if (clip == null)
            return;

        if (musicSource.clip == clip && musicSource.isPlaying)
            return;

        musicSource.Stop();
        musicSource.clip = clip;
        musicSource.Play();
    }

    private static void RegisterButton(Button button)
    {
        if (button == null || button.GetComponent<MenuButton>() != null)
            return;

        if (registeredButtons.Add(button))
            button.onClick.AddListener(PlayUiClick);
    }

    public static void RegisterButtons(GameObject root)
    {
        if (root == null)
            return;

        Button[] buttons = root.GetComponentsInChildren<Button>(true);
        foreach (Button button in buttons)
            RegisterButton(button);
    }

    public static void PlayUiClick()
    {
        if (uiSource == null || menuClick == null)
            return;

        uiSource.PlayOneShot(menuClick);
    }

    public static void SetBroomSweeping(bool isSweeping)
    {
        if (broomSource == null || broomSweep == null)
            return;

        if (isSweeping && !broomSource.isPlaying)
        {
            broomSource.clip = broomSweep;
            broomSource.Play();
        }
        else if (!isSweeping && broomSource.isPlaying)
        {
            broomSource.Stop();
        }
    }

    public static void PlayStorageInteraction(bool isDrawer, bool isOpening)
    {
        AudioClip clip = isDrawer
            ? (isOpening ? drawerOpen : drawerClose)
            : (isOpening ? cabinetOpen : cabinetClose);

        PlayEffect(clip);
    }

    public static void PlayFlashlightToggle(bool isOn)
    {
        PlayEffect(isOn ? flashlightOn : flashlightOff);
    }

    public static void PlayEvidenceReveal()
    {
        PlayEffect(evidenceReveal);
    }

    public static void PlayDismember()
    {
        PlayEffect(dismemberCut);
    }

    private static void PlayEffect(AudioClip clip)
    {
        if (effectsSource != null && clip != null)
            effectsSource.PlayOneShot(clip);
    }
}
