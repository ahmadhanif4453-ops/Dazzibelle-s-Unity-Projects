using UnityEngine;

// Put this on the object that has the Animator (the character model).
[RequireComponent(typeof(Animator))]
public class LeftHandIK : MonoBehaviour
{
    public Transform leftGrip;                    // empty child of the gun
    [Range(0f, 1f)] public float positionWeight = 1f;
    [Range(0f, 1f)] public float rotationWeight = 0f;

    Animator animator;

    void Awake() => animator = GetComponent<Animator>();

    void OnAnimatorIK(int layerIndex)
    {
        if (leftGrip == null) return;
        animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, positionWeight);
        animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, rotationWeight);
        animator.SetIKPosition(AvatarIKGoal.LeftHand, leftGrip.position);
        animator.SetIKRotation(AvatarIKGoal.LeftHand, leftGrip.rotation);
    }
}
