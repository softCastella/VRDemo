using System.Collections.Generic;

using UnityEngine;

using UnityEngine.XR.Hands;

using UnityEngine.XR.Interaction.Toolkit;

using UnityEngine.XR.Interaction.Toolkit.Interactors;



// Left/Right Controller에 부착한다.

// 이 컨트롤러의 인터랙터가 무언가를 잡았을 때, 잡힌 오브젝트의 Cylinder(또는 Cube)에 할당된 HandPoseData로

// 기본 Grip 애니메이션 대신 손모양을 고정한다(Animator를 끔). 놓으면 Animator를 복구한다.

public class ControllerGrabHandPose : MonoBehaviour

{

    [Tooltip("그랩 이벤트를 받을 인터랙터. 비우면 자식에서 자동 검색.")]

    [SerializeField] private XRBaseInteractor interactor;



    [Tooltip("손 비주얼의 Animator. 비우면 자식에서 자동 검색.")]

    [SerializeField] private Animator handAnimator;



    [Tooltip("손 본 루트(L_/R_Wrist를 포함하는 손 비주얼). 비우면 handAnimator의 오브젝트 사용.")]

    [SerializeField] private Transform handRoot;



    private bool _poseApplied;

    private bool _isRightHand;



    private void Awake()

    {

        _isRightHand = gameObject.name.IndexOf("Right", System.StringComparison.OrdinalIgnoreCase) >= 0;

        ResolveRefs();

    }



    private void ResolveRefs()

    {

        if (interactor == null)

            interactor = GetComponentInChildren<XRBaseInteractor>(true);

        if (handAnimator == null)

            handAnimator = GetComponentInChildren<Animator>(true);

        if (handRoot == null && handAnimator != null)

            handRoot = handAnimator.transform;

    }



    private string JointPrefix => _isRightHand ? "R_" : "L_";



    private void OnEnable()

    {

        ResolveRefs();

        if (interactor != null)

        {

            interactor.selectEntered.AddListener(OnSelectEntered);

            interactor.selectExited.AddListener(OnSelectExited);

        }

        else

        {

            Debug.LogWarning("[ControllerGrabHandPose] 인터랙터를 찾지 못했습니다.", this);

        }

    }



    private void OnDisable()

    {

        if (interactor != null)

        {

            interactor.selectEntered.RemoveListener(OnSelectEntered);

            interactor.selectExited.RemoveListener(OnSelectExited);

        }

        RestoreAnimator();

    }



    private void OnSelectEntered(SelectEnterEventArgs args)

    {

        var pose = ResolvePose(args.interactableObject);

        if (pose != null)

            ApplyPose(pose);

    }



    private void OnSelectExited(SelectExitEventArgs args)

    {

        if (_poseApplied)

            RestoreAnimator();

    }



    private HandPoseData ResolvePose(UnityEngine.XR.Interaction.Toolkit.Interactables.IXRSelectInteractable interactable)

    {

        if (interactable?.transform == null)

            return null;



        var cylinderPose = ResolveCylinderPose(interactable.transform);

        if (cylinderPose != null)

            return cylinderPose;



        var cube = interactable.transform.GetComponentInParent<Cube>();

        return cube != null ? cube.cubeData as HandPoseData : null;

    }



    private HandPoseData ResolveCylinderPose(Transform interactableTransform)

    {

        var behaviours = interactableTransform.GetComponentsInParent<MonoBehaviour>(true);

        foreach (var behaviour in behaviours)

        {

            if (behaviour == null || behaviour.GetType().Name != "Cylinder")

                continue;

            var fieldName = _isRightHand ? "rightHandPose" : "leftHandPose";

            var field = behaviour.GetType().GetField(fieldName);

            return field?.GetValue(behaviour) as HandPoseData;

        }

        return null;

    }



    private void ApplyPose(HandPoseData pose)

    {

        if (handRoot == null)

        {

            Debug.LogWarning("[ControllerGrabHandPose] handRoot가 없어 포즈를 적용할 수 없습니다.", this);

            return;

        }



        if (handAnimator != null)

            handAnimator.enabled = false;



        var bones = BuildNameMap(handRoot);

        var prefix = JointPrefix;

        foreach (var j in pose.joints)

        {

            if (j.jointID == XRHandJointID.Wrist)

                continue;



            if (bones.TryGetValue(prefix + j.jointID, out var bone))

                bone.localRotation = j.localRotation;

        }



        _poseApplied = true;

    }



    private void RestoreAnimator()

    {

        if (handAnimator != null)

            handAnimator.enabled = true;

        _poseApplied = false;

    }



    private static Dictionary<string, Transform> BuildNameMap(Transform root)

    {

        var map = new Dictionary<string, Transform>();

        foreach (var t in root.GetComponentsInChildren<Transform>(true))

            map[t.name] = t;

        return map;

    }

}

