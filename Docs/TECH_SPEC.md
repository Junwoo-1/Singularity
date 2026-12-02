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
    │   ├── Core/            # AsteroidProjectile, OrbitingPlanet, TestStar
    │   └── UI/              # HUD, 팝업, 도감 슬롯 프리팹
    ├── Scenes/
    │   └── MainGame.unity   # 단일 씬 기반 상태 전환 구조
    └── Scripts/
        ├── Core/            # GameManager, StageLoader, UpgradeManager, GravitySimulator, CameraViewportFitter
        ├── Gameplay/        # SlingshotController, TrajectoryPredictor, AsteroidProjectile, AsteroidSpawner
        ├── Celestial/       # TargetStar, OrbitingPlanet, GravitySource
        ├── Data/            # StarEvolutionTier, StarArchetypeData, StarStageData, StageDatabase, PlayerSaveData, SaveSystem
        ├── Editor/          # AlphaStageGenerator, SaveDataEditorTool (#if UNITY_EDITOR)
        └── UI/              # HUDController, UpgradePanelUI, EncyclopediaPanelUI, EncyclopediaSlotUI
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

---

## 4. 로컬 저장 및 영구 업그레이드 설계 (Save & Upgrade Architecture)
1. **로컬 JSON 저장 (`PlayerSaveData`, `SaveSystem`):**
   * 저장 경로: `Application.persistentDataPath/starforger_save.json`
   * 직렬화 엔진: `UnityEngine.JsonUtility` (UTF-8). 파일 부재 또는 손상 시 `PlayerSaveData.Sanitize()`를 거쳐 기본값(`massLevel=1`, `ammoLevel=1`, `multiShotLevel=1`)으로 복구한다.
   * 저장 항목: `starDust`, `unlockedStageIndex`, `massLevel`, `ammoLevel`, `multiShotLevel`, `List<StageProgressRecord> stageRecords` (`stageNumber`, `isCleared`, `bestUsedAmmo`, `clearCount`). 미클리어 시 `isCleared = false`, `bestUsedAmmo = 0`이며, `Sanitize()`에서 무결성을 보정한다.
2. **업그레이드 매니저 (`UpgradeManager`):**
   * **질량 강화 (`Mass`):** 기본 `10`, 레벨당 `+5`, 최대 `Lv.20`, 기본 비용 `30`, 비용 배율 `1.35x`.
   * **보유량 증가 (`Ammo`):** 레벨당 `+1`발, 최대 `Lv.10`, 기본 비용 `50`, 비용 배율 `1.5x`.
   * **멀티 샷 (`MultiShot`):** 레벨 `1`=1발 ~ 최대 `Lv.5`=5연발, 확산 각도 `6°`, 기본 비용 `100`, 비용 배율 `1.8x`.
   * 재화 증감·구매·스테이지 기록 갱신 즉시 `SaveSystem.Save`를 호출하고 `OnUpgradeDataChanged`를 발행한다.
   * 스테이지 기록 API: `RecordStageClear(stageIndex, stageNumber, usedAmmo)`, `GetStageRecord(stageNumber)`, `GetUnlockedCount()`, `UnlockAllStages(database)`.
3. **멀티 샷 & 다중 궤적 예측 연동:**
   * `AsteroidSpawner`: 사전 할당 버퍼로 `N`발을 먼저 모두 풀에서 꺼내 `ActiveProjectileCount == N`을 보장한 뒤 중앙 대칭 각도로 동시 발사한다.
   * `TrajectoryPredictor`: `Awake()`에서 최대 5개(`UpgradeManager.MaxSupportedMultiShot`)의 `LineRenderer` 및 `Vector3[]` 버퍼를 사전 할당하여 드래그 중 GC 할당 없이 다중 부채꼴 궤적을 렌더링한다.
4. **보상 루프 (`GameManager` + `UpgradePanelUI`):**
   * `GameManager`는 판당 실제 발사 횟수(`_usedShotCount`)를 `SlingshotController.OnLaunched`마다 누적하며, 스테이지 전환/재시작 시 `0`으로 초기화한다.
   * `StageClear`: `50 + (stageIndex + 1) * 25 + CurrentAmmo * 10` StarDust 지급 및 `RecordStageClear(CurrentStageIndex, stageNumber, _usedShotCount)` 호출(최초 해금 및 `bestUsedAmmo` 최소 기록 갱신).
   * `StageFail`: `Max(10, Round((50 + (stageIndex + 1) * 25) * 0.6 * TargetStar.Progress))` 위로 보상 지급.
   * 결과 패널 내부에 `UpgradePanelUI`를 배치하여 다음 도전 전 즉시 강화 가능.

---

## 5. 천체 도감 UI 및 모달 입력 잠금 (Star Encyclopedia & Input Lock)
1. **슬롯 재사용 최적화 (`EncyclopediaSlotUI` + `EncyclopediaPanelUI`):**
   * `EncyclopediaPanelUI`는 최초 오픈 시 `StageDatabase.TotalStages`만큼 `EncyclopediaSlotUI` 프리팹을 1회만 인스턴스화해 캐싱하며, 재오픈 또는 데이터 변경 시 `Instantiate`/`Destroy` 없이 기존 슬롯의 `Setup(StarStageData, StageProgressRecord, Action)`만 갱신한다.
   * 해금된 별(`isCleared == true`)은 `archetype.starSprite`(미지정 시 기본 스프라이트 유지)와 `starTintColor`, `starName`, 최소 발사 뱃지를 표시한다.
   * 미해금 별(`isCleared == false`)은 실루엣 색상(`#1F1F26`, `(0.12, 0.12, 0.15, 1)`)과 `"???"`로 마스킹한다.
2. **상세 정보 및 선택 플레이 (`Detail View`):**
   * 해금 별 선택 시 확대 이미지, 별 이름, `catalogId`, `spectralType`, `distanceLightYears`(광년), `tierDisplayName`, `최소 발사: N회`, `encyclopediaDescription` 및 **[이 별 도전하기]** 버튼을 활성화한다.
   * **[이 별 도전하기]** 클릭 시 도감 창을 닫고 입력 잠금을 해제한 뒤 `GameManager.StartStage(selectedStageIndex)`로 해당 스테이지를 즉시 시작한다.
   * 미해금 별 선택 시 실루엣 이미지와 미발견 안내 문구만 표시하고 도전 버튼을 숨긴다.
3. **모달 입력 잠금 (`GameManager.SetGameplayInputLocked`):**
   * `HUDController`의 `[도감]` 버튼으로 `EncyclopediaPanelUI.Open()`을 호출할 때 `GameManager.SetGameplayInputLocked(true)`로 배경 `SlingshotController`의 조준·발사 입력을 차단한다.
   * 창 닫기 시 `SetGameplayInputLocked(false)`를 호출하되, `GameState.Playing` 및 `CurrentAmmo > 0`인 경우에만 실제 슬링샷 입력이 복구된다.
