# Project Arena Rogue - Unity 클라이언트 개발 지침서 (GEMINI.md)

## 1. 프로젝트 개요 및 현재 진행 상태
* **프로젝트명:** Project Arena Rogue (6인 개인전 탑다운 로그라이크 액션 배틀로얄 모바일 게임)
* **현재 진행 상태:** **19단계까지 구현 완료**
  * 15.5~17단계: 3단 씬 분리(`TitleScene` → `LobbyScene` → `Game_BattleRoyale`), uGUI HUD, 듀얼 가상 조이스틱(`VirtualJoystick`), 월드 체력바(`WorldHealthBar`), 관전 카메라 구현 완료
  * 18~18.5단계: 3D 아레나·캐릭터·몬스터 프리팹 연동, 애니메이션 상태 동기화(`PlayerVisualController`), Y축 회전 보간, 피아식별 링, 플로팅 텍스트(`FloatingText3D`) 완료
  * 19단계: 전투 파티클 VFX(`BattleVFXManager.cs`), 싱글톤 오디오 매니저(`AudioManager.cs`), 카메라 셰이크 및 피격 플래시 연동(`NetworkManager.cs`) 완료
* **기술 스택:** Unity (URP), C#, Google.Protobuf, NativeWebSocket, TextMeshPro (`TMPro`), Unity Input System

---

## 2. 핵심 클라이언트 및 UI 개발 규칙
코드를 작성하거나 수정할 때 아래 규칙을 반드시 엄수해야 합니다.
1. **TextMeshPro 필수 사용:** 레거시 `UnityEngine.UI.Text`는 절대 사용하지 않으며, 모든 텍스트 UI는 반드시 `TMPro`(`TextMeshProUGUI`, `TextMeshPro`)만 사용합니다.
2. **기준 해상도 유지:** 모든 캔버스 UI는 가로(Landscape) **1920×1080** (`Scale With Screen Size`, `Match = 0.5`) 기준으로 설계합니다.
3. **아레나 맵 좌표 규격 준수:** 아레나 맵은 **가로(X) `100m` (`-50m` ~ `+50m`) × 세로(Z) `50m` (`-25m` ~ `+25m`)**의 직사각형이며, 중앙 보스 발판 원점은 `(0, 0, 0)`, 바닥 높이는 `Y = 0`입니다.
4. **기존 핵심 시스템 100% 보존:**
   * `NetworkManager.cs`의 20Hz(`0.05초`) 고정 틱 클라이언트 예측 및 서버 재조정(`ReconcileWithServer`) 로직 유지
   * 3단 씬 전환 흐름, 자동 재접속(`ReconnectRoutine`), 듀얼 가상 조이스틱, 월드 체력바, 관전 카메라(Q/E 전환) 유지
   * 19단계에 추가된 `BattleVFXManager` 및 `AudioManager` 싱글톤 호출부 유지
5. **안전장치(Fallback) 필수 적용:** 모든 프리팹(`GameObject`)과 오디오 클립(`AudioClip`) 슬롯은 Inspector에서 미연결(`null`) 상태여도 `NullReferenceException` 없이 기본 도형/폴백 파티클/무음 처리로 즉시 실행되도록 구현합니다.
6. **네임스페이스 충돌 방지:** `GameProtocol.PlayerInput`(Protobuf)과 `UnityEngine.InputSystem.PlayerInput`이 충돌하지 않도록 명확히 구분합니다.
7. **친절한 한국어 주석:** 새로 작성하거나 수정하는 C# 스크립트의 모든 주요 줄에는 초보자도 쉽게 이해하기 쉽게 친절한 한국어 주석을 작성합니다.

---

## 3. 클라이언트 아키텍처 및 연동 스펙
* **주요 매니저 및 스크립트 구성:**
  * `NetworkManager.cs`: 로그인(HTTP POST), 실시간 통신(WebSocket), 20Hz 예측/재조정, 엔티티 스냅샷 동기화 총괄 (`DontDestroyOnLoad`)
  * `PlayerVisualController.cs`: 캐릭터/보스 애니메이션 상태, Y축 방향 보간, 피아식별 바닥 링 관리
  * `BattleVFXManager.cs`: 발사/적중/폭발/유성/광폭화/보석/레벨업 파티클(폴백 포함), 퍼린 노이즈 기반 카메라 셰이크, 머티리얼 Emission 피격 플래시 전담 (`DontDestroyOnLoad`)
  * `AudioManager.cs`: 씬·페이즈별 BGM 페이드 전환(`lobbyBgm`, `battleBgm`, `bossBgm`), 8채널 풀링 SFX, 거리 감쇠(35m), UI 버튼 클릭음 자동 연결 및 `PlayerPrefs` 볼륨 저장 (`DontDestroyOnLoad`)
* **로컬 개발 보안 설정:** 에디터 환경에서 로컬 Caddy 자체 서명 인증서(Self-signed Certificate)를 신뢰하는 `#if UNITY_EDITOR` 예외 처리를 유지합니다.

---

## 4. AI 에이전트 작업 원칙 (Workflow)
1. **계획 우선 및 전체 파일 출력:** 코드를 수정하기 전에 변경할 C# 스크립트 목록과 구현 계획을 먼저 설명하며, 코드 제공 시 중간 생략(`// ...`) 없이 컴파일 가능한 전체 파일 단위로 작성합니다.
2. **에디터 수동 작업 안내:** 코드 수정 외에 Unity 에디터의 Hierarchy, Inspector 슬롯 연결, 프리팹 세팅, URP 머티리얼 변환 등 수동 작업이 필요한 경우 단계별로 명확히 안내합니다.
3. **서버 프로토콜 일관성:** 패킷 구조(`.proto`) 변경이 필요한 경우 분리된 Go 서버 프로젝트 측 `protocol.proto`와 동기화해야 함을 안내합니다.
4. **한국어 커밋 메시지 제안:** 작업 완료 후 `feat:`, `fix:`, `ui:` 형식의 한국어 Git 커밋 메시지를 제안합니다.