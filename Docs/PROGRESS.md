# Star Forger — 개발 진행 현황 (PROGRESS)

> PC ↔ 노트북 작업 환경 전환 시 현재 구현 상태와 `MainGame` 씬 구성을 빠르게 파악하기 위한 컨텍스트 동기화 문서입니다.
> - **엔진:** Unity 6.3 LTS (`6000.3.12f1`), 2D URP
> - **기준 문서:** `Docs/GDD.md`, `Docs/TECH_SPEC.md`

---

## 1. 완료된 Phase 및 구현 스크립트 요약

### Phase 1 — MVP 코어 프로토타입 (Step 1~3 완료)
| 파일 경로 | 네임스페이스 | 핵심 역할 |
| :--- | :--- | :--- |
| `Assets/_Project/Scripts/Core/CameraViewportFitter.cs` | `StarForger.Core` | 세로 화면(9:16)에서 설정된 가로 월드 폭(`_targetWorldWidth = 6`)이 유지되도록 `Camera.orthographicSize` 자동 보정 |
| `Assets/_Project/Scripts/Core/GravitySimulator.cs` | `StarForger.Core` | 활성 `GravitySource` 정적 레지스트리 관리, 시간 오프셋(`timeOffset`) 기반 합산 중력 가속도 계산(`CalculateAcceleration`), `step * Time.fixedDeltaTime` 공전 예측이 반영된 반암시적 오일러 기반 GC-Free 궤적 시뮬레이션(`SimulateTrajectory`) 제공 |
| `Assets/_Project/Scripts/Celestial/GravitySource.cs` | `StarForger.Celestial` | 천체 중력원 컴포넌트. `OnEnable`/`OnDisable` 시 `GravitySimulator` 자동 등록/해제, `Configure(...)` 런타임 수치 주입 및 `OrbitingPlanet` 미래 위치 조회(`GetPositionAtTime`) 지원 |
| `Assets/_Project/Scripts/Gameplay/SlingshotController.cs` | `StarForger.Gameplay` | New Input System(`Pointer.current`) 기반 상대 좌표 가상 슬링샷 입력 처리 및 이벤트 발행 |
| `Assets/_Project/Scripts/Gameplay/TrajectoryPredictor.cs` | `StarForger.Gameplay` | `SlingshotController` 조준 이벤트를 구독해 `GravitySimulator.SimulateTrajectory` 결과를 `LineRenderer`로 실시간 시각화 |
| `Assets/_Project/Scripts/Gameplay/AsteroidProjectile.cs` | `StarForger.Gameplay` | `Rigidbody2D`(`gravityScale=0`, `Continuous`) 기반 발사체. `GravitySimulator` 연동 비행, `TargetStar` 흡수 및 `public ReleaseToPool()` 제공 |
| `Assets/_Project/Scripts/Gameplay/AsteroidSpawner.cs` | `StarForger.Gameplay` | `ObjectPool<AsteroidProjectile>` 기반 스폰/회수, `ClearActiveProjectiles()` 일괄 정리 및 `OnAllProjectilesCleared` 이벤트 제공 |
| `Assets/_Project/Scripts/Celestial/TargetStar.cs` | `StarForger.Celestial` | 운석 흡수, 진행률 비례 성장 및 펀치 스케일 연출, `Configure(targetMassScore, baseScale, starSprite, tintColor)` 및 `ResetStar()` 제공 |
| `Assets/_Project/Scripts/Celestial/OrbitingPlanet.cs` | `StarForger.Celestial` | `FixedUpdate` 공전 이동, `GetPredictedPosition(timeOffset)` 예측 연동, `Configure(PlanetOrbitConfig)` 동적 초기화, 운석 차단 및 피격 반동(Punch Scale) |

### Phase 2 — Step 1: 확장 가능한 별 스테이지 데이터 구조 및 동적 스테이지 로더 *(방금 완료)*
| 파일 경로 | 네임스페이스 | 핵심 역할 |
| :--- | :--- | :--- |
| `Assets/_Project/Scripts/Data/StarEvolutionTier.cs` | `StarForger.Data` | 8단계 천체 유형 열거형 (`Protostar` ~ `NeutronStar`) 정의 |
| `Assets/_Project/Scripts/Data/StarArchetypeData.cs` | `StarForger.Data` | 천체 유형별 공유 외형·기본 스케일 프리셋(`tier`, `tierDisplayName`, `starSprite`, `starTintColor`, `defaultBaseScale`) ScriptableObject |
| `Assets/_Project/Scripts/Data/StarStageData.cs` | `StarForger.Data` | 실제 별 천문 메타데이터, 밸런스 데이터, `List<PlanetOrbitConfig>`를 보유한 직렬화 호환 스테이지 ScriptableObject |
| `Assets/_Project/Scripts/Data/StageDatabase.cs` | `StarForger.Data` | `List<StarStageData> stages` 순서 관리, `GetStage(int)` 범위 안전 조회 및 `TotalStages` 제공 |
| `Assets/_Project/Scripts/Core/StageLoader.cs` | `StarForger.Core` | `StageDatabase`와 `OrbitingPlanet` 프리팹 풀링을 이용해 `LoadStage(int)` 시 행성 활성화/비활성화(`GravitySimulator` 자동 등록/해제), `TargetStar`/`GravitySource` 설정 및 `GameManager` 초기화 수행 |
| `Assets/_Project/Scripts/Core/GameManager.cs` | `StarForger.Core` | `CurrentStageIndex` / `CurrentStageData` 관리, `StartStage(int)`, `RestartStage()`, `LoadNextStage()`(마지막 스테이지 시 0번 순환), `OnStageLoaded` 이벤트 및 승패 상태 머신 통합 |
| `Assets/_Project/Scripts/UI/HUDController.cs` | `StarForger.UI` | 상단 스테이지/별 이름(`STAGE N · 별이름`) 및 천체 유형 표시, 잔여 운석/질량 게이지 갱신, `StageClear` 시 `[다음 별 도전]` 버튼 및 `StageFail` 시 `[다시 도전]` 버튼 제어 |
| `Assets/_Project/Scripts/Editor/AlphaStageGenerator.cs` | `StarForger.Editor` | 메뉴 `StarForger > Generate Alpha 5 Stages`로 Archetype 에셋, 알파 실제 별 5종(`프록시마 센타우리`~`시리우스 B`), `StageDatabase.asset` 일괄 생성 (`#if UNITY_EDITOR`) |

---

## 2. `MainGame` 씬 오브젝트 및 데이터 자산 구조

기준 씬: `Assets/_Project/Scenes/MainGame.unity`

### 씬 하이어라키 및 컴포넌트 참조 연결 표
| Hierarchy 경로 | 주요 컴포넌트 | Inspector 설정 및 참조 연결 |
| :--- | :--- | :--- |
| **`Main Camera`** (`Tag: MainCamera`, `(0, 0, -10)`) | `Camera`, `AudioListener`, `UniversalAdditionalCameraData`, `CameraViewportFitter` | Clear Flags: Solid Color (`#0B0E1A`), `Orthographic`, `_targetWorldWidth = 6` |
| **`GameManager`** | `GameManager`, `StageLoader` *(또는 별도 오브젝트)* | `GameManager`: `_initialStageIndex = 0`, `_stageLoader`, `_slingshotController`, `_asteroidSpawner`, `_targetStar`<br>`StageLoader`: `_stageDatabase` → `StageDatabase.asset`, `_planetPrefab` → `OrbitingPlanet.prefab`, `_targetStar` → `TestStar`, `_gameManager` → `GameManager` |
| **`GameplaySystems`** (`(0, 0, 0)`) | `SlingshotController`, `AsteroidSpawner` | `SlingshotController`: `_launchOrigin` → `LaunchOrigin`, `_mainCamera` → `Main Camera`<br>`AsteroidSpawner`: `_slingshotController` → `GameplaySystems`, `_launchOrigin` → `LaunchOrigin`, `_asteroidPrefab` → `AsteroidProjectile.prefab` |
| ↳ **`LaunchOrigin`** (`(0, -3.5, 0)`) | `SpriteRenderer` | 발사 기준점 위치 마커 |
| ↳ **`TrajectoryLine`** (`(0, 0, 0)`) | `LineRenderer`, `TrajectoryPredictor` | `LineRenderer`: `useWorldSpace = true`, `sortingOrder = 10`, Material → `M_TrajectoryLine.mat`<br>`TrajectoryPredictor`: `_slingshotController` → `GameplaySystems`, `_stepCount = 30` |
| **`TestStar`** (`(0, 1.5, 0)`) | `SpriteRenderer`, `GravitySource`, `CircleCollider2D`, `TargetStar` | 런타임에 `StageLoader`가 `StarStageData` + `StarArchetypeData` 값으로 자동 덮어씀 |
| **`HUDCanvas`** | `Canvas`, `CanvasScaler`, `GraphicRaycaster`, `HUDController` | `CanvasScaler`: `Scale With Screen Size`, `1080x1920`, `Match = 0.5`<br>`HUDController`: `_gameManager`, `_targetStar`, `_stageTitleText`, `_starTierText`, `_ammoText`, `_massSlider`, `_massScoreText`, `_resultPanel`, `_resultText`, `_nextStageButton`, `_nextStageButtonText`, `_retryButton` 연결 |
| ↳ **`StageTitleText` / `StarTierText`** | `TextMeshProUGUI` | 상단 스테이지 번호·별 이름 및 천체 유형 표시 |
| ↳ **`MassGaugeSlider` / `MassScoreText`** | `Slider`, `TextMeshProUGUI` | 별 진화 진행률 바(`Min=0, Max=1, Interactable=false`) 및 점수 |
| ↳ **`AmmoText`** | `TextMeshProUGUI` | 잔여 운석 텍스트 |
| ↳ **`ResultPanel`** *(초기 비활성)* | `Image`, `ResultText`, `NextStageButton`, `RetryButton` | 클리어 시 `[다음 별 도전]`, 실패 시 `[다시 도전]` 표시 |
| **`EventSystem`** | `EventSystem`, `InputSystemUIInputModule` | New Input System 기반 UI 입력 처리 |

### 프로젝트 프리팹 및 데이터 에셋 구성
* `Assets/_Project/Prefabs/Core/AsteroidProjectile.prefab` — 운석 발사체 프리팹
* `Assets/_Project/Prefabs/Core/OrbitingPlanet.prefab` — 공전 행성 프리팹 (`StageLoader`가 스테이지별 `PlanetOrbitConfig`로 동적 풀링 스폰)
* `Assets/_Project/Data/Archetypes/` — `StarArchetypeData` 프리셋 8종 (`Protostar` ~ `NeutronStar`)
* `Assets/_Project/Data/Stages/` — 알파 실제 별 5종 (`Stage_01_ProximaCentauri` ~ `Stage_05_SiriusB`)
* `Assets/_Project/Data/StageDatabase.asset` — 스테이지 1~5 순서 목록 데이터베이스

---

## 3. 다음 진행 예정 사항 (Next Steps)

### Phase 2 — Step 2: 진화 단계별 시각 효과 및 연출 강화
* `StarArchetypeData` 기반 커스텀 발광/코로나 머티리얼·셰이더 전환 및 진화 달성 연출
* 행성 궤도 가이드라인(점선 원형 궤도 표시) 및 CSV/JSON 스테이지 대량 임포트 툴 확장

### Phase 3: 메타 시스템 및 폴리싱
* 영구 업그레이드(질량 강화, 탄약 증가, 멀티 샷), 로컬 저장(`SaveSystem` JSON)
* 천체 도감 UI(`EncyclopediaUI`: `StarStageData`의 `catalogId`, `spectralType`, `distanceLightYears`, `encyclopediaDescription` 활용)
* 타격감(히트스톱, 카메라 쉐이크, 흡수 파티클) 및 BGM/SFX 사운드 추가
