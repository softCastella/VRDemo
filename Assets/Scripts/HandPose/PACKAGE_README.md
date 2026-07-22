# VRDemo — Hand Pose + Grip + Fire Extinguisher 올인원 패키지

임포트하면 **데모 씬 2개 + 도구 + XR 리그 + 손 모델 + 스크립트**가 모두 들어옵니다.
아래 순서대로 셋업하면 데모 씬을 열고 ▶Play 할 수 있습니다.

---

## ⭐ 새 프로젝트 셋업 순서 (이대로 따라하세요)

1. **새 프로젝트 생성** — 가능하면 **URP 템플릿**으로 (URP가 미리 설정돼 수고 덜어줌)
2. **플랫폼 전환** — File ▸ Build Settings ▸ **Android ▸ Switch Platform**
   - 패키지 임포트 **전에** 해두면 재임포트를 두 번 안 함
   - ※ Android는 **Quest에 APK로 빌드/설치**할 때 필요. **에디터에서 Quest Link로 Play 테스트**만 할 거면 Windows(PC OpenXR)로도 됨
3. **UPM 패키지 설치** (없으면 컴파일 자체가 안 됨)
   - XR Interaction Toolkit `3.4.1`
   - XR Hands `1.7.3`
   - Input System
   - XR Plugin Management + OpenXR
   - Universal RP (URP) — URP 템플릿이면 생략
4. **프로젝트 설정 (.unitypackage가 못 담는 부분 — 한 번만)**
   - XR Plug-in Management ▸ **전환한 플랫폼(Android) 탭**에서 OpenXR 체크
     + **Hand Tracking Subsystem** 기능 + **Meta Quest / Oculus Touch** 인터랙션 프로파일
   - **Graphics/Quality**에서 **URP 파이프라인 에셋을 활성 렌더 파이프라인으로 지정**
   - **Player ▸ Active Input Handling = Input System Package (New)** 또는 Both
5. **이 패키지 임포트** (Assets ▸ Import Package ▸ Custom Package)
6. **데모 씬 열고 실행**
   - `Assets/Scenes/Step_10.unity` (소화기) 또는 `Step_09.unity` (라이플)
   - Quest 연결 후 **Build & Run**(APK) 또는 **Link로 ▶Play**(에디터)

> 핵심: **플랫폼 전환 + UPM 설치 → 그다음 임포트** 순서가 가장 깔끔합니다.
> 순서가 바뀌어도 결과는 같지만 재임포트가 한 번 더 일어날 뿐입니다.
> OpenXR 기능은 **전환한 플랫폼 탭에서** 켜야 적용됩니다 — 가장 자주 빠뜨리는 부분.

---

## 데모 씬
- `Assets/Scenes/Step_09.unity` — 라이플 그립 포즈 (Hand Pose Recorder + Rifle)
- `Assets/Scenes/Step_10.unity` — VR 소화기 (두 손 소방 시뮬레이션, 자체 카메라/바닥 포함)

## 도구 — Hand Pose Recorder
- 메뉴: `Tools ▸ Hand Pose Recorder` (현재 v1.0.5)
- 그립 포즈 캡처 → Attach to Target → 프리팹/포즈 SO 자동 저장
- 손목까지 일치시키려면 `Ghost Hand Model`에 그립용 손 모델 지정
- 자세한 사용법: `HandPose-Attach-Guide.md`, 변경 내역: `CHANGELOG.md`

## 핵심 포인트 / 트러블슈팅
- 핸드트래킹 **포즈 캡처는 실제 기기(Quest/Link)**에서만 값이 들어옵니다.
- 데스크톱 테스트: 소화기 씬은 게임 뷰 포커스 후 `V`(밸브)·`B`(분사)·`R`(리셋) 키로 확인.
- **컴파일 에러** → 거의 항상 3번(UPM 미설치)이 원인.
- **헤드셋에서 손/컨트롤러 인식 안 됨** → 거의 항상 4번(OpenXR/Hand Tracking 미체크)이 원인.
- 패키지에 URP 패키지 셰이더 파일이 일부 딸려오지만, 대상 프로젝트의 URP가 제공하므로 **중복·무해**하게 무시됩니다.

---

빈 프로젝트 → (Android 전환 + UPM 설치 + 설정 3가지) → **이 패키지 임포트** → 데모 씬 ▶Play
