# Codex 모델링 요청 — 무장 블록 Lv3 특화 8종 (2026-12-03)

작성: Claude. 기획은 `Docs/BLOCK_SPEC_SHIP_CLASS_PLAN_2026-12-03.md` 1장(2026-12-03 사용자 결정: B안 — Lv3 특화).
무장 블록을 Lv2에서 Lv3으로 올릴 때 **두 갈래 중 하나**를 고른다. 무기 종류는 그대로이고 이름 · 수치 · 사격 방식 일부 · **외형**이 바뀐다.
첫 묶음은 기관포 · 76mm 함포 · 40mm 쌍열포 · VLS, 무장마다 2갈래 = **모델 8종**.

기능은 Claude가 만들면서 처음엔 **런타임 임시 부착물**(색 띠 · 기본 도형)로 구분한다. 이 요청의 모델이 오면 바꿔 끼운다.
코드 · 데이터 · 프리팹 연결은 Claude가 한다. Codex는 **모델(FBX) · 원본 · 비교 이미지**까지만.

우선순위: **A(기관포) → B(76mm) → C(40mm) → D(VLS)** → E(VLS 탄, 선택). 기관포는 시작 함선 4척이 모두 달고 나가서 가장 자주 보인다.

---

## 0. 공통 규칙 (`CODEX_MODEL_REQUESTS_SUPPORT_2026-11-22.md` 0장과 같음)

- 다른 코드 · 에셋을 덮어쓰지 말 것. 관련 없는 프리팹 · 씬을 일괄 재생성하지 말 것. enum 순서 변경 금지. **기존 `MOD_*.prefab` · `Visual_Level1~3`은 건드리지 않는다**(Claude가 특화 외형을 옆에 붙인다).
- **단위 · 축**: 1 유닛 = 게임 1m. 앞 = +Z(포구 방향), 위 = +Y. FBX는 기존 모델과 같은 방식(Blender `apply_scale_options='FBX_SCALE_NONE'`, 유니티 루트 배율 100).
- **재질**: 새로 만들지 말고 기존 이름(`Assets/_Game/Art/Models/Materials` — `Naval Blue Grey` · `Deck Grey` · `Nonslip deck` · `Gunmetal`(`MAT_art_gunmetal`) · `Sensor Glass` · `Radar Glass` · `Warning Yellow` · `Sam Blue` · `Medical White`). 텍스처 없음.
- **아군 블록이다** — 적 붉은 띠(`Emergency Red` · `Warning red`)는 쓰지 말 것.
- **스타일**: 낮은 폴리곤 · 각진 면. 기존 단계 외형(`ArtSource/ModuleUpgrades`, `ArtSource/NobongAutomated_v22`)과 같은 결. 움직이는 부품 단위로 메시를 합친다(받침 / 포탑 / 포신).
- **결과물**: `ArtSource/BlockSpec_v1/`(blend · build 스크립트 · verify 스크립트 · manifest.json · 비교 PNG) + `Models/*.fbx`. 유니티 가져오기 검증은 별도 검증 프로젝트에서(기존 `verify_module_upgrades.py`처럼).

## 1. 특화 모델 공통 규격

### 1-1. 출발점 = 지금의 Lv3 외형

각 특화 모델은 **그 무장의 지금 Lv3 외형을 바탕으로 고친 것**이다. 받침 · 원점 · 회전축이 같아야 같은 칸에서 바꿔 끼울 수 있다.

| 무장 | 지금 Lv3 원본 | 특화 모델 이름 |
|---|---|---|
| 기관포 | `ArtSource/ModuleUpgrades/MOD_Autocannon_U2.fbx`(.blend) | `MOD_Autocannon_S_AP` · `MOD_Autocannon_S_PD` |
| 76mm 함포 | `ArtSource/ModuleUpgrades/MOD_Gun76_U2.fbx`(.blend) | `MOD_Gun76_S_Rapid` · `MOD_Gun76_S_Precision` |
| 40mm 쌍열포 | `ArtSource/NobongAutomated_v22/Models/MOD_Nobong_U2.fbx`(`NobongAngular.blend`) | `MOD_Nobong_S_AA` · `MOD_Nobong_S_HE` |
| VLS | `MOD_VLS.fbx`(단계 외형 없음 — `ArtSource/build_vls_8cell.py`) | `MOD_Vls_S_Heavy` · `MOD_Vls_S_Cluster` |

- **칸**: 1×1(2m 칸). 받침 발자국은 Lv3과 같게, 칸 밖으로 나가지 않게.
- **높이**: Lv3보다 **0.3m 이상 높이지 말 것**. 무장은 중간 높이(`ModuleHeight.Mid`)로 다른 무장의 사선을 가리는 판정이 있다.
- **노드 이름 · 위치 유지**: `TurretPivot` → `ElevationPivot` → `Muzzle`(40mm는 Lv3 FBX의 포구 노드 이름 그대로). `TurretPivot` 위치 · `ElevationPivot` 높이는 Lv3과 같게(포신 길이만 바뀌면 `Muzzle`만 앞으로).
- **VLS**: 8셀 덮개 구조를 그대로 — `VLSHatch_01~08` · `HatchWarning_01~08` · `LaunchPoint_01~08`, 셀 0.36m · 4열 × 2행 · 위치 동일. 덮개 경첩은 프리팹 빌더가 모델에서 계산하므로 **덮개 부품을 다른 메시와 합치지 말 것**.
- **삼각형 수**: Lv3 모델의 **+30% 이내**.

### 1-2. 위에서 보고 구별되기

전투 카메라(약 35m 높이, 비스듬히 위)에서 **같은 무장의 두 갈래끼리, 그리고 평범한 Lv3과** 실루엣으로 구별돼야 한다. 색만 다른 것은 안 된다.

**역할 띠 색**(포탑 윗면 또는 받침 둘레, 위에서 보이게 — 카드 · 현황판 색과 맞춘다):

| 색 | 역할 | 갈래 |
|---|---|---|
| `Warning Yellow` | 수상 화력 | 철갑탄 · 고속 연사 · 고폭 대수상 · 분산 자탄 |
| `Sam Blue` | 방공 · 요격 | 근접 방어 · 대공 탄막 |
| `Medical White` | 대형 표적 · 정밀 | 정밀 유도탄 · 대함 중탄두 |

같은 무장의 두 갈래는 늘 다른 색이 된다.

---

## A. 기관포 (우선 1)

### A-1. 철갑탄 — `MOD_Autocannon_S_AP` (노랑)

**게임에서**: 한 발 피해 ×1.4, 조금 느리게 쏨. 고속정 · 자폭 보트를 꿰뚫어 뒤의 한 척까지 맞힌다. 항공기에는 약해짐. "한 방이 무거운 대함 기관포"로 읽혀야 한다.

- 포신 **하나를 길고 굵게**(Lv3보다 약 +25% 길이), 큰 포구 제퇴기.
- 포탑 앞면에 **경사진 닫힌 장갑 방패**.
- 포탑 옆 철갑탄 탄약 상자(노란 띠).

### A-2. 근접 방어 — `MOD_Autocannon_S_PD` (파랑)

**게임에서**: 날아오는 미사일 · 드론을 먼저 겨눈다(작은 CIWS 역할). 사거리 조금 짧고 수상 피해 약해짐.

- **짧은 다총열 묶음**(3~4총열 회전식). 총열 묶음은 따로 — 빈 노드 `BarrelSpin`(앞 +Z 축으로 돈다, 게임이 쏠 때 돌림)을 `ElevationPivot` 아래에.
- 포탑 위나 옆에 **작은 사격통제 센서 상자**(창 `Sensor Glass`) 또는 작은 탐색 레이더 판.
- CIWS 블록(`MOD_Ciws` — 흰 돔)과 헷갈리지 않게 **흰 돔은 쓰지 말 것**.

## B. 76mm 함포 (우선 2)

### B-1. 고속 연사 — `MOD_Gun76_S_Rapid` (노랑)

**게임에서**: 발사 간격 ×0.65 · 장탄 +50%, 파편 반경은 조금 작아짐. "쉬지 않고 쏘는 포".

- 포신에 **골 진 냉각 재킷**(슬리브).
- 포탑 뒤나 아래에 **큰 급탄 드럼 · 탄약 상자**, 옆 탄피 배출구.

### B-2. 정밀 유도탄 — `MOD_Gun76_S_Precision` (흰색)

**게임에서**: 사거리 ×1.3, 조금 느리게 쏨. 보스의 열린 약점(금색) · 부위를 먼저 겨누고 그곳에 더 큰 피해. "멀리서 약점을 노리는 포".

- **각진 스텔스 포탑**(면을 줄이고 날카롭게), **더 길고 가는 포신**.
- 포탑 옆 **광학 · 레이저 지시기 상자**(렌즈 `Sensor Glass`) — 포신과 같이 들리게 `ElevationPivot` 아래에.

## C. 40mm 쌍열포 (우선 3)

### C-1. 대공 탄막 — `MOD_Nobong_S_AA` (파랑)

**게임에서**: 근접신관 폭발 반경 ×1.5, 미사일도 겨눠 공중 폭발로 요격. 수상 피해 약해짐.

- 포가 위 **작은 사격통제 레이더 접시**(돌아가는 부분은 따로 — 빈 노드 `RadarPivot`, +Y 축 회전).
- 포신 위 **높은 탄창 호퍼**(근접신관탄 — 파란 띠).

### C-2. 고폭 대수상 — `MOD_Nobong_S_HE` (노랑)

**게임에서**: 소형 수상함 피해 ×1.4 · 사거리 ×1.15, 항공기를 먼저 겨누지 않는다.

- **낮은 자세**, 앞 **장갑 방패**.
- 포가 양옆 **큰 고폭탄 상자 2개**(노란 띠). 레이더 없음 — C-1과 위에서 바로 갈리게.

## D. VLS (우선 4)

1-1절 덮개 규칙을 지킬 것(덮개 8개가 쏠 때 하나씩 열린다).

### D-1. 대함 중탄두 — `MOD_Vls_S_Heavy` (흰색)

**게임에서**: 피해 ×1.6, 큰 적 · 보스부터, 재보급이 조금 느림.

- 셀 둘레 **두꺼운 장갑 테두리**, 블록 가장자리 보강 리브.
- 덮개 위 경고 띠 자리(`HatchWarning_*`)를 **흰색**으로, 굵게.

### D-2. 분산 자탄 — `MOD_Vls_S_Cluster` (노랑)

**게임에서**: 한 발이 표적 근처에서 자탄 3발로 갈라져 작은 적 떼를 친다.

- 덮개마다 **여러 점의 작은 배기구 무늬**(위에서 점박이로 보이게).
- 블록 한쪽 모서리에 **낮은 데이터링크 안테나 기둥 1개**(1-1절 높이 제한 안에서).
- `HatchWarning_*`는 노란색.

## E. (선택) VLS 탄 — 갈래별 미사일 · 자탄

지금 VLS 미사일은 길이 약 1.5m · 지름 0.26m(0.72배 모델). 같은 크기 안에서:

| 파일 | 모습 | 노드 |
|---|---|---|
| `PRJ_VlsMissile_Heavy` | 굵은 탄두부 · 흰 띠 | `ExhaustPoint`(뒤 끝) |
| `PRJ_VlsMissile_Cluster` | 탄두부에 분리 이음선 3줄 · 노란 띠 | `ExhaustPoint` · `SplitPoint`(탄두부 가운데 — 자탄이 여기서 나온다) |
| `PRJ_Submunition` | 길이 약 0.5m 소형 자탄(작은 날개 4장) | `ExhaustPoint` |

없으면 Claude가 지금 미사일에 색 띠만 다르게 쓴다.

---

## 비교 이미지

무장마다 1장 — **Lv3 · 갈래 1 · 갈래 2를 나란히**, 2m 격자 칸 위에. 비스듬한 뷰와 전투 카메라 위에서 본 뷰(약 35m) 두 줄.
모두 4장(`COMPARE_Autocannon_Spec.png` 등). 위에서 본 줄에서 세 모델이 실루엣으로 구별되는지가 검수 기준이다.

## 받은 뒤 Claude가 하는 일

> **적용함(2026-12-03)**: 프리팹에 `Visual_SpecA/B`를 붙이는 대신 런타임에 놓는다 — `Editor/NavalBlockSpecArtBuilder`가 `Art/Models/Specs/*.fbx`를 원본 강화 모델과 같은 축(40mm만 축 변환 굽기) · 팔레트 재질로 임포트해 `Resources/Modules/Specs/*.prefab`을 만들고, `Modules/ModuleSpecVisual`이 Lv3 강화 모델 자리에 같은 자세로 놓은 뒤 조준 피벗 · 포구를 다시 연결한다. `BarrelSpin`(사격 중) · `RadarPivot`(늘) 회전, VLS는 특화 덮개 · 경고 띠를 원래 노드 아래로 옮겨 기존 경첩 연출을 그대로 따른다. 검사 `-blockSpecOnly`(8종 모델 · 포구 연결 · 회전 부품 · 덮개 16/16 · 셀 열면 특화 덮개가 들림 · 근접 사진 4장) · `-vlsOnly` 통과.

- 각 `MOD_*.prefab`에 `Visual_SpecA` · `Visual_SpecB`를 `Visual_Level1~3` 옆에 붙이고, 특화를 고르면 Lv3 대신 켠다. 조준 · 발사 부품(`TurretPivot` · `ElevationPivot` · `Muzzle`)을 켜진 외형에 다시 연결(지금 단계 외형과 같은 방식).
- `BarrelSpin` · `RadarPivot` 회전, VLS 덮개 경첩은 빌더가 새 모델에서 다시 계산.
- 확인: 새 검사 `-specOnly`(갈래별 외형 · 포구 재연결 · 덮개 열림 · 사선 가림 높이) 스크린샷, `-vlsOnly` · `-variantOnly` 다시 통과.
