using Unity.XR.CoreUtils.Bindings;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// Poke 3단계: 시작(접촉) → 중(밀리는 중) → 완료(EmergencyStop Z가 max까지 도달)
public class PushButtonPokeLogger : MonoBehaviour
{
    private enum PokePhase
    {
        None,
        Started,
        Active,
        Completed
    }

    [SerializeField] private XRPokeFilter pokeFilter;
    [SerializeField] private XRSimpleInteractable interactable;
    [SerializeField] private Transform emergencyStop;

    [Tooltip("EmergencyStop local Z 최대 이동량 (0 → 이 값까지 밀림).")]
    [SerializeField] private float maxPushDepth = 0.0231f;

    [Tooltip("Poke중으로 전환하는 최소 Z 이동량.")]
    [SerializeField] private float minActiveDepth = 0.001f;

    [Tooltip("Poke완료 판정 허용 오차.")]
    [SerializeField] private float completeDepthTolerance = 0.0005f;

    [SerializeField] private float smoothingSpeed = 16f;

    [Tooltip("Poke완료 직후 이 프레임 수 동안 새 Poke 시작을 무시한다.")]
    [SerializeField, Min(1)] private int suppressStartFramesAfterComplete = 3;

    private readonly BindingsGroup _bindingsGroup = new BindingsGroup();
    private PokePhase _phase = PokePhase.None;
    private IXRInteractor _activePokeInteractor;
    private int _suppressStartUntilFrame = -1;

    private Vector3 _initialLocalPosition;
    private float _targetPushDepth;
    private float _currentPushDepth;

    private void Awake()
    {
        pokeFilter ??= GetComponent<XRPokeFilter>();
        interactable ??= GetComponent<XRSimpleInteractable>();
        ResolveEmergencyStop();
    }

    private void Start()
    {
        if (pokeFilter != null && pokeFilter.pokeStateData != null)
            _bindingsGroup.AddBinding(pokeFilter.pokeStateData.Subscribe(OnPokeStateUpdated));
        else
            Debug.LogWarning("[PushButtonPokeLogger] XRPokeFilter 또는 pokeStateData를 찾지 못했습니다.", this);

        if (interactable != null)
        {
            interactable.hoverEntered.AddListener(OnHoverEntered);
            interactable.hoverExited.AddListener(OnHoverExited);
        }
        else
        {
            Debug.LogWarning("[PushButtonPokeLogger] XRSimpleInteractable을 찾지 못했습니다.", this);
        }
    }

    private void OnDestroy()
    {
        _bindingsGroup.Clear();

        if (interactable != null)
        {
            interactable.hoverEntered.RemoveListener(OnHoverEntered);
            interactable.hoverExited.RemoveListener(OnHoverExited);
        }
    }

    private void LateUpdate()
    {
        if (emergencyStop == null)
            return;

        if (smoothingSpeed <= 0f)
        {
            _currentPushDepth = _targetPushDepth;
        }
        else
        {
            _currentPushDepth = Mathf.Lerp(
                _currentPushDepth,
                _targetPushDepth,
                smoothingSpeed * Time.deltaTime);
        }

        ApplyLocalDepth(_currentPushDepth);
    }

    private void OnHoverEntered(HoverEnterEventArgs args)
    {
        if (args.interactorObject is not XRPokeInteractor)
            return;

        _activePokeInteractor = args.interactorObject;

        if (_phase != PokePhase.None || Time.frameCount <= _suppressStartUntilFrame)
            return;

        _phase = PokePhase.Started;
        LogPhase("Poke 시작");
    }

    private void OnHoverExited(HoverExitEventArgs args)
    {
        if (args.interactorObject is not XRPokeInteractor)
            return;

        ResetPush();

        if (ReferenceEquals(_activePokeInteractor, args.interactorObject))
            _activePokeInteractor = null;
    }

    private void OnPokeStateUpdated(PokeStateData data)
    {
        if (!IsRelevantTarget(data.target))
        {
            if (_phase != PokePhase.None)
                ResetPush();
            return;
        }

        float depth = ComputePushDepth(data);
        _targetPushDepth = depth;
        UpdatePhase(depth);
    }

    private void UpdatePhase(float depth)
    {
        if (_phase == PokePhase.Started && depth >= minActiveDepth)
        {
            _phase = PokePhase.Active;
            LogPhase("Poke중", depth);
        }

        if (_phase is PokePhase.Started or PokePhase.Active &&
            depth >= maxPushDepth - completeDepthTolerance)
        {
            _phase = PokePhase.Completed;
            _suppressStartUntilFrame = Time.frameCount + suppressStartFramesAfterComplete;
            LogPhase("Poke완료", depth);
        }
    }

    private float ComputePushDepth(PokeStateData data)
    {
        if (data.target == null)
            return 0f;

        var localPoint = data.target.InverseTransformPoint(data.axisAlignedPokeInteractionPoint);
        return Mathf.Clamp(Mathf.Abs(localPoint.z), 0f, maxPushDepth);
    }

    private void ResetPush()
    {
        _phase = PokePhase.None;
        _targetPushDepth = 0f;
        _currentPushDepth = 0f;

        if (emergencyStop != null)
            ApplyLocalDepth(0f);
    }

    private void ApplyLocalDepth(float depth)
    {
        var pos = _initialLocalPosition;
        pos.z = depth;
        emergencyStop.localPosition = pos;
    }

    private void ResolveEmergencyStop()
    {
        if (emergencyStop != null)
        {
            _initialLocalPosition = emergencyStop.localPosition;
            return;
        }

        foreach (var child in GetComponentsInChildren<Transform>(true))
        {
            if (child.name != "EmergencyStop")
                continue;

            emergencyStop = child;
            _initialLocalPosition = emergencyStop.localPosition;
            return;
        }

        Debug.LogWarning("[PushButtonPokeLogger] EmergencyStop Transform을 찾지 못했습니다.", this);
    }

    private void LogPhase(string label, float depth = -1f)
    {
        string hand = ResolveHand(_activePokeInteractor);
        if (depth >= 0f)
            Debug.Log($"[PushButtonPokeLogger] {label} — {hand} (z={depth:F4})");
        else
            Debug.Log($"[PushButtonPokeLogger] {label} — {hand}");
    }

    private bool IsRelevantTarget(Transform target)
    {
        if (target == null)
            return false;

        var root = pokeFilter != null ? pokeFilter.transform : transform;
        return target == root || target.IsChildOf(root) || root.IsChildOf(target);
    }

    private static string ResolveHand(IXRInteractor interactor)
    {
        if (interactor is XRBaseInteractor baseInteractor)
        {
            switch (baseInteractor.handedness)
            {
                case InteractorHandedness.Left: return "Left";
                case InteractorHandedness.Right: return "Right";
            }
        }

        string name = interactor?.transform != null ? interactor.transform.name : string.Empty;
        if (name.IndexOf("Left", System.StringComparison.OrdinalIgnoreCase) >= 0) return "Left";
        if (name.IndexOf("Right", System.StringComparison.OrdinalIgnoreCase) >= 0) return "Right";
        return "Unknown";
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (suppressStartFramesAfterComplete < 1)
            suppressStartFramesAfterComplete = 1;

        if (maxPushDepth < 0f)
            maxPushDepth = 0f;
    }
#endif
}
