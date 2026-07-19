using System;
using System.Collections.Generic;
using System.Collections; // Required for Coroutines
using UnityEngine;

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

    void LoadCardFaces()
    {
        cardFaceSprites = Resources.LoadAll<Sprite>("Sprites/CardSpriteSheet");
    }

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

    public IEnumerator DealCards()
    {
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
            cardScript.FlipCard(cardBackSprite); // Call the FlipCard method directly
        }
    }

    public int GetHighestSortingOrder()
    {
        return highestSortingOrder;
    }

    public void SetHighestSortingOrder(int newOrder)
    {
        highestSortingOrder = newOrder;

    }

    // Coroutine to handle the smooth movement of a single card
    private IEnumerator MoveCard(GameObject card, Vector3 targetPosition, float speed)
    {
        while (card.transform.position != targetPosition)
        {
            card.transform.position = Vector3.MoveTowards(card.transform.position, targetPosition, speed * Time.deltaTime);
            yield return null; // Wait until next frame
        }
    }

    // New method to handle a valid card drop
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

                // Flip the card below if it's currently face down
                if (!cardBelowScript.isFaceUp)
                {
                    cardBelowScript.FlipCard(cardBackSprite);
                }
            }
        }
    }

    public void MoveStackToTableau(List<GameObject> stack, Card targetCard)
    {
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

        if (targetPileIndex != -1 && originalPileIndex != -1)
        {
            // Remove the stack from its original pile
            int startIdx = tableauPiles[originalPileIndex].IndexOf(stack[0]);
            tableauPiles[originalPileIndex].RemoveRange(startIdx, stack.Count);

            // Add the stack to the new pile
            tableauPiles[targetPileIndex].AddRange(stack);

            // **NEW LOGIC:** Reassign sorting orders for the entire stack
            int newBaseSortingOrder = targetCard.GetComponent<SpriteRenderer>().sortingOrder + 1;
            for (int i = 0; i < stack.Count; i++)
            {
                var sr = stack[i].GetComponent<SpriteRenderer>();
                sr.sortingOrder = newBaseSortingOrder + i;
                stack[i].transform.position = new Vector3(stack[i].transform.position.x, stack[i].transform.position.y, targetCard.transform.position.z - (i + 1) * 0.1f);
            }
            // Update the highest sorting order in the GameManager
            highestSortingOrder = newBaseSortingOrder + stack.Count - 1;

            // Flip the new top card of the original pile if needed
            if (tableauPiles[originalPileIndex].Count > 0)
            {
                Card cardBelow = tableauPiles[originalPileIndex][tableauPiles[originalPileIndex].Count - 1].GetComponent<Card>();
                if (!cardBelow.isFaceUp)
                {
                    cardBelow.FlipCard(cardBackSprite);
                }
            }

            // Update topCards list for both piles
            if (tableauPiles[originalPileIndex].Count > 0)
                topCards[originalPileIndex] = tableauPiles[originalPileIndex][tableauPiles[originalPileIndex].Count - 1];
            else
                topCards[originalPileIndex] = null;

            if (tableauPiles[targetPileIndex].Count > 0)
                topCards[targetPileIndex] = tableauPiles[targetPileIndex][tableauPiles[targetPileIndex].Count - 1];
        }
    }

    public List<GameObject> GetStackFromCard(Card selectedCard)
    {
        for (int i = 0; i < tableauPiles.Length; i++)
        {
            int idx = tableauPiles[i].IndexOf(selectedCard.gameObject);
            if (idx != -1)
            {
                // Return all cards from selectedCard to the top of the pile
                return tableauPiles[i].GetRange(idx, tableauPiles[i].Count - idx);
            }
        }
        return new List<GameObject>();
    }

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

    public void HandleCardDoubleClick(Card card)
    {
        // 1. Try to move to foundation pile
        if (TryMoveToFoundation(card))
            return;

        // 2. Try to move to another tableau pile
        if (TryMoveToTableau(card))
            return;

        // If neither, do nothing (or play error sound)
    }

    // In GameManager.cs, replace the old methods with these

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

    // It's good practice to put repeated logic into a helper method.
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
                cardBelowScript.FlipCard(cardBackSprite);
            }
        }
    }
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

    // Add this new method to GameManager.cs

    public bool TryMoveToFoundationByDrag(Card draggedCard, int foundationIndex)
    {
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
        if (fromPile == -1) return false; // Should not happen, but good practice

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
    
    public void TryMoveStackToEmptyTableau(List<GameObject> stack, int targetPileIndex)
{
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
    if (originalPileIndex == -1) return;

    // 1. Update data
    int startIdx = tableauPiles[originalPileIndex].IndexOf(stack[0]);
    tableauPiles[originalPileIndex].RemoveRange(startIdx, stack.Count);
    tableauPiles[targetPileIndex].AddRange(stack);

    // 2. Update visuals
    Vector3 basePos = tableauPileTransforms[targetPileIndex].position;
    for (int k = 0; k < stack.Count; k++)
    {
        GameObject currentCardObj = stack[k];
        currentCardObj.transform.position = basePos + new Vector3(0, -0.5f * k, -0.1f * k);
        currentCardObj.GetComponent<SpriteRenderer>().sortingOrder = k; // Base order in a new pile
    }

    // 3. Update game state
    FlipExposedCard(originalPileIndex);
    UpdateTopCards();
    RecalculateHighestSortingOrder();
}
}