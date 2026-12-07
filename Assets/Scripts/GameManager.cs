using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Central coordinator for Klondike Solitaire (Draw-1):
/// deck creation, Fisher-Yates shuffle, initial deal, Stock/Waste draw & recycle,
/// Tableau/Foundation rule validation, scoring, move history (Undo), auto-complete,
/// win detection, and responsive camera framing.
/// </summary>
public class GameManager : MonoBehaviour
{
    public const int ScoreWasteToTableau = 5;
    public const int ScoreToFoundation = 10;
    public const int ScoreTableauFlip = 5;
    public const int ScoreFoundationToTableau = -15;

    private const float BaseTableauVerticalStep = 0.45f;
    private const float MinTableauVerticalStep = 0.24f;
    private const float MaxTableauColumnSpan = 4.6f;

    [Header("Scene References")]
    public CardInputHandler cardInputHandler;
    public GameObject cardPrefab;
    public Sprite cardBackSprite;
    public Transform stockPileTransform;
    public Transform foundationPileTransform1;
    public Transform foundationPileTransform2;
    public Transform foundationPileTransform3;
    public Transform foundationPileTransform4;
    public Transform[] tableauPileTransforms = new Transform[7];
    public Transform wastePileTransform;

    [Header("Optional UI Reference (Auto-Created if Null)")]
    public SolitaireUIManager uiManager;

    private readonly string[] suits = { "C", "D", "S", "H" };
    private readonly List<GameObject> spawnedCards = new List<GameObject>();
    private readonly List<GameObject> stockPile = new List<GameObject>();
    private readonly List<GameObject> wastePile = new List<GameObject>();
    private readonly List<GameObject>[] foundationPiles = new List<GameObject>[4];
    private readonly Stack<MoveCommand> undoStack = new Stack<MoveCommand>();

    public List<GameObject> topCards = new List<GameObject>();
    public List<GameObject>[] tableauPiles = new List<GameObject>[7];

    private Sprite[] cardFaceSprites;
    private Transform[] foundationTransforms;
    private SpriteRenderer stockPlaceholderRenderer;
    private int inputLockCount;
    private int highestSortingOrder;
    private int lastScreenWidth;
    private int lastScreenHeight;
    private Coroutine activeDealCoroutine;
    private Coroutine activeAutoCompleteCoroutine;

    public int Score { get; private set; }
    public int Moves { get; private set; }
    public float ElapsedSeconds { get; private set; }
    public bool IsTimerRunning { get; private set; }
    public bool HasWon { get; private set; }
    public bool IsAutoCompleting { get; private set; }
    public bool IsInputLocked => inputLockCount > 0;
    public bool CanUndo => !IsInputLocked && !HasWon && !IsAutoCompleting && undoStack.Count > 0;
    public int StockCount => stockPile.Count;
    public int WasteCount => wastePile.Count;

    void Awake()
    {
        for (int i = 0; i < 7; i++)
        {
            tableauPiles[i] = new List<GameObject>();
        }

        for (int i = 0; i < 4; i++)
        {
            foundationPiles[i] = new List<GameObject>();
        }

        foundationTransforms = new[]
        {
            foundationPileTransform1,
            foundationPileTransform2,
            foundationPileTransform3,
            foundationPileTransform4
        };
    }

    void Start()
    {
        LoadCardFaces();
        EnsurePileCollidersAndVisuals();
        EnsureUIManager();
        ConfigureCameraForWebGL();
        StartNewGame();
    }

    void Update()
    {
        if (Screen.width != lastScreenWidth || Screen.height != lastScreenHeight)
        {
            ConfigureCameraForWebGL();
        }

        if (IsTimerRunning && !HasWon)
        {
            ElapsedSeconds += Time.deltaTime;
            if (uiManager != null)
            {
                uiManager.UpdateTimer(ElapsedSeconds);
            }
        }
    }

    /// <summary>Loads all sliced card-front sprites from Resources/Sprites/CardSpriteSheet.</summary>
    private void LoadCardFaces()
    {
        cardFaceSprites = Resources.LoadAll<Sprite>("Sprites/CardSpriteSheet");
    }

    /// <summary>Ensures StockPile and WastePile have 2D colliders and clean empty-slot visuals.</summary>
    private void EnsurePileCollidersAndVisuals()
    {
        Vector2 cardColliderSize = new Vector2(1.5f, 2.175f);
        if (cardPrefab != null)
        {
            BoxCollider2D prefabCol = cardPrefab.GetComponent<BoxCollider2D>();
            if (prefabCol != null)
            {
                cardColliderSize = new Vector2(
                    prefabCol.size.x * cardPrefab.transform.localScale.x,
                    prefabCol.size.y * cardPrefab.transform.localScale.y);
            }
        }

        if (stockPileTransform != null)
        {
            BoxCollider2D stockCol = stockPileTransform.GetComponent<BoxCollider2D>();
            if (stockCol == null)
            {
                stockCol = stockPileTransform.gameObject.AddComponent<BoxCollider2D>();
            }
            stockCol.size = cardColliderSize;

            stockPlaceholderRenderer = stockPileTransform.GetComponent<SpriteRenderer>();
            if (stockPlaceholderRenderer == null)
            {
                stockPlaceholderRenderer = stockPileTransform.gameObject.AddComponent<SpriteRenderer>();
            }

            if (stockPlaceholderRenderer.sprite == null && wastePileTransform != null)
            {
                SpriteRenderer wasteSr = wastePileTransform.GetComponent<SpriteRenderer>();
                if (wasteSr != null && wasteSr.sprite != null)
                {
                    stockPlaceholderRenderer.sprite = wasteSr.sprite;
                    stockPileTransform.localScale = wastePileTransform.localScale;
                    stockCol.size = new Vector2(
                        cardColliderSize.x / Mathf.Max(0.01f, stockPileTransform.localScale.x),
                        cardColliderSize.y / Mathf.Max(0.01f, stockPileTransform.localScale.y));
                }
            }

            stockPlaceholderRenderer.color = new Color(1f, 1f, 1f, 0.35f);
            stockPlaceholderRenderer.sortingOrder = -5;
        }

        if (wastePileTransform != null)
        {
            SpriteRenderer wasteSr = wastePileTransform.GetComponent<SpriteRenderer>();
            if (wasteSr != null)
            {
                wasteSr.color = new Color(1f, 1f, 1f, 0.3f);
                wasteSr.sortingOrder = -5;
            }
        }

        if (foundationTransforms != null)
        {
            foreach (Transform ft in foundationTransforms)
            {
                if (ft == null) continue;
                SpriteRenderer sr = ft.GetComponent<SpriteRenderer>();
                if (sr != null)
                {
                    sr.sortingOrder = -5;
                }
            }
        }

        foreach (Transform tt in tableauPileTransforms)
        {
            if (tt == null) continue;
            SpriteRenderer sr = tt.GetComponent<SpriteRenderer>();
            if (sr != null)
            {
                sr.color = new Color(1f, 1f, 1f, 0.25f);
                sr.sortingOrder = -5;
            }
        }
    }

    /// <summary>Finds or creates the SolitaireUIManager so the HUD and modals always exist.</summary>
    private void EnsureUIManager()
    {
        if (uiManager == null)
        {
            uiManager = FindAnyObjectByType<SolitaireUIManager>();
        }

        if (uiManager == null)
        {
            GameObject uiObj = new GameObject("SolitaireUIManager");
            uiManager = uiObj.AddComponent<SolitaireUIManager>();
        }

        uiManager.Initialize(this);
    }

    /// <summary>
    /// Frames the orthographic camera so all 7 Tableau columns, Stock/Waste, Foundations,
    /// and the top HUD bar fit cleanly on both 16:9 and 16:10 WebGL viewports.
    /// </summary>
    public void ConfigureCameraForWebGL()
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        lastScreenWidth = Screen.width;
        lastScreenHeight = Screen.height;

        cam.backgroundColor = new Color(0.08f, 0.32f, 0.19f, 1f);
        cam.transform.position = new Vector3(5.1f, -0.35f, -10f);

        float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
        float minHalfWidthNeeded = 6.35f; // Covers x = -0.75 to 10.95 with comfortable side margin
        float minOrthoForWidth = minHalfWidthNeeded / Mathf.Max(0.5f, aspect);
        cam.orthographicSize = Mathf.Max(5.45f, minOrthoForWidth);
    }

    /// <summary>Resets all piles, score, timer, and undo history, then deals a fresh Klondike game.</summary>
    public void StartNewGame()
    {
        if (activeDealCoroutine != null)
        {
            StopCoroutine(activeDealCoroutine);
            activeDealCoroutine = null;
        }

        if (activeAutoCompleteCoroutine != null)
        {
            StopCoroutine(activeAutoCompleteCoroutine);
            activeAutoCompleteCoroutine = null;
        }

        if (cardInputHandler != null)
        {
            cardInputHandler.ClearSelection();
        }

        inputLockCount = 0;
        IsAutoCompleting = false;
        HasWon = false;
        IsTimerRunning = false;
        Score = 0;
        Moves = 0;
        ElapsedSeconds = 0f;
        undoStack.Clear();

        ClearBoardCards();
        CreateDeck();
        ShuffleDeck();

        if (uiManager != null)
        {
            uiManager.HideVictoryModal();
            uiManager.SetAutoCompleteVisible(false);
            uiManager.RefreshHUD(Score, Moves, ElapsedSeconds, CanUndo);
        }

        activeDealCoroutine = StartCoroutine(DealCards());
    }

    /// <summary>Destroys all active card instances and clears every pile list.</summary>
    private void ClearBoardCards()
    {
        foreach (GameObject cardObj in spawnedCards)
        {
            if (cardObj != null)
            {
                Destroy(cardObj);
            }
        }

        spawnedCards.Clear();
        stockPile.Clear();
        wastePile.Clear();
        topCards.Clear();

        for (int i = 0; i < 7; i++)
        {
            tableauPiles[i].Clear();
        }

        for (int i = 0; i < 4; i++)
        {
            foundationPiles[i].Clear();
        }
    }

    /// <summary>Maps a suit/rank pair to its corresponding sprite-sheet entry.</summary>
    private Sprite GetCardFaceSprite(string suit, int value)
    {
        int suitIndex = Array.IndexOf(suits, suit);
        int spriteIndex = (suitIndex * 13) + (value - 1);

        if (cardFaceSprites != null && spriteIndex >= 0 && spriteIndex < cardFaceSprites.Length)
        {
            return cardFaceSprites[spriteIndex];
        }

        Debug.LogWarning($"Sprite for {suit} {value} not found.");
        return null;
    }

    /// <summary>Instantiates all 52 face-down cards at the Stock position.</summary>
    private void CreateDeck()
    {
        Vector3 spawnPos = stockPileTransform != null ? stockPileTransform.position : Vector3.zero;
        for (int s = 0; s < suits.Length; s++)
        {
            for (int v = 1; v <= 13; v++)
            {
                GameObject newCard = Instantiate(cardPrefab, spawnPos, Quaternion.identity);
                newCard.name = $"Card_{suits[s]}_{v}";
                Card cardScript = newCard.GetComponent<Card>();
                Sprite faceSprite = GetCardFaceSprite(suits[s], v);
                cardScript.SetCard(v, suits[s], faceSprite, cardBackSprite);
                spawnedCards.Add(newCard);
            }
        }
    }

    /// <summary>Shuffles the 52-card deck using Fisher-Yates and populates the Stock pile.</summary>
    private void ShuffleDeck()
    {
        for (int i = spawnedCards.Count - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            GameObject temp = spawnedCards[i];
            spawnedCards[i] = spawnedCards[j];
            spawnedCards[j] = temp;
        }

        stockPile.Clear();
        stockPile.AddRange(spawnedCards);
    }

    /// <summary>Deals the 7 Tableau columns (1..7 cards) and reveals each column's top card.</summary>
    public IEnumerator DealCards()
    {
        AcquireInputLock();
        const float cardSpeed = 85f;
        const float dealDelay = 0.02f;

        for (int i = 0; i < 7; i++)
        {
            for (int j = 0; j <= i; j++)
            {
                int topIdx = stockPile.Count - 1;
                GameObject cardToDeal = stockPile[topIdx];
                stockPile.RemoveAt(topIdx);

                Vector3 basePos = tableauPileTransforms[i].position;
                Vector3 targetPosition = basePos + new Vector3(0f, -j * BaseTableauVerticalStep, -j * 0.05f);

                Card cardScript = cardToDeal.GetComponent<Card>();
                cardScript.SortingOrder = 220 + j;

                yield return StartCoroutine(MoveCardRoutine(cardToDeal, targetPosition, cardSpeed));

                tableauPiles[i].Add(cardToDeal);
                RefreshTableauColumnLayout(i);
            }

            yield return new WaitForSeconds(dealDelay);
        }

        RefreshStockVisuals();
        UpdateTopCards();

        yield return new WaitForSeconds(0.15f);

        for (int i = 0; i < 7; i++)
        {
            if (tableauPiles[i].Count > 0)
            {
                Card topCard = tableauPiles[i][tableauPiles[i].Count - 1].GetComponent<Card>();
                StartCoroutine(topCard.FlipCardRoutine(cardBackSprite));
                yield return new WaitForSeconds(0.06f);
            }
        }

        yield return new WaitForSeconds(0.3f);

        IsTimerRunning = true;
        ReleaseInputLock();
        RefreshUI();
        activeDealCoroutine = null;
    }

    /// <summary>Animates one card smoothly to a world position.</summary>
    private IEnumerator MoveCardRoutine(GameObject card, Vector3 targetPosition, float speed)
    {
        while (card != null && Vector3.Distance(card.transform.position, targetPosition) > 0.01f)
        {
            card.transform.position = Vector3.MoveTowards(
                card.transform.position,
                targetPosition,
                speed * Time.deltaTime);
            yield return null;
        }

        if (card != null)
        {
            card.transform.position = targetPosition;
        }
    }

    public void AcquireInputLock() => inputLockCount++;
    public void ReleaseInputLock() => inputLockCount = Mathf.Max(0, inputLockCount - 1);

    public int GetHighestSortingOrder() => highestSortingOrder;
    public void SetHighestSortingOrder(int newOrder) => highestSortingOrder = newOrder;

    // -------------------------------------------------------------------------
    // Stock & Waste (Draw-1)
    // -------------------------------------------------------------------------

    /// <summary>
    /// Handles clicking the Stock pile: draws 1 card face-up to Waste, or recycles Waste back to Stock.
    /// </summary>
    public void OnStockClicked()
    {
        if (IsInputLocked || HasWon || IsAutoCompleting)
        {
            return;
        }

        if (stockPile.Count > 0)
        {
            int topIdx = stockPile.Count - 1;
            GameObject drawnObj = stockPile[topIdx];
            stockPile.RemoveAt(topIdx);
            wastePile.Add(drawnObj);

            Card drawnCard = drawnObj.GetComponent<Card>();
            drawnCard.SetFaceUpImmediate(true, cardBackSprite);

            MoveCommand cmd = new MoveCommand(
                PileType.Stock, 0,
                PileType.Waste, 0,
                new List<GameObject> { drawnObj },
                Score);
            undoStack.Push(cmd);

            Moves++;
            RefreshStockVisuals();
            RefreshWasteVisuals();
            RefreshUI();
        }
        else if (wastePile.Count > 0)
        {
            List<GameObject> recycledCards = new List<GameObject>(wastePile);
            stockPile.Clear();
            for (int i = wastePile.Count - 1; i >= 0; i--)
            {
                GameObject cardObj = wastePile[i];
                cardObj.GetComponent<Card>().SetFaceUpImmediate(false, cardBackSprite);
                stockPile.Add(cardObj);
            }
            wastePile.Clear();

            MoveCommand cmd = new MoveCommand(
                PileType.Waste, 0,
                PileType.Stock, 0,
                recycledCards,
                Score,
                isRecycle: true);
            undoStack.Push(cmd);

            Moves++;
            RefreshStockVisuals();
            RefreshWasteVisuals();
            RefreshUI();
        }
    }

    /// <summary>Returns true if <paramref name="card"/> is the exposed top card of the Waste pile.</summary>
    public bool IsTopWasteCard(Card card)
    {
        return card != null &&
               wastePile.Count > 0 &&
               wastePile[wastePile.Count - 1] == card.gameObject;
    }

    /// <summary>Returns true if <paramref name="card"/> is the exposed top card of any Foundation pile.</summary>
    public bool IsTopFoundationCard(Card card, out int foundationIndex)
    {
        foundationIndex = -1;
        if (card == null) return false;

        for (int i = 0; i < foundationPiles.Length; i++)
        {
            if (foundationPiles[i].Count > 0 &&
                foundationPiles[i][foundationPiles[i].Count - 1] == card.gameObject)
            {
                foundationIndex = i;
                return true;
            }
        }
        return false;
    }

    // -------------------------------------------------------------------------
    // Stack & Rule Queries
    // -------------------------------------------------------------------------

    /// <summary>
    /// Returns the movable card(s) starting at <paramref name="selectedCard"/>:
    /// a valid face-up Tableau sub-stack, the top Waste card, or the top Foundation card.
    /// </summary>
    public List<GameObject> GetStackFromCard(Card selectedCard)
    {
        if (selectedCard == null || !selectedCard.isFaceUp || selectedCard.IsAnimating)
        {
            return new List<GameObject>();
        }

        if (IsTopWasteCard(selectedCard))
        {
            return new List<GameObject> { selectedCard.gameObject };
        }

        if (IsTopFoundationCard(selectedCard, out _))
        {
            return new List<GameObject> { selectedCard.gameObject };
        }

        for (int i = 0; i < tableauPiles.Length; i++)
        {
            int idx = tableauPiles[i].IndexOf(selectedCard.gameObject);
            if (idx != -1)
            {
                List<GameObject> stack = tableauPiles[i].GetRange(idx, tableauPiles[i].Count - idx);
                return IsValidMovableStack(stack) ? stack : new List<GameObject>();
            }
        }

        return new List<GameObject>();
    }

    /// <summary>Returns whether a card is the exposed top card of any Tableau pile.</summary>
    public bool IsTopTableauCard(Card card)
    {
        if (card == null) return false;

        foreach (List<GameObject> pile in tableauPiles)
        {
            if (pile.Count > 0 && pile[pile.Count - 1] == card.gameObject)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Validates that every card is face-up and descends in alternating colors.</summary>
    private static bool IsValidMovableStack(List<GameObject> stack)
    {
        if (stack == null || stack.Count == 0) return false;

        for (int i = 0; i < stack.Count; i++)
        {
            Card currentCard = stack[i] != null ? stack[i].GetComponent<Card>() : null;
            if (currentCard == null || !currentCard.isFaceUp || currentCard.IsAnimating)
            {
                return false;
            }

            if (i == 0) continue;

            Card previousCard = stack[i - 1].GetComponent<Card>();
            if (currentCard.IsRed == previousCard.IsRed || currentCard.value != previousCard.value - 1)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Checks whether <paramref name="movingCard"/> can legally land on Tableau column <paramref name="targetPileIndex"/>.</summary>
    public bool CanPlaceOnTableauColumn(Card movingCard, int targetPileIndex)
    {
        if (movingCard == null || !movingCard.isFaceUp ||
            targetPileIndex < 0 || targetPileIndex >= tableauPiles.Length)
        {
            return false;
        }

        List<GameObject> targetPile = tableauPiles[targetPileIndex];
        if (targetPile.Count == 0)
        {
            return movingCard.value == 13;
        }

        Card topCard = targetPile[targetPile.Count - 1].GetComponent<Card>();
        return topCard != null &&
               topCard.isFaceUp &&
               movingCard.IsRed != topCard.IsRed &&
               movingCard.value == topCard.value - 1;
    }

    /// <summary>Checks whether <paramref name="movingCard"/> can legally land on Foundation slot <paramref name="foundationIndex"/>.</summary>
    public bool CanPlaceOnFoundation(Card movingCard, int foundationIndex)
    {
        if (movingCard == null || !movingCard.isFaceUp ||
            foundationIndex < 0 || foundationIndex >= foundationPiles.Length)
        {
            return false;
        }

        List<GameObject> pile = foundationPiles[foundationIndex];
        if (pile.Count == 0)
        {
            return movingCard.value == 1;
        }

        Card topCard = pile[pile.Count - 1].GetComponent<Card>();
        return topCard != null &&
               movingCard.suit == topCard.suit &&
               movingCard.value == topCard.value + 1;
    }

    // -------------------------------------------------------------------------
    // Move Execution (Tableau, Waste, Foundation)
    // -------------------------------------------------------------------------

    /// <summary>Moves a dragged stack onto the Tableau column owned by <paramref name="targetCard"/>.</summary>
    public bool MoveStackToTableau(List<GameObject> stack, Card targetCard)
    {
        if (targetCard == null) return false;

        int targetPileIndex = FindTableauPileIndex(targetCard.gameObject);
        if (targetPileIndex == -1 || !IsTopTableauCard(targetCard))
        {
            return false;
        }

        return TryMoveStackToTableauColumn(stack, targetPileIndex);
    }

    /// <summary>Moves a dragged King-led stack onto an empty Tableau column.</summary>
    public bool TryMoveStackToEmptyTableau(List<GameObject> stack, int targetPileIndex)
    {
        if (targetPileIndex < 0 || targetPileIndex >= tableauPiles.Length ||
            tableauPiles[targetPileIndex].Count != 0)
        {
            return false;
        }

        return TryMoveStackToTableauColumn(stack, targetPileIndex);
    }

    /// <summary>Unified Tableau destination move supporting Tableau, Waste, and Foundation sources.</summary>
    public bool TryMoveStackToTableauColumn(List<GameObject> stack, int targetPileIndex)
    {
        if (IsInputLocked || HasWon || !IsValidMovableStack(stack))
        {
            return false;
        }

        Card leadCard = stack[0].GetComponent<Card>();
        if (!CanPlaceOnTableauColumn(leadCard, targetPileIndex))
        {
            return false;
        }

        if (!TryLocateMovableSource(stack, out PileType sourceType, out int sourceIndex, out int sourceStartIdx))
        {
            return false;
        }

        if (sourceType == PileType.Tableau && sourceIndex == targetPileIndex)
        {
            return false;
        }

        int previousScore = Score;
        RemoveFromSource(sourceType, sourceIndex, sourceStartIdx, stack.Count);
        tableauPiles[targetPileIndex].AddRange(stack);

        if (sourceType == PileType.Waste)
        {
            AddScore(ScoreWasteToTableau);
        }
        else if (sourceType == PileType.Foundation)
        {
            AddScore(ScoreFoundationToTableau);
        }

        MoveCommand cmd = new MoveCommand(
            sourceType, sourceIndex,
            PileType.Tableau, targetPileIndex,
            stack,
            previousScore);

        if (sourceType == PileType.Tableau)
        {
            cmd.FlippedSourceCard = TryFlipExposedTableauCard(sourceIndex);
        }

        undoStack.Push(cmd);
        Moves++;

        RefreshSourceVisuals(sourceType, sourceIndex);
        RefreshTableauColumnLayout(targetPileIndex);
        UpdateTopCards();
        RecalculateHighestSortingOrder();
        RefreshUI();
        return true;
    }

    /// <summary>Moves a single top card from Tableau or Waste to a specific Foundation slot.</summary>
    public bool TryMoveToFoundationByDrag(Card draggedCard, int foundationIndex)
    {
        if (IsInputLocked || HasWon || draggedCard == null || !draggedCard.isFaceUp || draggedCard.IsAnimating)
        {
            return false;
        }

        if (!CanPlaceOnFoundation(draggedCard, foundationIndex))
        {
            return false;
        }

        List<GameObject> singleCard = new List<GameObject> { draggedCard.gameObject };
        if (!TryLocateMovableSource(singleCard, out PileType sourceType, out int sourceIndex, out int sourceStartIdx))
        {
            return false;
        }

        if (sourceType == PileType.Foundation)
        {
            return false;
        }

        int previousScore = Score;
        RemoveFromSource(sourceType, sourceIndex, sourceStartIdx, 1);
        foundationPiles[foundationIndex].Add(draggedCard.gameObject);

        AddScore(ScoreToFoundation);

        MoveCommand cmd = new MoveCommand(
            sourceType, sourceIndex,
            PileType.Foundation, foundationIndex,
            singleCard,
            previousScore);

        if (sourceType == PileType.Tableau)
        {
            cmd.FlippedSourceCard = TryFlipExposedTableauCard(sourceIndex);
        }

        undoStack.Push(cmd);
        Moves++;

        RefreshSourceVisuals(sourceType, sourceIndex);
        RefreshFoundationVisuals(foundationIndex);
        UpdateTopCards();
        RecalculateHighestSortingOrder();
        RefreshUI();
        CheckWinCondition();
        return true;
    }

    /// <summary>Handles double-click: attempts Foundation first, then a legal Tableau column.</summary>
    public void HandleCardDoubleClick(Card card)
    {
        if (IsInputLocked || HasWon || IsAutoCompleting || card == null || !card.isFaceUp || card.IsAnimating)
        {
            return;
        }

        if (TryMoveToAnyFoundation(card))
        {
            cardInputHandler?.ClearSelection();
            return;
        }

        List<GameObject> stack = GetStackFromCard(card);
        if (stack.Count == 0) return;

        for (int col = 0; col < tableauPiles.Length; col++)
        {
            if (CanPlaceOnTableauColumn(card, col) && TryMoveStackToTableauColumn(stack, col))
            {
                cardInputHandler?.ClearSelection();
                return;
            }
        }
    }

    /// <summary>Handles right-click: sends an exposed Tableau or Waste top card to its Foundation if legal.</summary>
    public void HandleCardRightClick(Card card)
    {
        if (IsInputLocked || HasWon || IsAutoCompleting || card == null || !card.isFaceUp || card.IsAnimating)
        {
            return;
        }

        if (TryMoveToAnyFoundation(card))
        {
            cardInputHandler?.ClearSelection();
        }
    }

    /// <summary>Finds the first legal Foundation slot for <paramref name="card"/> and moves it there.</summary>
    public bool TryMoveToAnyFoundation(Card card)
    {
        if (card == null) return false;

        // Only top card of Waste or Tableau can go to Foundation
        if (!IsTopWasteCard(card) && !IsTopTableauCard(card))
        {
            return false;
        }

        for (int i = 0; i < foundationPiles.Length; i++)
        {
            if (CanPlaceOnFoundation(card, i))
            {
                return TryMoveToFoundationByDrag(card, i);
            }
        }

        return false;
    }

    // -------------------------------------------------------------------------
    // Undo (Command Pattern)
    // -------------------------------------------------------------------------

    /// <summary>Reverses the most recent move, flip, draw, or stock recycle.</summary>
    public void UndoLastMove()
    {
        if (!CanUndo)
        {
            return;
        }

        cardInputHandler?.ClearSelection();

        MoveCommand cmd = undoStack.Pop();

        if (cmd.IsRecycle)
        {
            // Reverse recycle: Stock -> Waste in original face-up order
            stockPile.Clear();
            wastePile.Clear();
            foreach (GameObject cardObj in cmd.Cards)
            {
                cardObj.GetComponent<Card>().SetFaceUpImmediate(true, cardBackSprite);
                wastePile.Add(cardObj);
            }
            RefreshStockVisuals();
            RefreshWasteVisuals();
        }
        else
        {
            // If the move flipped a face-down card on the source tableau, flip it back down first
            if (cmd.FlippedSourceCard != null)
            {
                cmd.FlippedSourceCard.SetFaceUpImmediate(false, cardBackSprite);
            }

            // Remove from target
            RemoveExactCardsFromPile(cmd.TargetType, cmd.TargetIndex, cmd.Cards);

            // Restore to source
            AddCardsToPile(cmd.SourceType, cmd.SourceIndex, cmd.Cards);

            if (cmd.SourceType == PileType.Stock)
            {
                foreach (GameObject cardObj in cmd.Cards)
                {
                    cardObj.GetComponent<Card>().SetFaceUpImmediate(false, cardBackSprite);
                }
            }

            RefreshSourceVisuals(cmd.TargetType, cmd.TargetIndex);
            RefreshSourceVisuals(cmd.SourceType, cmd.SourceIndex);
        }

        Score = cmd.PreviousScore;
        Moves = Mathf.Max(0, Moves - 1);
        UpdateTopCards();
        RecalculateHighestSortingOrder();
        RefreshUI();
    }

    // -------------------------------------------------------------------------
    // Auto-Complete & Win Condition
    // -------------------------------------------------------------------------

    /// <summary>
    /// Returns true when Stock and Waste are empty and every remaining Tableau card is face-up.
    /// </summary>
    public bool CanAutoComplete()
    {
        if (HasWon || IsAutoCompleting || IsInputLocked)
        {
            return false;
        }

        if (stockPile.Count > 0 || wastePile.Count > 0)
        {
            return false;
        }

        int tableauCardCount = 0;
        for (int i = 0; i < tableauPiles.Length; i++)
        {
            foreach (GameObject cardObj in tableauPiles[i])
            {
                tableauCardCount++;
                Card c = cardObj.GetComponent<Card>();
                if (c == null || !c.isFaceUp)
                {
                    return false;
                }
            }
        }

        return tableauCardCount > 0;
    }

    /// <summary>Triggers the smooth Auto-Complete sequence to finish the game.</summary>
    public void StartAutoComplete()
    {
        if (!CanAutoComplete())
        {
            return;
        }

        if (activeAutoCompleteCoroutine != null)
        {
            StopCoroutine(activeAutoCompleteCoroutine);
        }

        activeAutoCompleteCoroutine = StartCoroutine(AutoCompleteRoutine());
    }

    private IEnumerator AutoCompleteRoutine()
    {
        IsAutoCompleting = true;
        AcquireInputLock();
        uiManager?.SetAutoCompleteVisible(false);

        bool movedAny = true;
        while (movedAny && !HasWon)
        {
            movedAny = false;

            // Pick the lowest-rank available top card so Foundations advance evenly
            Card bestCard = null;
            int bestFoundation = -1;
            int bestRank = int.MaxValue;

            for (int col = 0; col < tableauPiles.Length; col++)
            {
                if (tableauPiles[col].Count == 0) continue;

                Card topCard = tableauPiles[col][tableauPiles[col].Count - 1].GetComponent<Card>();
                for (int f = 0; f < foundationPiles.Length; f++)
                {
                    if (CanPlaceOnFoundation(topCard, f) && topCard.value < bestRank)
                    {
                        bestRank = topCard.value;
                        bestCard = topCard;
                        bestFoundation = f;
                    }
                }
            }

            if (bestCard != null && bestFoundation != -1)
            {
                int fromCol = FindTableauPileIndex(bestCard.gameObject);
                tableauPiles[fromCol].RemoveAt(tableauPiles[fromCol].Count - 1);
                foundationPiles[bestFoundation].Add(bestCard.gameObject);

                bestCard.SortingOrder = 400 + foundationPiles[bestFoundation].Count;
                Vector3 targetPos = foundationTransforms[bestFoundation].position;

                yield return StartCoroutine(MoveCardRoutine(bestCard.gameObject, targetPos, 48f));

                AddScore(ScoreToFoundation);
                Moves++;
                RefreshTableauColumnLayout(fromCol);
                RefreshFoundationVisuals(bestFoundation);
                RefreshUI();

                movedAny = true;
                CheckWinCondition();
            }
        }

        IsAutoCompleting = false;
        ReleaseInputLock();
        RefreshUI();
        activeAutoCompleteCoroutine = null;
    }

    /// <summary>Checks whether all 4 Foundations hold 13 cards (52 total) and triggers Victory.</summary>
    private void CheckWinCondition()
    {
        int totalFoundationCards = 0;
        for (int i = 0; i < foundationPiles.Length; i++)
        {
            totalFoundationCards += foundationPiles[i].Count;
        }

        if (totalFoundationCards == 52 && !HasWon)
        {
            HasWon = true;
            IsTimerRunning = false;
            uiManager?.SetAutoCompleteVisible(false);
            uiManager?.ShowVictoryModal(Score, Moves, ElapsedSeconds);
        }
    }

    // -------------------------------------------------------------------------
    // Internal Helpers & Visual Layout
    // -------------------------------------------------------------------------

    private void AddScore(int delta)
    {
        Score = Mathf.Max(0, Score + delta);
    }

    private Card TryFlipExposedTableauCard(int pileIndex)
    {
        if (tableauPiles[pileIndex].Count == 0) return null;

        GameObject topObj = tableauPiles[pileIndex][tableauPiles[pileIndex].Count - 1];
        Card topCard = topObj.GetComponent<Card>();
        if (topCard != null && !topCard.isFaceUp)
        {
            AddScore(ScoreTableauFlip);
            StartCoroutine(FlipExposedCardRoutine(topCard));
            return topCard;
        }

        return null;
    }

    private IEnumerator FlipExposedCardRoutine(Card card)
    {
        AcquireInputLock();
        yield return card.FlipCardRoutine(cardBackSprite);
        ReleaseInputLock();
    }

    private bool TryLocateMovableSource(
        List<GameObject> stack,
        out PileType sourceType,
        out int sourceIndex,
        out int startIndex)
    {
        sourceType = PileType.Tableau;
        sourceIndex = -1;
        startIndex = -1;

        if (stack == null || stack.Count == 0) return false;

        GameObject first = stack[0];

        if (stack.Count == 1 && wastePile.Count > 0 && wastePile[wastePile.Count - 1] == first)
        {
            sourceType = PileType.Waste;
            sourceIndex = 0;
            startIndex = wastePile.Count - 1;
            return true;
        }

        if (stack.Count == 1 && IsTopFoundationCard(first.GetComponent<Card>(), out int fIdx))
        {
            sourceType = PileType.Foundation;
            sourceIndex = fIdx;
            startIndex = foundationPiles[fIdx].Count - 1;
            return true;
        }

        for (int i = 0; i < tableauPiles.Length; i++)
        {
            int idx = tableauPiles[i].IndexOf(first);
            if (idx != -1 && StackMatchesTableauTail(tableauPiles[i], idx, stack))
            {
                sourceType = PileType.Tableau;
                sourceIndex = i;
                startIndex = idx;
                return true;
            }
        }

        return false;
    }

    private void RemoveFromSource(PileType sourceType, int sourceIndex, int startIdx, int count)
    {
        switch (sourceType)
        {
            case PileType.Waste:
                wastePile.RemoveRange(startIdx, count);
                break;
            case PileType.Foundation:
                foundationPiles[sourceIndex].RemoveRange(startIdx, count);
                break;
            case PileType.Tableau:
                tableauPiles[sourceIndex].RemoveRange(startIdx, count);
                break;
            case PileType.Stock:
                stockPile.RemoveRange(startIdx, count);
                break;
        }
    }

    private void RemoveExactCardsFromPile(PileType pileType, int pileIndex, List<GameObject> cards)
    {
        List<GameObject> pile = GetPileList(pileType, pileIndex);
        if (pile == null) return;

        foreach (GameObject c in cards)
        {
            pile.Remove(c);
        }
    }

    private void AddCardsToPile(PileType pileType, int pileIndex, List<GameObject> cards)
    {
        List<GameObject> pile = GetPileList(pileType, pileIndex);
        if (pile != null)
        {
            pile.AddRange(cards);
        }
    }

    private List<GameObject> GetPileList(PileType pileType, int pileIndex)
    {
        switch (pileType)
        {
            case PileType.Stock: return stockPile;
            case PileType.Waste: return wastePile;
            case PileType.Tableau: return tableauPiles[pileIndex];
            case PileType.Foundation: return foundationPiles[pileIndex];
            default: return null;
        }
    }

    private int FindTableauPileIndex(GameObject cardObj)
    {
        for (int i = 0; i < tableauPiles.Length; i++)
        {
            if (tableauPiles[i].Contains(cardObj))
            {
                return i;
            }
        }
        return -1;
    }

    private static bool StackMatchesTableauTail(
        List<GameObject> tableauPile,
        int startIndex,
        List<GameObject> stack)
    {
        if (startIndex < 0 || tableauPile.Count - startIndex != stack.Count)
        {
            return false;
        }

        for (int i = 0; i < stack.Count; i++)
        {
            if (tableauPile[startIndex + i] != stack[i])
            {
                return false;
            }
        }

        return true;
    }

    private void RefreshSourceVisuals(PileType sourceType, int sourceIndex)
    {
        switch (sourceType)
        {
            case PileType.Stock:
                RefreshStockVisuals();
                break;
            case PileType.Waste:
                RefreshWasteVisuals();
                break;
            case PileType.Foundation:
                RefreshFoundationVisuals(sourceIndex);
                break;
            case PileType.Tableau:
                RefreshTableauColumnLayout(sourceIndex);
                break;
        }
    }

    /// <summary>Positions every card in a Tableau column with dynamic vertical compression for tall stacks.</summary>
    public void RefreshTableauColumnLayout(int colIndex)
    {
        if (colIndex < 0 || colIndex >= tableauPiles.Length || tableauPileTransforms[colIndex] == null)
        {
            return;
        }

        List<GameObject> pile = tableauPiles[colIndex];
        Vector3 basePos = tableauPileTransforms[colIndex].position;
        int count = pile.Count;
        float yStep = count <= 11
            ? BaseTableauVerticalStep
            : Mathf.Max(MinTableauVerticalStep, MaxTableauColumnSpan / Mathf.Max(1, count - 1));

        for (int k = 0; k < count; k++)
        {
            GameObject cardObj = pile[k];
            if (cardObj == null) continue;

            cardObj.transform.position = basePos + new Vector3(0f, -k * yStep, -k * 0.05f);
            cardObj.GetComponent<Card>().SortingOrder = (colIndex * 30) + k;
        }
    }

    private void RefreshStockVisuals()
    {
        if (stockPileTransform == null) return;

        Vector3 stockPos = stockPileTransform.position;
        for (int i = 0; i < stockPile.Count; i++)
        {
            GameObject cardObj = stockPile[i];
            if (cardObj == null) continue;
            cardObj.transform.position = stockPos + new Vector3(0f, 0f, -i * 0.005f);
            cardObj.GetComponent<Card>().SortingOrder = 10 + i;
        }
    }

    private void RefreshWasteVisuals()
    {
        if (wastePileTransform == null) return;

        Vector3 wastePos = wastePileTransform.position;
        for (int i = 0; i < wastePile.Count; i++)
        {
            GameObject cardObj = wastePile[i];
            if (cardObj == null) continue;
            cardObj.transform.position = wastePos + new Vector3(0f, 0f, -i * 0.005f);
            cardObj.GetComponent<Card>().SortingOrder = 250 + i;
        }
    }

    private void RefreshFoundationVisuals(int foundationIndex)
    {
        if (foundationIndex < 0 || foundationIndex >= foundationTransforms.Length) return;
        Transform targetTransform = foundationTransforms[foundationIndex];
        if (targetTransform == null) return;

        List<GameObject> pile = foundationPiles[foundationIndex];
        for (int i = 0; i < pile.Count; i++)
        {
            GameObject cardObj = pile[i];
            if (cardObj == null) continue;
            cardObj.transform.position = targetTransform.position + new Vector3(0f, 0f, -i * 0.005f);
            cardObj.GetComponent<Card>().SortingOrder = 300 + (foundationIndex * 20) + i;
        }
    }

    private void UpdateTopCards()
    {
        topCards.Clear();
        for (int i = 0; i < tableauPiles.Length; i++)
        {
            topCards.Add(tableauPiles[i].Count > 0 ? tableauPiles[i][tableauPiles[i].Count - 1] : null);
        }
    }

    public void RecalculateHighestSortingOrder()
    {
        int maxOrder = 0;
        foreach (List<GameObject> pile in tableauPiles)
        {
            foreach (GameObject cardObj in pile)
            {
                if (cardObj == null) continue;
                int order = cardObj.GetComponent<Card>().SortingOrder;
                if (order > maxOrder) maxOrder = order;
            }
        }
        highestSortingOrder = maxOrder;
    }

    private void RefreshUI()
    {
        if (uiManager == null) return;

        uiManager.RefreshHUD(Score, Moves, ElapsedSeconds, CanUndo);
        uiManager.SetAutoCompleteVisible(CanAutoComplete());
    }
}
