using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace LegendsAscend.Testing
{
    // Test-only viewer for Test_Protagonista_Final. It reads keys, switches between the looping Fast Run animation
    // and static deformation poses, moves the review camera and shows basic performance numbers. It does not
    // move the character root, does not use physics and does not touch gameplay systems.
    public sealed class ProtagonistaTestViewer : MonoBehaviour
    {
        public Animator animator;
        public ProtagonistaOrbitCamera orbit;
        public Light keyLight;
        public SkinnedMeshRenderer body;
        public string runStateName = "Fast Run";

        public static readonly string[] CameraPresets = { "Cuerpo", "Entrepierna", "Hombros", "Pies", "Espalda", "Perfil" };

        private ProtagonistaPoseRig rig;
        private int poseIndex = -1;     // -1 = running animation, -2 = T-pose
        private bool outlineOn = true;
        private float fps = 60f, ms = 16f;
        private bool overlay = true;
        public bool captureHidesOverlay;
        private int cameraIndex;
        private static readonly int OutlineWidth = Shader.PropertyToID("_OutlineWidth");
        private float savedOutline = 1.4f;
        private int triCount, boneCount;

        public ProtagonistaPoseRig Rig { get { EnsureRig(); return rig; } }

        private void Awake() { EnsureRig(); }

        private void EnsureRig()
        {
            if (rig == null && animator != null) rig = new ProtagonistaPoseRig(animator);
        }

        private void Start()
        {
            if (body != null && body.sharedMaterial != null && body.sharedMaterial.HasProperty(OutlineWidth))
                savedOutline = Mathf.Max(0.5f, body.sharedMaterial.GetFloat(OutlineWidth));
            if (body != null && body.sharedMesh != null) { uint indices = 0; for (int i = 0; i < body.sharedMesh.subMeshCount; i++) indices += body.sharedMesh.GetIndexCount(i); triCount = (int)(indices / 3); boneCount = body.bones.Length; }
            if (orbit != null && rig != null) orbit.frontDirection = rig.Forward;
            SetCamera(0);
        }

        public void ShowRun(float normalizedTime = -1f, float speed = 1f)
        {
            poseIndex = -1;
            EnsureRig(); if (!animator.enabled) rig.ResetToBind();
            animator.enabled = true;
            animator.speed = speed;
            if (normalizedTime >= 0f) { animator.Play(runStateName, 0, normalizedTime); animator.Update(0f); }
        }

        public void ShowTPose() { poseIndex = -2; animator.enabled = false; EnsureRig(); rig.ResetToBind(); }

        public void ShowPose(string pose)
        {
            animator.enabled = false; EnsureRig(); rig.Apply(pose);
            poseIndex = System.Array.IndexOf(ProtagonistaPoseRig.PoseNames, pose);
        }

        public void SetCamera(int index)
        {
            if (orbit == null || animator == null) return;
            cameraIndex = (index % CameraPresets.Length + CameraPresets.Length) % CameraPresets.Length;
            Vector3 hips = animator.GetBoneTransform(HumanBodyBones.Hips).position;
            Vector3 chest = animator.GetBoneTransform(HumanBodyBones.Chest).position;
            Vector3 feet = (animator.GetBoneTransform(HumanBodyBones.LeftFoot).position + animator.GetBoneTransform(HumanBodyBones.RightFoot).position) * 0.5f;
            Vector3 center = animator.transform.position + new Vector3(0, 0.5f, 0);
            switch (cameraIndex)
            {
                case 0: orbit.Set(center, 2.2f, 28f, 7f); break;
                case 1: orbit.Set(hips - new Vector3(0, 0.04f, 0), 0.9f, 35f, 12f); break;
                case 2: orbit.Set(chest + new Vector3(0, 0.08f, 0), 0.95f, 25f, 6f); break;
                case 3: orbit.Set(feet + new Vector3(0, 0.05f, 0), 0.8f, 32f, 14f); break;
                case 4: orbit.Set(center, 2.2f, 180f, 8f); break;
                case 5: orbit.Set(center, 2.2f, 90f, 4f); break;
            }
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (dt > 0f) { fps = Mathf.Lerp(fps, 1f / dt, 0.05f); ms = Mathf.Lerp(ms, dt * 1000f, 0.05f); }
            Keyboard k = Keyboard.current;
            if (k == null) return;
            if (k.digit1Key.wasPressedThisFrame) ShowRun();
            if (k.digit2Key.wasPressedThisFrame) ShowTPose();
            int n = ProtagonistaPoseRig.PoseNames.Length;
            if (k.rightArrowKey.wasPressedThisFrame || k.dKey.wasPressedThisFrame) ShowPose(ProtagonistaPoseRig.PoseNames[(poseIndex + 1 + n) % n]);
            if (k.leftArrowKey.wasPressedThisFrame || k.aKey.wasPressedThisFrame) ShowPose(ProtagonistaPoseRig.PoseNames[(poseIndex - 1 + n) % n]);
            if (k.spaceKey.wasPressedThisFrame && animator.enabled) animator.speed = animator.speed > 0f ? 0f : 1f;
            if (k.upArrowKey.wasPressedThisFrame && animator.enabled) animator.speed = Mathf.Min(3f, animator.speed + 0.25f);
            if (k.downArrowKey.wasPressedThisFrame && animator.enabled) animator.speed = Mathf.Max(0f, animator.speed - 0.25f);
            if (k.cKey.wasPressedThisFrame) SetCamera(cameraIndex + 1);
            if (k.zKey.wasPressedThisFrame) SetCamera(cameraIndex - 1);
            if (k.oKey.wasPressedThisFrame && body != null && body.sharedMaterial.HasProperty(OutlineWidth))
            { outlineOn = !outlineOn; body.sharedMaterial.SetFloat(OutlineWidth, outlineOn ? savedOutline : 0f); }
            if (keyLight != null)
            {
                if (k.jKey.isPressed) keyLight.transform.Rotate(0f, -60f * dt, 0f, Space.World);
                if (k.lKey.isPressed) keyLight.transform.Rotate(0f, 60f * dt, 0f, Space.World);
            }
            if (k.hKey.wasPressedThisFrame) overlay = !overlay;
        }

        private void OnGUI()
        {
            if (!overlay || captureHidesOverlay) return;
            var sb = new StringBuilder();
            string mode = poseIndex == -1 ? "Fast Run (bucle)" : poseIndex == -2 ? "T-pose" : "Pose: " + ProtagonistaPoseRig.PoseNames[poseIndex];
            sb.AppendLine("PROTAGONISTA OPTIMIZADO V1 - revision");
            sb.AppendLine(mode + (animator != null && animator.enabled ? "  x" + animator.speed.ToString("0.00") : ""));
            sb.AppendLine("Camara: " + CameraPresets[cameraIndex]);
            sb.AppendLine(string.Format("{0:0} FPS  {1:0.0} ms", fps, ms));
            if (body != null && body.sharedMesh != null)
                sb.AppendLine(string.Format("Malla: {0} verts, {1} tris, {2} huesos, {3} material(es)",
                    body.sharedMesh.vertexCount, triCount, boneCount, body.sharedMaterials.Length));
#if UNITY_EDITOR
            sb.AppendLine(string.Format("Editor stats: {0} drawcalls, {1:0.0}k tris, {2} SetPass",
                UnityEditor.UnityStats.drawCalls, UnityEditor.UnityStats.triangles / 1000f, UnityEditor.UnityStats.setPassCalls));
#endif
            sb.AppendLine("");
            sb.AppendLine("1 Fast Run | 2 T-pose | </> A/D pose anterior/siguiente");
            sb.AppendLine("Espacio pausa | Arriba/Abajo velocidad | C/Z camara | O contorno | J/L luz | H ocultar");
            sb.AppendLine("Raton: der. orbitar, central desplazar, rueda zoom");
            GUI.Box(new Rect(8, 8, 520, 22f * 9 + 8), GUIContent.none);
            GUI.Label(new Rect(14, 10, 510, 22f * 9 + 4), sb.ToString());
        }
    }
}
