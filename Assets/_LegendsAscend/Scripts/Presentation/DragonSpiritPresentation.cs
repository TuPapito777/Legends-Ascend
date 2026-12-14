using UnityEngine;
namespace LegendsAscend.Presentation
{
    public sealed class DragonSpiritPresentation:MonoBehaviour
    {
        [SerializeField] Transform visual;
        [SerializeField] Animator animator;
        [SerializeField] float headAnimationSpeed=1;
        Vector3 scale;
        float revealed;
        bool fading;
        public Animator Animator=>animator;
        public void Configure(Transform body,Animator motion){visual=body;animator=motion;scale=body.localScale;}
        void Awake(){scale=visual.localScale;}
        public void Begin(){revealed=0;fading=false;visual.localScale=Vector3.zero;animator.speed=headAnimationSpeed;animator.Play("SpiritFlight",0,0);animator.Update(0);}
        void Update(){if(!fading){revealed+=Time.deltaTime;visual.localScale=scale*Mathf.SmoothStep(0,1,Mathf.Clamp01(revealed/.14f));}}
        public void Fade(float amount){fading=true;visual.localScale=scale*Mathf.SmoothStep(0,1,Mathf.Clamp01(amount));}
    }
}
