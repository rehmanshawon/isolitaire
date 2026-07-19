using System;
using System.Collections.Generic;
using System.Collections; // Required for Coroutines
using UnityEngine;

/// <summary>
/// Coordinates the current Solitaire board: deck creation, initial dealing, move execution,
/// board-model updates, and temporary input locks while cards animate.
/// Stock/waste, undo, hints, and broader UI work are intentionally scheduled for later phases.
/// </summary>
public class GameManager : MonoBehaviour
{
    public CardInputHandler cardInputHandler;// Reference to the CardInputHandler script   
    public GameObject cardPrefab;
    public Sprite cardBackSprite;
    public Transform stockPileTransform; // New variable to hold the StockPile's Transform
    public Transform foundationPileTransform1; // New variable to hold the FoundationPile's Transform
    public Transform foundationPileTransform2; // New variable to hold the FoundationPile's Transform
    public Transform foundationPileTransform3; // New variable to hold the FoundationPile's Transform
    public Transform foundationPileTransform4; // New variable to hold the FoundationPile's Transform
    public Transform[] tableauPileTransforms = new Transform[7];
    public Transform wastePileTransform; // New variable to hold the WastePile's Transform

    private List<GameObject> deck = new List<GameObject>();
    private string[] suits = { "C", "D", "S", "H" };
    private Sprite[] cardFaceSprites;
    private Stack<GameObject> stockPile = new Stack<GameObject>(); // Use a Stack for LIFO behavior
    public List<GameObject> topCards = new List<GameObject>(); // To store the top card of each column
    // New variables to track each column
    public List<GameObject>[] tableauPiles = new List<GameObject>[7];
    private List<GameObject>[] foundationPiles = new List<GameObject>[4];

    private int highestSortingOrder = 0;
    private int inputLockCount;

    public bool IsInputLocked => inputLockCount > 0;

    /// <summary>Initializes the in-memory piles, creates and shuffles a deck, then begins the initial deal.</summary>
    void Start()
    {
        for (int i = 0; i < 7; i++)
        {
            tableauPiles[i] = new List<GameObject>();
        }
        for (int i = 0; i < 4; i++) // <-- ADD THIS LOOP
        {
            foundationPiles[i] = new List<GameObject>();
        }
        LoadCardFaces();
        CreateDeck();
        ShuffleDeck();
        StartCoroutine(DealCards()); // Start the coroutine here
    }

    /// <summary>Loads the card-front sprites that are ordered by suit and rank in the sprite sheet.</summary>
    void LoadCardFaces()
    {
        cardFaceSprites = Resources.LoadAll<Sprite>("Sprites/CardSpriteSheet");
    }

    /// <summary>Maps a suit/rank pair to its corresponding sprite-sheet entry.</summary>
    Sprite GetCardFaceSprite(string suit, int value)
    {
        int suitIndex = Array.IndexOf(suits, suit);
        int spriteIndex = (suitIndex * 13) + (value - 1);

        if (spriteIndex >= 0 && spriteIndex < cardFaceSprites.Length)
        {
            return cardFaceSprites[spriteIndex];
        }
        Debug.LogWarning($"Sprite for {suit} {value} not found.");
        return null;
    }

    /// <summary>Instantiates all 52 face-down cards and stores them in the temporary deck list.</summary>
    void CreateDeck()
    {
        for (int s = 0; s < suits.Length; s++)
        {
            for (int v = 1; v <= 13; v++)
            {
                GameObject newCard = Instantiate(cardPrefab, transform.position, Quaternion.identity);
                newCard.transform.position = stockPileTransform.position;
                Card cardScript = newCard.GetComponent<Card>();
                Sprite faceSprite = GetCardFaceSprite(suits[s], v);
                cardScript.SetCard(v, suits[s], faceSprite, cardBackSprite);
                cardScript.transform.position = stockPileTransform.position;
                deck.Add(newCard);

            }
        }
    }

    /// <summary>Shuffles the temporary deck with Fisher-Yates and transfers it to the LIFO stock model.</summary>
    void ShuffleDeck()
    {
        for (int i = deck.Count - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            GameObject temp = deck[i];
            deck[i] = deck[j];
            deck[j] = temp;
        }
        // Add all shuffled cards to the stock pile
        foreach (GameObject card in deck)
        {
            stockPile.Push(card);
        }
        deck.Clear();
    }

    /// <summary>
    /// Deals the seven tableau columns, reveals each column's top card, and locks input until
    /// the opening animation is complete.
    /// </summary>
    public IEnumerator DealCards()
    {
        AcquireInputLock();
        float cardSpeed = 100f; // Adjust this value to change the speed
        float dealDelay = 0.05f; // Delay between dealing each card
                                 // Inside the loops, set sortingOrder based on a counter
        int sortingOrderCounter = 0;

        for (int i = 0; i < 7; i++)
        {
            for (int j = 0; j <= i; j++)
            {
                // Get the card from the top of the stock pile
                GameObject cardToDeal = stockPile.Pop();
                // Get the card's data
                Card cardScript = cardToDeal.GetComponent<Card>();


                // Position the card and set sorting order
                float horizontalSpacing = cardPrefab.GetComponent<SpriteRenderer>().bounds.size.x + 0.2f;
                Vector3 targetPosition = new Vector3(i * horizontalSpacing, (-j * 0.5f) - 0.2f, -j * 0.1f);

                // Animate the card movement
                yield return StartCoroutine(MoveCard(cardToDeal, targetPosition, cardSpeed));

                // Add card to the correct pile list
                tableauPiles[i].Add(cardToDeal);


                //cardScript.GetComponent<SpriteRenderer>().sortingOrder = j;

                cardScript.GetComponent<SpriteRenderer>().sortingOrder = sortingOrderCounter;
                sortingOrderCounter++;

                if (j == i)
                {

                    topCards.Add(cardToDeal); // Store the top card to flip later
                }
            }
            yield return new WaitForSeconds(dealDelay); // Wait between columns

        }
        highestSortingOrder = sortingOrderCounter;
        // Now, position the remaining cards in the stock pile.
        // Use a foreach loop to position the remaining cards without popping them.
        int remainingCards = stockPile.Count;
        for (int i = 0; i < remainingCards; i++)
        {
            GameObject card = stockPile.ToArray()[i]; // Get card without removing
            card.transform.position = stockPileTransform.position;
            // The cards are already face down from the SetCard method
        }
        yield return new WaitForSeconds(0.5f); // Wait a moment before flipping the top cards
        // **Part 2: Animate the flipping of the top cards**
        float flipDelay = 0.5f;
        foreach (GameObject card in topCards)
        {
            Card cardScript = card.GetComponent<Card>();
            yield return new WaitForSeconds(flipDelay);
            yield return cardScript.FlipCardRoutine(cardBackSprite);
        }
        ReleaseInputLock();
    }

    /// <summary>Prevents new card interactions; locks are reference-counted for nested animations.</summary>
    public void AcquireInputLock()
    {
        inputLockCount++;
    }

    /// <summary>Releases one interaction lock without allowing the counter to become negative.</summary>
    public void ReleaseInputLock()
    {
        inputLockCount = Mathf.Max(0, inputLockCount - 1);
    }

    /// <summary>Returns the highest normal board sorting order currently recorded.</summary>
    public int GetHighestSortingOrder()
    {
        return highestSortingOrder;
    }

    /// <summary>Updates the highest normal board sorting order after a card move.</summary>
    public void SetHighestSortingOrder(int newOrder)
    {
        highestSortingOrder = newOrder;

    }

    /// <summary>Animates one card to a board position during the initial deal.</summary>
    private IEnumerator MoveCard(GameObject card, Vector3 targetPosition, float speed)
    {
        while (card.transform.position != targetPosition)
        {
            card.transform.position = Vector3.MoveTowards(card.transform.position, targetPosition, speed * Time.deltaTime);
            yield return null; // Wait until next frame
        }
    }

    /// <summary>
    /// Legacy single-card tableau helper retained for scene/API compatibility.
    /// The active drag flow uses <see cref="MoveStackToTableau"/> so it can validate and move full stacks.
    /// </summary>
    public void MoveCardToTableau(Card movedCard, Card targetCard)
    {
        int targetPileIndex = -1;
        int originalPileIndex = -1;

        // Find the index of the pile the target card is on
        for (int i = 0; i < tableauPiles.Length; i++)
        {
            if (tableauPiles[i].Contains(targetCard.gameObject))
            {
                targetPileIndex = i;

            }
            // Find the index of the pile the moved card came from (origin pile)
            if (tableauPiles[i].Contains(movedCard.gameObject))
            {
                originalPileIndex = i;
            }

        }

        if (targetPileIndex != -1 && originalPileIndex != -1)
        {
            // Remove the card from its original pile
            tableauPiles[originalPileIndex].Remove(movedCard.gameObject);
            // Add the moved card to the new pile and update the sorting order
            movedCard.GetComponent<SpriteRenderer>().sortingOrder = highestSortingOrder + 1; // Set to highest
            highestSortingOrder++;
            // Add the moved card to the new pile and update the sorting order
            tableauPiles[targetPileIndex].Add(movedCard.gameObject);

            // Update topCards list
            int index = topCards.FindIndex(c => c.GetComponent<Card>() == targetCard);
            if (index != -1)
            {
                topCards[index] = movedCard.gameObject;
            }

            // This is the corrected logic:
            // Check if a hidden card below is now revealed
            if (tableauPiles[originalPileIndex].Count > 0)
            {
                GameObject cardBelow = tableauPiles[originalPileIndex][tableauPiles[originalPileIndex].Count - 1];
                Card cardBelowScript = cardBelow.GetComponent<Card>();

                // Flip the card below if it's currently face down.
                if (!cardBelowScript.isFaceUp)
                {
                    FlipExposedCard(originalPileIndex);
                }
            }
        }
    }

    /// <summary>
    /// Executes a validated tableau-to-tableau stack move, updates the visual stack, and exposes
    /// the newly uncovered source card when necessary.
    /// </summary>
    public bool MoveStackToTableau(List<GameObject> stack, Card targetCard)
    {
        if (!IsValidMovableStack(stack) || targetCard == null || !targetCard.isFaceUp)
        {
            return false;
        }

        int targetPileIndex = -1;
        int originalPileIndex = -1;

        // Find the index of the pile the target card is on
        for (int i = 0; i < tableauPiles.Length; i++)
        {
            if (tableauPiles[i].Contains(targetCard.gameObject))
                targetPileIndex = i;
            if (tableauPiles[i].Contains(stack[0]))
                originalPileIndex = i;
        }

        if (targetPileIndex != -1 && originalPileIndex != -1 &&
            targetPileIndex != originalPileIndex &&
            tableauPiles[targetPileIndex].Count > 0 &&
            tableauPiles[targetPileIndex][tableauPiles[targetPileIndex].Count - 1] == targetCard.gameObject)
        {
            bool movingCardIsRed = stack[0].GetComponent<Card>().suit == "H" ||
                                   stack[0].GetComponent<Card>().suit == "D";
            bool targetCardIsRed = targetCard.suit == "H" || targetCard.suit == "D";
            if (movingCardIsRed == targetCardIsRed ||
                stack[0].GetComponent<Card>().value != targetCard.value - 1)
            {
                return false;
            }

            // Remove the stack from its original pile
            int startIdx = tableauPiles[originalPileIndex].IndexOf(stack[0]);
            if (!StackMatchesTableauTail(tableauPiles[originalPileIndex], startIdx, stack))
            {
                return false;
            }

            tableauPiles[originalPileIndex].RemoveRange(startIdx, stack.Count);

            // Add the stack to the new pile
            tableauPiles[targetPileIndex].AddRange(stack);

            // **NEW LOGIC:** Reassign sorting orders for the entire stack
            int newBaseSortingOrder = targetCard.GetComponent<SpriteRenderer>().sortingOrder + 1;
            for (int i = 0; i < stack.Count; i++)
            {
                var sr = stack[i].GetComponent<SpriteRenderer>();
                sr.sortingOrder = newBaseSortingOrder + i;
                stack[i].transform.position = targetCard.transform.position +
                    new Vector3(0f, -0.5f * (i + 1), -0.1f * (i + 1));
            }
            // Update the highest sorting order in the GameManager
            highestSortingOrder = newBaseSortingOrder + stack.Count - 1;

            // Flip the new top card of the original pile if needed
            if (tableauPiles[originalPileIndex].Count > 0)
            {
                Card cardBelow = tableauPiles[originalPileIndex][tableauPiles[originalPileIndex].Count - 1].GetComponent<Card>();
                if (!cardBelow.isFaceUp)
                {
                    FlipExposedCard(originalPileIndex);
                }
            }

            // Update topCards list for both piles
            if (tableauPiles[originalPileIndex].Count > 0)
                topCards[originalPileIndex] = tableauPiles[originalPileIndex][tableauPiles[originalPileIndex].Count - 1];
            else
                topCards[originalPileIndex] = null;

            if (tableauPiles[targetPileIndex].Count > 0)
                topCards[targetPileIndex] = tableauPiles[targetPileIndex][tableauPiles[targetPileIndex].Count - 1];

            return true;
        }

        return false;
    }

    /// <summary>Confirms that a proposed stack is the exact contiguous tail of its source tableau pile.</summary>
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

    /// <summary>
    /// Returns the validated face-up tableau stack starting at <paramref name="selectedCard"/>;
    /// returns an empty list when the card cannot begin a legal move.
    /// </summary>
    public List<GameObject> GetStackFromCard(Card selectedCard)
    {
        if (selectedCard == null || !selectedCard.isFaceUp || selectedCard.IsAnimating)
        {
            return new List<GameObject>();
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

    /// <summary>Returns whether a card is the exposed top card of any tableau pile.</summary>
    public bool IsTopTableauCard(Card card)
    {
        if (card == null)
        {
            return false;
        }

        foreach (List<GameObject> pile in tableauPiles)
        {
            if (pile.Count > 0 && pile[pile.Count - 1] == card.gameObject)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Validates that every card is face up and the stack descends in alternating colours.</summary>
    private bool IsValidMovableStack(List<GameObject> stack)
    {
        if (stack == null || stack.Count == 0)
        {
            return false;
        }

        for (int i = 0; i < stack.Count; i++)
        {
            Card currentCard = stack[i].GetComponent<Card>();
            if (currentCard == null || !currentCard.isFaceUp || currentCard.IsAnimating)
            {
                return false;
            }

            if (i == 0)
            {
                continue;
            }

            Card previousCard = stack[i - 1].GetComponent<Card>();
            bool currentIsRed = currentCard.suit == "H" || currentCard.suit == "D";
            bool previousIsRed = previousCard.suit == "H" || previousCard.suit == "D";
            if (currentIsRed == previousIsRed || currentCard.value != previousCard.value - 1)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Rebuilds the cached sorting-order maximum after a move that reorders a pile.</summary>
    public void RecalculateHighestSortingOrder()
    {
        int maxOrder = 0;
        foreach (var pile in tableauPiles)
        {
            foreach (var cardObj in pile)
            {
                int order = cardObj.GetComponent<SpriteRenderer>().sortingOrder;
                if (order > maxOrder)
                    maxOrder = order;
            }
        }
        highestSortingOrder = maxOrder;
    }

    /// <summary>Attempts the predictable double-click action: foundation first, then another tableau pile.</summary>
    public void HandleCardDoubleClick(Card card)
    {
        if (IsInputLocked || card == null || !card.isFaceUp || card.IsAnimating)
        {
            return;
        }

        // 1. Try to move to foundation pile
        if (TryMoveToFoundation(card))
            return;

        // 2. Try to move to another tableau pile
        if (TryMoveToTableau(card))
            return;

        // If neither, do nothing (or play error sound)
    }

    /// <summary>Moves a top tableau card to a compatible foundation when possible.</summary>
    private bool TryMoveToFoundation(Card card)
    {
        // A card can only move to a foundation if it's the top card of its tableau pile
        int fromPile = -1;
        for (int i = 0; i < tableauPiles.Length; i++)
        {
            if (tableauPiles[i].Count > 0 && tableauPiles[i][tableauPiles[i].Count - 1] == card.gameObject)
            {
                fromPile = i;
                break;
            }
        }

        if (fromPile == -1) return false; // Card is not a movable top card

        // Case 1: Moving an Ace to an empty foundation pile
        if (card.value == 1)
        {
            for (int i = 0; i < foundationPiles.Length; i++)
            {
                if (foundationPiles[i].Count == 0)
                {
                    MoveCardToFoundation(card, fromPile, i);
                    return true;
                }
            }
        }
        // Case 2: Moving a non-Ace card to a foundation pile
        else
        {
            for (int i = 0; i < foundationPiles.Length; i++)
            {
                if (foundationPiles[i].Count > 0)
                {
                    Card topCard = foundationPiles[i][foundationPiles[i].Count - 1].GetComponent<Card>();
                    // Check for same suit and ascending value
                    if (card.suit == topCard.suit && card.value == topCard.value + 1)
                    {
                        MoveCardToFoundation(card, fromPile, i);
                        return true;
                    }
                }
            }
        }

        return false;
    }

    /// <summary>Commits a tableau-to-foundation move and refreshes the exposed source state.</summary>
    private void MoveCardToFoundation(Card card, int fromTableauPile, int toFoundationPile)
    {
        // Get the correct foundation transform
        Transform[] foundations = { foundationPileTransform1, foundationPileTransform2, foundationPileTransform3, foundationPileTransform4 };
        Transform targetTransform = foundations[toFoundationPile];

        // 1. Update data models
        tableauPiles[fromTableauPile].Remove(card.gameObject);
        foundationPiles[toFoundationPile].Add(card.gameObject);

        // 2. Update visual position and sorting
        card.transform.position = targetTransform.position;
        card.GetComponent<SpriteRenderer>().sortingOrder = 100 + foundationPiles[toFoundationPile].Count;
        SetHighestSortingOrder(card.GetComponent<SpriteRenderer>().sortingOrder);

        // 3. Update game state
        FlipExposedCard(fromTableauPile);
        UpdateTopCards();
        cardInputHandler.ClearSelection(); // Reset the drag state!
    }

    /// <summary>
    /// Finds a legal tableau destination for a double-clicked stack. Its move execution will be
    /// consolidated with the drag path during the later rules-cleanup phase.
    /// </summary>
    private bool TryMoveToTableau(Card card)
    {
        // Find the pile and index of the selected card
        int fromPile = -1, fromIndex = -1;
        for (int i = 0; i < tableauPiles.Length; i++)
        {
            int idx = tableauPiles[i].IndexOf(card.gameObject);
            if (idx != -1)
            {
                fromPile = i;
                fromIndex = idx;
                break;
            }
        }
        if (fromPile == -1) return false;

        // Get the stack to move (from the selected card to the top)
        List<GameObject> movingStack = tableauPiles[fromPile].GetRange(fromIndex, tableauPiles[fromPile].Count - fromIndex);
        if (!IsValidMovableStack(movingStack))
        {
            return false;
        }

        // Try to move to another tableau pile
        for (int j = 0; j < tableauPiles.Length; j++)
        {
            if (j == fromPile) continue; // Don't try to move to the same pile

            // --- Case 1: Moving a King to an EMPTY pile ---
            if (tableauPiles[j].Count == 0)
            {
                if (card.value == 13) // Only Kings can move to empty piles
                {
                    // Move the data model first
                    tableauPiles[fromPile].RemoveRange(fromIndex, movingStack.Count);
                    tableauPiles[j].AddRange(movingStack);

                    // Then, update the visual position and sorting order
                    Vector3 basePos = tableauPileTransforms[j].position; // Use the correct transform from our new array
                    for (int k = 0; k < movingStack.Count; k++)
                    {
                        GameObject currentCardObj = movingStack[k];
                        currentCardObj.transform.position = basePos + new Vector3(0, -0.5f * k, -0.1f * k);
                        currentCardObj.GetComponent<SpriteRenderer>().sortingOrder = k; // Base order in a new pile
                    }

                    // Crucially, update the state of the original pile
                    FlipExposedCard(fromPile);
                    UpdateTopCards();
                    RecalculateHighestSortingOrder();
                    cardInputHandler.ClearSelection();
                    return true;
                }
            }
            // --- Case 2: Moving a card to a NON-EMPTY pile ---
            else
            {
                Card topCard = tableauPiles[j][tableauPiles[j].Count - 1].GetComponent<Card>();
                bool isCardRed = (card.suit == "H" || card.suit == "D");
                bool isTopRed = (topCard.suit == "H" || topCard.suit == "D");

                // Check Solitaire rules: alternating color and descending value
                if (isCardRed != isTopRed && card.value == topCard.value - 1)
                {
                    // Move the data model first
                    tableauPiles[fromPile].RemoveRange(fromIndex, movingStack.Count);
                    tableauPiles[j].AddRange(movingStack);

                    // Then, update the visual position and sorting order
                    Vector3 basePos = topCard.transform.position;
                    for (int k = 0; k < movingStack.Count; k++)
                    {
                        GameObject currentCardObj = movingStack[k];
                        currentCardObj.transform.position = basePos + new Vector3(0, -0.5f * (k + 1), -0.1f * (k + 1));
                        int newOrder = topCard.GetComponent<SpriteRenderer>().sortingOrder + 1 + k;
                        currentCardObj.GetComponent<SpriteRenderer>().sortingOrder = newOrder;
                    }

                    // Crucially, update the state of the original pile
                    FlipExposedCard(fromPile);
                    UpdateTopCards();
                    RecalculateHighestSortingOrder();
                    cardInputHandler.ClearSelection();
                    return true;
                }
            }
        }
        return false;
    }

    /// <summary>Starts a flip for the new top card of a tableau pile when that card is face down.</summary>
    private void FlipExposedCard(int pileIndex)
    {
        // Check if there's a card left in the pile to expose
        if (tableauPiles[pileIndex].Count > 0)
        {
            GameObject cardBelowObject = tableauPiles[pileIndex][tableauPiles[pileIndex].Count - 1];
            Card cardBelowScript = cardBelowObject.GetComponent<Card>();
            // Flip it only if it's face down
            if (!cardBelowScript.isFaceUp)
            {
                StartCoroutine(FlipExposedCardRoutine(cardBelowScript));
            }
        }
    }

    /// <summary>Keeps input locked for the entire exposed-card flip animation.</summary>
    private IEnumerator FlipExposedCardRoutine(Card card)
    {
        AcquireInputLock();
        yield return card.FlipCardRoutine(cardBackSprite);
        ReleaseInputLock();
    }
    /// <summary>Rebuilds the legacy top-card cache from the authoritative tableau pile lists.</summary>
    private void UpdateTopCards()
    {
        topCards.Clear();
        for (int i = 0; i < tableauPiles.Length; i++)
        {
            if (tableauPiles[i].Count > 0)
                topCards.Add(tableauPiles[i][tableauPiles[i].Count - 1]);
            else
                topCards.Add(null);
        }
    }

    /// <summary>
    /// Validates and commits a drag from the exposed top tableau card to the selected foundation.
    /// </summary>
    public bool TryMoveToFoundationByDrag(Card draggedCard, int foundationIndex)
    {
        if (draggedCard == null || !draggedCard.isFaceUp || draggedCard.IsAnimating ||
            foundationIndex < 0 || foundationIndex >= foundationPiles.Length)
        {
            return false;
        }

        // Find the original pile of the dragged card
        int fromPile = -1;
        for (int i = 0; i < tableauPiles.Length; i++)
        {
            if (tableauPiles[i].Contains(draggedCard.gameObject))
            {
                fromPile = i;
                break;
            }
        }
        if (fromPile == -1 || tableauPiles[fromPile][tableauPiles[fromPile].Count - 1] != draggedCard.gameObject)
        {
            return false;
        }

        bool isValidMove = false;

        // Case 1: Moving an Ace to an empty foundation
        if (draggedCard.value == 1 && foundationPiles[foundationIndex].Count == 0)
        {
            isValidMove = true;
        }
        // Case 2: Moving a subsequent card to a foundation
        else if (foundationPiles[foundationIndex].Count > 0)
        {
            Card topCard = foundationPiles[foundationIndex][foundationPiles[foundationIndex].Count - 1].GetComponent<Card>();
            if (draggedCard.suit == topCard.suit && draggedCard.value == topCard.value + 1)
            {
                isValidMove = true;
            }
        }

        if (isValidMove)
        {
            // Get the correct foundation transform
            Transform[] foundations = { foundationPileTransform1, foundationPileTransform2, foundationPileTransform3, foundationPileTransform4 };
            Transform targetTransform = foundations[foundationIndex];

            // 1. Update data
            tableauPiles[fromPile].Remove(draggedCard.gameObject);
            foundationPiles[foundationIndex].Add(draggedCard.gameObject);

            // 2. Update visuals
            draggedCard.transform.position = targetTransform.position;
            draggedCard.GetComponent<SpriteRenderer>().sortingOrder = 100 + foundationPiles[foundationIndex].Count;

            // 3. Update game state
            FlipExposedCard(fromPile);
            UpdateTopCards();
            RecalculateHighestSortingOrder();
            return true;
        }

        return false;
    }
    
    /// <summary>
    /// Moves a validated King-led tableau stack to an empty tableau anchor and exposes the source if needed.
    /// </summary>
    public bool TryMoveStackToEmptyTableau(List<GameObject> stack, int targetPileIndex)
    {
    if (!IsValidMovableStack(stack) || stack[0].GetComponent<Card>().value != 13 ||
        targetPileIndex < 0 || targetPileIndex >= tableauPiles.Length ||
        tableauPiles[targetPileIndex].Count != 0)
    {
        return false;
    }

    // Find the original pile
    int originalPileIndex = -1;
    for (int i = 0; i < tableauPiles.Length; i++)
    {
        if (tableauPiles[i].Contains(stack[0]))
        {
            originalPileIndex = i;
            break;
        }
    }
    if (originalPileIndex == -1 || originalPileIndex == targetPileIndex)
    {
        return false;
    }

    // 1. Update data
    int startIdx = tableauPiles[originalPileIndex].IndexOf(stack[0]);
    if (!StackMatchesTableauTail(tableauPiles[originalPileIndex], startIdx, stack))
    {
        return false;
    }

    tableauPiles[originalPileIndex].RemoveRange(startIdx, stack.Count);
    tableauPiles[targetPileIndex].AddRange(stack);

    // 2. Update visuals
    Vector3 basePos = tableauPileTransforms[targetPileIndex].position;
    for (int k = 0; k < stack.Count; k++)
    {
        GameObject currentCardObj = stack[k];
        currentCardObj.transform.position = basePos + new Vector3(0, -0.5f * k, -0.1f * k);
        currentCardObj.GetComponent<SpriteRenderer>().sortingOrder = k + 1;
    }

    // 3. Update game state
    FlipExposedCard(originalPileIndex);
    UpdateTopCards();
    RecalculateHighestSortingOrder();
    return true;
}
}
