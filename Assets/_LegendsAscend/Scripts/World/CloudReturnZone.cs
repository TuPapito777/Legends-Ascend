using System.Collections;
using LegendsAscend.Progression;
using LegendsAscend.Story;
using LegendsAscend.Testing;
using UnityEngine;

namespace LegendsAscend.World
{
    public sealed class CloudReturnZone : MonoBehaviour
    {
        public AsteriaMapLayout layout;
        public TerrainData originalGround;
        public Terrain terrain;
        public CharacterController player;
        public Collider[] enemyWalls;
        Vector3 lastFirm;
        float lastYaw;
        bool returning;
        StoryUi ui;
        ProtagonistaTestLocomotion motor;
        Collider[] playerBodies;

        void Start()
        {
            if (!player || !layout || !terrain) { enabled = false; return; }
            motor = player.GetComponent<ProtagonistaTestLocomotion>();
            playerBodies = player.GetComponentsInChildren<Collider>(true);
            lastFirm = new Vector3(0, 0, layout.edge - 10);
            lastFirm.y = terrain.SampleHeight(lastFirm) + terrain.transform.position.y + 0.15f;
        }

        void LateUpdate()
        {
            var p = player.transform.position;
            float radius = Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z));
            if (returning || radius < layout.edge - 25 || radius > layout.edge + 35) return;
            // Place y las secuencias de historia pueden desactivar/reactivar el controller.
            foreach (var wall in enemyWalls)
                foreach (var body in playerBodies)
                    if (body && body.enabled && body.gameObject.activeInHierarchy && !Physics.GetIgnoreCollision(body, wall))
                        Physics.IgnoreCollision(body, wall);
            if (radius < layout.edge - 2 && player.isGrounded &&
                Physics.Raycast(p + Vector3.up, Vector3.down, out var hit, 2.2f, ~0, QueryTriggerInteraction.Ignore) &&
                Vector3.Angle(hit.normal, Vector3.up) <= player.slopeLimit)
            {
                lastFirm = p;
                lastYaw = player.transform.eulerAngles.y;
            }
            if (radius >= layout.edge - 2 && p.y < layout.fallY) StartCoroutine(Return());
        }

        IEnumerator Return()
        {
            returning = true;
            if (!ui) ui = FindAnyObjectByType<StoryUi>();
            if (ui) yield return ui.Fade(Color.white, 1, 0.2f);
            PlayerRespawn.Place(player.transform, lastFirm + Vector3.up * 0.08f, lastYaw);
            if (motor) motor.ResetAfterExternalAction(false);
            if (ui) yield return ui.Fade(Color.white, 0, 0.3f);
            returning = false;
        }
    }
}
