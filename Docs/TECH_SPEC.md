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
    │   ├── CSV/
    │   │   ├── Chapters/    # Ch01_LocalNeighborhood.csv ~ Ch10_Extragalactic.csv (10개 챕터 100개 실제 천체, UTF-8 BOM)
    │   │   └── StarStagesMaster.csv # 단일 CSV 마스터 호환 파일
    │   ├── StageDatabase.asset  # 전체 스테이지 및 챕터 메타데이터 목록 (StageDatabase)
    │   ├── Archetypes/      # 천체 유형별 공유 외형 프리셋 (StarArchetypeData)
    │   └── Stages/          # 개별 실제 별 스테이지 데이터 (StarStageData)
    ├── Prefabs/
    │   ├── Core/            # AsteroidProjectile, OrbitingPlanet, TestStar
    │   └── UI/              # HUD, 팝업, 도감 슬롯 프리팹
    ├── Scenes/
    │   └── MainGame.unity   # 단일 씬 기반 상태 전환 구조
    └── Scripts/
        ├── Audio/           # AudioManager (BGM 루프 + 다중 채널 SFX 풀 + 음소거 저장)
        ├── Core/            # GameManager, StageLoader, UpgradeManager, GravitySimulator, CameraViewportFitter, OrbitalCameraController, VFXManager, FeedbackManager, AppLifecycleManager, StarForgerLogger
        ├── Gameplay/        # SlingshotController (+ .Ballistics / .Orbit / .Visuals partial), TrajectoryPredictor, AsteroidProjectile, AsteroidSpawner, PooledVFX
        ├── Celestial/       # TargetStar, OrbitingPlanet, GravitySource, GravityWellVisualizer, StarProgressRing, OrbitalTrailEffect
        │   └── Gimmicks/    # ArcShieldGimmick, BinaryStarGimmick, BlackHoleGimmick, WormholeGimmick, GimmickVisualUtility
        ├── Visuals/         # StarfieldBackground (3단 깊이 도트 패럴랙스 우주 배경)
        ├── Data/            # StarEvolutionTier, StarArchetypeData, StarChapterData, StarStageData, StageDatabase, AsteroidSkinData, PlayerSaveData, SaveSystem
        ├── Editor/          # StarStageCsvImporterWindow, CsvParser, StageBalanceGenerator, TMPFontBatchApplier, SaveDataEditorTool, Legacy(AlphaStageGenerator, EncyclopediaUIFixer, HyperCasualUIPackager, Patch2UIPackager, Patch3SetupTool, Patch3PolishTool) (#if UNITY_EDITOR)
        └── UI/              # HUDController (+ .LobbyTransition / .ModalsAndResults partial), UpgradePanelUI, EncyclopediaPanelUI (+ .Virtualization / .Filters / .DetailView partial), EncyclopediaSlotUI, SkinShopPanelUI, FloatingTextManager, AmmoIconBarUI, ResultPanelUI, SettingsPanelUI, SafeAreaFitter, SplashLoadingUI, ExitConfirmPanelUI
```

---

## 3. 스테이지 및 천체 데이터 구조 (Stage & Archetype Architecture)
수백 개의 실제 우주 별 스테이지와 천체 도감 확장을 위해 **[유형별 외형 프리셋]**과 **[개별 별 수치/천문 데이터]**를 분리한다.

1. **`StarEvolutionTier` (`StarForger.Data`):** `Protostar`, `RedDwarf`, `MainSequence`, `Subgiant`, `RedGiant`, `Supergiant`, `WhiteDwarf`, `NeutronStar` 8단계 분류 열거형.
2. **`StarArchetypeData` (`ScriptableObject`):** 동일 유형의 별이 공유하는 시각/기본 크기 프리셋 (`tier`, `tierDisplayName`, `starSprite`, `starTintColor`, `defaultBaseScale`).
3. **`StarChapterData` & `StarStageData` (`StarForger.Data`):** 3단계 우주 계층(`Region → Chapter → Stage`) 및 패치 3 예약 필드를 포함하는 직렬화 구조.
   * **`StarChapterData` (`[Serializable]`):** `chapterId`, `chapterNumber`, `regionName`, `chapterName`, `chapterSubtitle`, `themeColor`, `startStageNumber`, `endStageNumber`, `passiveRewardTag`.
   * **`StarStageData` 천문 도감·소속 메타데이터:** `stageNumber`, `starName`, `catalogId`, `spectralType`, `distanceLightYears`, `encyclopediaDescription`, `chapterId`, `regionName`, `constellationName`, `isBossStage`.
   * **밸런스 & 패치 3 예약 데이터:** `archetype`, `targetMassScore`, `startingAmmo`, `starGravityStrength`, `starInfluenceRadius`, `parShots`(3성 마스터리 기준 최소 발사 횟수), `gimmickTag`(`"None"`, `"ArcShield"`, `"BinaryStar"`, `"BlackHole"`, `"Wormhole"`).
   * **동적 발사대 설정:** `launchOriginMode` (`FixedCenter`, `ShiftOnShot`, `PendulumOrbit`, `FullOrbit`, `EllipticalOrbit`), `launchArcHalfAngle` (`0° ~ 65°`, 기본 `32°`), `launchOrbitSpeedDeg` (`-35° ~ +35°/초`, 부호로 시계/반시계 회전 지정), `launchOrbitEccentricity` (`0 ~ 0.55`, `EllipticalOrbit` 이심률), `launchOrbitTiltDeg` (`0° ~ 180°`, 타원 장축 경사각).
   * **공전 행성 구성:** `List<PlanetOrbitConfig>` (`orbitRadius`, `angularSpeed`, `initialAngle`, `gravityStrength`, `influenceRadius`, `planetScale`, `planetColor`).
4. **`StageDatabase` (`ScriptableObject`):** `List<StarStageData> stages`와 `List<StarChapterData> chapters`를 보유하며, 범위 안전 조회(`GetStage`, `GetChapter`), `null` 슬롯 우회 탐색(`TryGetValidStageIndex`, `TryGetNextValidStageIndex`, `HasValidStageAfter`), 그리고 O(1)/Zero-GC 조회 캐시(`IndexOfStage`, `IndexOfStageNumber`, `GetChapterById`, `GetChapterForStage`, `GetStageIndicesInChapter(chapterId, resultBuffer)`)를 제공한다. `UpgradeManager.GetChapterClearProgress(chapterId, out cleared, out total)`는 이 버퍼 기반 조회로 챕터별 수집률을 할당 없이 산출한다.
5. **`StageLoader` (`StarForger.Core`):** `LoadStage(int stageIndex)` 시 `TryGetValidStageIndex`로 안전 인덱스를 확정하고, `OrbitingPlanet` 풀 비활성화/재사용(`GravitySource.OnDisable`/`OnEnable` 연동), `TargetStar` + `GravitySource` 설정 적용, `SlingshotController.ConfigureLaunchOrigin(...)` 동적 발사대 구성 및 `GameManager.InitializeStageGameplay` 호출로 씬을 동적으로 재구성한다.
6. **단일 진실 공급원 중력·접선 에너지 감쇠 및 궤적 동기화 (`GravitySimulator`, `OrbitingPlanet`, `AsteroidProjectile`, `TrajectoryPredictor`):**
   * `OrbitingPlanet`에 `[DefaultExecutionOrder(-50)]`, `AsteroidProjectile`에 `[DefaultExecutionOrder(10)]`을 적용해 매 `FixedUpdate`마다 행성이 먼저 `dt`만큼 공전한 뒤 발사체가 통합 적분을 수행하도록 순서를 고정한다.
   * **통합 속도 적분 및 스윙바이 선분 판정 SSOT (`GravitySimulator`):** `IntegrateVelocity`와 `TryEvaluateSwingByZone(segA, segB, bodyPosition, innerHazardRadius, swingByRadius)`를 `AsteroidProjectile.FixedUpdate()`와 `TrajectoryPredictor`(`SimulateTrajectoryClipped`)가 완전히 동일하게 호출한다. 중력 가속 후 `TargetStar` 기준 방사 성분($v_{\parallel}$)은 보존하고 접선 성분($v_{\perp}$)에만 감쇠율 `0.68/s` × 코로나 항력(근접 시 최대 `1.8배`) × 고속 보존 계수(`7.5~14 u/s` 구간 `1.0 → 0.36`)를 지수 감쇠(`Mathf.Exp`)로 적용하며, 웜홀·슬링샷의 선분-원 교차 및 2D 벡터 회전 역시 `TryIntersectSegmentCircle`/`RotateVector2` 단일 구현을 공유한다.
   * `AsteroidProjectile`은 `Rigidbody2D.linearDamping = 0f`와 `RigidbodySleepMode2D.NeverSleep`을 강제해 Unity 내부 감쇠와의 오차 및 저속 수면을 차단한다.
   * `TrajectoryPredictor`와 `AsteroidSpawner`는 동일한 `GravitySimulator.RotateVector2` 확산 각도 공식과 `LaunchOrigin.position` 실시간 좌표를 공유한다.

---

## 4. 로컬 저장 및 영구 업그레이드 설계 (Save & Upgrade Architecture)
1. **로컬 JSON 저장 (`PlayerSaveData`, `SaveSystem`):**
   * 저장 경로: `Application.persistentDataPath/starforger_save.json` (임시 파일 `.tmp` 기록 후 백업 `.bak`과 교체하는 크래시 안전 저장 방식 적용)
   * 직렬화 엔진: `UnityEngine.JsonUtility` (UTF-8). 주 파일이 누락·손상된 경우 `.bak` 백업 파일에서 자동 복구하며, 모두 실패 시 `PlayerSaveData.Sanitize()`를 거쳐 기본값(`saveVersion=1`, `massLevel=1`, `ammoLevel=1`, `multiShotLevel=1`)으로 복구한다.
   * 저장 항목: `saveVersion`, `starDust`, `unlockedStageIndex`, `massLevel`, `ammoLevel`, `multiShotLevel`, `hasUnseenEncyclopediaStar`(신규 해금 도감 Red Dot 알림 플래그), `List<StageProgressRecord> stageRecords` (`stageNumber`, `isCleared`, `bestUsedAmmo`, `clearCount`). `Sanitize()`는 유효하지 않은 `stageNumber <= 0` 레코드를 제거하고 중복 `stageNumber`를 최선 기록으로 병합한다.
2. **업그레이드 매니저 (`UpgradeManager`):**
   * **질량 강화 (`Mass`):** 기본 `10`, 레벨당 `+5`, 최대 `Lv.20`, 기본 비용 `30`, 비용 배율 `1.35x`.
   * **보유량 증가 (`Ammo`):** 레벨당 `+1`발, 최대 `Lv.10`, 기본 비용 `50`, 비용 배율 `1.5x`.
   * **멀티 샷 (`MultiShot`):** 레벨 `1`=1발 ~ 최대 `Lv.5`=5연발, 레벨별 발당 질량 감쇠 테이블(`1.00 / 0.65 / 0.52 / 0.44 / 0.38`, `EffectiveMassPerProjectile`), 점진적 확산 각도(`0° / 8° / 9° / 10° / 11°`), 기본 비용 `100`, 비용 배율 `1.8x`.
   * 내부 `Dictionary<int, int>` 인덱스 캐시와 해금 카운트 캐시를 유지하여 수백 개 스테이지에서도 `GetStageRecord(stageNumber)` 및 `GetUnlockedCount()`를 O(1)로 조회하며, 데이터베이스 기준 수집 수 조회 `GetUnlockedCount(StageDatabase)`를 제공한다.
   * 재화 증감(`int.MaxValue` 오버플로우 방지)·구매·스테이지 기록 갱신 즉시 `SaveSystem.Save`를 호출하고 `OnUpgradeDataChanged`를 발행한다. `RecordStageClear(stageIndex, stageNumber, usedAmmo, starDustReward)`로 클리어 기록과 보상 지급을 단일 디스크 저장·단일 이벤트로 원자 처리한다.
3. **발사 제어 및 멀티 샷 상태 머신 정합성 (`GameManager`, `AsteroidSpawner`, `TargetStar`, `SlingshotController`):**
   * `GameManager`는 `OnEnable` 시 `AsteroidSpawner.SetExternalLaunchControl(true)`로 발사 승인 순서를 단일 제어한다. 1회 발사(멀티 샷 N연발 포함) 시 잔여 탄약(`CurrentAmmo`)은 `1`만 차감되며 `AsteroidSpawner.FireFromSlingshot`으로 N발을 배치(`_isSpawningBatch` 보호) 생성해 모든 발사체가 소멸(`ActiveProjectileCount == 0`)했을 때만 실패를 판정한다.
   * `TargetStar`는 목표 질량 도달 즉시 `_hasReachedTarget = true`로 중복 흡수를 차단하며, `GameManager.HandleTargetMassReached()`는 상태를 `StageClear`로 즉시 전이하고 `TargetStar.SetAbsorptionEnabled(false)` 및 `AsteroidSpawner.ClearActiveProjectiles()`를 선행 호출해 뒤따르는 멀티 샷 운석의 오흡수·지연 실패 판정을 원천 차단한다.
   * `SlingshotController`는 `wasPressedThisFrame` 시 사전 할당된 `PointerEventData`와 `List<RaycastResult>`로 UI 위 터치를 GC 없이 차단하며, 단일 진실 공급원 `CalculateLaunchVelocity` 기반 비선형 발사력 곡선(`_maxDragDistance = 4.6f`, `_launchForceMultiplier = 2.95f` → 최대 속도 `13.57 u/s`, `_minLaunchSpeed = 2.4f`, `_dragPowerExponent = 1.35f`), 당김 세기 색상 피드백(장력 링 + 발사대 `하늘 → 노랑 → 주황/빨강`), 연타 방지 장전 쿨타임(`_shotCooldown = 0.65s`, `LaunchOrigin` `0→1` 스케일+플래시), 동적 발사대 UX(하단 궤도 레일 `alpha 0.15`, `ShiftOnShot` 최소 각도 차 `_minShiftAngleDelta = arcHalfAngle * 0.75f` 보장 10회 Zero-GC 랜덤 샘플링 + 반대 구간 폴백·SmoothStep `0.62s` 슬라이드·도착 예고 마커·이동 트레일·도착 핑, `PendulumOrbit` `0.48 rad/s` + `_continuePendulumWhileAiming = true`로 조준 중 연속 이동) 및 포커스 상실 시 자동 조준 취소를 처리한다. 조준 당김 벡터는 순수 스크린 좌표 델타(`_dragStartScreenPos` → `_currentPointerScreenPos`)를 직교 카메라 스케일로 환산해 이동 중인 `LaunchOrigin`·카메라 쉐이크와 완전히 분리하며, 조준 중 매 프레임 `OnAimUpdated`를 발행해 `TrajectoryPredictor`가 실시간 `LaunchOrigin.position` 기준 궤적선·스윙바이 예고를 갱신하고 발사 프레임에 `AsteroidSpawner`가 동일 좌표에서 운석을 생성한다.
   * `TrajectoryPredictor`: `Awake()`에서 최대 5개(`UpgradeManager.MaxSupportedMultiShot`)의 `LineRenderer`, `Vector3[]` 버퍼 및 일반/스윙바이 황금 예고 `Gradient`를 사전 할당해 Zero-GC로 동작한다. `GravitySimulator.SimulateTrajectoryClipped`로 천체(`TargetStar`·예측 `OrbitingPlanet`) 표면 충돌 시 즉시 절단, 최대 호 길이(`_maxTrajectoryLength = 8.0f`) 절단, 끝단 `30%`(`0.70 → 1.00`) 페이드아웃, 행성 비충돌 스윙바이 통과 시 황금빛 예고 컬러링을 수행한다.
4. **보상 루프 (`GameManager` + `UpgradePanelUI`):**
   * `GameManager`는 판당 실제 발사 횟수(`_usedShotCount`)를 `SlingshotController.OnLaunched`마다 누적하며, 스테이지 전환/재시작 시 `0`으로 초기화한다. 스테이지 전환(`StartStage`) 시에는 행성·별 재구성 전에 입력 잠금 및 활성 운석 회수를 선행한다.
   * `StageClear`: `50 + (stageIndex + 1) * 25 + CurrentAmmo * 10` StarDust 지급 및 `RecordStageClear(CurrentStageIndex, stageNumber, _usedShotCount, totalReward)` 원자 호출(최초 해금 및 `bestUsedAmmo` 최소 기록 갱신).
   * `StageFail`: `Max(10, Round((50 + (stageIndex + 1) * 25) * 0.6 * TargetStar.Progress))` 위로 보상 지급.
   * 결과 패널 내부에 `UpgradePanelUI`를 배치하여 다음 도전 전 즉시 강화 가능.

---

## 5. 천체 도감 UI (가상화 스크롤·필터) 및 모달 입력 잠금 (Star Encyclopedia & Input Lock)
1. **300~500+ 항성 대응 가상화 그리드 스크롤 & 2단 필터 (`EncyclopediaPanelUI` + `EncyclopediaSlotUI`):**
   * `Content`에서 `GridLayoutGroup`과 `ContentSizeFitter`를 제거하고, `3열 × 7행 = 고정 21개` 슬롯 풀만 최초 1회 생성해 스크롤 중 `Instantiate`/`Destroy` 0회(Zero-GC)로 재사용한다.
   * **6종 카테고리 탭 (`EncyclopediaCategory`):** `[전체]`, `[왜성]`(`Protostar`/`RedDwarf`), `[주계열성]`(`MainSequence`), `[거성]`(`Subgiant`/`RedGiant`), `[초거성]`(`Supergiant`), `[특이천체]`(`WhiteDwarf`/`NeutronStar`) 및 **`[발견한 별만 보기]`** 토글을 지원하며, 사전 할당된 `List<int> _filteredStageIndices` 버퍼를 재사용한다.
   * 필터 결과 수에 따라 `Content` 높이를 수학적으로 산출하고, `ScrollRect.onValueChanged` 시 `firstVisibleRow` 변경 프레임에만 21개 풀 슬롯의 `anchoredPosition`과 `Setup()`을 교체한다. 결과가 0개면 `"아직 발견한 천체가 없습니다."` 빈 상태 텍스트를 표시한다.
   * `EncyclopediaSlotUI`는 정적 공유 `StringBuilder`와 직전 바인딩 상태 캐시(Dirty-Check)를 사용하여 데이터가 변하지 않은 슬롯의 TMP 메시 재빌드를 생략한다.
   * 해금된 별(`isCleared == true`)은 `archetype.starSprite`와 `starTintColor`, `starName`, 최소 발사 뱃지를 표시하고, 미해금 별은 실루엣(`#1F1F26`)과 `"???"`로 마스킹한다.
   * 최초 별 해금 시 `PlayerSaveData.hasUnseenEncyclopediaStar = true`로 로비 엄지 영역 도감 카드의 Red Dot을 점등하고, `EncyclopediaPanelUI.Open()` 시 `UpgradeManager.MarkEncyclopediaSeen()`으로 즉시 해제·저장한다.
2. **상세 정보 및 선택 플레이 (`Detail View`):**
   * 해금 별 선택 시 확대 이미지, 별 이름, `catalogId`, `spectralType`, `distanceLightYears`(광년), `tierDisplayName`, `최소 발사: N회`, `encyclopediaDescription` 및 **[이 별 도전하기]** 버튼을 활성화한다.
   * **[이 별 도전하기]** 클릭 시 도감 창을 닫고 입력 잠금을 해제한 뒤 `GameManager.StartStage(selectedStageIndex)`로 해당 스테이지를 즉시 시작한다.
   * 미해금 별 선택 시 실루엣 이미지와 미발견 안내 문구만 표시하고 도전 버튼을 숨긴다.
3. **키 기반 다중 팝업 입력 잠금 (`GameManager.SetGameplayInputLocked(string lockKey, bool isLocked)`):**
   * `GameManager`는 내부 `HashSet<string> _inputLockKeys`로 모달별 독립 토큰(`"SplashLoading"`, `"Encyclopedia"`, `"Settings"`, `"SkinShop"`, `"ExitConfirm"`)을 관리한다(기존 `bool` 오버로드는 `"Default"` 키로 하위 호환 유지).
   * 2개 이상의 오버레이/모달이 겹쳐도 하나의 창이 닫힐 때 다른 창의 입력 잠금을 해제하지 않으며, 모든 모달은 `Close()`와 `OnDisable()` 양쪽에서 자신의 키를 해제해 외부 비활성화 시에도 입력 먹통(Soft-Lock)이 발생하지 않는다.
   * 잠금 획득·스테이지 전환·`OnDisable()` 시 `SlingshotController.CancelAimIfActive()` 및 `RestoreTimeScaleSafely()`를 자동 호출해 잔여 드래그와 비정상 `Time.timeScale`을 차단한다.

---

## 6. 타격감·파티클 VFX·사운드 폴리싱 아키텍처 (Feedback, VFX & Audio)
코어 게임플레이 스크립트와 연출 코드를 분리하기 위해 **이벤트 구독 기반 매니저 패턴**을 사용한다.

1. **충돌 좌표 이벤트, Hit Flash 및 스윙바이(Swing-by) 배수 시스템 (`AsteroidProjectile`, `TargetStar`, `OrbitingPlanet`):**
   * `OrbitingPlanet`: 시각적 행성 반지름의 `85%`(`_hitboxRadiusRatio = 0.85f`)로 축소된 관대한 파괴 히트박스와 시각 반지름의 `3.3배`(`_swingByRadiusMultiplier = 3.3f`, 중력 반경 상한 `65%`)로 대폭 확장된 스윙바이 감지 반경, 캐싱된 `PlanetId`, `OnPlanetImpact(Vector2, Color)`, `OnSwingByPulse(Vector2, int)`, `OnVisualConfigChanged(OrbitingPlanet)` 이벤트를 제공한다.
   * `AsteroidProjectile`: `TrailRenderer` 부착 시 풀 대여(`Launch`) 및 반환(`ReleaseToPool`) 시점에 `emitting` 제어와 `Clear()`를 수행해 재사용 잔상을 방지한다. 비행 중 `FixedUpdate`에서 사전 할당된 `List<int> _grazedPlanetIds`(용량 8)로 중복 없이 행성 근접을 감지(Zero-GC)하여 배수(`CurrentMultiplier`, `1` → 최대 `5`), 속도 부스트(`_swingBySpeedBoost = 1.08x`), 고에너지 황금/청백색 트레일 전환 및 `OnSwingByTriggered(Vector2, int)` 이벤트를 발행한다. 줌아웃 스케일에 맞춰 `_outOfBoundsRadius = 22f`, `_maxLifetime = 9f`로 확장했다.
   * `TargetStar`: `AbsorbAsteroid(baseMassScore, hitPosition, multiplier = 1)`로 최종 점수(`baseMassScore * multiplier`)를 반영하고, `OnStarImpact(Vector2, Color, int)`와 `OnStarScoreAbsorbed(Vector2, float, int)`를 발행하며 `Time.unscaledDeltaTime` 기반 `0.08초` 무할당 흰색 Hit Flash를 수행한다.
2. **중력장 시각화 & 월드 스페이스 플로팅 텍스트 (`GravityWellVisualizer`, `FloatingTextManager`):**
   * `GravityWellVisualizer` (`StarForger.Celestial`): `OrbitingPlanet`에 부착되어 `Awake()`에서 48세그먼트 로컬 원형 링을 1회만 생성하고(`Update` 위치 재계산 없음), 확장된 스윙바이 반경에 일치하는 슬림한 반투명 링(`alpha = 0.21`, 선 두께 `0.022`) 표시 및 스윙바이 발동 시 밝기·두께 펄스(`2.2x`) 연출을 수행한다.
   * `OrbitalTrailEffect` (`StarForger.Celestial`): 공전 행성·쌍성계 등 임의의 공전 천체에 독립적으로 부착할 수 있는 범용 `TrailRenderer` 궤도 잔상 컴포넌트. `Configure(bodyColor, bodyScale, angularSpeedDeg)`로 각속도에 반비례하는 유지 시간(`Clamp(110° / |ω|, 0.45s, 3.2s)`)과 천체 스케일 `25%` 시작 폭, 은은한 알파(`0.28 → 0.0`)를 자동 세팅하며, 스테이지 전환·리셋 직후 `ClearTrail()` 호출로 화면 횡단 직선 잔상을 차단한다.
   * `FloatingTextManager` (`StarForger.UI`): `ObjectPool<TMP_Text>`와 `_rentedTexts` 이중 반환 방지 가드, 단일 구조체 리스트 루프로 GC 없이 월드 스페이스 `SWING-BY x2!`(황금빛), `+10`, `x2! +20` 플로팅 팝업을 위로 띄우며 페이드아웃한다.
3. **오브젝트 풀 기반 파티클 (`PooledVFX`, `VFXManager`):**
   * `PooledVFX`: `ParticleSystemStopAction.Callback` 및 `OnParticleSystemStopped()`로 자동 풀 반환(`_isReleased` 이중 반환 차단, 안전 수명 폴백 포함)하며, `Play(position, tintColor, scaleMultiplier)`로 천체 색상을 즉시 입힌다.
   * `VFXManager`: `ObjectPool<PooledVFX>` 3종 채널(`_starAbsorbVfxPrefab`, `_planetHitVfxPrefab`, `_starEvolutionVfxPrefab`)을 운용하며, `HandleStageLoaded` 및 `OnDisable`에서 `ClearAllActiveVFX()`와 행성 구독 재동기화를 수행해 스테이지 전환 시 잔여 파티클과 파괴된 참조 누적을 차단한다. 프리팹 미할당 시 에러 없이 생략된다.
4. **카메라 쉐이크 & Zero-GC 히트스톱 (`FeedbackManager`):**
   * `LateUpdate`(`[DefaultExecutionOrder(100)]`)에서 `Camera.orthographicSize`를 건드리지 않고 초기 `_basePosition` 기준 로컬 오프셋 진동만 감쇠 적용한 뒤 원위치로 복귀한다(발사/스윙바이 약함 / 행성 중간 / 별 흡수 묵직함 / 콤보 배수 가중 / 진화 성공 강함).
   * 히트스톱은 코루틴 할당 없이 `Update()` 실시간 타임스탬프(`Time.realtimeSinceStartup >= _hitstopEndRealtime`) 비교로 Zero-GC 동작하며(별 흡수 `0.025초` + 배수당 연장, 진화 성공 `0.06초`, `timeScale = 0.05`), `OnStageLoaded`·`OnDisable`·`OnDestroy`·`OnApplicationPause(true)`·`OnApplicationQuit`에서 `Time.timeScale = 1f`를 강제 복구한다. Android JNI `Vibrator`/`VibrationEffect` 객체는 `OnDestroy()`에서 `DisposePlatformHaptics()`로 명시적 해제한다.
5. **다중 채널 사운드 매니저 (`AudioManager` - `StarForger.Audio`):**
   * BGM 루프 `AudioSource` 1개와 4~12채널 순환 SFX `AudioSource` 풀(유휴 채널 우선 탐색)을 자동 구성해 멀티 샷 동시 타격음 끊김을 방지하며, 씬 버튼 클릭 리스너의 `OnEnable`/`OnDisable` 대칭 바인딩과 `isActiveAndEnabled` 가드를 보장한다.
   * 모든 `AudioClip`(`_bgmClip`, `_launchClip`, `_starAbsorbClip`, `_planetHitClip`, `_swingByClip`, `_stageClearClip`, `_stageFailClip`, `_buttonClickClip`)이 비어 있어도 무경고·무에러로 동작한다.
   * SFX 재생 시 랜덤 피치(`0.94 ~ 1.06`), 별 진화 진행률 비례 피치 상승 및 스윙바이 콤보 배수 피치 상승을 지원하며, `ToggleMute()` / `SetMuted(bool)` 상태를 `PlayerPrefs`(`StarForger_AudioMuted`)에 영구 저장한다.

---

## 7. 심리스 로비 및 하이퍼캐주얼 모바일 UI/UX 아키텍처 (Seamless Lobby, HUD & Haptics)
1. **심리스 로비 상태 머신 (`GameManager`, `SlingshotController`, `HUDController`):**
   * `GameState`에 `Lobby`를 추가(`Lobby`, `Playing`, `StageClear`, `StageFail`)하여 앱 시작과 `[NEXT]` 스테이지 이동 시 `Lobby`로 진입하되, `SlingshotController.InputEnabled = true`를 유지한다.
   * `LobbyOverlay` 루트에는 풀스크린 `Image`를 두지 않고 하단 업그레이드 카드 버튼만 `raycastTarget = true`로 두어, 빈 화면 터치 드래그 시 `SlingshotController.OnAimStarted`가 즉시 발행되고 `GameManager`가 **드래그 취소 없이** `Lobby → Playing`으로 전이한다.
   * `HUDController`는 `Playing` 전이 즉시 `_lobbyOverlayGroup.blocksRaycasts = false`를 적용하고 `0.2초` 동안 페이드/슬라이드 아웃한다. `Lobby` 상태에서 운석 보유량을 업그레이드하면 `GameManager`가 즉시 `CurrentAmmo`/`MaxAmmo`를 갱신해 하단 아이콘 바에 실시간 반영한다. `[RETRY]`는 `StartStage(index, enterLobby: false)`로 로비를 건너뛰고 즉시 `Playing`으로 진입한다.
2. **시각 중심 인게임 HUD (`StarProgressRing`, `AmmoIconBarUI`, `HUDController`):**
   * `StarProgressRing` (`StarForger.Celestial`): `TargetStar` 자식으로 부착되는 로컬 `LineRenderer`(64세그먼트 사전 할당, 12시 방향 시계방향 채움). `TargetStar.OnMassChanged`를 구독해 진화 진행률(`0 ~ 100%`)을 원형 오라로 표시하고 `85%` 이상 도달 시 선 두께·알파 맥동(Pulse)을 연출한다.
   * `AmmoIconBarUI` (`StarForger.UI`): `Awake()`에서 최대 15개(`_maxIconSlots`) `Image` 슬롯과 `SlotVisualState[]` 배열을 사전 풀링하여 GC 없이 소모 축소·페이드(`0.22초`) 및 충전 팝인(`0.18초`)을 처리한다.
   * 상단 HUD는 Helix Jump 스타일 `[현재 스테이지] ━━(Slider)━━ [다음 스테이지]` 배지·바와 우상단 `StarDust` 필·`[도감]`·`[설정]` 버튼으로 구성한다.
3. **도파민 결과 화면 & 설정 모달 (`ResultPanelUI`, `SettingsPanelUI`):**
   * `ResultPanelUI`: 클리어 뷰(`STAGE X`, `EVOLVED!`, 별 이름, `0.6초` ease-out 보상 숫자 카운팅 via `TMP_Text.SetText`, 대형 초록 `[NEXT]`)와 실패 뷰(`"진화 XX% 달성!"`, `0.45초` 애니메이션 게이지, 위로 보상, 인라인 `UpgradePanelUI`, `[RETRY]`)를 단일 컨트롤러에서 전환 연출한다.
   * `SettingsPanelUI`: 사운드 ON/OFF(`AudioManager.ToggleMute`), 모바일 진동 ON/OFF(`FeedbackManager.ToggleHaptic`), 2회 클릭 확인(`3초` 자동 해제) 세이브 초기화(`UpgradeManager.ResetSaveData` + Stage 1 복귀), `[X]` 닫기 및 `GameManager.SetGameplayInputLocked` 모달 입력 잠금을 제공한다.
4. **모바일 햅틱 피드백 (`FeedbackManager` + `SlingshotController`):**
   * `SlingshotController.OnMaxTensionReached` 이벤트(90% 히스테리시스 재무장)를 추가하고, `FeedbackManager`에 `HapticStrength` (`Light`/`Medium`/`Heavy`), `PlayerPrefs`(`StarForger_HapticEnabled`) 영구 저장, `0.045초` 쿨다운, Android JNI `Vibrator`/`VibrationEffect` 캐싱 및 iOS 폴백 진동을 구현했다.
5. **모바일 Safe Area 자동 보정 & 에디터 UI 패키저 (`SafeAreaFitter`, `HyperCasualUIPackager`):**
   * `SafeAreaFitter` (`StarForger.UI`): `Screen.safeArea`, 해상도, 화면 방향, `Canvas.scaleFactor` 변경 시에만 `RectTransform` 앵커를 갱신하는 Zero-GC 컴포넌트. 일부 안드로이드 기기의 반투명 3버튼 내비게이션 바로 인해 `safeArea.yMin == 0`으로 보고되는 경우에도 최소 하단 안전 패딩(`_minBottomPaddingPx = 48f`)을 자동 보장하며 `OnSafeAreaApplied` 이벤트를 발행한다.
   * `HyperCasualUIPackager` (`#if UNITY_EDITOR`, 메뉴 `StarForger > Package Hyper-Casual UI`): `HUDCanvas` 아래 `SafeAreaRoot`(`SafeAreaFitter`)를 배치해 `TopProgressHUD`·`AmmoIconBar`·`LobbyOverlay`를 안전 영역 내부로 정리하고, `DopamineResultPanel`·`SettingsPanel`·`EncyclopediaPanel`은 풀스크린 배경 위에 내부 `SafeAreaContent`(`SafeAreaFitter`)를 구성해 전 화면 시스템 바 겹침을 해소한다.
6. **줌아웃 공간 스케일 및 비겹침 공전 궤도 규격 (`CameraViewportFitter`, `AlphaStageGenerator`, `SlingshotController`):**
   * `CameraViewportFitter._targetWorldWidth = 10.0f` (`x ∈ [-5.0, +5.0]`, 9:16 `y ∈ [-8.89, +8.89]`, 20:9 `y ∈ [-11.11, +11.11]`), 중심 별 `(0, +1.6)`, 발사대 `(0, -5.2)`(비행 활주로 `6.8` 단위)를 표준 좌표계로 사용한다.
   * 별 기본 스케일 `0.38 ~ 0.96`(`_maxScaleMultiplier = 1.35`), 행성 스케일 `0.30 ~ 0.36`(파괴 히트박스 `85%`, 스윙바이 반경 `3.3x` = `0.50 ~ 0.59`), 운석 스케일 `0.22`(트레일 폭 `0.13`)로 비율을 정리하고, 다중 행성 간 궤도 반지름 간격을 `1.25f ~ 1.35f`(예: 2궤도 `2.00 / 3.35`, 3궤도 `1.75 / 3.00 / 4.28`)와 고속 교차 공전(`64 ~ 135°/s`)으로 설계해 확장된 스윙바이 링도 절대 겹치지 않도록 보장한다.
   * `SlingshotController`(`_minDragDistance = 0.35f`, `_maxDragDistance = 4.6f`, `_launchForceMultiplier = 2.95f`, `_minLaunchSpeed = 2.4f`, `_dragPowerExponent = 1.35f`, `_shotCooldown = 0.65f`, 최대 속도 `13.57 u/s`) 및 확장된 중력(별 `GM 48 ~ 115` / `influenceRadius 10.5 ~ 12.5`, 행성 `GM 14 ~ 24` / `influenceRadius 3.2 ~ 3.8`)으로 중력 커브와 스윙바이의 정밀한 손맛을 제공한다.
7. **엄지 영역 UX, 부트 스플래시, 플랫폼 규격 종료·자동 저장 및 실기기 UI 비겹침 규격 (`SplashLoadingUI`, `AppLifecycleManager`, `ExitConfirmPanelUI`, `Patch2UIPackager`):**
   * **로비/인게임 HUD 분리 & 동적 드래그 가이드 (`HUDController` + `Patch2UIPackager`):** 우상단 `StarDustBadge`와 `[설정]` 버튼의 높이(`118px`)와 세로 중심(`y=0`)을 일치시키고 `20px` 간격을 확보했다. `Lobby`에서는 상단 `StageInfoGroup`(`alpha=0`)과 하단 `AmmoIconBar`(`alpha=0`)를 숨기고, `Playing` 진입 시 `0.2초` 페이드 인으로 전환해 타이틀·업그레이드 패널과의 겹침을 원천 차단한다. `DragGuide`는 `Camera.WorldToScreenPoint(launchOrigin.position)`으로 항상 `LaunchOrigin` 흰 점 위 `+82px` 및 하단 천체 도감 카드 위 최소 `36px` 간격을 유지한다.
   * **하단 여백 & 도감 5단 비겹침 규격:** `AmmoIconBar`는 `SafeAreaRoot` 내부 하단 `44px` 여백, `LobbyUpgradePanel`은 좌우 `24px` 바깥 여백·카드 간격 `14px`·내부 `12px` 패딩(`AutoSize`)을 적용하고 `LobbyEncyclopediaButton`(`252×118`)은 좌측 `24px` 정렬·업그레이드 상단 `+26px` 간격으로 배치한다. `EncyclopediaPanel`은 루트를 풀스크린 완전 불투명 `#0A0E1A`(`alpha=1.0`)으로 분리하고 내부 `SafeAreaContent`에 5단 수직 분리(`Header 100px` / `Tab 72px` / `Filter 60px` / `ScrollRect` 가변 / `DetailPanel 450px` 내 설명·도전 버튼 `16px` 분리)를 적용하며, 메뉴 `StarForger > Fix Patch 2 UI Overlap & Margins`로 원클릭 보정할 수 있다.
   * **부트 스플래시 (`SplashLoadingUI`):** `HUDCanvas` 최상위 레이어(`#0A0E1A`)에서 회전 엠블럼·진행 바·3단계 상태 문구를 최소 `1.0초`간 연출한 뒤 `0.35초` 페이드 아웃하며 `GameManager.SetGameplayInputLocked`를 해제한다(`_skipInEditor` 에디터 옵션 제공).
   * **플랫폼 규격 라이프사이클 (`AppLifecycleManager` + `ExitConfirmPanelUI`):** `OnApplicationPause`/`OnApplicationFocus`/`OnApplicationQuit` 시 `UpgradeManager.SaveImmediate()`로 자동 저장하며, Android/Editor에서는 New Input System(`Keyboard.current.escapeKey.wasPressedThisFrame`)으로 `ExitConfirm → Settings → SkinShop → Encyclopedia 챕터 드롭다운 → Encyclopedia → ExitConfirm 오픈` 우선순위 스택을 처리한다. `#if UNITY_IOS` 빌드에서는 종료 UI와 `Application.Quit()`을 완전히 제외해 App Store 심사 규정을 준수한다.

---

## 8. 다중 챕터 CSV 기반 대규모 실제 별 스테이지 파이프라인 (Multi-CSV Chapter Pipeline)
3단계 우주 계층(`Region → Chapter → Stage`)으로 분할된 10개 이상의 챕터 CSV를 병합 검증하고 Unity 에셋과 `StageDatabase`로 안전하게 동기화하는 에디터 파이프라인(`#if UNITY_EDITOR`)이다.

1. **RFC-4180 호환 CSV 파서 (`Assets/_Project/Scripts/Editor/CsvParser.cs`):**
   * 쉼표(`,`), 이중 따옴표(`""`), 셀 내 줄바꿈이 포함된 한글 천문 설명을 상태 머신으로 파싱하며, UTF-8 BOM 유무와 무관하게 읽고 헤더 이름(대소문자 무시·별칭 포함)으로 컬럼을 매핑한다.
   * 내보내기(`WriteFileWithUtf8Bom`) 시 Windows Excel 한글 깨짐을 방지하는 UTF-8(BOM 포함) + RFC-4180 이스케이프로 저장한다.
2. **100~500+ 스케일 점근선 자동 밸런서 & 비겹침 궤도 생성기 (`Assets/_Project/Scripts/Editor/StageBalanceGenerator.cs`):**
   * `stageNumber * 7919` 시드 기반 `System.Random`으로 비어 있거나 `0`인 밸런스 항목(`targetMass`, `startingAmmo`, `parShots`, `planetCount`, `starGravity`, `launchMode`, `planets`)을 항상 동일하게 재현한다.
   * **100~500+ 점근선 S-커브 + 로그 포화 `targetMass` & `parShots`:** `UpgradeManager` 최대 강화(`Mass Lv.20 = 105`, `MultiShot Lv.5 = 5발 × 0.38 = 1.90x`, `Ammo Lv.10 = +9발`)를 기준으로 `40 + 820·(1 - e^(-(x/62)^1.25)) + 155·ln(1 + x/22)` 곡선(일반 상한 `1480`, 보스 상한 `1650`)을 적용해 100~500 스테이지에서도 HP 벽이 생기지 않도록 보호한다. `CalculateParShots`로 3성 마스터리 기준 발사 수를 자동 산출하며 `ValidateStageFeasibility`로 최대 강화 기준 클리어 가능성을 검증한다.
   * **비겹침 궤도 수학적 보장:** 줌아웃 스케일(`x ∈ [-5, +5]`, 발사 거리 `6.8`) 내에서 모든 인접 공전 궤도 반지름 차이(`ΔR`)를 최소 **`1.24f` 이상**(검증 기준 `>= 1.2f`), 외곽 상한 `<= 4.46f`로 보장한다.
   * **보스/커스텀 궤도 문법 (`customPlanets`):** 세미콜론(`;`)으로 행성을 구분하고 쉼표(`,`)로 `key=value` 속성을 지정한다(`r` 필수, `spd`·`g`·`sz`·`inf`·`ang`·`col` 선택).
3. **다중 챕터 CSV 임포터/엑스포터 윈도우 (`StarStageCsvImporterWindow.cs`, 메뉴 `StarForger > Stage CSV Pipeline Window`):**
   * **기본 모드 `Import All Chapter CSVs`:** `Assets/_Project/Data/CSV/Chapters/` 내 모든 `.csv` 파일을 파일명 순(`Ch01_...` → `Ch10_...`)으로 자동 병합한다(단일 `TextAsset` 모드 및 구 14컬럼 CSV 하위 호환 유지). 선택적으로 `ChaptersMeta.csv`로 챕터 이름/색상/보상 태그 오버라이드 가능.
   * **강화된 Dry Run 검증:** 다중 파일 간 `stageNumber` 중복/1~N 누락 연속성 검사, `catalogId` 중복, 잘못된 `archetypeKey`, `isBossStage == true`인데 `customPlanets` 누락 경고, 궤도 겹침(`< 1.2f`), 한글 설명 누락, **100개 전체 `UpgradeManager` 최대 강화 클리어 가능성 리포트**, 도감 5대 분류·기믹 태그·챕터 분포 집계를 출력한다.
   * **GUID 보존 Upsert & `StageDatabase.chapters` 자동 집계:** 기존 `StarStageData`/`StarArchetypeData` GUID를 보존하며 Upsert 갱신하고, `StageDatabase.stages`와 `StageDatabase.chapters`를 오름차순 자동 정렬·저장한다(`Clean Orphan Stage Assets` 기본 `false`).
4. **확장 20컬럼 CSV 스키마 & 10개 챕터 100개 실제 천체 (`Assets/_Project/Data/CSV/Chapters/`):**
   * 스키마: `stageNumber, chapterId, regionName, constellationName, starName, catalogId, archetypeKey, spectralType, distanceLightYears, isBossStage, targetMass, startingAmmo, parShots, planetCount, launchMode, gimmickTag, customPlanets, encyclopediaDescription, launchOrbitSpeedDeg, launchOrbitEccentricity` (선택 `launchOrbitTiltDeg` 및 구버전 CSV 하위 호환, `launchOrbitSpeedDeg` 음수 시계 방향 파싱 지원)
   * 지원 `archetypeKey` 12종(`Protostar`, `RedDwarf`, `MainSequence`, `BlueMainSequence`, `Subgiant`, `RedGiant`, `Supergiant`, `BlueSupergiant`, `Hypergiant`, `WhiteDwarf`, `NeutronStar`, `BlackHole`) 및 패치 3 `gimmickTag` 5종(`None`, `ArcShield`, `BinaryStar`, `BlackHole`, `Wormhole`).
   * **10개 챕터 · 100개 실제 검증 천체 구축:** `Ch01_LocalNeighborhood.csv` ~ `Ch10_Extragalactic.csv` (UTF-8 BOM, 왜성 13 / 주계열성 32 / 거성 16 / 초거성 24 / 특이천체 15, 보스 10종 전원 커스텀 비겹침 궤도 탑재, Ch.01 `FixedCenter` 2 / `ShiftOnShot` 4 / `PendulumOrbit` 4, Ch.02~10 `FullOrbit` 46 / `EllipticalOrbit` 44).
5. **HUD 및 도감 챕터·보스 UI 연동 (`HUDController`, `EncyclopediaPanelUI`, `EncyclopediaSlotUI`, `Patch2UIPackager`):**
   * 상단 HUD 별 소제목에 `적색왜성 · Ch.01 가까운 이웃` 형태로 소속 챕터를 표시하고, 보스 스테이지는 원형 배지 황금 강조 + `[BOSS]` 접두어로 구분한다.
   * 도감 Row 3 필터 바 우측의 `[전체 챕터 ▼]` 버튼 클릭 시 아래로 펼쳐지는 스크롤 드롭다운 팝업(`_chapterDropdownPanel`, 최대 높이 `520px`, 메뉴 `StarForger > Setup Chapter Dropdown UI`)을 표시한다. `[전체 챕터]` + `StageDatabase.chapters` 전체 항목과 챕터별 수집률(`X/10`, 10/10 완성 시 `★패시브` 강조)·선택 하이라이트를 캐시된 항목 풀(최초 1회 생성 후 재사용)로 렌더링하며, 바깥 영역 터치 차단(`_dropdownDismissBlocker`)·Back/ESC 우선 닫기·도감 닫기 연동과 6종 천체 유형 탭 × 챕터 필터 × `[발견한 별만 보기]` 3중 조합 Zero-GC 필터링을 제공한다. 상세 패널에는 `소속 구역 · 별자리` + `[BOSS]` 배지 + 3성 별점(`★ ★ ★`) + 한국어 대규모 거리(만/억 광년) 포맷을 표시한다.

---

## 9. 패치 3 & 3.5 아키텍처: 원형/타원 360° 공전 카메라, 측면 발사각 제한, 4대 특수 천체 기믹, 3성 마스터리 & 스킨 격납고
1. **2단 카메라 리그, `FullOrbit`/`EllipticalOrbit` 360° 공전 & 측면 발사각 제한 (`OrbitalCameraController`, `CameraViewportFitter`, `SlingshotController`, `StarfieldBackground`, `FloatingTextManager`, `FeedbackManager`):**
   * **계층 분리 및 타원 프레이밍 보정:** `CameraRig`(`OrbitalCameraController`, `[DefaultExecutionOrder(50)]`)가 `FullOrbit`·`EllipticalOrbit` 실시간 방사 벡터 `Atan2(centerToLaunch.x, -centerToLaunch.y)`에 맞춰 항성을 항상 발사대 수직 상단에 정렬하고, 타원 근일점/원일점 거리 변화에 따라 `_currentStarOffsetY`와 `CameraViewportFitter.SetDynamicWidthMultiplier`(`1.0 ~ 1.16x`)를 `SmoothDamp`로 보정해 HUD 잘림을 방지한다. 자식 `Main Camera`(`localPosition = Vector3.zero`)는 로컬 쉐이크(`Order 100`)만 담당한다.
   * **타원 궤도 케플러 변조 & 72세그먼트 닫힌 레일:** `SlingshotController`의 `EllipticalOrbit`는 장반경 `a <= 7.55`, 단반경 `b = a·sqrt(1-e²)`, 초점 오프셋 `c = a·e·0.54`(근일점 `>= 5.55` 행성 비침범, 원일점 `<= 9.1` 중력 영향권 유지), 장축 기울기 회전과 케플러 속도 보정 `Clamp(a / dist, 0.80, 1.25)`로 조준 중에도 연속 공전하며 72세그먼트 닫힌 타원 레일(`alpha 0.12`)을 렌더링한다.
   * **좌·우 측면 발사각 제한 SSOT & 부채꼴 가이드:** `SlingshotController.CalculateLaunchVelocity` 단일 메서드에서 실시간 `toStarDir` 기준 `32° ~ 105°` 측면 섹터로 방향만 클램핑(속력 보존, 중앙 `±3°` 히스테리시스)하여 `TrajectoryPredictor`와 `AsteroidSpawner`가 100% 동일한 탄도를 공유한다. 조준 중 Zero-GC 사전 할당 좌·우 부채꼴 `LineRenderer`(각 13포인트)를 표시하며, 중앙 금지 구역 진입 시 클램핑된 쪽 섹터를 웜 앰버/오렌지로 강조한다.
   * **카메라 기준 드래그 투영 & 정립 텍스트:** `SlingshotController.CalculateWorldPullVector`가 스크린 드래그 변위 `(dx, dy)`를 `_cameraTransform.right`/`_cameraTransform.up`으로 투영해 360° 어떤 회전각에서도 일관된 조작감을 유지하며, `FloatingTextManager`(`Order 60`)와 `StarfieldBackground`(`Order 70`)가 회전 정립 및 3단 패럴랙스 별빛을 처리한다.
2. **4대 특수 천체 기믹 단일 진실 공급원 (`Celestial/Gimmicks/` + `GravitySimulator` + `TrajectoryPredictor` + `AsteroidProjectile` + `StageLoader`):**
   * `StageLoader`는 고정 무게중심 앵커(`StageBarycenterAnchor`)를 중심으로 행성·발사대·카메라·기믹을 정렬하고, `gimmickTag`에 따라 4종 기믹(`ArcShieldGimmick`, `BinaryStarGimmick`, `BlackHoleGimmick`, `WormholeGimmick`, 모두 `[DefaultExecutionOrder(-45)]`) 중 해당 기믹만 활성화한다.
   * **`ArcShieldGimmick`:** `GetPredictedAngle(futureTime)` 및 `TryIntersectSegment`를 `GravitySimulator.SimulateTrajectoryClipped`와 `AsteroidProjectile.FixedUpdate`가 동일하게 호출해 미래 공전 각도에서 정확히 차단·절단한다.
   * **`BinaryStarGimmick`:** `GravitySource.SetPositionPredictor(IOrbitPositionPredictor)`로 주성과 동반성의 미래 좌표를 중력 적분과 충돌 절단에 모두 반영하며, 양쪽 별 모두 `OrbitalTrailEffect` 이중 꼬리를 표시하고 동반성 명중 시 `1.2x` 보너스 질량을 `TargetStar.AbsorbAsteroid`로 합산한다.
   * **`BlackHoleGimmick`:** 초강력 국지 중력(`56~70`)과 사건의 지평선(`r=0.36`) 소멸 절단을 적용하며, 외곽 스윙바이 링 통과 시 단번에 `+2` 배수 및 `1.15x` 가속을 부여한다.
   * **`WormholeGimmick`:** `TryTeleportSegment`와 `0.25초` 재진입 쿨타임을 런타임·예측선이 공유한다. `TrajectorySimulationResult`의 세그먼트 분할 인덱스(`SegmentCount`, `SegmentBreak0`, `SegmentBreak1`, 최대 2회 텔레포트)를 `TrajectoryPredictor`의 브랜치당 3개 사전 할당 `LineRenderer`로 그려 화면 횡단 직선 없이 Zero-GC로 시각화한다.
3. **3성 마스터리, 챕터 영구 패시브 & 운석 스킨 격납고 (`PlayerSaveData`, `UpgradeManager`, `GameManager`, `AsteroidSkinData`, `SkinShopPanelUI`, `Patch3SetupTool`):**
   * `StageProgressRecord.bestStars`(`0~3`, 구 세이브 클리어 기록 `0 → 1` 자동 마이그레이션)와 `unlockedSkinIds`/`equippedSkinId`를 로컬 JSON에 저장한다.
   * `UpgradeManager`는 10/10 완성 챕터의 영구 패시브(`TotalPassiveMassMultiplier`, `TotalPassiveSwingByBonus`, `TotalPassiveDustMultiplier`, `TotalPassiveSwingByRadiusMultiplier`, `TotalPassiveBonusAmmo`)를 합산해 `EffectiveMassPerProjectile`, `BonusAmmoCount`, `GravitySimulator.GlobalSwingByRadiusMultiplier`/`GlobalSwingByScoreBonus`, `GameManager` 보상에 실시간 반영한다.
   * `AsteroidSkinCatalog` 6종(`classic_rock` ~ `golden_nova`, 150성 무료 해금 포함)은 `AsteroidSpawner`가 발사 직전 Zero-GC 캐시 `Gradient`로 `AsteroidProjectile.ApplyVisualSkin`에 적용한다. 에디터 메뉴 `StarForger > Legacy > Patch 3 > Apply Patch 3 Setup & Wire Scene`(`Patch3SetupTool.cs`)으로 씬·기믹·스킨을 구축하고, `StarForger > Legacy > Patch 3 > Apply Patch 3.5 UI Fixes & Orbit Polish`(`Patch3PolishTool.cs`)로 결과 창 7단 비겹침·도감 슬롯 배지/중앙 3성 분리·상세 패널 6행 메타/22px 설명 여백·챕터 드롭다운 184px 비잘림 진행률·측면 발사각 및 타원 카메라 기본값을 원클릭 적용한다.

---

## 10. 코드베이스 리팩토링, Zero-GC 품질 보증 & 에디터 메뉴 체계
1. **Inspector 직렬화 보존 `partial class` 모듈화:** 씬·프리팹 컴포넌트 참조와 `[SerializeField]` 557개 전량을 100% 보존하기 위해 새 `MonoBehaviour`로 분리하지 않고 `partial class`로 책임을 분리했다.
   * **`SlingshotController` (4파일):** `SlingshotController.cs`(필드·입력·상태) / `.Ballistics.cs`(속도 곡선·측면 발사각 제한 SSOT) / `.Orbit.cs`(동적 발사대 5모드·타원 케플러 공전) / `.Visuals.cs`(장력 링·레일·부채꼴 가이드·장전 연출).
   * **`HUDController` (3파일):** `HUDController.cs`(필드·이벤트 바인딩·상단 헤더) / `.LobbyTransition.cs`(로비 크로스 페이드·드래그 가이드 동적 배치) / `.ModalsAndResults.cs`(승패 결과 패널·모달 상호 배타 오픈).
   * **`EncyclopediaPanelUI` (4파일):** `EncyclopediaPanelUI.cs`(필드·라이프사이클·수집 헤더) / `.Virtualization.cs`(21슬롯 고정 풀링·스크롤 재배치) / `.Filters.cs`(6종 탭·발견 필터·챕터 드롭다운) / `.DetailView.cs`(상세 메타·만/억 광년 포맷).
2. **도메인 리로드 대응 & 조건부 로깅 (`StarForgerLogger`):**
   * `AsteroidSkinCatalog` 캐시 `Gradient`와 `EncyclopediaSlotUI` 정적 `StringBuilder`에 `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]` 초기화를 추가해 Unity 6 Enter Play Mode(Domain Reload Off) 환경에서 정적 캐시 오염을 차단한다.
   * 런타임 정보 로그는 `StarForgerLogger.Log`(`#if UNITY_EDITOR` + `[Conditional("UNITY_EDITOR")]`)로 일원화해 릴리즈 빌드(Android/iOS)에서 로그 호출과 문자열 포맷 비용을 컴파일 타임에 완전 제거한다.
3. **에디터 메뉴 체계 정돈 (`Assets/_Project/Scripts/Editor/`):**
   * **주력 파이프라인:** `StarForger > Stage CSV Pipeline Window` (`StarStageCsvImporterWindow.cs`)
   * **상시 유틸리티 (`StarForger > Tools > ...`):** `Apply Korean TMP Font`, `Save Data > Reset Save Data / Add 1000 Test StarDust / Unlock All Encyclopedia Stars`
   * **일회성 마이그레이션·패치 도구 (`StarForger > Legacy > ...`):** `Generate Alpha 5 Stages`, `Fix & Wire Encyclopedia UI`, `Package Hyper-Casual UI`, `Patch 2 > ...`, `Patch 3 > ...`
