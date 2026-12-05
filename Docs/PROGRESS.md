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
| `Assets/_Project/Scripts/Gameplay/AsteroidProjectile.cs` | `StarForger.Gameplay` | `Rigidbody2D`(`gravityScale=0`, `Continuous`) 기반 발사체. `GravitySimulator` 연동 비행, `TargetStar` 흡수 및 `public ReleaseToPool()` 제공 |
| `Assets/_Project/Scripts/Celestial/TargetStar.cs` | `StarForger.Celestial` | 운석 흡수, 진행률 비례 성장 및 펀치 스케일 연출, `Configure(...)` 및 `ResetStar()` 제공 |
| `Assets/_Project/Scripts/Celestial/OrbitingPlanet.cs` | `StarForger.Celestial` | `FixedUpdate` 공전 이동, `GetPredictedPosition(timeOffset)` 예측 연동, `Configure(PlanetOrbitConfig)` 동적 초기화, 운석 차단 및 피격 반동(Punch Scale) |

### Phase 2 — Step 1: 확장 가능한 별 스테이지 데이터 구조 및 동적 스테이지 로더 (완료)
| 파일 경로 | 네임스페이스 | 핵심 역할 |
| :--- | :--- | :--- |
| `Assets/_Project/Scripts/Data/StarEvolutionTier.cs` | `StarForger.Data` | 8단계 천체 유형 열거형 (`Protostar` ~ `NeutronStar`) 정의 |
| `Assets/_Project/Scripts/Data/StarArchetypeData.cs` | `StarForger.Data` | 천체 유형별 공유 외형·기본 스케일 프리셋 ScriptableObject |
| `Assets/_Project/Scripts/Data/StarStageData.cs` | `StarForger.Data` | 실제 별 천문 메타데이터, 밸런스 데이터, `List<PlanetOrbitConfig>`를 보유한 직렬화 호환 스테이지 ScriptableObject |
| `Assets/_Project/Scripts/Data/StageDatabase.cs` | `StarForger.Data` | `List<StarStageData> stages` 순서 관리, `GetStage(int)` 범위 안전 조회 및 `TotalStages` 제공 |
| `Assets/_Project/Scripts/Core/StageLoader.cs` | `StarForger.Core` | `StageDatabase`와 `OrbitingPlanet` 프리팹 풀링을 이용해 `LoadStage(int)` 시 행성 활성화/비활성화, `TargetStar`/`GravitySource` 설정 및 `GameManager` 초기화 수행 |
| `Assets/_Project/Scripts/Editor/AlphaStageGenerator.cs` | `StarForger.Editor` | 메뉴 `StarForger > Generate Alpha 5 Stages`로 Archetype 에셋, 알파 실제 별 5종, `StageDatabase.asset` 일괄 생성 (`#if UNITY_EDITOR`) |

### Phase 3 — Step 1: 영구 업그레이드, StarDust 보상 루프, JSON 로컬 저장 및 업그레이드 UI (완료)
| 파일 경로 | 네임스페이스 | 핵심 역할 |
| :--- | :--- | :--- |
| `Assets/_Project/Scripts/Data/PlayerSaveData.cs` | `StarForger.Data` | 보유 재화(`starDust`), 해금 스테이지(`unlockedStageIndex`), 업그레이드 레벨(`massLevel`, `ammoLevel`, `multiShotLevel`), 스테이지 클리어 기록(`List<StageProgressRecord> stageRecords`) 직렬화 클래스 |
| `Assets/_Project/Scripts/Data/SaveSystem.cs` | `StarForger.Data` | `Application.persistentDataPath/starforger_save.json` 경로 `JsonUtility` 저장/로드/삭제 및 손상 시 기본값 복구 유틸리티 |
| `Assets/_Project/Scripts/Editor/SaveDataEditorTool.cs` | `StarForger.Editor` | 메뉴 `StarForger > Reset Save Data`, `Add 1000 Test StarDust`, `Unlock All Encyclopedia Stars` 에디터 도구 (`#if UNITY_EDITOR`, 플레이 중 실시간 반영 지원) |
| `Assets/_Project/Scripts/Core/UpgradeManager.cs` | `StarForger.Core` | `SaveSystem` 연동 재화 증감, 3종 업그레이드 구매, `RecordStageClear(stageIndex, stageNumber, usedAmmo)`, `GetStageRecord`, `GetUnlockedCount`, `UnlockAllStages` 및 `OnUpgradeDataChanged` 이벤트 제공 |
| `Assets/_Project/Scripts/Gameplay/AsteroidSpawner.cs` | `StarForger.Gameplay` | `UpgradeManager` 연동 멀티 샷 `N`발 풀 선할당(`ActiveProjectileCount == N` 보장) 후 중앙 대칭 각도 동시 발사 및 강화 질량 적용 |
| `Assets/_Project/Scripts/Gameplay/TrajectoryPredictor.cs` | `StarForger.Gameplay` | `Awake()`에서 최대 5개 `LineRenderer`·버퍼를 사전 할당해 멀티 샷 레벨에 맞춰 다중 중력 궤적을 GC 없이 동시 표시 |
| `Assets/_Project/Scripts/Core/GameManager.cs` | `StarForger.Core` | `BonusAmmoCount` 반영 탄약 설정, 판당 실제 발사 횟수(`_usedShotCount`) 추적, `StageClear` 시 `RecordStageClear` 호출, 모달 UI용 `SetGameplayInputLocked(bool)` 제어 |
| `Assets/_Project/Scripts/UI/UpgradePanelUI.cs` | `StarForger.UI` | 질량·보유량·멀티샷 3종 버튼의 레벨(`Lv.1`), 효과(`10 → 15`), 비용 및 버튼 활성화(`interactable`) 실시간 갱신 |
| `Assets/_Project/Scripts/UI/HUDController.cs` | `StarForger.UI` | 상단 보유 `StarDust` 상시 표시, 상단 `[도감]` 버튼 ↔ `EncyclopediaPanelUI` 연동, 결과 패널 내 획득 재화 및 `UpgradePanelUI` 연동 |

### Phase 3 — Step 2: 천체 도감 UI, 별 해금/최고 기록 저장 및 도감 스테이지 선택 플레이 (완료)
| 파일 경로 | 네임스페이스 | 핵심 역할 |
| :--- | :--- | :--- |
| `Assets/_Project/Scripts/UI/EncyclopediaSlotUI.cs` | `StarForger.UI` | 도감 그리드 개별 별 카드 UI. 정적 공유 `StringBuilder`와 Dirty-Check 캐시로 수백 개 슬롯 재오픈 시 TMP/레이아웃 재빌드를 최소화하며 해금/실루엣 전환 수행 |
| `Assets/_Project/Scripts/UI/EncyclopediaPanelUI.cs` | `StarForger.UI` | `StageDatabase` 기반 슬롯 1회 일괄 생성(레이아웃 일시 정지 최적화)·캐싱, O(1) 선택 하이라이트 및 인덱스 조회, 무할당 거리 포맷팅, **[이 별 도전하기]** 즉시 플레이 연동 |
| `Assets/_Project/Scripts/Editor/EncyclopediaUIFixer.cs` | `StarForger.Editor` | 메뉴 `StarForger > Fix & Wire Encyclopedia UI`로 `EncyclopediaSlotUI` 프리팹·`EncyclopediaPanel` 9:16 레이아웃·`ScrollRect`/`GridLayoutGroup` 및 Inspector 참조 일괄 교정 (`#if UNITY_EDITOR`) |
| `Assets/_Project/Scripts/Editor/TMPFontBatchApplier.cs` | `StarForger.Editor` | 메뉴 `StarForger > Apply Korean TMP Font` 에디터 윈도우로 열린 씬(비활성 포함), 프리팹, `TMP_Settings` 기본 폰트에 한글 `TMP_FontAsset` 일괄 적용 (`#if UNITY_EDITOR`) |

### 전체 코드베이스 정밀 감사 및 안정화 리팩토링 (Phase 1 ~ 3-2 완료)
* **상태 머신 & 경합 조건 제거:** `GameManager` 단일 발사 제어(`AsteroidSpawner.SetExternalLaunchControl` / `FireFromSlingshot`), `StageClear` 직후 `TargetStar.SetAbsorptionEnabled(false)` + `ClearActiveProjectiles()` 선행으로 멀티 샷 잔여 운석의 중복 흡수·지연 실패 판정 차단, `StageClear` 기록/보상 단일 디스크 저장 원자화, `SlingshotController` 무할당 UI 클릭 관통 방지 및 앱 포커스 상실 시 조준 자동 취소.
* **다중 중력 & 궤적 예측 100% 동기화:** `OrbitingPlanet`(`[DefaultExecutionOrder(-50)]`) ↔ `AsteroidProjectile`(`[DefaultExecutionOrder(10)]`) 실행 순서 고정, `GravitySimulator.RotateVector2` 단일화 및 `TrajectoryPredictor` ↔ `AsteroidSpawner.LaunchPosition` 기준점 동기화, `AsteroidProjectile` `NeverSleep` 및 `TrailRenderer` 풀 초기화 대비, `GravitySimulator` 파괴된 중력원 지연 정리.
* **모바일 GC 최적화 & 300+ 스테이지 확장성:** 핫 패스 `Transform` 캐싱(`GravitySource`, `OrbitingPlanet`, `TargetStar`, `AsteroidProjectile`, `SlingshotController`), `CameraViewportFitter` 런타임 해상도 변화 대응, `SaveSystem` `.tmp`/`.bak` 크래시 안전 저장 및 자동 복구, `PlayerSaveData` `saveVersion` 및 중복 레코드 병합, `StageDatabase`/`UpgradeManager`/`EncyclopediaPanelUI` O(1) 조회·O(1) 선택 하이라이트·슬롯 Dirty-Check 적용.

### Phase 3 — Step 3: 타격감(Shake·Hitstop·Hit Flash), 풀링 파티클 VFX 및 사운드 시스템 (완료)
| 파일 경로 | 네임스페이스 | 핵심 역할 |
| :--- | :--- | :--- |
| `Assets/_Project/Scripts/Gameplay/PooledVFX.cs` | `StarForger.Gameplay` | `ParticleSystemStopAction.Callback` 기반 자동 풀 반환(`_isReleased` 이중 반환 방지), 천체 색상·스케일 즉시 반영 파티클 컴포넌트 |
| `Assets/_Project/Scripts/Core/VFXManager.cs` | `StarForger.Core` | `ObjectPool<PooledVFX>` 기반 별 흡수(배수 스케일 증폭)·스윙바이 스파크·행성 파편·별 진화 초신성 VFX 풀링 및 이벤트 연동 |
| `Assets/_Project/Scripts/Core/FeedbackManager.cs` | `StarForger.Core` | 카메라 `orthographicSize` 비간섭 로컬 오프셋 쉐이크(발사·스윙바이·행성·별 흡수·콤보 가중·클리어) 및 `WaitForSecondsRealtime` 캐싱 히트스톱 전담 제어 |
| `Assets/_Project/Scripts/Audio/AudioManager.cs` | `StarForger.Audio` | BGM 단일 채널 + 다중 SFX 순환 채널 풀, 랜덤 피치·진행률/콤보 피치 상승, 스윙바이 클립 지원, 무클립 안전 처리, `ToggleMute` + `PlayerPrefs` 저장 지원 |
| `Assets/_Project/Scripts/Celestial/TargetStar.cs` *(확장)* | `StarForger.Celestial` | 배수 흡수 `AbsorbAsteroid(baseMass, hitPos, multiplier=1)`, `OnStarImpact(Vector2, Color, int)` / `OnStarScoreAbsorbed(Vector2, float, int)` 및 `0.08초` 무할당 흰색 Hit Flash |
| `Assets/_Project/Scripts/Celestial/OrbitingPlanet.cs` *(확장)* | `StarForger.Celestial` | 스윙바이 감지 반경(`_swingByRadius`, 자동 `2.6x`), `OnPlanetImpact(Vector2, Color)`, `OnSwingByPulse(Vector2, int)`, `OnVisualConfigChanged` 제공 |
| `Assets/_Project/Scripts/Gameplay/AsteroidProjectile.cs` *(확장)* | `StarForger.Gameplay` | Zero-GC `List<int> _grazedPlanetIds` 스윙바이 감지·속도 부스트(`1.08x`)·황금/청백색 고에너지 트레일 전환·`OnSwingByTriggered` 발행 및 배수 점수 전달 |

### Phase 3 — Step 4: 스윙바이(Swing-by) UX 고도화, 중력장 시각화, 궤적 페이드아웃 및 플로팅 텍스트 (완료)
| 파일 경로 | 네임스페이스 | 핵심 역할 |
| :--- | :--- | :--- |
| `Assets/_Project/Scripts/Celestial/GravityWellVisualizer.cs` | `StarForger.Celestial` | `OrbitingPlanet` 부착용 48세그먼트 로컬 `LineRenderer` 원형 중력장 링(`Awake` 1회 생성, 반투명 `alpha=0.25`), 스윙바이 발동 시 밝기·두께 펄스 피드백 |
| `Assets/_Project/Scripts/UI/FloatingTextManager.cs` | `StarForger.UI` | `ObjectPool<TMP_Text>` 기반 월드 스페이스 플로팅 텍스트 (`SWING-BY x2!`, `+10`, `x2! +20`) 무할당 팝인·상승·페이드아웃 연출 |
| `Assets/_Project/Scripts/Gameplay/TrajectoryPredictor.cs` *(확장)* | `StarForger.Gameplay` | 다중 예측선에 시작 `0.9` → `55%` → `75%` 이후 완전 투명 페이드아웃 `Gradient` 자동 적용 |
| `Assets/_Project/Scripts/Editor/AlphaStageGenerator.cs` *(리밸런싱)* | `StarForger.Editor` | Stage 1~5 공전 행성을 저궤도(`1.45f ~ 2.10f`)로 좁히고 행성 중력(`7.5f ~ 12.5f`)을 상향해 커브 샷 및 스윙바이 적극 유도 |

### Phase 3 — Step 5: 하이퍼캐주얼 UI/UX 플로우(심리스 로비·아이콘 HUD·도파민 결과·설정/햅틱) (완료)
| 파일 경로 | 네임스페이스 | 핵심 역할 |
| :--- | :--- | :--- |
| `Assets/_Project/Scripts/Core/GameManager.cs` *(확장)* | `StarForger.Core` | `GameState.Lobby` 추가, `SlingshotController.OnAimStarted` 구독으로 드래그 유지 심리스 `Lobby → Playing` 전이, 로비 중 탄약 업그레이드 실시간 반영 |
| `Assets/_Project/Scripts/Gameplay/SlingshotController.cs` *(확장)* | `StarForger.Gameplay` | 최대 장력 도달 시 1회 발행되는 `OnMaxTensionReached` 이벤트(90% 히스테리시스 재무장) 추가 |
| `Assets/_Project/Scripts/Core/FeedbackManager.cs` *(확장)* | `StarForger.Core` | `HapticStrength`(`Light`/`Medium`/`Heavy`), `ToggleHaptic` + `PlayerPrefs` 저장, Android JNI `VibrationEffect` 캐싱 햅틱 제어 및 최대 장력·스윙바이·흡수·클리어 연동 |
| `Assets/_Project/Scripts/Celestial/StarProgressRing.cs` | `StarForger.Celestial` | `TargetStar` 자식 원형 에너지 링 게이지(`LineRenderer` 64세그먼트 사전 할당, 12시 시계방향 채움, `85%` 이상 맥동 연출) |
| `Assets/_Project/Scripts/UI/AmmoIconBarUI.cs` | `StarForger.UI` | 하단 가로 운석 아이콘 바 (`Awake` 15슬롯 사전 풀링, 소모 시 축소·페이드아웃 후 비활성화, Zero-GC) |
| `Assets/_Project/Scripts/UI/ResultPanelUI.cs` | `StarForger.UI` | 클리어 뷰(`STAGE X`, `EVOLVED!`, `0.6초` 보상 카운팅, 대형 초록 `[NEXT]`) 및 실패 뷰(`진화 XX% 달성!`, 애니메이션 게이지, 인라인 업그레이드, `[RETRY]`) 전담 UI |
| `Assets/_Project/Scripts/UI/SettingsPanelUI.cs` | `StarForger.UI` | 사운드·진동 토글, 2회 클릭 확인 세이브 초기화, 닫기(`[X]`) 및 모달 입력 잠금 컨트롤러 |
| `Assets/_Project/Scripts/UI/HUDController.cs` *(확장)* | `StarForger.UI` | 심리스 로비 `0.2초` 페이드/슬라이드 아웃, 드래그 가이드 바운싱, Helix Jump 상단 스테이지 배지, 도감/설정 모달 상호 배타 전환 및 `ResultPanelUI` 위임 |
| `Assets/_Project/Scripts/Editor/HyperCasualUIPackager.cs` | `StarForger.Editor` | 메뉴 `StarForger > Package Hyper-Casual UI`로 9:16 하이퍼캐주얼 UI 전체 계층·`SafeAreaRoot`/`SafeAreaFitter`·`StarProgressRing`·`SerializedObject` 참조 자동 구성 (`#if UNITY_EDITOR`) |

### Phase 3 — Step 6: 카메라 줌아웃 공간 스케일 재설계, 비겹침 공전 궤도 밸런싱 & 모바일 Safe Area 보정 (완료)
| 파일 경로 | 네임스페이스 | 핵심 역할 |
| :--- | :--- | :--- |
| `Assets/_Project/Scripts/UI/SafeAreaFitter.cs` | `StarForger.UI` | `Screen.safeArea`·해상도·방향 변경 시에만 `RectTransform` 앵커를 보정하는 Zero-GC 모바일 안전 영역 컴포넌트 |
| `Assets/_Project/Scripts/Core/CameraViewportFitter.cs` *(리밸런싱)* | `StarForger.Core` | 기준 가로 월드 폭 `_targetWorldWidth`를 `6f → 10f`로 확장해 깊은 우주 시야 확보 |
| `Assets/_Project/Scripts/UI/FloatingTextManager.cs` *(리밸런싱)* | `StarForger.UI` | 줌아웃 화각에 맞춰 월드 플로팅 텍스트 기본 크기(`3.8 → 5.2`) 및 상승 거리(`0.75 → 1.1`) 보정 |

### 패치 1 — 코어 물리·손맛·밸런스 대수술 (완료)
| 파일 경로 | 네임스페이스 | 핵심 역할 |
| :--- | :--- | :--- |
| `Assets/_Project/Scripts/Core/GravitySimulator.cs` & `TargetStar.cs` | `StarForger.Core` / `Celestial` | 단일 진실 공급원 `IntegrateVelocity`(중력 + 접선 에너지 감쇠 `0.68/s`, 코로나 항력 최대 `1.8x`, 고속 보존 `0.36x`) 및 `SimulateTrajectoryClipped`(선분-원 천체 충돌 절단·호 길이 제한·비충돌 스윙바이 예고) 구현 |
| `Assets/_Project/Scripts/Gameplay/AsteroidProjectile.cs` | `StarForger.Gameplay` | `linearDamping = 0f` 강제 유지 및 `GravitySimulator.IntegrateVelocity` 단일 호출로 예측선과 오차 0 동기화 |
| `Assets/_Project/Scripts/Core/UpgradeManager.cs` / `AsteroidSpawner.cs` / `UpgradePanelUI.cs` | `StarForger.Core` / `Gameplay` / `UI` | 멀티샷 발당 질량 배율 감쇠(`1.00 / 0.65 / 0.52 / 0.44 / 0.38`, `EffectiveMassPerProjectile`), 점진적 확산 각도(`8° ~ 11°`) 및 UI 발당 배율(%) 표기 적용 |
| `Assets/_Project/Scripts/Gameplay/TrajectoryPredictor.cs` | `StarForger.Gameplay` | 천체 표면 즉시 절단, 최대 호 길이 `8.0` 절단 + 끝단 30%(`0.70→1.00`) 페이드아웃, 사전 할당 Gradient 교체 기반 Zero-GC 황금빛 스윙바이 예고 컬러링 구현 |
| `Assets/_Project/Scripts/Celestial/OrbitingPlanet.cs` & `GravityWellVisualizer.cs` | `StarForger.Celestial` | 행성 파괴 히트박스 `85%` 관대화(`_hitboxRadiusRatio = 0.85f`), 스윙바이 반경 시각 반지름 `3.3배` 확장 및 슬림 오라(`alpha 0.21`, 두께 `0.022`) 조정 |
| `Assets/_Project/Scripts/Gameplay/SlingshotController.cs` / `StarStageData.cs` / `StageLoader.cs` / `GameManager.cs` | `StarForger.Gameplay` / `Data` / `Core` | 비선형 저에너지 발사 커브, 연타 방지 장전 쿨타임(`0.65s` + `0→1` 스케일/플래시 연출), 동적 발사대 3모드(`FixedCenter` / `ShiftOnShot` / `PendulumOrbit`) 구현 |
| `Assets/_Project/Scripts/Editor/AlphaStageGenerator.cs` *(패치 1 리밸런싱)* | `StarForger.Editor` | Stage 1~5 공전 각속도 `1.9~2.0배` 상향(`64~135°/s`, 교차 공전), `3.3x` 스윙바이 비겹침 궤도(`ΔR 1.25~1.35`) 및 스테이지별 동적 발사대 모드 배정 |

### 패치 1.5 — 공전 궤도 트레일 + 동적 발사대 UX 개선 + 발사 힘 세분화 (완료)
| 파일 경로 | 네임스페이스 | 핵심 역할 |
| :--- | :--- | :--- |
| `Assets/_Project/Scripts/Celestial/OrbitalTrailEffect.cs` | `StarForger.Celestial` | 쌍성계 등 모든 공전 천체에 독립 부착 가능한 범용 `TrailRenderer` 궤도 잔상 (`110°` 각속도 비례 유지 시간 `0.45~3.2s`, 스케일 `25%` 시작 폭, `0.28→0` 알파, `ClearTrail()` 직선 잔상 차단) |
| `Assets/_Project/Scripts/Celestial/OrbitingPlanet.cs` *(확장)* | `StarForger.Celestial` | `OrbitalTrailEffect` 자동 탐색/1회 자식 생성, `Configure`/`ResetOrbit`/`OnEnable` 시 위치 배치 직후 `ClearTrail()` 호출 보장 |
| `Assets/_Project/Scripts/Gameplay/SlingshotController.cs` *(UX·커브 고도화)* | `StarForger.Gameplay` | 단일 진실 공급원 `CalculateLaunchVelocity` 도입, 최대 속도 `-27.4%` 하향(`18.7 → 13.57 u/s`), 드래그 범위 `+35.3%` 확장(`3.4 → 4.6`), 장력 링 색상 피드백(`하늘→노랑→주황/빨강`), 동적 발사대 시선 유도(하단 레일 `alpha 0.15`·SmoothStep `0.62s` 슬라이드·도착 예고 링·이동 트레일·도착 핑), `PendulumOrbit` 속도 완화(`0.85 → 0.48 rad/s`) 및 조준 중 완전 정지(`0.0x`) |
| `Assets/_Project/Scripts/Core/GravitySimulator.cs` *(보조 보정)* | `StarForger.Core` | 하향된 최대 발사 속도(`13.57 u/s`)에 맞춰 고속 접선 감쇠 보존 구간을 `7.5 ~ 14.0 u/s`로 동기화 |

### 패치 2 — 모바일 UX 고도화 · 대규모 도감 가상화 · 첫 로딩 화면 · 플랫폼 규격 종료 & 실기기 UI 겹침 보정 *(완료)*
| 파일 경로 | 네임스페이스 | 핵심 역할 |
| :--- | :--- | :--- |
| `Assets/_Project/Scripts/Data/PlayerSaveData.cs` & `Core/UpgradeManager.cs` | `StarForger.Data` / `Core` | `hasUnseenEncyclopediaStar` 신규 해금 알림 플래그 추가, 최초 클리어 시 점등·`MarkEncyclopediaSeen()` 해제 및 백그라운드용 `SaveImmediate()` 추가 |
| `Assets/_Project/Scripts/UI/SafeAreaFitter.cs` *(보강)* | `StarForger.UI` | 반투명 3버튼 내비게이션 바(`safeArea.yMin == 0`) 방어용 최소 하단 안전 패딩(`_minBottomPaddingPx = 48f`) 및 `OnSafeAreaApplied` 이벤트 추가 |
| `Assets/_Project/Scripts/UI/HUDController.cs` *(확장)* | `StarForger.UI` | 로비 엄지 영역 도감 카드·Red Dot 연동, `Lobby`/`Playing` 간 `StageInfoGroup`·`AmmoIconBar` 크로스 페이드 분리, `LaunchOrigin` 월드 좌표 기반 `DragGuide` 자동 배치(`+82px`, 도감 최소 `36px` 간격) |
| `Assets/_Project/Scripts/UI/EncyclopediaPanelUI.cs` *(전면 가상화)* | `StarForger.UI` | 6종 천체 카테고리 탭, `[발견한 별만 보기]` 필터, 빈 상태 안내, 고정 21슬롯(`3×7`) Zero-GC 가상화 스크롤 및 좁고 긴 해상도(S25 Ultra 등) 자동 셀 폭 적응 |
| `Assets/_Project/Scripts/UI/SplashLoadingUI.cs` | `StarForger.UI` | 깊은 우주(`#0A0E1A`) 최상위 부트 로딩 오버레이 (회전 별 엠블럼, `0→100%` `1.0s` 진행 바 + 3단계 상태 문구, `0.35s` 페이드 아웃, `_skipInEditor` 지원) |
| `Assets/_Project/Scripts/UI/ExitConfirmPanelUI.cs` & `Core/AppLifecycleManager.cs` | `StarForger.UI` / `Core` | Android/iOS 공통 백그라운드·종료 자동 저장, New Input System(`Keyboard.current.escapeKey`) 기반 Android 뒤로가기 우선순위 스택 & 종료 확인 모달 (`#if UNITY_IOS` 완전 비활성화 준수) |
| `Assets/_Project/Scripts/Editor/Patch2UIPackager.cs` | `StarForger.Editor` | 메뉴 `StarForger > Apply Patch 2 UI (...)` 및 `StarForger > Fix Patch 2 UI Overlap & Margins`로 실기기 비겹침 여백·로비/인게임 분리·불투명 5단 도감·스플래시/종료 모달 일괄 교정 (`#if UNITY_EDITOR`) |

### 패치 3-1 — 3단계 우주 계층 · 다중 챕터 CSV 파이프라인 · 10개 챕터 100개 실제 천체 구축 *(완료)*
| 파일 경로 | 네임스페이스 | 핵심 역할 |
| :--- | :--- | :--- |
| `Assets/_Project/Scripts/Data/StarChapterData.cs` | `StarForger.Data` | 챕터 메타데이터 직렬화 클래스 (`chapterId`, `chapterNumber`, `regionName`, `chapterName`, `chapterSubtitle`, `themeColor`, `startStageNumber`~`endStageNumber`, `passiveRewardTag`) |
| `Assets/_Project/Scripts/Data/StarStageData.cs` & `StageDatabase.cs` *(확장)* | `StarForger.Data` | `chapterId`/`regionName`/`constellationName`/`isBossStage` 및 패치 3 예약 필드(`parShots`, `gimmickTag`) 추가, `StageDatabase.chapters` + O(1)/Zero-GC 조회(`GetChapterById`, `GetChapterForStage`, `GetStageIndicesInChapter`) 구현 |
| `Assets/_Project/Scripts/Core/UpgradeManager.cs` *(확장)* | `StarForger.Core` | 패치 3 챕터 보상용 Zero-GC 수집률 조회 `GetChapterClearProgress(chapterId, out cleared, out total)` 추가 |
| `Assets/_Project/Scripts/Editor/CsvParser.cs` | `StarForger.Editor` | 쉼표·따옴표·줄바꿈 포함 한글 셀을 지원하는 RFC-4180 상태 머신 CSV 파서(헤더 기반 컬럼 매핑, UTF-8 BOM 대응 읽기/쓰기) (`#if UNITY_EDITOR`) |
| `Assets/_Project/Scripts/Editor/StageBalanceGenerator.cs` *(100~500+ 리밸런싱)* | `StarForger.Editor` | `stageNumber * 7919` 시드 기반 100~500+ 점근선 S-커브+로그 상한(`1480`/`1650`), `parShots` 자동 계산, `UpgradeManager` 최대 강화 클리어 가능성 검증, 인접 간격 `>= 1.24f` 비겹침 공전 궤도 및 `customPlanets` 파서 (`#if UNITY_EDITOR`) |
| `Assets/_Project/Scripts/Editor/StarStageCsvImporterWindow.cs` *(다중 CSV 업그레이드)* | `StarForger.Editor` | 메뉴 `StarForger > Stage CSV Pipeline Window` — `Chapters/` 폴더 다중 CSV 병합 임포트 기본 지원, 다중 파일 연속성·밸런스 Dry Run, `StageDatabase.chapters` 자동 집계, 기존 GUID 보존 Upsert, 18컬럼 UTF-8 BOM Export (`#if UNITY_EDITOR`) |
| `Assets/_Project/Scripts/UI/HUDController.cs` / `EncyclopediaPanelUI.cs` / `EncyclopediaSlotUI.cs` / `Editor/Patch2UIPackager.cs` *(챕터·보스 UI 연동)* | `StarForger.UI` / `Editor` | 상단 HUD 소제목 챕터 표기(`적색왜성 · Ch.01 가까운 이웃`) + 보스 황금 배지/`[BOSS]`, 도감 Row 3 챕터 필터 + 상세 `소속 구역·별자리`/`[BOSS]` 배지 + 만/억 광년 포맷 |
| `Assets/_Project/Data/CSV/Chapters/Ch01_*.csv` ~ `Ch10_*.csv` | *(데이터)* | 실제 천문학 검증 천체 **100개(10개 챕터, UTF-8 BOM)** — 왜성 13 / 주계열성 32 / 거성 16 / 초거성 24 / 특이천체 15, 보스 10종 커스텀 궤도 및 패치 3 기믹 태깅(`BinaryStar`/`ArcShield`/`BlackHole`/`Wormhole`) 완료 |

### 패치 3-1.5 — 천체 도감 챕터 드롭다운 팝업 & 동적 발사대(랜덤 이동·실시간 조준) 고도화 *(완료)*
| 파일 경로 | 네임스페이스 | 핵심 역할 |
| :--- | :--- | :--- |
| `Assets/_Project/Scripts/UI/EncyclopediaPanelUI.cs` & `Core/AppLifecycleManager.cs` | `StarForger.UI` / `Core` | 도감 Row 3 `[전체 챕터 ▼]` 클릭 시 아래로 펼쳐지는 최대 `520px` 스크롤 드롭다운 팝업(`_chapterDropdownPanel`), `[전체 챕터]` + 전 챕터 수집률(`X/10`) 캐시 풀 재사용, 선택 하이라이트, 투명 바깥 터치 닫기(`_dropdownDismissBlocker`), Back/ESC 우선 닫기(`드롭다운 → 도감`) 및 도감 닫기 시 자동 정리 |
| `Assets/_Project/Scripts/Gameplay/SlingshotController.cs` & `MainGame.unity` | `StarForger.Gameplay` | `ShiftOnShot` 최소 각도 변화량(`_minShiftAngleDelta = arcHalfAngle * 0.75f`, 10회 Zero-GC 랜덤 샘플링 + 반대 구간 폴백) 보장 랜덤 이동으로 좌/중앙/우 고른 배치 구현; `PendulumOrbit` `_continuePendulumWhileAiming = true`(`_pendulumAimSpeedMultiplier = 1f`)로 조준 중 연속 왕복 이동 + 순수 스크린 좌표 델타 당김 벡터 계산 + 매 프레임 `OnAimUpdated`로 `TrajectoryPredictor`·`AsteroidSpawner` 실시간 동기화 |
| `Assets/_Project/Scripts/Editor/Patch2UIPackager.cs` *(확장)* | `StarForger.Editor` | 원클릭 메뉴 `StarForger > Setup Chapter Dropdown UI` 추가 — `ChapterDropdownDismissBlocker`·`ChapterDropdownPanel`(`ScrollRect`/`Viewport`/`Content`/`ChapterDropdownItemTemplate`) 계층 생성, 한글 TMP 폰트 및 5개 `[SerializeField]` 자동 연결, `SlingshotController` 실시간 진자 옵션 동기화 (`#if UNITY_EDITOR`) |

### 패치 3 — 360° 공전 카메라 · 4대 특수 천체 기믹 · 3성 마스터리 & 패시브 · 운석 스킨 격납고 *(완료)*
| 파일 경로 | 네임스페이스 | 핵심 역할 |
| :--- | :--- | :--- |
| `Assets/_Project/Scripts/Core/OrbitalCameraController.cs` & `Visuals/StarfieldBackground.cs` | `StarForger.Core` / `Visuals` | `CameraRig` 2단 계층(`Main Camera` 로컬 쉐이크 분리) 360° 공전 카메라 + 105개 3단 깊이(`0.15/0.35/0.60`) 프로시저럴 도트 패럴랙스 우주 별빛 배경 |
| `Assets/_Project/Scripts/Gameplay/SlingshotController.cs` / `UI/FloatingTextManager.cs` / `Core/FeedbackManager.cs` | `StarForger.Gameplay` / `UI` / `Core` | `FullOrbit` 360° 공전 발사대(`14~20°/초`, 72세그먼트 원형 레일 `alpha 0.12`, 조준 중 연속 공전), 카메라 `right/up` 기준 드래그 투영, 플로팅 텍스트 카메라 회전 정립, `CameraRig` 하 `localPosition = Vector3.zero` 쉐이크 보정 |
| `Assets/_Project/Scripts/Celestial/Gimmicks/ArcShieldGimmick.cs` / `BinaryStarGimmick.cs` / `BlackHoleGimmick.cs` / `WormholeGimmick.cs` / `GimmickVisualUtility.cs` | `StarForger.Celestial.Gimmicks` | 4대 특수 천체 기믹 구현 (`ArcShield` 미래 각도 호 차단, `BinaryStar` 이중 공전·이중 `OrbitalTrailEffect`·동반성 `1.2x` 합산, `BlackHole` 초강력 중력·사건의 지평선·`+2` 배수/`1.15x` 스윙바이, `Wormhole` 양방향 포털·`0.25s` 쿨타임) |
| `Assets/_Project/Scripts/Core/GravitySimulator.cs` / `Celestial/GravitySource.cs` / `Gameplay/AsteroidProjectile.cs` / `Gameplay/TrajectoryPredictor.cs` / `Core/StageLoader.cs` | `StarForger.Core` / `Celestial` / `Gameplay` | `IOrbitPositionPredictor` 확장, 4대 기믹 단일 진실 공급원 통합, 웜홀 세그먼트 분리 예측(브랜치당 3 `LineRenderer`, 최대 2회 텔레포트, Zero-GC), 고정 무게중심 앵커 기반 `StageLoader` 기믹 스위칭 + VFX/Feedback/Audio 이벤트 연동 |
| `Assets/_Project/Scripts/Data/PlayerSaveData.cs` / `Data/AsteroidSkinData.cs` / `Core/UpgradeManager.cs` / `Core/GameManager.cs` | `StarForger.Data` / `Core` | 3성 마스터리(`bestStars`, 구 세이브 자동 마이그레이션, 최초 달성 마스터리 보너스 `StarDust`), 10개 챕터 완성 영구 패시브 합산 반영, 6종 운석 스킨 프리셋(`classic_rock` ~ `golden_nova`) 해금/장착 및 `AsteroidSpawner` 자동 적용 |
| `Assets/_Project/Scripts/UI/SkinShopPanelUI.cs` / `ResultPanelUI.cs` / `EncyclopediaSlotUI.cs` / `EncyclopediaPanelUI.cs` / `HUDController.cs` / `Core/AppLifecycleManager.cs` | `StarForger.UI` / `Core` | 로비 우측 하단 `[운석 스킨]` 대칭 버튼 + 2열 6종 스킨 격납고 모달, 결과/도감 3성 별점(`★ ★ ★`)·패시브 활성 배너 표시, `AppLifecycleManager` Back 스택 등록 |
| `Assets/_Project/Scripts/Editor/Patch3SetupTool.cs` / `StageBalanceGenerator.cs` / `StarStageCsvImporterWindow.cs` / `Data/CSV/Chapters/Ch05~Ch10` | `StarForger.Editor` / *(데이터)* | Ch.05~10 후반 18개 스테이지 `FullOrbit` 배치, Dry Run 분포 리포트 확장, 원클릭 메뉴 `StarForger > Apply Patch 3 Setup & Wire Scene` 구축 (`#if UNITY_EDITOR`) |

### 패치 3.5 — UI 겹침·가독성 일괄 교정 · 타원 궤도(`EllipticalOrbit`) 주력화 · 좌·우 측면 발사각 제한 *(완료)*
| 파일 경로 | 네임스페이스 | 핵심 역할 |
| :--- | :--- | :--- |
| `Assets/_Project/Scripts/UI/EncyclopediaSlotUI.cs` / `EncyclopediaPanelUI.cs` / `Editor/Patch2UIPackager.cs` | `StarForger.UI` / `Editor` | 슬롯 우측 상단 `[최소 X발]` 배지 단일화 + 아이콘↔이름 중앙 `★ ★ ★` 분리, 도감 상세 중복 최소발사 줄 제거 + 6행 여유 행간·22px 설명 여백, 챕터 드롭다운 우측 `10/10 ★` 184px 비잘림 확장 |
| `Assets/_Project/Scripts/Data/StarStageData.cs` / `Core/CameraViewportFitter.cs` / `Core/OrbitalCameraController.cs` / `Core/StageLoader.cs` | `StarForger.Data` / `Core` | `LaunchOriginMode.EllipticalOrbit` + `launchOrbitSpeedDeg`/`launchOrbitEccentricity`/`launchOrbitTiltDeg` 추가, 타원 근일점/원일점 `SmoothDamp` 오프셋·미세 줌아웃(`1.0~1.16x`) 보정 및 스테이지 로드 연동 |
| `Assets/_Project/Scripts/Gameplay/SlingshotController.cs` | `StarForger.Gameplay` | 케플러 속도 변조(`0.80x~1.25x`) 타원 궤도 이동·72세그먼트 닫힌 타원 레일(`alpha 0.12`), SSOT `CalculateLaunchVelocity` 측면 발사각 제한(`32°~105°`, `±3°` 히스테리시스, 속력 보존) 및 Zero-GC 좌·우 허용 부채꼴 가이드(금지 구역 진입 시 앰버 강조) 구현 |
| `Assets/_Project/Scripts/Editor/StageBalanceGenerator.cs` / `StarStageCsvImporterWindow.cs` / `Data/CSV/Chapters/Ch01~Ch10` | `StarForger.Editor` / *(데이터)* | 20컬럼 CSV 스키마(`launchOrbitSpeedDeg` 음수 시계 방향 지원 + `launchOrbitEccentricity`), Ch.01 입문(`FixedCenter` 2 / `ShiftOnShot` 4 / `PendulumOrbit` 4) 및 Ch.02~10 360° 공전 주력화(`FullOrbit` 46 / `EllipticalOrbit` 44) 반영 |
| `Assets/_Project/Scripts/Editor/Patch3PolishTool.cs` & `Patch3SetupTool.cs` | `StarForger.Editor` | 원클릭 메뉴 `StarForger > Legacy > Patch 3 > Apply Patch 3.5 UI Fixes & Orbit Polish` 신설 — 클리어 7단 비겹침, `EncyclopediaSlotUI.prefab` 중앙 3성, 도감 상세·드롭다운 폭, 측면 발사각·타원 카메라 기본값 일괄 교정 (`#if UNITY_EDITOR`) |

### 전체 코드베이스 전수 감사 및 전면 리팩토링 *(완료)*
| 파일 경로 | 네임스페이스 | 핵심 역할 |
| :--- | :--- | :--- |
| `Assets/_Project/Scripts/Core/GravitySimulator.cs` & `Gameplay/AsteroidProjectile.cs` & `Celestial/Gimmicks/WormholeGimmick.cs` / `BlackHoleGimmick.cs` / `ArcShieldGimmick.cs` | `StarForger.Core` / `Gameplay` / `Celestial.Gimmicks` | 스윙바이 선분 판정 SSOT(`TryEvaluateSwingByZone`) 통합으로 고속 터널링·예측 오차 제거, 중복 `TryIntersectCircle` 제거, 기믹 코어 `Transform` 캐싱 및 `LineRenderer.positionCount` 불필요 재할당 차단 |
| `Assets/_Project/Scripts/Gameplay/SlingshotController.cs` (+ `.Ballistics.cs`, `.Orbit.cs`, `.Visuals.cs`) | `StarForger.Gameplay` | `[SerializeField]` 100% 보존 4파일 `partial class` 모듈화, `CancelAimIfActive()` 추가, `GravitySimulator.RotateVector2` 공용화, 미사용 상태 변수 정리 |
| `Assets/_Project/Scripts/Core/GameManager.cs` & `AppLifecycleManager.cs` & `StarForgerLogger.cs` & `UI/SettingsPanelUI.cs` / `SkinShopPanelUI.cs` / `SplashLoadingUI.cs` / `ExitConfirmPanelUI.cs` | `StarForger.Core` / `UI` | 키 기반 다중 팝업 입력 잠금(`HashSet<string>` 토큰, 전 모달 `OnDisable` 잠금 해제 및 `Time.timeScale`/`CancelAimIfActive` 안전 복구), `[Conditional("UNITY_EDITOR")]` 로거 도입, iOS 빌드 0경고 정리 |
| `Assets/_Project/Scripts/Core/FeedbackManager.cs` / `VFXManager.cs` / `UI/FloatingTextManager.cs` / `Audio/AudioManager.cs` / `Data/AsteroidSkinData.cs` / `UI/EncyclopediaSlotUI.cs` | `StarForger.Core` / `UI` / `Audio` / `Data` | `FeedbackManager` 히트스톱 코루틴 제거(Zero-GC 실시간 타이머)·`OnApplicationPause` 복구·Android JNI `.Dispose()`, `VFXManager` 스테이지 전환/`OnDisable` 풀 회수, `FloatingTextManager` `_rentedTexts` 이중 반환 방지, `AudioManager` 버튼 리스너 `OnDisable`/`OnEnable` 대칭화, Domain Reload `SubsystemRegistration` 정적 캐시 초기화 |
| `Assets/_Project/Scripts/Core/StageLoader.cs` & `UI/HUDController.cs` (+ `.LobbyTransition.cs`, `.ModalsAndResults.cs`) & `UI/EncyclopediaPanelUI.cs` (+ `.Virtualization.cs`, `.Filters.cs`, `.DetailView.cs`) | `StarForger.Core` / `UI` | `StageLoader` 발사대·카메라 단계 추출 및 `OnDestroy` 정리, `HUDController`(3파일)·`EncyclopediaPanelUI`(4파일) `partial class` 분리, `HUDController` 중복 전역 잠금 해제 제거 및 `"Encyclopedia"` 키 잠금 통일 |
| `Assets/_Project/Scripts/Editor/*.cs` | `StarForger.Editor` | 에디터 메뉴 체계 정돈: `StarForger > Stage CSV Pipeline Window`(주력), `StarForger > Tools > ...`(폰트/세이브), `StarForger > Legacy > ...`(일회성 패치·마이그레이션 도구 분리) |

---

## 2. 로컬 저장 파일 구조 및 `MainGame` 씬 구성

### 로컬 세이브 파일 구조 (`starforger_save.json`)
* **저장 경로:** `Application.persistentDataPath/starforger_save.json`
```json
{
  "saveVersion": 1,
  "starDust": 0,
  "unlockedStageIndex": 0,
  "massLevel": 1,
  "ammoLevel": 1,
  "multiShotLevel": 1,
  "stageRecords": [
    {
      "stageNumber": 1,
      "isCleared": true,
      "bestUsedAmmo": 4,
      "clearCount": 1
    }
  ]
}
```

### `MainGame.unity` 씬 하이어라키 및 컴포넌트 참조 연결 표
| Hierarchy 경로 | 주요 컴포넌트 | Inspector 설정 및 참조 연결 |
| :--- | :--- | :--- |
| **`CameraRig`** *(패치 3 추가)* | `OrbitalCameraController` | `Main Camera` 부모 리그. 일반 모드 `(0, 0, -10)` 정렬, `FullOrbit` 모드 시 항성 중상단·발사대 중하단 유지 360° 회전 |
| ↳ **`Main Camera`** | `Camera`, `CameraViewportFitter` | `localPosition = (0, 0, 0)`, `Orthographic` (`8.89` preview), `_targetWorldWidth = 10` (`FeedbackManager` 로컬 쉐이크 전담) |
| **`StarfieldBackground`** *(패치 3 추가)* | `StarfieldBackground` | 105개 3단 깊이(`0.15/0.35/0.60`) 도트 패럴랙스 우주 별빛 배경 |
| **`GameManager`** | `GameManager` | `_initialStageIndex = 0`, 3성 마스터리 추적(`_usedShotCount`, `_hadSwingByHit`, `_hazardCrashCount`), `_upgradeManager`, `_stageLoader`, `_slingshotController`, `_asteroidSpawner`, `_targetStar` |
| **`StageLoader`** | `StageLoader` | `_stageDatabase` → `StageDatabase.asset`, `_planetPrefab`, `_targetStar`, `_gameManager`, `_orbitalCameraController`, 하위 4대 기믹(`Gimmick_ArcShield` / `Gimmick_BinaryStar` / `Gimmick_BlackHole` / `Gimmick_Wormhole`) |
| **`UpgradeManager`** *(Phase 3-1 추가)* | `UpgradeManager` | 질량(`10`, `+5`, Max `20`, `30`, `1.35x`), 보유량(`+1`, Max `10`, `50`, `1.5x`), 멀티샷(`1~5발`, 발당 `100~38%`, 확산 `8~11°`, `100`, `1.8x`) |
| **`GameplaySystems`** | `SlingshotController`, `AsteroidSpawner` | `SlingshotController`: 비선형 커브(`2.4~13.57`, 드래그 `4.6`, 지수 `1.35`), 순수 스크린 델타 조준, 장력 링 색상 피드백, 쿨타임 `0.65s`, 동적 발사대 UX(`ShiftOnShot` 최소 거리 `0.75x` 보장 랜덤 이동·레일·예고 링·트레일·도착 핑, `Pendulum 0.48` 조준 중 연속 이동) / `AsteroidSpawner`: `EffectiveMassPerProjectile` 적용 |
| ↳ **`LaunchOrigin`** | `SpriteRenderer` | 발사 기준점 `(0, -5.2, 0)` (동적 발사대 이동 및 장전 `0→1` 스케일/플래시 연출 대상) |
| ↳ **`TrajectoryLine`** | `LineRenderer`, `TrajectoryPredictor` | `TrajectoryPredictor`: `_stepCount = 55`, `_maxTrajectoryLength = 8.0`, 페이드 `0.70→1.00`, 천체 충돌 절단 및 황금 스윙바이 예고 |
| **`TestStar`** | `SpriteRenderer`, `GravitySource`, `CircleCollider2D`, `TargetStar` | 위치 `(0, +1.6, 0)`, `StageLoader`가 스테이지별 데이터·아키타입으로 동적 초기화 |
| ↳ **`ProgressRing`** *(Phase 3-5 추가)* | `LineRenderer`, `StarProgressRing` | 별 주위 원형 진화 오라 게이지 (`_ringLocalRadius = 0.65`, `_baseLineWidth = 0.055`) |
| **`HUDCanvas`** | `Canvas`, `CanvasScaler(1080x1920)`, `GraphicRaycaster`, `HUDController` | 신규 하이퍼캐주얼 UI 및 모달/로비/결과 참조 일괄 연결 (`StarForger > Package Hyper-Casual UI`) |
| ↳ **`SafeAreaRoot`** *(Phase 3-6 추가)* | `SafeAreaFitter` (`_minBottomPaddingPx=48`) | `TopProgressHUD`, `AmmoIconBar`, `LobbyOverlay`를 `Screen.safeArea` 및 최소 하단 패딩 안쪽으로 안전 배치 |
| ↳↳ **`TopProgressHUD`** *(패치 2 보정)* | `TopActionRow`(`StarDustBadge` + `SettingsIconButton` 118px 일치/20px 간격), `StageInfoGroup`(`CanvasGroup`, `StageProgressRow`, `StarSubtitleRow`) | 우상단 재화·설정 정렬 + `Lobby` 숨김 / `Playing` 페이드 인 스테이지 진행 바 |
| ↳↳ **`AmmoIconBar`** *(패치 2 보정)* | `AmmoIconBarUI`, `CanvasGroup`, `HorizontalLayoutGroup`, `AmmoIcon_01~15`, `OverflowText` | `SafeAreaRoot` 내 하단 `44px` 여백, `Lobby` 숨김 / `Playing` 페이드 인 아이콘형 잔여 운석 바 |
| ↳↳ **`LobbyOverlay`** *(패치 3 확장)* | `CanvasGroup`, `LobbySlideContent`, `TitleLogoGroup`, `DragGuide`, `LobbyEncyclopediaButton`(좌측 `24px`), `LobbySkinShopButton`(우측 `24px` 대칭), `LobbyUpgradePanel` | 비차단 심리스 로비 + 좌/우 대칭 엄지 영역 도감/스킨 카드 + 여백/AutoSize 보정 3종 업그레이드 |
| ↳ **`DopamineResultPanel`** *(패치 3 확장, 초기 비활성)* | `ResultPanelUI`, `CanvasGroup`, `SafeAreaContent`, `ClearView`(`ClearStarsText`, `ClearMasteryBonusText`), `FailView`(`FailUpgradePanel`) | 클리어 3성(`★ ★ ★`)·마스터리 보너스·보상 카운팅/대형 `[NEXT]` 및 실패 진화% 게이지/인라인 업그레이드/`[RETRY]` |
| ↳ **`EncyclopediaPanel`** *(패치 3 확장, 초기 비활성)* | `EncyclopediaPanelUI`, 불투명 `#0A0E1A` + `SafeAreaContent` 내 5단(`Header`+`ChapterPassiveStatusText` / `FilterBar` / `StarScrollView` 21슬롯 / `DetailPanel`) + `ChapterDropdownPanel` | 챕터 드롭다운 수집률·`★패시브` 활성 표기, 슬롯·상세 3성 별점, Zero-GC 가상화 도감 |
| ↳ **`SkinShopPanel`** *(패치 3 추가, 초기 비활성)* | `SkinShopPanelUI`, `SafeAreaContent`, `ModalCard`, `SkinCardsGrid`(2열 × 3행 = 6종 카드) | StarDust/누적 150성 운석 스킨 6종 미리보기·구매·장착 격납고 모달 |
| ↳ **`SettingsPanel`** *(Phase 3-5 추가, 초기 비활성)* | `SettingsPanelUI`, `SafeAreaContent`(`SafeAreaFitter`), `SoundToggleButton`, `HapticToggleButton`, `ResetDataButton`, `CloseButton` | 설정 모달 (풀스크린 딤 배경 + Safe Area 카드, 사운드·진동 토글 + 2회 확인 초기화) |
| ↳ **`ExitConfirmPanel`** *(패치 2 추가, 초기 비활성)* | `ExitConfirmPanelUI`, `SafeAreaContent`(`SafeAreaFitter`), `CancelButton`, `ExitButton` | 안드로이드 뒤로가기 종료 확인 모달 (iOS 자동 비활성화) |
| ↳ **`SplashLoadingPanel`** *(패치 2 추가, 최상위 활성)* | `SplashLoadingUI`, `CanvasGroup`, `SafeAreaContent`, `StarEmblem`, `LoadingProgressSlider`, `LoadingStatusText` | 앱 시작 `#0A0E1A` 부트/로딩 오버레이 (`1.0초` 채움 + `0.35초` 페이드 아웃) |
| **`EventSystem`** | `EventSystem`, `InputSystemUIInputModule` | New Input System 기반 UI 입력 처리 |
| **`AppLifecycleManager`** *(패치 3 확장)* | `AppLifecycleManager` | 백그라운드·종료 자동 저장 + New Input System 안드로이드 Back 우선순위 스택(`ExitConfirm → Settings → SkinShop → 도감 드롭다운 → 도감 → ExitConfirm`) |
| **`VFXManager`** *(Phase 3-3 추가)* | `VFXManager` | `_starAbsorbVfxPrefab`, `_planetHitVfxPrefab`, `_starEvolutionVfxPrefab` 연결 (시스템 참조 자동 탐색 지원) |
| **`FeedbackManager`** *(Phase 3-3 추가)* | `FeedbackManager` | 발사/행성 충돌/별 흡수/진화 클리어 카메라 쉐이크 및 히트스톱 수치 제어 (참조 자동 탐색 지원) |
| **`AudioManager`** *(Phase 3-3 추가)* | `AudioManager` | `_bgmClip` 및 7종 SFX `AudioClip` 슬롯(`_swingByClip` 포함), `_muteToggleButton`(선택), 6채널 SFX 풀 자동 생성 |
| **`FloatingTextManager`** *(Phase 3-4 추가)* | `FloatingTextManager` | `_floatingTextPrefab`(선택, 미할당 시 기본 월드 `TextMeshPro` 자동 생성), 스윙바이·점수 플로팅 텍스트 풀링 |

### 프로젝트 프리팹 추가 항목 (Phase 3-2 ~ 3-4)
* `Assets/_Project/Prefabs/Core/OrbitingPlanet.prefab`: `LineRenderer` + `GravityWellVisualizer` 부착으로 스윙바이 중력장 링 시각화
* `Assets/_Project/Prefabs/UI/EncyclopediaSlotUI.prefab` (`Button`, `Image`, `EncyclopediaSlotUI`: `_button`, `_starIcon`, `_numberText`, `_nameText`, `_bestRecordText`, `_bestRecordBadge`(선택))
* `Assets/_Project/Prefabs/UI/FloatingScoreText.prefab` *(선택)*: 월드 스페이스 `TextMeshPro` 프리팹 (`FloatingTextManager._floatingTextPrefab` 연결)
* `Assets/_Project/Art/VFX/` (선택 생성): `VFX_StarAbsorb.prefab`, `VFX_PlanetHit.prefab`, `VFX_StarEvolution.prefab` (`ParticleSystem` + `PooledVFX`)

---

## 3. 향후 작업 로드맵 (Next Steps)

### 패치 4 (후속) — 대규모 콘텐츠 확장, 비주얼 셰이더 & 글로벌 출시 폴리싱
* `Assets/_Project/Data/CSV/Chapters/`에 `Ch11_*.csv`~`Ch30_*.csv` 추가로 300+ 무중단 확장 (자동 순환 챕터 패시브·점근선 밸런서 연동 완료)
* URP 2D Bloom/발광 셰이더 머티리얼 고도화, 실제 우주 앰비언트 BGM·타격/스윙바이/웜홀 오디오 에셋 연결, Android AAB / iOS Xcode 출시 빌드 QA
