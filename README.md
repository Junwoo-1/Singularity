# ✨ STAR FORGER : Gravity Slingshot

> **중력장을 가르고, 스윙바이로 가속해, 우주 속 실제 항성들을 진화시키는 2D 물리 궤도 슈팅 게임**

![Unity](https://img.shields.io/badge/Unity-6.3_LTS-000000?style=flat-square&logo=unity&logoColor=white)
![Platform](https://img.shields.io/badge/Platform-Android_%7C_iOS-3DDC84?style=flat-square&logo=android&logoColor=white)
![Language](https://img.shields.io/badge/Language-C%23-239120?style=flat-square&logo=csharp&logoColor=white)
![Render Pipeline](https://img.shields.io/badge/Render_Pipeline-URP_2D-0078D7?style=flat-square)

---

## 📖 프로젝트 소개

**Star Forger**는 모바일 세로 화면(한 손 조작)에 최적화된 **물리 기반 중력 슬링샷 하이퍼캐주얼 게임**입니다.  
플레이어는 항성 주위를 공전하는 발사대에서 운석을 발사해 중심 별에 질량을 공급하고, 방해 행성의 중력을 역이용한 **스윙바이(Swing-by) 커브 샷**으로 실제 천문학에 존재하는 100개 이상의 항성을 진화·수집합니다.

---

## 🎮 핵심 게임플레이 특징

### 1. 중력 물리 & 측면 발사각 커브 슈팅
* **좌·우 측면 발사각 제한 (`32° ~ 105°`):** 항성 정면 직사를 제한하고 좌·우 허용 섹터로만 발사하게 설계하여, 항성·행성 중력을 읽고 휘어 꽂는 커브 슈팅의 본질적인 재미를 극대화했습니다.
* **접선 궤도 감쇠 (Tangential Orbital Decay):** 순수 뉴턴 중력에서 약한 수평 발사가 무한 공전에 갇히는 문제를 해결하기 위해, 항성 기준 접선 속도 성분에만 선택적 에너지 감쇠를 적용해 직관적이고 가파른 낙하 궤도를 구현했습니다.
* **스윙바이 콤보 (`x2 ~ x5`):** 행성이나 블랙홀의 중력권을 아슬아슬하게 스쳐 지나가면 운석이 가속되며 트레일이 고에너지 색상으로 전환되고, 명중 시 배수 점수·강화된 타격감·플로팅 콤보 연출이 발동합니다.

### 2. 단계적으로 진화하는 동적 발사대 & 궤도 카메라
스테이지 진행에 따라 발사 플랫폼이 5단계로 진화하며 매 판 새로운 궤도 퍼즐을 제공합니다.

| 모드 | 특징 | 적용 구간 |
| :--- | :--- | :--- |
| `FixedCenter` | 하단 중앙 고정 발사대 (기초 중력 학습) | Ch.01 초반 |
| `ShiftOnShot` | 발사 시 최소 각도 이상 떨어진 랜덤 지점으로 부드럽게 이동 (도착 예고 링 & 핑) | Ch.01 중반 |
| `PendulumOrbit` | 조준 드래그 중에도 멈추지 않고 하단 호(Arc)를 실시간 왕복 | Ch.01 후반 |
| `FullOrbit` | 항성 주위를 360° 공전하며 **궤도 회전 카메라 리그**가 함께 회전 | Ch.02 ~ Ch.10 주력 |
| `EllipticalOrbit` | 이심률과 케플러식 속도 변조가 적용된 타원 궤도 공전 + 동적 카메라 프레이밍 | Ch.02 ~ Ch.10 보스·심화 |

### 3. 4대 특수 천체 기믹
실제 천체의 천문학적 특성을 반영한 4종 기믹이 스테이지와 보스전에 배치됩니다.
* **아크 실드 (`ArcShield`):** 중심 별 주위를 공전하는 부채꼴 방어막 호 — 커브 샷 또는 공전 우회 유도
* **쌍성계 (`BinaryStar`):** 두 항성이 공통 무게중심을 두고 공전하며 이중 궤도 트레일과 복합 중력장 형성
* **블랙홀 (`BlackHole`):** 강력한 중력과 강착 원반 — 코어 충돌 시 소멸, 스윙바이 성공 시 즉시 배수 `+2` & 고속 가속
* **웜홀 (`Wormhole`):** 속력을 유지한 채 반대편 포털로 텔레포트하는 양방향 공간 이동 기믹

### 4. 실제 우주 100개 항성 & 엔드게임 메타
* **3대 우주 구역 · 10개 별자리 챕터 · 100개 실제 천체:** `프록시마 센타우리`, `시리우스 A`, `베텔게우스`, `백조자리 X-1`, `궁수자리 A*`, `에아렌델` 등 실제 카탈로그 ID·분광형·거리·설명을 수록했습니다.
* **3성 마스터리 & 챕터 영구 패시브:** 최소 발사 기준(`parShots`), 스윙바이 명중, 무충돌 클리어에 따라 별점을 부여하며, 챕터(10/10) 완성 시 영구 패시브 버프가 해금됩니다.
* **성장 & 커스터마이징:** `질량 강화`, `운석 보유량`, `멀티 샷`(발당 질량 감쇠·확산각 트레이드오프 적용) 업그레이드 및 `StarDust`로 해금하는 **6종 운석 스킨·트레일 격납고**를 제공합니다.

---

## 🛠 기술 아키텍처 & 최적화

### 1. 물리-예측선 단일 진실 공급원 (Single Source of Truth)
* `GravitySimulator`의 단일 통합 물리 적분 메서드를 실제 비행(`AsteroidProjectile.FixedUpdate`)과 조준 예측(`TrajectoryPredictor`)이 그대로 공유합니다.
* 접선 감쇠, 쌍성계 이중 중력, 아크 실드 미래 각도 충돌 절단, 웜홀 텔레포트, 발사각 클램핑이 **예측선과 실제 탄도 간 오차 없이 100% 일치**합니다.

### 2. Zero-GC 모바일 핫패스 최적화
* `Update` / `FixedUpdate` / 드래그 갱신 / 가상화 스크롤 콜백에서 힙 할당을 원천 차단했습니다.
* `UnityEngine.Pool.ObjectPool` 기반 운석·파티클 VFX·플로팅 텍스트 풀링 (이중 반환 방어 포함).
* `LineRenderer` 버퍼 캐싱(`SetPositions`), `TMP_Text.SetText` 활용, `LINQ` 및 런타임 문자열 결합 배제.
* **가상화 스크롤 천체 도감:** 100~500개 이상의 항성 목록을 고정 슬롯(21개 내외) 재활용 방식으로 렌더링하여 60fps를 유지합니다.

### 3. 디커플링 이벤트 기반 피드백 & 카메라 리그
* 코어 로직과 연출을 이벤트로 분리해 `FeedbackManager`(카메라 쉐이크·`WaitForSecondsRealtime` 히트스톱·햅틱), `VFXManager`, `AudioManager`(멀티 채널 SFX 풀 + 랜덤 피치)가 독립적으로 구독합니다.
* **`CameraRig` 2단 계층:** 부모(`OrbitalCameraController`)가 궤도 이동·Z축 회전을, 자식(`Main Camera`)이 `CameraViewportFitter`와 로컬 쉐이크 오프셋을 전담해 회전과 타격 쉐이크의 충돌을 제거했습니다.

### 4. CSV 기반 대규모 스테이지 자동 생성 파이프라인
* `Assets/_Project/Data/CSV/Chapters/` 폴더의 챕터별 CSV 파일(RFC-4180 호환 UTF-8)을 원클릭으로 파싱·검증(Dry Run)하고 `ScriptableObject` 에셋으로 일괄 변환합니다.
* **GUID 보존 Upsert:** 재임포트 시 기존 에셋을 덮어써 참조와 Git 히스토리를 보호합니다.
* **결정론적 비겹침 궤도 밸런서:** `stageNumber` 시드 기반으로 행성 간 최소 궤도 간격을 수학적으로 보장하며, 보스 스테이지는 `customPlanets` 구문으로 수동 오버라이드를 지원합니다.

### 5. 모바일 UX 및 스토어 심사 규격 준수
* **심리스 로비 (Seamless Lobby):** 별도 `[PLAY]` 버튼 없이 앱 진입 직후 화면을 당기는 순간 로비 UI가 슬라이드 아웃되며 즉시 플레이로 전환됩니다.
* **디바이스 대응:** `SafeAreaFitter`로 노치·안드로이드 3버튼 내비게이션 바 침범을 방지하며, 고해상도 기기(예: Galaxy S25 Ultra) 실기기 검증을 완료했습니다.
* **플랫폼 라이프사이클:** Android는 New Input System 기반 뒤로가기(`Back`) 팝업 스택 및 종료 확인 모달을 지원하며, iOS는 App Store HIG 규정에 맞춰 앱 내 종료 UI를 숨기고 백그라운드 자동 저장(`OnApplicationPause`)만 수행합니다.

---

## 📂 프로젝트 폴더 구조

```text
StarForger/
├── Assets/
│   └── _Project/
│       ├── Art/                 # 스프라이트, 머티리얼, 한글 도트 TMP 폰트
│       ├── Audio/               # BGM 및 SFX 클립
│       ├── Data/
│       │   ├── CSV/Chapters/    # 챕터별 마스터 CSV (Ch01 ~ Ch10, 100개 천체)
│       │   ├── Archetypes/      # 천체 유형별 StarArchetype 에셋
│       │   ├── Stages/          # 자동 생성된 StarStageData ScriptableObject
│       │   └── StageDatabase.asset
│       ├── Prefabs/             # 운석, 공전 행성, VFX, 도감 슬롯 등 프리팹
│       ├── Scenes/
│       │   └── MainGame.unity   # 단일 통합 메인 씬
│       └── Scripts/
│           ├── Audio/           # AudioManager
│           ├── Celestial/       # TargetStar, OrbitingPlanet, GravitySimulator, OrbitalTrailEffect
│           │   └── Gimmicks/    # ArcShield, BinaryStar, BlackHole, Wormhole
│           ├── Core/            # GameManager, StageLoader, FeedbackManager, VFXManager, OrbitalCameraController, AppLifecycleManager
│           ├── Data/            # StarStageData, StarChapterData, StageDatabase, PlayerSaveData, AsteroidSkinData
│           ├── Editor/          # CsvParser, StageBalanceGenerator, StarStageCsvImporterWindow
│           ├── Gameplay/        # SlingshotController, TrajectoryPredictor, AsteroidProjectile, AsteroidSpawner, UpgradeManager
│           ├── UI/              # HUDController, EncyclopediaPanelUI, ResultPanelUI, SkinShopPanelUI, SettingsPanelUI, SafeAreaFitter, SplashLoadingUI
│           └── Visuals/         # StarfieldBackground, StarProgressRing, GravityWellVisualizer
├── Docs/
│   ├── GDD.md                   # 게임 기획 문서
│   ├── TECH_SPEC.md             # 기술 설계 및 아키텍처 문서
│   └── PROGRESS.md              # 개발 마일스톤 및 패치 로그
└── Builds/                      # 플랫폼별 테스트 빌드 출력 폴더 (.gitignore 제외)
```

---

## 🚀 실행 및 콘텐츠 확장 방법

### 개발 환경
* **Unity:** `6000.3 LTS (Unity 6.3 LTS)`
* **Packages:** Universal RP (2D), Input System, TextMeshPro

### 로컬 실행
1. 저장소를 클론한 뒤 Unity Hub에서 프로젝트를 `Unity 6.3 LTS`로 엽니다.
2. `Assets/_Project/Scenes/MainGame.unity` 씬을 열고 **Game 뷰**를 세로 비율(`1080 x 1920` 또는 `1080 x 2340`)로 설정합니다.
3. **Play** 버튼을 눌러 심리스 로비에서 바로 드래그해 플레이할 수 있습니다.

### 신규 챕터 / 별 스테이지 추가 (CSV 파이프라인)
1. `Assets/_Project/Data/CSV/Chapters/` 폴더에 새 CSV 파일(예: `Ch11_Andromeda.csv`, UTF-8 with BOM)을 추가합니다.
2. Unity 상단 메뉴에서 **`StarForger > Stage CSV Pipeline Window`**를 엽니다.
3. **`[1. CSV 데이터 검증 (Dry Run)]`**으로 중복 ID·궤도 겹침·밸런스를 검사합니다.
4. **`[2. 스테이지 에셋 일괄 생성 및 DB 갱신]`**을 클릭하면 `ScriptableObject` 생성과 `StageDatabase` 등록이 자동으로 완료됩니다.

---

## 🗺 개발 로드맵

- [x] **Core Prototype:** 중력 슬링샷 물리, 궤적 예측선, 기본 업그레이드 루프
- [x] **Polishing:** 풀링 기반 VFX, 카메라 쉐이크, 히트스톱, 멀티 채널 사운드, 햅틱
- [x] **Patch 1 & 1.5:** 스윙바이 콤보, 접선 궤도 감쇠, 멀티샷 리밸런싱, 동적 발사대, 공전 트레일
- [x] **Patch 2:** 하이퍼캐주얼 심리스 로비, Safe Area 대응, 가상화 천체 도감, 스플래시 로딩, 플랫폼 종료 규격
- [x] **Content Expansion:** 3대 우주 구역 · 10개 챕터 · 100개 실제 천체 CSV 파이프라인 구축
- [x] **Patch 3 & 3.5:** `FullOrbit` / `EllipticalOrbit` 궤도 카메라, 4대 특수 기믹, 3성 마스터리, 스킨 격납고, 측면 발사각 제한
- [x] **Refactoring:** 비대 클래스 책임 분리, Zero-GC 감사, 이벤트·입력 잠금 안전성 강화

---

## 📄 라이선스

This project is licensed under the MIT License - see the [LICENSE](LICENSE) file for details.
