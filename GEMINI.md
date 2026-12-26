# Project Arena Rogue - Unity 6 클라이언트 개발 지침서 (GEMINI.md)

## 1. 프로젝트 개요 및 현재 진행 상태
* **프로젝트명:** Project Arena Rogue (6인 개인전 탑다운 로그라이크 액션 배틀로얄 모바일 게임)
* **Unity 버전:** **Unity 6 (`6000.7.1f1`)**, URP (Universal Render Pipeline)
* **현재 진행 상태:** **19단계까지 구현 완료**
  * 15.5~17단계: 3단 씬 분리(`TitleScene` → `LobbyScene` → `Game_BattleRoyale`), uGUI HUD, 듀얼 가상 조이스틱(`VirtualJoystick`), 월드 체력바(`WorldHealthBar`), 관전 카메라 구현 완료
  * 18~18.5단계: 3D 아레나·캐릭터·몬스터 프리팹 연동, 애니메이션 상태 동기화(`PlayerVisualController`), Y축 회전 보간, 피아식별 링, 플로팅 텍스트(`FloatingText3D`) 완료
  * 19단계: 전투 파티클 VFX(`BattleVFXManager.cs`), 싱글톤 오디오 매니저(`AudioManager.cs`), 카메라 셰이크 및 피격 플래시 연동(`NetworkManager.cs`) 완료
* **기술 스택:** Unity 6 (URP), C#, Google.Protobuf, NativeWebSocket, TextMeshPro (`TMPro`), Unity Input System

---

## 2. Unity 6 코딩 규칙 및 클라이언트 개발 표준
코드를 작성하거나 수정할 때 아래 규칙을 반드시 엄수해야 합니다.

### 2.1 Unity 6 (`6000.x`) API 및 성능 규칙
1. **Unity 6 최신 API 사용 (구버전 Deprecated API 금지):**
   * 씬 검색 시 구버전 `FindObjectOfType` / `FindObjectsOfType`를 사용하지 않고, `FindFirstObjectByType<T>()` / `FindAnyObjectByType<T>()` / `FindObjectsByType<T>(FindObjectsSortMode.None)`를 사용합니다.
   * 물리 속도 제어 시 구버전 `Rigidbody.velocity` / `Rigidbody2D.velocity` 대신 `Rigidbody.linearVelocity` / `Rigidbody2D.linearVelocity`를 사용합니다.
   * 비동기 작업 시 코루틴 또는 Unity 6의 `Awaitable`을 목적에 맞게 사용하며, 오브젝트 파괴 후 접근을 방지하기 위해 `destroyCancellationToken` 또는 null 체크를 적용합니다.
   * 입력 처리는 구버전 `UnityEngine.Input` 혼합을 지양하고 Unity Input System(`UnityEngine.InputSystem`) 및 기존 `VirtualJoystick` 입력 흐름과 일관성을 유지합니다.
2. **직렬화 및 접근 제어:**
   * Inspector에 노출할 필드는 `public` 대신 `[SerializeField] private`으로 선언하고 `[Header("...")]`로 논리적 그룹을 나눕니다.
   * 외부에서 읽기만 필요한 프로퍼티는 `public T Value { get; private set; }` 형태를 사용합니다.
   * 직렬화된 필드 이름을 변경할 때는 `[FormerlySerializedAs("oldName")]`을 붙여 기존 씬/프리팹의 Inspector 연결이 끊어지지 않도록 보호합니다.
3. **네이밍 컨벤션:**
   * 클래스, 구조체, 열거형, 메서드, 프로퍼티, `const` 상수: `PascalCase`
   * `private` / 지역 변수 / 매개변수: `camelCase`
   * 인터페이스: `I` 접두사 + `PascalCase` (예: `IDamageable`)
   * 스크립트 파일명은 내부 핵심 `MonoBehaviour` / 클래스 이름과 100% 일치시킵니다.
4. **모바일 런타임 성능 및 GC 최소화:**
   * `Update()`, `FixedUpdate()`, `LateUpdate()` 내부에서는 매 프레임 GC 할당(LINQ, `new` 컬렉션 생성, 불필요한 문자열 결합)과 반복적인 `GetComponent` / `Find*` 호출을 금지하고 `Awake()`/`Start()`에서 캐싱합니다.
   * 반복 생성되는 이펙트/오디오/투사체 등은 가능한 한 풀링(Pooling) 패턴을 우선 적용합니다.

### 2.2 프로젝트 핵심 클라이언트 및 UI 규칙
1. **TextMeshPro 필수 사용:** 레거시 `UnityEngine.UI.Text`는 절대 사용하지 않으며, 모든 텍스트 UI는 반드시 `TMPro`(`TextMeshProUGUI`, `TextMeshPro`)만 사용합니다.
2. **기준 해상도 유지:** 모든 캔버스 UI는 가로(Landscape) **1920×1080** (`Scale With Screen Size`, `Match = 0.5`) 기준으로 설계합니다.
3. **아레나 맵 좌표 규격 준수:** 아레나 맵은 **가로(X) `100m` (`-50m` ~ `+50m`) × 세로(Z) `50m` (`-25m` ~ `+25m`)**의 직사각형이며, 중앙 보스 발판 원점은 `(0, 0, 0)`, 바닥 높이는 `Y = 0`입니다.
4. **기존 핵심 시스템 100% 보존:**
   * `NetworkManager.cs`의 20Hz(`0.05초`) 고정 틱 클라이언트 예측 및 서버 재조정(`ReconcileWithServer`) 로직 유지
   * 3단 씬 전환 흐름, 자동 재접속(`ReconnectRoutine`), 듀얼 가상 조이스틱, 월드 체력바, 관전 카메라(Q/E 전환) 유지
   * 19단계에 추가된 `BattleVFXManager` 및 `AudioManager` 싱글톤 호출부 유지
5. **안전장치(Fallback) 필수 적용:** 모든 프리팹(`GameObject`)과 오디오 클립(`AudioClip`) 슬롯은 Inspector에서 미연결(`null`) 상태여도 `NullReferenceException` 없이 기본 도형/폴백 파티클/무음 처리로 즉시 실행되도록 구현합니다.
6. **네임스페이스 충돌 방지:** `GameProtocol.PlayerInput`(Protobuf)과 `UnityEngine.InputSystem.PlayerInput`, `GameProtocol.Vector3`와 `UnityEngine.Vector3` 등이 충돌하지 않도록 `using` 별칭 또는 전체 경로로 명확히 구분합니다.
7. **친절한 한국어 주석:** 새로 작성하거나 수정하는 C# 스크립트의 모든 주요 줄에는 초보자도 쉽게 이해할 수 있도록 친절한 한국어 주석을 작성합니다.

---

## 3. Assets 폴더 정리 기준
신규 파일이나 에셋을 추가하거나 정리할 때는 현재 프로젝트의 `Assets/` 구조를 기준으로 아래 배치 원칙을 따릅니다.

### 3.1 표준 폴더 구조 및 역할
| 경로 | 역할 및 배치 대상 |
| :--- | :--- |
| `Assets/Scenes/` | 빌드 대상 게임 씬 (`TitleScene`, `LobbyScene`, `Game_BattleRoyale`) |
| `Assets/Scripts/Contents/` | 게임플레이 도메인 로직 (`Arena`, `Combat`, `Monster`, `Player`) |
| `Assets/Scripts/Core/` | 씬·게임 생명주기 등 핵심 기반 코드 |
| `Assets/Scripts/Protocol/` | Protobuf 자동 생성 패킷 코드 (`Protocol.cs` — 수동 편집 지양, `.proto` 기준으로 갱신) |
| `Assets/Scripts/Systems/` | 전역 시스템 (`Data`, `Interface`, `Managers`, `Network`) |
| `Assets/Scripts/UI/` | 화면 UI 매니저·컨트롤러 및 `UI/World/`(월드 공간 체력바, 플로팅 텍스트 등) |
| `Assets/Scripts/Utils/` | 공용 상수(`Define`), 확장 메서드(`Extension`), 컴포넌트 유틸(`ComponentUtil`) |
| `Assets/_Projects/Art/2D/UI/` | UI 스프라이트, 아이콘, GUI 에셋 팩 |
| `Assets/_Projects/Art/3D/` | 3D 모델·애니메이션·머티리얼 (`Animation`, `Characters`, `Enemies`, `Environment`, `Props`, `Weapons`) |
| `Assets/_Projects/Art/Audio/` | 사운드 리소스 (`BGM/`, `SFX/`) |
| `Assets/_Projects/Art/VFX/` | 파티클, 셰이더 그래프, 이펙트 에셋 |
| `Assets/_Projects/Fonts/` | 프로젝트 전용 폰트 및 TextMeshPro SDF 에셋 |
| `Assets/_Projects/Prefabs/` | 게임 오브젝트 프리팹 (`Characters`, `Enemies`, `Items`, 공용 UI 프리팹 등) |
| `Assets/Plugins/` | 외부 컴파일 라이브러리 (`Google.Protobuf.dll` 등) |
| `Assets/Settings/` | URP 렌더러/파이프라인 에셋, 볼륨 프로파일, Adaptive Performance, Build Profiles |
| `Assets/TextMesh Pro/`, `Assets/URPDefaultResources/` | Unity·패키지 기본 리소스 (커스텀 프로젝트 파일 혼입 금지) |

### 3.2 폴더 정리 및 네이밍 원칙
1. **`Assets/` 루트 오염 금지:** `InputSystem_Actions.inputactions` 등 프로젝트 전역 설정 에셋을 제외하고, 신규 스크립트·프리팹·리소스를 `Assets/` 루트에 직접 두지 않습니다.
2. **코드와 리소스 분리 유지:** C# 스크립트는 `Assets/Scripts/` 하위에, 아트·폰트·프리팹 등 리소스는 `Assets/_Projects/` 하위에 일관되게 배치합니다.
3. **일관된 영문 네이밍:** 신규 폴더 및 에셋 이름은 공백·특수문자·한글을 피하고 영문 `PascalCase` 또는 `Category_Name` 형태(예: `Boss_ArenaWarden.prefab`)를 사용합니다.
4. **외부 에셋 팩 격리:** 서드파티 에셋 팩은 `Assets/_Projects/Art/` 하위 용도별 폴더에 묶어 관리하며, 프로젝트에 직접 쓰지 않는 데모 씬·테스트 스크립트가 빌드나 프로젝트 코드와 충돌하지 않도록 주의합니다.
5. **기존 오타 폴더/파일 취급 주의:** 기존 경로(예: `Assets/_Projects/Art/3D/Envirnoment`, `ItemCapasule.prefab`)의 이름을 정리할 때는 반드시 사용자의 확인을 받은 뒤 아래 4절의 `.meta` 처리 규칙을 지켜 일괄 정리합니다.

---

## 4. `.meta` 파일 필수 동반 처리 규칙 (최우선 원칙)
Unity는 씬, 프리팹, 머티리얼, ScriptableObject 간의 모든 참조를 파일 경로가 아니라 **`.meta` 파일 내부의 `guid`**로 관리합니다. Unity 에디터 외부(터미널, 파일 탐색기, AI 에이전트 파일 조작)에서 `Assets/` 하위 파일이나 폴더를 다룰 때 **아래 규칙을 예외 없이 반드시 준수**해야 합니다.

1. **파일 이동(Move) 시:**
   * 대상 파일(예: `Foo.cs`, `Bar.prefab`)을 이동할 때, 같은 위치의 대응하는 `.meta` 파일(`Foo.cs.meta`, `Bar.prefab.meta`)을 **반드시 동일한 목적지 폴더로 함께 이동**합니다.
2. **파일/폴더 이름 변경(Rename) 시:**
   * 파일이나 폴더의 이름을 변경할 때, 대응하는 `.meta` 파일 이름도 **반드시 `<새이름>.meta`로 함께 변경**합니다. (GUID를 그대로 유지해야 Missing Script / Missing Reference가 발생하지 않습니다.)
3. **폴더 이동(Move) 시:**
   * 폴더를 이동할 때 폴더 본체와 함께 **폴더 자체의 `<폴더명>.meta` 파일도 반드시 함께 이동**하며, 폴더 내부의 모든 하위 파일·하위 폴더와 각각의 `.meta` 파일이 그대로 유지되도록 처리합니다.
4. **파일/폴더 삭제(Delete) 시:**
   * 파일이나 폴더를 삭제할 때 대응하는 **`.meta` 파일도 반드시 함께 삭제**하여 고아(Orphan) `.meta` 파일이 남지 않도록 합니다.
   * 폴더를 삭제하면 해당 폴더의 `<폴더명>.meta`와 내부의 모든 파일 및 `.meta` 파일을 빠짐없이 함께 정리합니다.
5. **신규 생성 및 복제(Create / Copy) 시:**
   * 새 파일이나 폴더를 생성할 때는 `.meta` 파일을 임의로 만들거나 다른 파일의 `.meta`를 복사하지 않습니다. (GUID 충돌을 유발하므로 Unity 에디터가 자동으로 새 GUID를 발급하도록 맡깁니다.)
6. **작업 후 무결성 확인:**
   * `Assets/` 내부에서 이동·이름 변경·삭제 작업을 수행한 직후에는 반드시 다음을 점검합니다:
     * 이동/이름 변경한 모든 파일·폴더 옆에 대응 `.meta`가 정상 존재하는지 확인
     * 원본 파일/폴더 없이 혼자 남은 고아 `.meta` 파일이 없는지 확인

---

## 5. 클라이언트 아키텍처 및 연동 스펙
* **주요 매니저 및 스크립트 구성:**
  * `NetworkManager.cs`: 로그인(HTTP POST), 실시간 통신(WebSocket), 20Hz 예측/재조정, 엔티티 스냅샷 동기화 총괄 (`DontDestroyOnLoad`)
  * `PlayerVisualController.cs`: 캐릭터/보스 애니메이션 상태, Y축 방향 보간, 피아식별 바닥 링 관리
  * `BattleVFXManager.cs`: 발사/적중/폭발/유성/광폭화/보석/레벨업 파티클(폴백 포함), 퍼린 노이즈 기반 카메라 셰이크, 머티리얼 Emission 피격 플래시 전담 (`DontDestroyOnLoad`)
  * `AudioManager.cs`: 씬·페이즈별 BGM 페이드 전환(`lobbyBgm`, `battleBgm`, `bossBgm`), 8채널 풀링 SFX, 거리 감쇠(35m), UI 버튼 클릭음 자동 연결 및 `PlayerPrefs` 볼륨 저장 (`DontDestroyOnLoad`)
* **로컬 개발 보안 설정:** 에디터 환경에서 로컬 Caddy 자체 서명 인증서(Self-signed Certificate)를 신뢰하는 `#if UNITY_EDITOR` 예외 처리를 유지합니다.

---

## 6. AI 에이전트 작업 원칙 (Workflow)
1. **계획 우선 및 전체 파일 출력:** 코드를 수정하기 전에 변경할 C# 스크립트 목록과 구현 계획을 먼저 설명하며, 코드 제공 시 중간 생략(`// ...`) 없이 컴파일 가능한 전체 파일 단위로 작성합니다.
2. **에디터 수동 작업 안내:** 코드 수정 외에 Unity 에디터의 Hierarchy, Inspector 슬롯 연결, 프리팹 세팅, URP 머티리얼 변환 등 수동 작업이 필요한 경우 단계별로 명확히 안내합니다.
3. **서버 프로토콜 일관성:** 패킷 구조(`.proto`) 변경이 필요한 경우 분리된 Go 서버 프로젝트 측 `protocol.proto`와 동기화해야 함을 안내합니다.
4. **한국어 커밋 메시지 제안:** 작업 완료 후 `feat:`, `fix:`, `ui:`, `docs:` 형식의 한국어 Git 커밋 메시지를 제안합니다.
