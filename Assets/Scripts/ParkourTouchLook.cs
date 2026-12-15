using UnityEngine;
using UnityEngine.EventSystems;

public sealed class ParkourTouchLook : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    private int? pointer;
    private Vector2 pendingDelta;

    public void OnPointerDown(PointerEventData data)
    {
        if (!pointer.HasValue)
            pointer = data.pointerId;
    }

    public void OnDrag(PointerEventData data)
    {
        if (pointer == data.pointerId)
            pendingDelta += data.delta * (1080f / Mathf.Max(1, UnityEngine.Device.Screen.height));
    }

    public void OnPointerUp(PointerEventData data)
    {
        if (pointer == data.pointerId)
            pointer = null;
    }

    public Vector2 ConsumeDelta()
    {
        Vector2 delta = pendingDelta;
        pendingDelta = Vector2.zero;
        return delta;
    }

    private void OnDisable()
    {
        pointer = null;
        pendingDelta = Vector2.zero;
    }
}
