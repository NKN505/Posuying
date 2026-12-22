using UnityEngine;
using UnityEngine.EventSystems;

// Un hueco del inventario: avisa a la ventana de lo que hace el raton (o el dedo)
// sobre el. Lo crea InventoryPanel por codigo; no hay que ponerlo a mano.
public class InventorySlotButton : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler,
    IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler
{
    public int index;
    public InventoryPanel panel;

    public void OnPointerEnter(PointerEventData e) => panel.AlEntrar(index);
    public void OnPointerExit(PointerEventData e) => panel.AlSalir(index);

    // Tras arrastrar, Unity manda tambien un clic: ese no cuenta
    public void OnPointerClick(PointerEventData e) { if (!e.dragging) panel.AlPulsar(index, e); }

    public void OnBeginDrag(PointerEventData e) => panel.AlEmpezarArrastre(index, e);
    public void OnDrag(PointerEventData e) => panel.AlArrastrar(e);
    public void OnDrop(PointerEventData e) => panel.AlDejarEn(index);
    public void OnEndDrag(PointerEventData e) => panel.AlAcabarArrastre(e);
}
