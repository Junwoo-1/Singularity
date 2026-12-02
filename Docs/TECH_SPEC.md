# Technical Specification (TECH_SPEC) — [가제: 스타 메이커 / Star Forger]

## 1. 개발 환경 및 프로젝트 설정 (Environment & Setup)
* **엔진 버전:** Unity 6.3 LTS
* **렌더 파이프라인:** 2D URP (Universal Render Pipeline)
* **타겟 플랫폼 및 해상도:** Android / iOS (세로 고정 Portrait, 기준 해상도 `1080x1920`, 9:16 비율)
* **프레임 레이트:** 모바일 환경에서 `Application.targetFrameRate = 60` 고정
* **필수 패키지:**
  * `com.unity.inputsystem` (New Input System — 터치/포인터 입력 처리)
  * `com.unity.ugui` & TextMeshPro (UI 및 폰트 렌더링)
* **Unity 6 API 주의사항:**
  * 구버전 `Rigidbody2D.velocity` 대신 **`Rigidbody2D.linearVelocity`**를 사용한다.
  * 구버전 `FindObjectOfType` 대신 **`FindFirstObjectByType`** / **`FindObjectsByType`** 또는 정적 레지스트리 패턴을 사용한다.
  * 런타임 중 `Resources.Load` 사용을 금지하고, 인스펙터 참조(`StageDatabase`) 기반 에셋 로딩을 사용한다.

---

## 2. 폴더 구조 (Directory Structure)
모든 프로젝트 에셋은 `Assets/_Project/` 하위에 격리하여 외부 패키지/에셋과 섞이지 않도록 관리한다.

```text
Assets/
└── _Project/
    ├── Art/
    │   ├── Materials/       # URP 2D 발광(Glow) 및 커스텀 셰이더 머티리얼
    │   ├── Sprites/         # 별, 행성, 운석, 배경 스프라이트
    │   └── VFX/             # 충돌/진화 파티클 프리팹
    ├── Audio/               # BGM 및 SFX
    ├── Data/
    │   ├── StageDatabase.asset  # 전체 스테이지 순서 목록 (StageDatabase)
    │   ├── Archetypes/      # 천체 유형별 공유 외형 프리셋 (StarArchetypeData)
    │   └── Stages/          # 개별 실제 별 스테이지 데이터 (StarStageData)
    ├── Prefabs/
    │   ├── Core/            # AsteroidProjectile, OrbitingPlanet, TargetStar
    │   └── UI/              # HUD, 팝업, 도감 슬롯 프리팹
    ├── Scenes/
    │   └── MainGame.unity   # 단일 씬 기반 상태 전환 구조
    └── Scripts/
        ├── Core/            # GameManager, StageLoader, GravitySimulator, CameraViewportFitter
        ├── Gameplay/        # SlingshotController, TrajectoryPredictor, AsteroidProjectile, AsteroidSpawner
        ├── Celestial/       # TargetStar, OrbitingPlanet, GravitySource
        ├── Data/            # StarEvolutionTier, StarArchetypeData, StarStageData, StageDatabase, SaveSystem
        ├── Editor/          # AlphaStageGenerator 등 에디터 자동화 도구 (#if UNITY_EDITOR)
        └── UI/              # HUDController, UpgradePanel, EncyclopediaUI
```

---

## 3. 스테이지 및 천체 데이터 구조 (Stage & Archetype Architecture)
수백 개의 실제 우주 별 스테이지와 천체 도감 확장을 위해 **[유형별 외형 프리셋]**과 **[개별 별 수치/천문 데이터]**를 분리한다.

1. **`StarEvolutionTier` (`StarForger.Data`):** `Protostar`, `RedDwarf`, `MainSequence`, `Subgiant`, `RedGiant`, `Supergiant`, `WhiteDwarf`, `NeutronStar` 8단계 분류 열거형.
2. **`StarArchetypeData` (`ScriptableObject`):** 동일 유형의 별이 공유하는 시각/기본 크기 프리셋 (`tier`, `tierDisplayName`, `starSprite`, `starTintColor`, `defaultBaseScale`).
3. **`StarStageData` (`ScriptableObject`):** CSV/JSON 일괄 임포트 호환 직렬화 구조.
   * **천문 도감 메타데이터:** `stageNumber`, `starName`, `catalogId`, `spectralType`, `distanceLightYears`, `encyclopediaDescription`
   * **밸런스 데이터:** `archetype`, `targetMassScore`, `startingAmmo`, `starGravityStrength`, `starInfluenceRadius`
   * **공전 행성 구성:** `List<PlanetOrbitConfig>` (`orbitRadius`, `angularSpeed`, `initialAngle`, `gravityStrength`, `influenceRadius`, `planetScale`, `planetColor`)
4. **`StageDatabase` (`ScriptableObject`):** `List<StarStageData> stages`, 범위 안전 조회 `GetStage(int index)` 및 `TotalStages` 제공.
5. **`StageLoader` (`StarForger.Core`):** `LoadStage(int stageIndex)` 시 `OrbitingPlanet` 풀 비활성화/재사용(`GravitySource.OnDisable`/`OnEnable` 연동), `TargetStar` + `GravitySource` 설정 적용, `GameManager.InitializeStageGameplay` 호출로 씬을 동적으로 재구성한다.
