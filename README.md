# ✨ STAR FORGER : Gravity Slingshot

> **중력장을 가르고, 스윙바이로 가속해, 우주 속 실제 항성들을 진화시키는 2D 물리 궤도 슈팅 게임**

![Unity](https://img.shields.io/badge/Unity-6.3_LTS-000000?style=flat-square&logo=unity&logoColor=white)
![Platform](https://img.shields.io/badge/Platform-Android_%7C_iOS-3DDC84?style=flat-square&logo=android&logoColor=white)
![Language](https://img.shields.io/badge/Language-C%23-239120?style=flat-square&logo=csharp&logoColor=white)
![Render Pipeline](https://img.shields.io/badge/Render_Pipeline-URP_2D-0078D7?style=flat-square)
![Project](https://img.shields.io/badge/Project-Solo_Personal_Dev-5865F2?style=flat-square)

---

## 📖 프로젝트 소개

**Star Forger**는 모바일 세로 화면(한 손 조작)에 맞춰 개발한 개인 인디 프로젝트이자 **물리 기반 중력 슬링샷 하이퍼캐주얼 게임**입니다.  
항성 주위를 공전하는 발사대에서 운석을 쏘아 중심 별에 질량을 공급하고, 행성과 블랙홀의 중력을 역이용한 **스윙바이(Swing-by) 커브 샷**으로 실제 우주에 존재하는 100개의 항성을 진화·수집합니다.

외부 그래픽 에셋 의존도를 최소화하고, 유니티 기본 도형·프로시저럴 라인·파티클·트레일과 픽셀 폰트(`갈무리9`)만으로 레트로 천문 관측소 감성의 비주얼과 손맛을 구현하는 데 초점을 맞췄습니다.

<!-- 스크린샷 또는 플레이 GIF를 Docs/Images/에 추가한 뒤 주석을 해제해 사용하세요 -->
<!--
| 심리스 로비 | 궤도 공전 & 스윙바이 | 천체 도감 & 스킨 격납고 |
| :---: | :---: | :---: |
| ![Lobby](Docs/Images/lobby.png) | ![Gameplay](Docs/Images/gameplay.gif) | ![Encyclopedia](Docs/Images/encyclopedia.png) |
-->

---

## 🎮 핵심 게임플레이

### 1. 중력 물리 & 측면 발사각 커브 슈팅
* **좌·우 측면 발사각 제한 (`32° ~ 105°`):** 항성 정면 직사를 차단하고 좌·우 허용 섹터로만 발사하도록 설계해, 중력 휘어짐을 읽고 꽂아 넣는 커브 슈팅의 본질적인 재미를 살렸습니다.
* **접선 궤도 감쇠 (Tangential Orbital Decay):** 순수 뉴턴 중력에서 약한 수평 발사가 무한 공전에 갇히는 문제를 해결하기 위해, 항성 기준 접선 속도 성분에만 선택적 에너지 감쇠를 적용하여 직관적이고 가파른 낙하 궤도를 구현했습니다.
* **스윙바이 콤보 (`x2 ~ x5`):** 공전 행성이나 블랙홀의 중력권을 아슬아슬하게 스치면 운석이 가속되며 트레일이 고에너지 색상으로 전환되고, 명중 시 배수 점수·강화된 타격감·플로팅 콤보 연출이 터집니다.

### 2. 단계적으로 진화하는 동적 발사대 & 궤도 카메라
| 모드 | 특징 | 적용 구간 |
| :--- | :--- | :--- |
| `FixedCenter` | 하단 중앙 고정 발사대 (기초 중력 조작 입문) | Ch.01 초반 |
| `ShiftOnShot` | 발사 시 최소 각도 이상 떨어진 랜덤 지점으로 이동 (도착 예고 링 & 핑) | Ch.01 중반 |
| `PendulumOrbit` | 조준 드래그 중에도 하단 호(Arc)를 멈추지 않고 실시간 왕복 | Ch.01 후반 |
| `FullOrbit` | 항성 주위를 360° 공전하며 **궤도 회전 카메라 리그**가 함께 회전 | Ch.02 ~ Ch.10 주력 |
| `EllipticalOrbit` | 이심률과 케플러식 속도 변조가 적용된 타원 궤도 공전 + 동적 프레이밍 | Ch.02 ~ Ch.10 보스·심화 |

### 3. 4대 특수 천체 기믹
* **아크 실드 (`ArcShield`):** 중심 별 주위를 도는 부채꼴 방어막 호 — 커브 샷 또는 공전 우회 유도
* **쌍성계 (`BinaryStar`):** 두 항성이 공통 무게중심 주위를 공전하며 이중 궤도 트레일과 복합 중력장 형성
* **블랙홀 (`BlackHole`):** 강한 국지 중력과 강착 원반 — 코어 충돌 시 소멸, 스윙바이 성공 시 즉시 배수 `+2` 및 고속 가속
* **웜홀 (`Wormhole`):** 속력을 유지한 채 반대편 포털로 텔레포트하는 양방향 공간 이동 기믹

### 4. 실제 천체 100개 & 엔드게임 메타
* **3대 우주 구역 · 10개 별자리 챕터 · 100개 실제 천체:** `프록시마 센타우리`, `시리우스 A`, `베텔게우스`, `백조자리 X-1`, `궁수자리 A*`, `에아렌델` 등 실제 카탈로그 ID·분광형·거리·설명을 수록했습니다.
* **3성 마스터리 & 챕터 영구 패시브:** 최소 발사 기준(`parShots`), 스윙바이 명중, 무충돌 조건에 따라 별점을 부여하며, 챕터(10/10) 완성 시 영구 패시브 보너스가 해금됩니다.
* **성장 & 커스터마이징:** `질량 강화`, `운석 보유량`, `멀티 샷`(발당 질량 감쇠·확산각 트레이드오프 적용) 업그레이드 및 `StarDust`로 해금하는 **6종 운석 스킨·트레일 격납고**를 제공합니다.

---

## 🛠 기술 아키텍처 & 최적화

* **물리-예측선 단일 진실 공급원 (SSOT):** `GravitySimulator`의 단일 통합 적분 공식을 실제 비행(`AsteroidProjectile.FixedUpdate`)과 궤적 예측(`TrajectoryPredictor`)이 그대로 공유합니다. 접선 감쇠, 쌍성계 이중 중력, 아크 실드 미래 충돌 절단, 웜홀 텔레포트, 발사각 클램핑이 예측선과 실제 탄도 간 오차 없이 일치합니다.
* **Zero-GC 모바일 핫패스:** `Update` / `FixedUpdate` / 드래그 갱신 / 스크롤 콜백에서 힙 할당을 제거했습니다. `ObjectPool` 기반 운석·파티클·플로팅 텍스트 풀링(이중 반환 방어 포함), `LineRenderer` 버퍼 캐싱(`SetPositions`), `TMP_Text.SetText` 사용, `LINQ` 및 런타임 문자열 결합 배제를 적용했습니다.
* **가상화 스크롤 천체 도감:** 100~500개 이상의 항성 목록을 고정 슬롯 재활용 방식으로 렌더링하고, 천체 유형 탭·챕터 드롭다운·발견 필터를 GC 없이 전환합니다.
* **디커플링 피드백 & 2단 카메라 리그:** 코어 로직과 연출을 이벤트로 분리해 `FeedbackManager`(쉐이크·`WaitForSecondsRealtime` 히트스톱·햅틱), `VFXManager`, `AudioManager`(멀티 채널 SFX 풀 + 랜덤 피치)가 구독합니다. `CameraRig`(궤도 회전)와 자식 `Main Camera`(로컬 쉐이크·뷰포트 보정)를 분리해 회전과 타격 쉐이크 충돌을 제거했습니다.
* **CSV 기반 스테이지 대량 생산 파이프라인:** `Assets/_Project/Data/CSV/Chapters/`의 챕터별 CSV(RFC-4180 UTF-8)를 원클릭으로 검증(Dry Run)하고 `ScriptableObject`로 변환합니다. 기존 에셋 GUID를 보존하는 Upsert 방식과 결정론적 비겹침 궤도 밸런서를 적용했습니다.
* **모바일 UX & 플랫폼 규격:** 첫 드래그로 즉시 진입하는 심리스 로비, `SafeAreaFitter`(노치·안드로이드 3버튼 내비게이션 바 대응, Galaxy S25 Ultra 실기기 검증), Android New Input System 뒤로가기 팝업 스택 및 iOS HIG 준수 백그라운드 자동 저장(`OnApplicationPause`)을 구현했습니다.

---

## 📂 프로젝트 구조

```text
StarForger/
├── Assets/
│   └── _Project/
│       ├── Art/                 # 기본 스프라이트, 머티리얼, 갈무리9 한글 TMP 폰트
│       ├── Audio/               # BGM 및 CC0 SFX 클립
│       ├── Data/
│       │   ├── CSV/Chapters/    # 챕터별 마스터 CSV (Ch01 ~ Ch10, 100개 천체)
│       │   ├── Archetypes/      # 천체 유형별 StarArchetype 에셋
│       │   ├── Stages/          # 자동 생성된 StarStageData ScriptableObject
│       │   └── StageDatabase.asset
│       ├── Prefabs/             # 운석, 공전 행성, VFX, 도감 슬롯 프리팹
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
│   ├── TECH_SPEC.md             # 기술 설계 문서
│   └── PROGRESS.md              # 패치 및 마일스톤 기록
└── Builds/                      # 플랫폼별 테스트 빌드 출력 (.gitignore 제외)
```

---

## 🚀 실행 및 스테이지 확장

### 개발 환경
* **Unity:** `6000.3 LTS (Unity 6.3 LTS)`
* **Packages:** Universal RP (2D), Input System, TextMeshPro

### 신규 챕터 CSV 추가
1. `Assets/_Project/Data/CSV/Chapters/` 폴더에 새 CSV 파일(예: `Ch11_Andromeda.csv`, UTF-8 with BOM)을 추가합니다.
2. Unity 상단 메뉴에서 **`StarForger > Stage CSV Pipeline Window`**를 실행합니다.
3. **`[1. CSV 데이터 검증 (Dry Run)]`** 확인 후 **`[2. 스테이지 에셋 일괄 생성 및 DB 갱신]`**을 클릭합니다.

---

## 🗺 개발 진행 현황

- [x] **Core & Polishing:** 중력 슬링샷 물리, 궤적 예측, 풀링 VFX, 쉐이크·히트스톱·햅틱, 사운드 매니저
- [x] **Patch 1 & 1.5:** 스윙바이 콤보, 접선 궤도 감쇠, 멀티샷 리밸런싱, 동적 발사대, 공전 트레일
- [x] **Patch 2:** 심리스 로비, Safe Area 대응, 가상화 천체 도감, 스플래시 로딩, 플랫폼 종료/자동 저장
- [x] **Content Expansion:** 3대 우주 구역 · 10개 챕터 · 100개 실제 천체 CSV 파이프라인 구축
- [x] **Patch 3 & 3.5:** `FullOrbit` / `EllipticalOrbit` 궤도 카메라, 4대 특수 기믹, 3성 마스터리, 스킨 격납고, 측면 발사각 제한
- [x] **Audio & Refactoring:** BGM/SFX 적용, 비대 클래스 분리, Zero-GC 감사, 이벤트·입력 잠금 안전성 강화

---

## 🎨 사용 에셋 및 크레딧 (Credits & Third-Party Assets)

본 프로젝트는 아래의 폰트 및 오디오 리소스를 제외하고 모든 프로시저럴 비주얼을 직접 제작했습니다.

| 구분 | 리소스 | 출처 / 라이선스 |
| :--- | :--- | :--- |
| **Font** | **갈무리9 (Galmuri9)** | Minseo Lee (`quiple`) — [SIL Open Font License 1.1](https://github.com/quiple/galmuri) |
| **BGM** | 우주 앰비언트 배경음악 | Google Gemini 생성 오디오 |
| **SFX** | 발사 · 충돌 · 흡수 · UI 효과음 | Creative Commons Zero (CC0 1.0 Universal, Public Domain) |
| **Visuals** | 천체 · 궤도 · 파티클 · UI | 자체 제작 (Unity 기본 프리미티브, `LineRenderer`, `TrailRenderer`, `ParticleSystem`) |

---

## 📄 라이선스

Copyright (c) 2026 Loitec. All Rights Reserved.

본 저장소의 소스 코드, 기획 문서, 스테이지 데이터 및 자체 제작 리소스는 개인 프로젝트 기록 및 포트폴리오 열람 목적으로 공개되었습니다. 저작권자의 사전 서면 동의 없는 무단 복제, 수정, 재배포 및 상업적 이용을 금지합니다.  
외부 폰트(`갈무리9`) 및 CC0 효과음의 권리는 각 원저작자 및 해당 라이선스 규정을 따릅니다.
