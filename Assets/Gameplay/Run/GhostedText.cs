using TMPro;
using UnityEngine;

public sealed class GhostedText : MonoBehaviour
{
    [SerializeField] private TMP_Text ghost;
    [SerializeField, Min(0f)] private float ghostLagSeconds = 0.5f;
    [SerializeField] private Vector2 floatDistancePixels = new(3f, 6f);
    [SerializeField, Min(0.1f)] private float floatPeriodSeconds = 4f;

    private TMP_Text text;
    private Vector2 textRestingPosition;
    private Vector2 ghostRestingPosition;

    private void Awake()
    {
        text = GetComponent<TMP_Text>();
        textRestingPosition = text.rectTransform.anchoredPosition;
        ghostRestingPosition = ghost.rectTransform.anchoredPosition;
    }

    private void LateUpdate()
    {
        text.rectTransform.anchoredPosition = textRestingPosition + FloatOffset(Time.unscaledTime);
        ghost.rectTransform.anchoredPosition = ghostRestingPosition + FloatOffset(Time.unscaledTime - ghostLagSeconds);
        ghost.text = text.text;
        ghost.maxVisibleCharacters = text.maxVisibleCharacters;
    }

    private Vector2 FloatOffset(float timeSeconds)
    {
        float angle = timeSeconds * 2f * Mathf.PI / floatPeriodSeconds;
        return Vector2.Scale(floatDistancePixels, new Vector2(Mathf.Sin(angle * .5f), Mathf.Sin(angle)));
    }
}
