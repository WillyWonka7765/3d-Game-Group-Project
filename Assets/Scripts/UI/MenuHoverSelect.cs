using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>Selects a menu item when the mouse is over it, so mouse and keyboard share one highlight.</summary>
public class MenuHoverSelect : MonoBehaviour, IPointerEnterHandler
{
    public void OnPointerEnter(PointerEventData eventData) => EventSystem.current.SetSelectedGameObject(gameObject);
}
