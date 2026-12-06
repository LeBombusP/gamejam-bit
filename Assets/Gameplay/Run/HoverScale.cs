using UnityEngine;
using UnityEngine.EventSystems;

public sealed class HoverScale : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [SerializeField] private float hoveredScale = 1.08f;
    [SerializeField, Min(0f)] private float sharpness = 14f;

    private float targetScale = 1f;

    public void OnPointerEnter(PointerEventData eventData) => targetScale = hoveredScale;

    public void OnPointerExit(PointerEventData eventData) => targetScale = 1f;

    private void OnDisable()
    {
        targetScale = 1f;
        transform.localScale = Vector3.one;
    }

    private void Update() =>
        transform.localScale = Vector3.one * Mathf.Lerp(transform.localScale.x, targetScale, 1f - Mathf.Exp(-sharpness * Time.deltaTime));
}
