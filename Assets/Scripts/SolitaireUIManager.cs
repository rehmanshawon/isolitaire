using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// Builds and manages the responsive WebGL HUD (1920x1080 CanvasScaler, Match 0.5),
/// top control bar (New Game, Undo, Score, Moves, Timer), Auto-Complete button,
/// and Victory Modal. Works automatically at runtime without manual scene wiring.
/// </summary>
public class SolitaireUIManager : MonoBehaviour
{
    [Header("Optional Pre-Wired UI References")]
    [SerializeField] private Button newGameButton;
    [SerializeField] private Button undoButton;
    [SerializeField] private Button autoCompleteButton;
    [SerializeField] private TextMeshProUGUI scoreText;
    [SerializeField] private TextMeshProUGUI movesText;
    [SerializeField] private TextMeshProUGUI timerText;
    [SerializeField] private GameObject victoryModal;
    [SerializeField] private TextMeshProUGUI victoryStatsText;
    [SerializeField] private Button playAgainButton;

    private GameManager gameManager;
    private TMP_FontAsset runtimeFont;
    private bool isInitialized;

    public void Initialize(GameManager manager)
    {
        gameManager = manager;
        if (isInitialized)
        {
            return;
        }

        EnsureEventSystem();
        EnsureCanvasAndUI();
        BindButtons();
        HideVictoryModal();
        SetAutoCompleteVisible(false);
        isInitialized = true;
    }

    public void RefreshHUD(int score, int moves, float elapsedSeconds, bool canUndo)
    {
        if (scoreText != null) scoreText.text = $"Score: {score}";
        if (movesText != null) movesText.text = $"Moves: {moves}";
        UpdateTimer(elapsedSeconds);

        if (undoButton != null)
        {
            undoButton.interactable = canUndo;
        }
    }

    public void UpdateTimer(float elapsedSeconds)
    {
        if (timerText == null) return;

        int totalSeconds = Mathf.Max(0, Mathf.FloorToInt(elapsedSeconds));
        int minutes = totalSeconds / 60;
        int seconds = totalSeconds % 60;
        timerText.text = $"Time: {minutes:00}:{seconds:00}";
    }

    public void SetAutoCompleteVisible(bool visible)
    {
        if (autoCompleteButton != null)
        {
            autoCompleteButton.gameObject.SetActive(visible);
        }
    }

    public void ShowVictoryModal(int finalScore, int totalMoves, float elapsedSeconds)
    {
        if (victoryModal == null) return;

        int totalSeconds = Mathf.Max(0, Mathf.FloorToInt(elapsedSeconds));
        int minutes = totalSeconds / 60;
        int seconds = totalSeconds % 60;

        if (victoryStatsText != null)
        {
            victoryStatsText.text =
                $"Final Score: <b>{finalScore}</b>\n" +
                $"Total Moves: <b>{totalMoves}</b>\n" +
                $"Time Taken: <b>{minutes:00}:{seconds:00}</b>";
        }

        victoryModal.SetActive(true);
    }

    public void HideVictoryModal()
    {
        if (victoryModal != null)
        {
            victoryModal.SetActive(false);
        }
    }

    private void EnsureEventSystem()
    {
        EventSystem eventSystem = FindAnyObjectByType<EventSystem>();
        if (eventSystem == null)
        {
            GameObject esObj = new GameObject("EventSystem");
            eventSystem = esObj.AddComponent<EventSystem>();
        }

        if (eventSystem.GetComponent<InputSystemUIInputModule>() == null)
        {
            eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();
        }
    }

    private void EnsureCanvasAndUI()
    {
        if (newGameButton != null && undoButton != null && scoreText != null &&
            movesText != null && timerText != null && victoryModal != null)
        {
            return;
        }

        runtimeFont = GetOrCreateFallbackFont();

        Canvas canvas = FindAnyObjectByType<Canvas>();
        if (canvas == null)
        {
            GameObject canvasObj = new GameObject("SolitaireHUDCanvas");
            canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasObj.AddComponent<GraphicRaycaster>();
        }

        Transform root = canvas.transform;

        // Top HUD Bar
        GameObject topBar = CreatePanel("TopHUDBar", root, new Color(0.05f, 0.16f, 0.10f, 0.90f));
        RectTransform topRect = topBar.GetComponent<RectTransform>();
        topRect.anchorMin = new Vector2(0f, 1f);
        topRect.anchorMax = new Vector2(1f, 1f);
        topRect.pivot = new Vector2(0.5f, 1f);
        topRect.anchoredPosition = Vector2.zero;
        topRect.sizeDelta = new Vector2(0f, 76f);

        // Title & Subtitle
        TextMeshProUGUI titleLabel = CreateTMP("TitleLabel", topBar.transform, "SOLITAIRE BLISS", 26, FontStyles.Bold, new Color(1f, 0.88f, 0.52f, 1f));
        RectTransform titleRect = titleLabel.rectTransform;
        titleRect.anchorMin = new Vector2(0f, 0.5f);
        titleRect.anchorMax = new Vector2(0f, 0.5f);
        titleRect.pivot = new Vector2(0f, 0.5f);
        titleRect.anchoredPosition = new Vector2(28f, 12f);
        titleRect.sizeDelta = new Vector2(430f, 32f);
        titleLabel.alignment = TextAlignmentOptions.MidlineLeft;

        TextMeshProUGUI subtitleLabel = CreateTMP(
            "SubtitleLabel",
            topBar.transform,
            "FIND YOUR MOMENT OF BLISS. CLASSIC KLONDIKE SOLITAIRE",
            13,
            FontStyles.Normal,
            new Color(0.86f, 0.93f, 0.89f, 0.9f));
        RectTransform subtitleRect = subtitleLabel.rectTransform;
        subtitleRect.anchorMin = new Vector2(0f, 0.5f);
        subtitleRect.anchorMax = new Vector2(0f, 0.5f);
        subtitleRect.pivot = new Vector2(0f, 0.5f);
        subtitleRect.anchoredPosition = new Vector2(28f, -15f);
        subtitleRect.sizeDelta = new Vector2(430f, 20f);
        subtitleLabel.alignment = TextAlignmentOptions.MidlineLeft;

        // Buttons (Left)
        newGameButton = CreateButton("NewGameButton", topBar.transform, "New Game",
            new Vector2(475f, 0f), new Vector2(165f, 48f),
            new Color(0.16f, 0.52f, 0.33f, 1f), Color.white);

        undoButton = CreateButton("UndoButton", topBar.transform, "Undo",
            new Vector2(655f, 0f), new Vector2(130f, 48f),
            new Color(0.22f, 0.35f, 0.45f, 1f), Color.white);

        // Stats (Right)
        timerText = CreateStatLabel("TimerText", topBar.transform, "Time: 00:00", -40f, 200f);
        movesText = CreateStatLabel("MovesText", topBar.transform, "Moves: 0", -260f, 190f);
        scoreText = CreateStatLabel("ScoreText", topBar.transform, "Score: 0", -470f, 200f);

        // Auto-Complete Floating Button (Bottom-Center)
        autoCompleteButton = CreateButton("AutoCompleteButton", root, "Auto-Complete",
            Vector2.zero, new Vector2(250f, 56f),
            new Color(0.85f, 0.65f, 0.14f, 1f), new Color(0.08f, 0.08f, 0.08f, 1f));
        RectTransform autoRect = autoCompleteButton.GetComponent<RectTransform>();
        autoRect.anchorMin = new Vector2(0.5f, 0f);
        autoRect.anchorMax = new Vector2(0.5f, 0f);
        autoRect.pivot = new Vector2(0.5f, 0f);
        autoRect.anchoredPosition = new Vector2(0f, 28f);

        // Victory Modal
        victoryModal = CreatePanel("VictoryModalBackdrop", root, new Color(0f, 0f, 0f, 0.68f));
        RectTransform backdropRect = victoryModal.GetComponent<RectTransform>();
        backdropRect.anchorMin = Vector2.zero;
        backdropRect.anchorMax = Vector2.one;
        backdropRect.offsetMin = Vector2.zero;
        backdropRect.offsetMax = Vector2.zero;

        GameObject modalCard = CreatePanel("VictoryCard", victoryModal.transform, new Color(0.10f, 0.22f, 0.15f, 0.98f));
        RectTransform cardRect = modalCard.GetComponent<RectTransform>();
        cardRect.anchorMin = new Vector2(0.5f, 0.5f);
        cardRect.anchorMax = new Vector2(0.5f, 0.5f);
        cardRect.pivot = new Vector2(0.5f, 0.5f);
        cardRect.sizeDelta = new Vector2(540f, 380f);

        TextMeshProUGUI winTitle = CreateTMP("VictoryTitle", modalCard.transform, "You Win!", 44, FontStyles.Bold, new Color(1f, 0.86f, 0.35f, 1f));
        winTitle.rectTransform.anchorMin = new Vector2(0.5f, 1f);
        winTitle.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        winTitle.rectTransform.pivot = new Vector2(0.5f, 1f);
        winTitle.rectTransform.anchoredPosition = new Vector2(0f, -34f);
        winTitle.rectTransform.sizeDelta = new Vector2(460f, 64f);
        winTitle.alignment = TextAlignmentOptions.Center;

        victoryStatsText = CreateTMP("VictoryStats", modalCard.transform, "", 28, FontStyles.Normal, Color.white);
        victoryStatsText.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
        victoryStatsText.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        victoryStatsText.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        victoryStatsText.rectTransform.anchoredPosition = new Vector2(0f, 8f);
        victoryStatsText.rectTransform.sizeDelta = new Vector2(460f, 150f);
        victoryStatsText.alignment = TextAlignmentOptions.Center;

        playAgainButton = CreateButton("PlayAgainButton", modalCard.transform, "Play Again",
            Vector2.zero, new Vector2(220f, 58f),
            new Color(0.18f, 0.62f, 0.38f, 1f), Color.white);
        RectTransform playRect = playAgainButton.GetComponent<RectTransform>();
        playRect.anchorMin = new Vector2(0.5f, 0f);
        playRect.anchorMax = new Vector2(0.5f, 0f);
        playRect.pivot = new Vector2(0.5f, 0f);
        playRect.anchoredPosition = new Vector2(0f, 34f);
    }

    private void BindButtons()
    {
        if (newGameButton != null)
        {
            newGameButton.onClick.RemoveAllListeners();
            newGameButton.onClick.AddListener(() => gameManager?.StartNewGame());
        }

        if (undoButton != null)
        {
            undoButton.onClick.RemoveAllListeners();
            undoButton.onClick.AddListener(() => gameManager?.UndoLastMove());
        }

        if (autoCompleteButton != null)
        {
            autoCompleteButton.onClick.RemoveAllListeners();
            autoCompleteButton.onClick.AddListener(() => gameManager?.StartAutoComplete());
        }

        if (playAgainButton != null)
        {
            playAgainButton.onClick.RemoveAllListeners();
            playAgainButton.onClick.AddListener(() => gameManager?.StartNewGame());
        }
    }

    private GameObject CreatePanel(string objName, Transform parent, Color color)
    {
        GameObject obj = new GameObject(objName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        obj.transform.SetParent(parent, false);
        obj.GetComponent<Image>().color = color;
        return obj;
    }

    private TextMeshProUGUI CreateTMP(
        string objName,
        Transform parent,
        string text,
        float fontSize,
        FontStyles style,
        Color color)
    {
        GameObject obj = new GameObject(objName, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        obj.transform.SetParent(parent, false);
        TextMeshProUGUI tmp = obj.GetComponent<TextMeshProUGUI>();
        if (runtimeFont != null)
        {
            tmp.font = runtimeFont;
        }
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.fontStyle = style;
        tmp.color = color;
        return tmp;
    }

    private TextMeshProUGUI CreateStatLabel(
        string objName,
        Transform parent,
        string initialText,
        float rightOffset,
        float width)
    {
        TextMeshProUGUI label = CreateTMP(objName, parent, initialText, 24, FontStyles.Bold, Color.white);
        RectTransform rect = label.rectTransform;
        rect.anchorMin = new Vector2(1f, 0.5f);
        rect.anchorMax = new Vector2(1f, 0.5f);
        rect.pivot = new Vector2(1f, 0.5f);
        rect.anchoredPosition = new Vector2(rightOffset, 0f);
        rect.sizeDelta = new Vector2(width, 46f);
        label.alignment = TextAlignmentOptions.MidlineRight;
        return label;
    }

    private Button CreateButton(
        string objName,
        Transform parent,
        string label,
        Vector2 anchoredPos,
        Vector2 size,
        Color bgColor,
        Color textColor)
    {
        GameObject obj = new GameObject(objName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        obj.transform.SetParent(parent, false);

        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 0.5f);
        rect.anchorMax = new Vector2(0f, 0.5f);
        rect.pivot = new Vector2(0f, 0.5f);
        rect.anchoredPosition = anchoredPos;
        rect.sizeDelta = size;

        Image img = obj.GetComponent<Image>();
        img.color = bgColor;

        Button btn = obj.GetComponent<Button>();
        ColorBlock colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.1f, 1.1f, 1.1f, 1f);
        colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
        colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.5f);
        btn.colors = colors;

        TextMeshProUGUI tmp = CreateTMP("Label", obj.transform, label, 22, FontStyles.Bold, textColor);
        RectTransform labelRect = tmp.rectTransform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;
        tmp.alignment = TextAlignmentOptions.Center;

        return btn;
    }

    private static TMP_FontAsset GetOrCreateFallbackFont()
    {
        if (TMP_Settings.defaultFontAsset != null)
        {
            return TMP_Settings.defaultFontAsset;
        }

        Font builtinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (builtinFont == null)
        {
            builtinFont = Font.CreateDynamicFontFromOSFont("Arial", 32);
        }

        return builtinFont != null ? TMP_FontAsset.CreateFontAsset(builtinFont) : null;
    }
}
