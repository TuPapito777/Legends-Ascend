using UnityEngine;
namespace LegendsAscend.Presentation.SwordInvocation
{
    // Single replaceable weapon instance. No damage, physics, inventory or movement authority.
    public sealed class SummonedWeapon : MonoBehaviour
    {
        public Transform GripSocket;
        public Transform Visual;
        public bool IsVisible => Visual && Visual.gameObject.activeSelf;
        public bool IsHeld { get; private set; }
        private Transform home;
        private void Awake() { home=transform.parent;HideVisual(); }
        // Safe inside Awake/OnDisable: Unity forbids reparenting while a hierarchy is being (de)activated.
        public void HideVisual()
        {
            IsHeld=false;
            if(Visual)Visual.gameObject.SetActive(false);
        }
        public void Hide()
        {
            HideVisual();
            if(home)transform.SetParent(home,false);
            transform.localScale=Vector3.one;
        }
        public void FloatNearGrip(Vector3 offset,float visibility)
        {
            if(!GripSocket||!Visual)return;
            IsHeld=false;Visual.gameObject.SetActive(true);
            transform.SetPositionAndRotation(GripSocket.TransformPoint(offset),GripSocket.rotation);
            transform.localScale=Vector3.one;
            Visual.localScale=Vector3.one*Mathf.SmoothStep(0,1,visibility);
        }
        public void AttachToHand()
        {
            if(!GripSocket||!Visual)return;
            transform.SetParent(GripSocket,false);transform.localPosition=Vector3.zero;
            transform.localRotation=Quaternion.identity;transform.localScale=Vector3.one;
            Visual.localScale=Vector3.one;Visual.gameObject.SetActive(true);IsHeld=true;
        }
        // Future throws can detach THIS SAME weapon; no duplicate sword is spawned.
        public void Detach(Transform destination)
        { transform.SetParent(destination,true);IsHeld=false; }
    }
}
