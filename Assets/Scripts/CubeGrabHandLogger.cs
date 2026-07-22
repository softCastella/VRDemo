using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// Left Controller에 부착해 사용한다. 씬의 MyCube들이 잡히거나 호버될 때
// 어느 손(Left/Right)으로 어떤 색(Red/Blue) 큐브를 다뤘는지 콘솔에 출력한다.
public class CubeGrabHandLogger : MonoBehaviour
{
    [Tooltip("감지할 큐브들의 XRGrabInteractable. 비워두면 씬에서 MyCube 컴포넌트를 가진 오브젝트를 자동으로 찾는다.")]
    [SerializeField] private List<XRGrabInteractable> cubeInteractables = new List<XRGrabInteractable>();

    // 큐브별로 "닿았다"를 출력했고 아직 "벗어났다"를 출력하지 않은 상태를 추적한다.
    // XRI는 잡는 동안 hoverExited가 selectExited보다 먼저 발생할 수 있어,
    // 이 플래그로 출력 시점을 보정해 닿았다 → 잡았다 → 놨다 → 벗어났다 순서를 보장한다.
    private readonly HashSet<XRGrabInteractable> _hoverLogged = new HashSet<XRGrabInteractable>();

    private void Awake()
    {
        if (cubeInteractables == null || cubeInteractables.Count == 0)
            cubeInteractables = FindCubeInteractables();
    }

    private void OnEnable()
    {
        if (cubeInteractables == null || cubeInteractables.Count == 0)
            cubeInteractables = FindCubeInteractables();

        if (cubeInteractables.Count == 0)
        {
            Debug.LogWarning("[CubeGrabHandLogger] MyCube 컴포넌트를 가진 XRGrabInteractable을 찾지 못했습니다. Inspector에서 직접 지정해 주세요.");
            return;
        }

        foreach (var cube in cubeInteractables)
        {
            if (cube == null) continue;
            cube.selectEntered.AddListener(OnCubeGrabbed);
            cube.selectExited.AddListener(OnCubeReleased);
            cube.hoverEntered.AddListener(OnCubeHoverEntered);
            cube.hoverExited.AddListener(OnCubeHoverExited);
        }
    }

    private void OnDisable()
    {
        if (cubeInteractables == null) return;

        foreach (var cube in cubeInteractables)
        {
            if (cube == null) continue;
            cube.selectEntered.RemoveListener(OnCubeGrabbed);
            cube.selectExited.RemoveListener(OnCubeReleased);
            cube.hoverEntered.RemoveListener(OnCubeHoverEntered);
            cube.hoverExited.RemoveListener(OnCubeHoverExited);
        }
    }

    private void OnCubeHoverEntered(HoverEnterEventArgs args)
    {
        var grab = args.interactableObject as XRGrabInteractable;
        // 이미 닿은 상태(잡는 도중 다른 손이 호버 등)면 중복 출력하지 않는다.
        if (grab == null || _hoverLogged.Contains(grab)) return;

        _hoverLogged.Add(grab);
        string hand = ResolveHand(args.interactorObject);
        string color = ResolveCubeColor(args.interactableObject);
        Debug.Log($"{hand} 손이 {color} 큐브에 닿았다! (Hover Enter)");
    }

    private void OnCubeGrabbed(SelectEnterEventArgs args)
    {
        string hand = ResolveHand(args.interactorObject);
        string color = ResolveCubeColor(args.interactableObject);
        Debug.Log($"{hand} 손으로 {color} 큐브를 잡았다!");
    }

    private void OnCubeReleased(SelectExitEventArgs args)
    {
        string hand = ResolveHand(args.interactorObject);
        string color = ResolveCubeColor(args.interactableObject);
        Debug.Log($"{hand} 손으로 {color} 큐브를 놨다!");

        // 놓는 순간에는 잡는 동안 빠져있던 호버 때문에 isHovered가 일시적으로 false일 수 있다.
        // 한 프레임 뒤 XRI가 호버를 재평가했을 때도 여전히 호버가 아니라면(손이 실제로 떠났다면) 벗어났다를 출력한다.
        var grab = args.interactableObject as XRGrabInteractable;
        if (grab != null && _hoverLogged.Contains(grab) && isActiveAndEnabled)
            StartCoroutine(CheckHoverAfterRelease(args.interactorObject, args.interactableObject, grab));
    }

    private IEnumerator CheckHoverAfterRelease(IXRInteractor interactor, IXRInteractable interactable, XRGrabInteractable grab)
    {
        yield return null;

        // 손이 그대로 큐브 위에 있으면 hoverEntered가 다시 발생해 호버가 복구되므로 출력하지 않는다.
        if (_hoverLogged.Contains(grab) && !grab.isHovered)
            LogHoverExit(interactor, interactable, grab);
    }

    private void OnCubeHoverExited(HoverExitEventArgs args)
    {
        var grab = args.interactableObject as XRGrabInteractable;
        if (grab == null || !_hoverLogged.Contains(grab)) return;

        // 잡혀 있는 동안의 hoverExited는 무시하고, 놨다 이후에 벗어났다를 출력한다.
        if (grab.isSelected) return;

        LogHoverExit(args.interactorObject, args.interactableObject, grab);
    }

    private void LogHoverExit(IXRInteractor interactor, IXRInteractable interactable, XRGrabInteractable grab)
    {
        _hoverLogged.Remove(grab);
        string hand = ResolveHand(interactor);
        string color = ResolveCubeColor(interactable);
        Debug.Log($"{hand} 손이 {color} 큐브에서 벗어났다! (Hover Exit)");
    }

    private static string ResolveCubeColor(IXRInteractable interactable)
    {
        var cube = interactable?.transform != null ? interactable.transform.GetComponent<MyCube>() : null;
        return cube != null ? cube.cubeColor.ToString() : "Unknown";
    }

    private static string ResolveHand(IXRInteractor interactor)
    {
        if (interactor is XRBaseInteractor baseInteractor)
        {
            switch (baseInteractor.handedness)
            {
                case InteractorHandedness.Left:  return "Left";
                case InteractorHandedness.Right: return "Right";
            }
        }

        // handedness가 설정되어 있지 않은 경우 오브젝트 이름으로 추정한다.
        string name = interactor?.transform != null ? interactor.transform.name : string.Empty;
        if (name.IndexOf("Left", System.StringComparison.OrdinalIgnoreCase) >= 0) return "Left";
        if (name.IndexOf("Right", System.StringComparison.OrdinalIgnoreCase) >= 0) return "Right";
        return "Unknown";
    }

    private static List<XRGrabInteractable> FindCubeInteractables()
    {
        var result = new List<XRGrabInteractable>();
        var cubes = FindObjectsByType<MyCube>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var cube in cubes)
        {
            var grab = cube.GetComponent<XRGrabInteractable>();
            if (grab != null)
                result.Add(grab);
        }

        return result;
    }
}
