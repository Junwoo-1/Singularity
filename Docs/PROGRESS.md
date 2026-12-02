# Star Forger — 개발 진행 현황 (PROGRESS)

> PC ↔ 노트북 작업 환경 전환 시 현재 구현 상태와 `MainGame` 씬 구성을 빠르게 파악하기 위한 컨텍스트 동기화 문서입니다.
> - **엔진:** Unity 6.3 LTS (`6000.3.12f1`), 2D URP
> - **기준 문서:** `Docs/GDD.md`, `Docs/TECH_SPEC.md`

---

## 1. 완료된 Phase 및 구현 스크립트 요약 (Phase 1 MVP 코어 프로토타입 완료)

### Phase 1 — Step 1: 세로 화면 씬 세팅, 슬링샷 입력, 다중 중력 시뮬레이터 및 궤적 예측
| 파일 경로 | 네임스페이스 | 핵심 역할 |
| :--- | :--- | :--- |
| `Assets/_Project/Scripts/Core/CameraViewportFitter.cs` | `StarForger.Core` | 세로 화면(9:16)에서 설정된 가로 월드 폭(`_targetWorldWidth = 6`)이 유지되도록 `Camera.orthographicSize` 자동 보정 |
| `Assets/_Project/Scripts/Core/GravitySimulator.cs` | `StarForger.Core` | 활성 `GravitySource` 정적 레지스트리 관리, 시간 오프셋(`timeOffset`) 기반 합산 중력 가속도 계산(`CalculateAcceleration`), `step * Time.fixedDeltaTime` 공전 예측이 반영된 반암시적 오일러(Semi-Implicit Euler) 기반 GC-Free 궤적 시뮬레이션(`SimulateTrajectory`) 제공 |
| `Assets/_Project/Scripts/Celestial/GravitySource.cs` | `StarForger.Celestial` | 천체에 부착되는 중력원 컴포넌트(`_gravityStrength`, `_influenceRadius`, `_minDistance`). 활성화/비활성화 시 `GravitySimulator`에 자동 등록/해제되며 `OrbitingPlanet` 연동 시 미래 시간 오프셋 위치(`GetPositionAtTime`) 제공 |
| `Assets/_Project/Scripts/Gameplay/SlingshotController.cs` | `StarForger.Gameplay` | New Input System(`Pointer.current`) 기반 상대 좌표 가상 슬링샷 입력 처리. `InputEnabled` 제어 및 `OnAimStarted`, `OnAimUpdated`, `OnAimCancelled`, `OnLaunched` 이벤트 발행 |
| `Assets/_Project/Scripts/Gameplay/TrajectoryPredictor.cs` | `StarForger.Gameplay` | `SlingshotController` 조준 이벤트를 구독해 `GravitySimulator.SimulateTrajectory` 결과를 `LineRenderer`로 실시간 시각화 (버퍼 사전 할당으로 GC 방지) |

### Phase 1 — Step 2: 운석 발사체, 오브젝트 풀링 및 중심 별 충돌·성장
| 파일 경로 | 네임스페이스 | 핵심 역할 |
| :--- | :--- | :--- |
| `Assets/_Project/Scripts/Gameplay/AsteroidProjectile.cs` | `StarForger.Gameplay` | `Rigidbody2D`(`gravityScale=0`, `linearDamping=0`, `Continuous`) + `CircleCollider2D` 기반 발사체. `FixedUpdate`에서 `GravitySimulator.CalculateAcceleration`을 `linearVelocity`에 누적해 예측 궤적과 동기화, 이동 방향 회전 연출, `IsReleased` 및 `public ReleaseToPool()` 제공, 수명(`8s`)/이탈 반경(`15f`) 초과 또는 `TargetStar` 트리거 충돌 시 풀 반환 |
| `Assets/_Project/Scripts/Gameplay/AsteroidSpawner.cs` | `StarForger.Gameplay` | `UnityEngine.Pool.ObjectPool<AsteroidProjectile>` 기반 풀링 관리. `SlingshotController.OnLaunched` 구독 시 `_launchOrigin.position`에서 발사체 스폰, 활성 발사체 리스트 추적 및 일괄 정리(`ClearActiveProjectiles`), `ActiveProjectileCount` 및 `OnAllProjectilesCleared` 이벤트 제공 |
| `Assets/_Project/Scripts/Celestial/TargetStar.cs` | `StarForger.Celestial` | `[RequireComponent(typeof(GravitySource), typeof(CircleCollider2D))]`. `AbsorbAsteroid(massScore)` 호출 시 질량 누적, 진행률(`0~1`)에 비례한 목표 스케일 성장(`_baseScale` → `_baseScale * _maxScaleMultiplier`), 흡수 순간 탄성 스케일 펀치 연출(`_punchScaleAmount`, `_scaleLerpSpeed`), `OnMassChanged` / `OnTargetMassReached` 이벤트 및 `ResetStar()` 제공 |

### Phase 1 — Step 3: 공전 행성 장애물, 승패 상태 머신 및 기본 HUD *(방금 완료)*
| 파일 경로 | 네임스페이스 | 핵심 역할 |
| :--- | :--- | :--- |
| `Assets/_Project/Scripts/Celestial/OrbitingPlanet.cs` | `StarForger.Celestial` | `[RequireComponent(typeof(GravitySource), typeof(CircleCollider2D))]`. 기준점(`_orbitCenter`) 주위를 `_orbitRadius`, `_angularSpeed`(양수=반시계/음수=시계), `_initialAngle` 기준으로 `FixedUpdate` 공전 이동. `GetPredictedPosition(timeOffset)`으로 궤적 예측선과 미래 공전 위치 동기화, `AsteroidProjectile` 트리거 충돌 시 즉시 풀 반환 및 탄성 피격 스케일 반동(Punch Scale), `ResetOrbit()` 제공 |
| `Assets/_Project/Scripts/Core/GameManager.cs` | `StarForger.Core` | `GameState { Playing, StageClear, StageFail }` 상태 머신. `SlingshotController.OnLaunched` 시 잔여 운석 차감 및 `0`발 시 입력 차단, `TargetStar.OnTargetMassReached` 시 `StageClear`, `Playing` 중 잔여 운석 `0` 및 `AsteroidSpawner.OnAllProjectilesCleared` 시 `StageFail` 전이. `RestartStage()`로 활성 운석·별·행성·탄약·입력 일괄 초기화 및 `Application.targetFrameRate = 60` 설정 |
| `Assets/_Project/Scripts/UI/HUDController.cs` | `StarForger.UI` | `GameManager` 및 `TargetStar` 이벤트를 구독하여 잔여 운석 수(`TMP_Text.SetText`), 별 진화 게이지(`Slider`) 및 점수(`TMP_Text.SetText`), 결과 패널(`_resultPanel`) 성공/실패 문구 및 `[다시 도전]` 버튼(`GameManager.RestartStage`)을 GC 할당 없이 갱신 |

---

## 2. `MainGame` 씬 오브젝트 및 컴포넌트 연결 상태

기준 씬: `Assets/_Project/Scenes/MainGame.unity`

### 씬 하이어라키 및 컴포넌트 참조 연결 표
| Hierarchy 경로 | 주요 컴포넌트 | Inspector 설정 및 참조 연결 |
| :--- | :--- | :--- |
| **`Main Camera`** (`Tag: MainCamera`, `(0, 0, -10)`) | `Camera`, `AudioListener`, `UniversalAdditionalCameraData`, `CameraViewportFitter` | Clear Flags: Solid Color (`#0B0E1A`), `Orthographic`, `_targetWorldWidth = 6` |
| **`GameManager`** *(Phase 1-3 추가)* | `GameManager` | `_startingAmmo = 5`, `_slingshotController` → `GameplaySystems`, `_asteroidSpawner` → `GameplaySystems`, `_targetStar` → `TestStar`, `_orbitingPlanets` → `[OrbitingPlanet]` (미지정 시 `Awake` 자동 탐색) |
| **`GameplaySystems`** (`(0, 0, 0)`) | `SlingshotController`, `AsteroidSpawner` | `SlingshotController`: `_launchOrigin` → `LaunchOrigin`, `_mainCamera` → `Main Camera`, `_minDragDistance = 0.25`, `_maxDragDistance = 2.5`, `_launchForceMultiplier = 5`<br>`AsteroidSpawner`: `_slingshotController` → `GameplaySystems`, `_launchOrigin` → `LaunchOrigin`, `_asteroidPrefab` → `AsteroidProjectile.prefab`, `_defaultMassScore = 10` |
| ↳ **`LaunchOrigin`** (`(0, -3.5, 0)`) | `SpriteRenderer` | 발사 기준점 위치 마커 |
| ↳ **`TrajectoryLine`** (`(0, 0, 0)`) | `LineRenderer`, `TrajectoryPredictor` | `LineRenderer`: `useWorldSpace = true`, `sortingOrder = 10`, Material → `M_TrajectoryLine.mat`<br>`TrajectoryPredictor`: `_slingshotController` → `GameplaySystems`, `_stepCount = 30`, `_lineZPosition = 0` |
| **`TestStar`** (`(0, 1.5, 0)`) | `SpriteRenderer`, `GravitySource`, `CircleCollider2D`, `TargetStar` | `GravitySource`: `_gravityStrength = 25`, `_influenceRadius = 6`, `_minDistance = 0.5`<br>`CircleCollider2D`: `Is Trigger = true`, `Radius = 0.5`<br>`TargetStar`: `_targetMassScore = 100`, `_baseScale = 1`, `_maxScaleMultiplier = 1.5`, `_punchScaleAmount = 0.15`, `_scaleLerpSpeed = 12` |
| **`OrbitingPlanet`** *(Phase 1-3 추가)* | `SpriteRenderer`, `GravitySource`, `CircleCollider2D`, `OrbitingPlanet` | `GravitySource`: `_gravityStrength = 5`, `_influenceRadius = 2.5`, `_minDistance = 0.35`<br>`CircleCollider2D`: `Is Trigger = true`, `Radius = 0.5`<br>`OrbitingPlanet`: `_orbitCenter` → `TestStar`, `_orbitRadius = 2.2`, `_angularSpeed = 45`, `_initialAngle = 0` |
| **`HUDCanvas`** *(Phase 1-3 추가)* | `Canvas`, `CanvasScaler`, `GraphicRaycaster`, `HUDController` | `CanvasScaler`: `Scale With Screen Size`, `1080x1920`, `Match = 0.5`<br>`HUDController`: `_gameManager`, `_targetStar`, `_ammoText`, `_massSlider`, `_massScoreText`, `_resultPanel`, `_resultText`, `_retryButton` 연결 |
| ↳ **`AmmoText`** | `TextMeshProUGUI` | 상단/하단 잔여 운석 텍스트 (`"운석: 5 / 5"`) |
| ↳ **`MassGaugeSlider`** | `Slider` | 별 진화 진행률 바 (`Min = 0`, `Max = 1`, `Interactable = false`) |
| ↳ **`MassScoreText`** | `TextMeshProUGUI` | 별 질량 점수 텍스트 (`"0 / 100"`) |
| ↳ **`ResultPanel`** *(초기 비활성)* | `Image`, 자식 `ResultText` (`TextMeshProUGUI`), `RetryButton` (`Button`) | `StageClear` / `StageFail` 시 결과 메시지 및 `[다시 도전]` 버튼 표시 |
| **`EventSystem`** *(UI 생성 시 자동 생성)* | `EventSystem`, `InputSystemUIInputModule` | UI 버튼 클릭 입력 처리 (New Input System 모듈 사용 필수) |

### 프로젝트 프리팹 및 머티리얼 구성
* `Assets/_Project/Prefabs/Core/AsteroidProjectile.prefab`
  * `SpriteRenderer` (`Sorting Order = 5`), `Rigidbody2D` (`Dynamic`, `Gravity Scale = 0`, `Linear Damping = 0`, `Continuous`, `Freeze Rotation = true`), `CircleCollider2D` (`Is Trigger = true`, `Radius = 0.5`), `AsteroidProjectile` (`_maxLifetime = 8`, `_outOfBoundsRadius = 15`)
* `Assets/_Project/Art/Materials/M_TrajectoryLine.mat`
  * URP 2D Unlit 기반 궤적 예측선 머티리얼

> **참고:** `ProjectSettings/Physics2DSettings.asset`의 전역 중력(`m_Gravity`)은 현재 `(0, -9.81)`이지만 `AsteroidProjectile.Awake()`에서 `gravityScale = 0f`를 강제하므로 전역 중력의 영향을 받지 않습니다. 추후 GDD 기준에 맞춰 `ProjectSettings > Physics 2D > Gravity`를 `(0, 0)`으로 맞추는 것을 권장합니다.

---

## 3. 다음 진행 예정 사항 (Next Steps — Phase 2)

### Phase 2 — Step 1: `ScriptableObject` 기반 스테이지 / 별 진화 데이터 구조화
* `Assets/_Project/Scripts/Data/StarStageData.cs` (`StarForger.Data`) 생성
  * Stage 1(원시성) ~ Stage 5(백색왜성)별 목표 질량, 기본 제공 운석 수, 중심 별 크기/중력 세기, 공전 행성 배치 스펙(반지름, 각속도, 시작 각도, 중력 세기)을 데이터 에셋(`Assets/_Project/Data/Stages/`)으로 분리
* `GameManager`, `TargetStar`, `OrbitingPlanet`이 하드코딩된 Inspector 기본값 대신 `StarStageData`를 주입받아 스테이지를 구성하고 다음 스테이지로 전환할 수 있도록 확장

### Phase 2 — Step 2: 진화 단계별 시각 효과 및 연출 강화
* 별 진화 단계(원시성 → 적색왜성 → 주계열성 → 적색거성 → 백색왜성)에 따른 스프라이트/머티리얼/색상 전환 및 스케일/글로우 연출
* Phase 3 예정: 영구 업그레이드(`StarDust`), 로컬 저장(`SaveSystem`), 천체 도감 UI, 타격감(히트스톱, 카메라 쉐이크, 흡수 파티클) 및 BGM/SFX
