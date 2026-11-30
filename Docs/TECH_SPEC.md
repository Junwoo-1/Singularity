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
  * 구버전 `FindObjectOfType` 대신 **`FindFirstObjectByType`** 또는 정적 레지스트리 패턴을 사용한다.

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
    │   └── Stages/          # 스테이지별 StarStageData (ScriptableObject)
    ├── Prefabs/
    │   ├── Core/            # AsteroidProjectile, OrbitingPlanet, TargetStar
    │   └── UI/              # HUD, 팝업, 도감 슬롯 프리팹
    ├── Scenes/
    │   └── MainGame.unity   # 단일 씬 기반 상태 전환 구조
    └── Scripts/
        ├── Core/            # GameManager, GravitySimulator, ObjectPool 관리
        ├── Gameplay/        # SlingshotController, TrajectoryPredictor, AsteroidProjectile
        ├── Celestial/       # TargetStar, OrbitingPlanet, GravitySource
        ├── Data/            # StarStageData(SO), PlayerSaveData, SaveSystem
        └── UI/              # HUDController, UpgradePanel, EncyclopediaUI