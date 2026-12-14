using UnityEngine;
using UnityEngine.Rendering;
namespace LegendsAscend.Vfx.Cine
{
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class CineSceneLook : MonoBehaviour
    {
        public CineLookProfile Settings;
        public Volume SceneVolume;
        [SerializeField] bool captured,applied,oldFog;
        [SerializeField] FogMode oldMode;
        [SerializeField] Color oldColor;
        [SerializeField] float oldDensity,oldStart,oldEnd;
        public void ApplySceneLook()
        {
            if(!Settings || !SceneVolume || gameObject.scene!=UnityEngine.SceneManagement.SceneManager.GetActiveScene())return;
            if(!captured) { oldFog=RenderSettings.fog; oldMode=RenderSettings.fogMode; oldColor=RenderSettings.fogColor;
                oldDensity=RenderSettings.fogDensity; oldStart=RenderSettings.fogStartDistance; oldEnd=RenderSettings.fogEndDistance; captured=true; }
            applied=true; Refresh();
        }
        void Refresh()
        {
            if(!applied || !Settings || !SceneVolume || gameObject.scene!=UnityEngine.SceneManagement.SceneManager.GetActiveScene())return;
            float k=Mathf.Clamp01(Settings.Intensity); SceneVolume.weight=k;
            if(k<=0) { RestoreFog(); return; }
            RenderSettings.fog=true; RenderSettings.fogMode=FogMode.ExponentialSquared;
            RenderSettings.fogColor=Color.Lerp(oldColor,Settings.FogColor,k);
            RenderSettings.fogDensity=Mathf.Lerp(oldFog && oldMode==FogMode.ExponentialSquared?oldDensity:0,Settings.FogDensity,k);
        }
        void Update() { Refresh(); }
        void RestoreFog() { RenderSettings.fog=oldFog; RenderSettings.fogMode=oldMode; RenderSettings.fogColor=oldColor;
            RenderSettings.fogDensity=oldDensity; RenderSettings.fogStartDistance=oldStart; RenderSettings.fogEndDistance=oldEnd; }
        [ContextMenu("RestoreSceneLook")]
        public void RestoreSceneLook()
        {
            if(SceneVolume)SceneVolume.weight=0;
            if(captured && gameObject.scene==UnityEngine.SceneManagement.SceneManager.GetActiveScene())RestoreFog();
            applied=false;
        }
        void OnDisable() { if(applied)RestoreSceneLook(); }
    }
}
