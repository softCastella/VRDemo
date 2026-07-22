using UnityEngine;

public class Cylinder : MonoBehaviour
{
    [Tooltip("왼손으로 잡았을 때 적용할 HandPoseData (예: HandPose_Snapshot_Left).")]
    public ScriptableObject leftHandPose;

    [Tooltip("오른손으로 잡았을 때 적용할 HandPoseData (예: HandPose_Snapshot_Right).")]
    public ScriptableObject rightHandPose;
}
