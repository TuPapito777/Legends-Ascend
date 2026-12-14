using UnityEngine;
using UnityEngine.EventSystems;

namespace LegendsAscend.UI.Radial
{
    public sealed class RadialMenuItem : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler, ISelectHandler, ISubmitHandler
    {
        public RadialMenuView owner;
        public int index;
        public void OnPointerEnter(PointerEventData e) => owner.Select(index);
        public void OnSelect(BaseEventData e) => owner.Select(index);
        public void OnPointerClick(PointerEventData e) { if (e.button == PointerEventData.InputButton.Left) owner.Activate(index); }
        public void OnSubmit(BaseEventData e) => owner.Activate(index);
    }
}
