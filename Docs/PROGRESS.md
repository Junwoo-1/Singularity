# Star Forger — 개발 진행 현황 (PROGRESS)

> PC ↔ 노트북 작업 환경 전환 시 현재 구현 상태와 `MainGame` 씬 구성을 빠르게 파악하기 위한 컨텍스트 동기화 문서입니다.
> - **엔진:** Unity 6.3 LTS (`6000.3.12f1`), 2D URP
> - **기준 문서:** `Docs/GDD.md`, `Docs/TECH_SPEC.md`

---

## 1. 완료된 Phase 및 구현 스크립트 요약

### Phase 1 — Step 1: 세로 화면 씬 세팅, 슬링샷 입력, 다중 중력 시뮬레이터 및 궤적 예측
| 파일 경로 | 네임스페이스 | 핵심 역할 |
| :--- | :--- | :--- |
| `Assets/_Project/Scripts/Core/CameraViewportFitter.cs` | `StarForger.Core` | 세로 화면(9:16)에서 설정된 가로 월드 폭(`_targetWorldWidth = 6`)이 유지되도록 `Camera.orthographicSize` 자동 보정 |
| `Assets/_Project/Scripts/Core/GravitySimulator.cs` | `StarForger.Core` | 활성 `GravitySource` 정적 레지스트리 관리, 특정 위치의 합산 중력 가속도 계산(`CalculateAcceleration`), 반암시적 오일러(Semi-Implicit Euler) 기반 GC-Free 궤적 시뮬레이션(`SimulateTrajectory`) 제공 |
| `Assets/_Project/Scripts/Celestial/GravitySource.cs` | `StarForger.Celestial` | 천체에 부착되는 중력원 컴포넌트(`_gravityStrength`, `_influenceRadius`, `_minDistance`). 활성화/비활성화 시 `GravitySimulator`에 자동 등록/해제 |
| `Assets/_Project/Scripts/Gameplay/SlingshotController.cs` | `StarForger.Gameplay` | New Input System(`Pointer.current`) 기반 상대 좌표 가상 슬링샷 입력 처리. `OnAimStarted`, `OnAimUpdated`, `OnAimCancelled`, `OnLaunched` 이벤트 발행 |
| `Assets/_Project/Scripts/Gameplay/TrajectoryPredictor.cs` | `StarForger.Gameplay` | `SlingshotController` 조준 이벤트를 구독해 `GravitySimulator.SimulateTrajectory` 결과를 `LineRenderer`로 실시간 시각화 (버퍼 사전 할당으로 GC 방지) |

### Phase 1 — Step 2: 운석 발사체, 오브젝트 풀링 및 중심 별 충돌·성장 *(방금 완료)*
| 파일 경로 | 네임스페이스 | 핵심 역할 |
| :--- | :--- | :--- |
| `Assets/_Project/Scripts/Gameplay/AsteroidProjectile.cs` | `StarForger.Gameplay` | `Rigidbody2D`(`gravityScale=0`, `linearDamping=0`, `Continuous`) + `CircleCollider2D` 기반 발사체. `FixedUpdate`에서 `GravitySimulator.CalculateAcceleration`을 `linearVelocity`에 누적해 예측 궤적과 100% 동기화, 이동 방향 회전 연출, `_isReleased` 가드로 이중 반환 차단, 수명(`8s`)/이탈 반경(`15f`) 초과 또는 `TargetStar` 트리거 충돌 시 풀 반환 |
| `Assets/_Project/Scripts/Gameplay/AsteroidSpawner.cs` | `StarForger.Gameplay` | `UnityEngine.Pool.ObjectPool<AsteroidProjectile>` 기반 풀링 관리. `SlingshotController.OnLaunched` 구독 시 `_launchOrigin.position`에서 발사체 초기화 및 스폰. `ActiveProjectileCount` 및 `OnAllProjectilesCleared` 이벤트 제공 |
| `Assets/_Project/Scripts/Celestial/TargetStar.cs` | `StarForger.Celestial` | `[RequireComponent(typeof(GravitySource), typeof(CircleCollider2D))]`. `AbsorbAsteroid(massScore)` 호출 시 질량 누적, 진행률(`0~1`)에 비례한 목표 스케일 성장(`_baseScale` → `_baseScale * _maxScaleMultiplier`), 흡수 순간 탄성 스케일 펀치 연출(`_punchScaleAmount`, `_scaleLerpSpeed`), `OnMassChanged` / `OnTargetMassReached` 이벤트 및 `ResetStar()` 제공 |

---

## 2. `MainGame` 씬 오브젝트 및 컴포넌트 연결 상태

기준 씬: `Assets/_Project/Scenes/MainGame.unity`

### 씬 하이어라키 구성
1. **`Main Camera`** (`Tag: MainCamera`, Position: `(0, 0, -10)`)
   - `Camera` (Orthographic)
   - `AudioListener`
   - `UniversalAdditionalCameraData`
   - `CameraViewportFitter` (`_targetWorldWidth = 6`)
2. **`GameplaySystems`** (Position: `(0, 0, 0)`)
   - `SlingshotController`:
     - `_launchOrigin` → `LaunchOrigin`
     - `_mainCamera` → `Main Camera`
     - `_minDragDistance = 0.25`, `_maxDragDistance = 2.5`, `_launchForceMultiplier = 5`
   - `AsteroidSpawner` *(Phase 1-2에서 씬에 추가/연결 필요)*:
     - `_slingshotController` → `GameplaySystems` (`SlingshotController`)
     - `_launchOrigin` → `LaunchOrigin` (`Transform`)
     - `_asteroidPrefab` → `Assets/_Project/Prefabs/Core/AsteroidProjectile.prefab`
     - `_defaultMassScore = 10`
   - **`LaunchOrigin`** *(자식, Position: `(0, -3.5, 0)`)*: `SpriteRenderer` (발사 기준점 표시)
   - **`TrajectoryLine`** *(자식, Position: `(0, 0, 0)`)*:
     - `LineRenderer` (`useWorldSpace = true`, `sortingOrder = 10`)
     - `TrajectoryPredictor` (`_slingshotController` → `GameplaySystems`, `_stepCount = 30`)
3. **`TestStar`** (Position: `(0, 1.5, 0)`)
   - `SpriteRenderer` (원형 스프라이트, 황금색)
   - `GravitySource` (`_gravityStrength = 25`, `_influenceRadius = 6`, `_minDistance = 0.5`)
   - `CircleCollider2D` *(Phase 1-2에서 `TargetStar` 추가 시 자동 부착, `Is Trigger = true`)*
   - `TargetStar` *(Phase 1-2에서 씬에 추가 필요)*:
     - `_targetMassScore = 100`, `_baseScale = 1`, `_maxScaleMultiplier = 1.5`, `_punchScaleAmount = 0.15`, `_scaleLerpSpeed = 12`

### 프로젝트 프리팹 구성
* `Assets/_Project/Prefabs/Core/AsteroidProjectile.prefab` *(Phase 1-2에서 생성 필요)*
  * `SpriteRenderer`
  * `Rigidbody2D` (`Dynamic`, `Gravity Scale = 0`, `Linear Damping = 0`, `Collision Detection = Continuous`, `Freeze Rotation = true` — 코드 `Awake()`에서도 강제 동기화)
  * `CircleCollider2D` (`Is Trigger = true`, 스프라이트 크기에 맞춘 `Radius`)
  * `AsteroidProjectile` (`_maxLifetime = 8`, `_outOfBoundsRadius = 15`)

> **참고:** `ProjectSettings/Physics2DSettings.asset`의 전역 중력(`m_Gravity`)은 현재 `(0, -9.81)`이지만 `AsteroidProjectile.Awake()`에서 `gravityScale = 0f`를 강제하므로 전역 중력의 영향을 받지 않습니다. 추후 GDD 기준에 맞춰 `ProjectSettings > Physics 2D > Gravity`를 `(0, 0)`으로 맞추는 것을 권장합니다.

---

## 3. 다음 진행 예정 사항 (Next Steps)

### Phase 1 — Step 3: 공전 행성 (`OrbitingPlanet`)
* `Assets/_Project/Scripts/Celestial/OrbitingPlanet.cs` (`StarForger.Celestial`) 구현
  * 중심 별 주위를 일정 반지름($R$)과 각속도($\omega$, 시계/반시계 방향)로 원형/타원 공전 이동
  * `GravitySource`를 함께 사용하여 운석 궤적을 방해하거나 스윙바이(중력 도움) 변수 제공
  * 운석(`AsteroidProjectile`)과 충돌 시 운석 소멸/반사 처리 연동
* `Assets/_Project/Prefabs/Core/OrbitingPlanet.prefab` 제작 및 `MainGame` 배치 테스트

### Phase 1 — Step 4: 게임 승패 루프 (`GameManager`) 및 기본 인게임 HUD
* `Assets/_Project/Scripts/Core/GameManager.cs` (`StarForger.Core`) 구현
  * 스테이지 상태 머신 (`Ready` / `Playing` / `Clear` / `Fail`)
  * 잔여 운석 카운트 관리 및 발사 시 `SlingshotController.InputEnabled` 제어
  * `TargetStar.OnTargetMassReached` → 클리어 판정
  * 잔여 운석 `0`개 && `AsteroidSpawner.OnAllProjectilesCleared` (단, 목표 미달성 시) → 실패 판정
* `Assets/_Project/Scripts/UI/HUDController.cs` (`StarForger.UI`) 구현
  * `TargetStar.OnMassChanged` 연동 목표 질량 게이지, 잔여 운석 수 표시, 간단 클리어/재도전 UI

### Phase 2 이후 예정
* `ScriptableObject` (`StarStageData`) 기반 Stage 1~5 데이터 분리 및 진화 비주얼 전환
* 영구 업그레이드(`StarDust`), 로컬 저장(`SaveSystem`), 천체 도감 UI, 타격감 VFX/SFX 폴리싱
