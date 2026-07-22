using UnityEngine;

/// <summary>
/// 컨트롤러(부모) 기준으로 장갑의 위치/회전 오프셋을 관리한다.
/// 실제 손과 장갑의 방향이 어긋날 때 인스펙터 값으로 정렬하는 용도.
///
/// 사용법:
/// 1) LeftGlove 루트(Animator 있는 오브젝트)에 이 컴포넌트 추가
///    - 추가하는 순간 현재 로컬 위치/회전을 오프셋으로 캡처함 (모양 안 변함)
/// 2) Play 모드에서 헤드셋 쓰고 rotationOffset / positionOffset 값을 조절
///    - 매 프레임 적용되므로 실시간으로 정렬 확인 가능
/// 3) 마음에 드는 값이 나오면:
///    - 컴포넌트 헤더 우클릭 → Copy Component
///    - Play 종료 후 다시 우클릭 → Paste Component Values  ← 값 유지!
/// </summary>
[ExecuteAlways]
public class GloveTransformOffset : MonoBehaviour
{
    [Header("컨트롤러 기준 로컬 오프셋")]
    public Vector3 positionOffset;
    [Tooltip("오일러 각도 (X, Y, Z)")]
    public Vector3 rotationOffset;

    // 컴포넌트를 처음 붙일 때: 현재 상태를 그대로 캡처 (장갑이 튀지 않게)
    private void Reset()
    {
        CaptureCurrent();
    }

    private void LateUpdate()
    {
        if (Application.isPlaying)
            ApplyNow();
    }

    private void OnValidate()
    {
        // 에디터에서 값 수정 시 즉시 반영
        if (!Application.isPlaying)
            ApplyNow();
    }

    public void ApplyNow()
    {
        transform.localPosition = positionOffset;
        transform.localRotation = Quaternion.Euler(rotationOffset);
    }

    [ContextMenu("현재 로컬 트랜스폼을 오프셋으로 캡처")]
    public void CaptureCurrent()
    {
        positionOffset = transform.localPosition;
        rotationOffset = transform.localRotation.eulerAngles;
    }

    [ContextMenu("현재 오프셋 값 콘솔 출력")]
    public void PrintOffsets()
    {
        Debug.Log($"[GloveOffset] {name}  positionOffset={positionOffset:F4}  rotationOffset={rotationOffset:F2}");
    }
}
