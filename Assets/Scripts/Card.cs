using System.Collections;
using UnityEngine;

public class Card : MonoBehaviour
{
    public int value;
    public string suit;
    public bool isFaceUp;

    private Sprite faceSprite;
    private SpriteRenderer spriteRenderer;

    public bool IsAnimating { get; private set; }

    void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
    }

    public void SetCard(int cardValue, string cardSuit, Sprite newFaceSprite, Sprite backSprite)
    {
        value = cardValue;
        suit = cardSuit;
        faceSprite = newFaceSprite;
        spriteRenderer.sprite = backSprite;
        isFaceUp = false;
        transform.localRotation = Quaternion.identity;
        transform.position = new Vector3(transform.position.x, transform.position.y, 0f);
    }

    public void FlipCard(Sprite backSprite)
    {
        if (!IsAnimating)
        {
            StartCoroutine(FlipCardRoutine(backSprite));
        }
    }

    public IEnumerator FlipCardRoutine(Sprite backSprite)
    {
        if (IsAnimating)
        {
            yield break;
        }

        IsAnimating = true;
        const float halfDuration = 0.15f;
        try
        {
            yield return RotateCard(0f, 90f, halfDuration);

            isFaceUp = !isFaceUp;
            spriteRenderer.sprite = isFaceUp ? faceSprite : backSprite;

            yield return RotateCard(90f, 0f, halfDuration);
        }
        finally
        {
            transform.localRotation = Quaternion.identity;
            IsAnimating = false;
        }
    }

    private IEnumerator RotateCard(float fromY, float toY, float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            float yRotation = Mathf.Lerp(fromY, toY, elapsed / duration);
            transform.localRotation = Quaternion.Euler(0f, yRotation, 0f);
            elapsed += Time.deltaTime;
            yield return null;
        }

        transform.localRotation = Quaternion.Euler(0f, toY, 0f);
    }
}
