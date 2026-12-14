using UnityEngine;
using LegendsAscend.Enemies;
using LegendsAscend.SwordCharge;
using LegendsAscend.SwordThrow;

namespace LegendsAscend.Combat
{
    [DefaultExecutionOrder(14100), DisallowMultipleComponent]
    public sealed class ChargedSwordCC : MonoBehaviour
    {
        public SwordThrowAbility Throw;
        public SwordChargeState Charge;
        EnemyElectrocution receiver;
        EnemyElectrocution visualReceiver;
        Transform visualTarget;
        Transform target, chest;
        Vector3 localPoint;
        Quaternion localRotation;
        int anchor = -1, charge = -1;
        bool attempted;

        void Update()
        {
            var d = Throw && Throw.isActiveAndEnabled && Throw.State == SwordThrowAbility.ZState.Anchored ? Throw.AnchoredTarget : null;
            bool valid = Charge && Charge.isActiveAndEnabled && Charge.IsXCharged && d != null && d.IsAlive && d.DamageRoot && d.DamageRoot.gameObject.activeInHierarchy;
            if (!valid) { Release(); attempted = false; return; }
            if (target != d.DamageRoot || anchor != Throw.AnchorCount || charge != Charge.ChargeCount)
            {
                Release(); attempted = false; target = d.DamageRoot; anchor = Throw.AnchorCount; charge = Charge.ChargeCount;
            }
            if (attempted) return;
            attempted = true;
            receiver = target.GetComponent<EnemyElectrocution>();
            if (!receiver || !receiver.Begin(this, Throw.SwordTransform)) { receiver = null; return; }
            visualReceiver = receiver; visualTarget = target;
            chest = receiver.FindBone(HumanBodyBones.Chest);
            if (!chest) chest = receiver.FindBone(HumanBodyBones.Spine);
            if (chest)
            {
                localPoint = chest.InverseTransformPoint(Throw.SwordPosition);
                localRotation = Quaternion.Inverse(chest.rotation) * Throw.SwordTransform.rotation;
            }
        }

        // Follow the animated torso after Z's root anchor has been updated, without reparenting the weapon.
        void LateUpdate()
        {
            if (!visualReceiver || !chest || !Throw || !Throw.SwordTransform) return;
            if (Throw.State != SwordThrowAbility.ZState.Anchored || Throw.AnchoredTarget == null || Throw.AnchoredTarget.DamageRoot != visualTarget || visualReceiver.Weight <= 0 && !visualReceiver.Active)
            { visualReceiver = null; visualTarget = null; chest = null; return; }
            float w = visualReceiver.Active ? 1 : visualReceiver.Weight;
            Throw.SwordTransform.SetPositionAndRotation(
                Vector3.Lerp(Throw.SwordPosition, chest.TransformPoint(localPoint), w),
                Quaternion.Slerp(Throw.SwordTransform.rotation, chest.rotation * localRotation, w));
        }
        void Release() { if (receiver) receiver.End(this); receiver = null; target = null; }
        void OnDisable() { Release(); attempted = false; visualReceiver = null; visualTarget = null; chest = null; }
    }
}
