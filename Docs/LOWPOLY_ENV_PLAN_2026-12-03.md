# 로우폴리 환경 · 해역 테마 · 밀도와 가시성 — 구현 계획 (2026-12-03)

작성: Claude. **상태: 계획 확정 · Codex 모델 A~H 납품 · 검수 완료(2026-12-05) · 게임 연결 대기(코드 변경 없음, 결정 D1~D7 확정 2026-12-04 — D7 = 해역별 적 도색 4-6)** — 다른 챗이 프로젝트 파일을 고치는 중이라 그 작업이 들어간 뒤 시작한다(7장 충돌 점검). **연결 작업 안내는 9장.**
- 스타일: 사용자 결정 **C안 = 면 단위 명암 + 팔레트**. 시안 `ArtSource/LowPolyEnvMockup_v0/`(01 스타일 비교 · 02 해역 테마 · 03 상호작용 · 04 움직임 · 05 · 06 해역별 적 도색).
- 분담: 모델은 Codex(`Docs/CODEX_MODEL_REQUESTS_LOWPOLY_ENV_2026-12-03.md`), 셰이더 · 배치 · 기능 · 검증은 Claude.
- 이번 요청의 추가 목표: **맵 밀도를 높이되 플레이 중 가시성 문제가 생기지 않게**, **해역마다 테마가 분명히 드러나게**.

---

## 1. 출발점(지금 코드에서 확인한 것)

| 항목 | 현재 | 계획에 주는 뜻 |
|---|---|---|
| 카메라(`QuarterViewCamera`) | 원근, 내려다보는 각 52°, 세로 시야각 45°, 거리 72(휠 58~92), **방향 고정(북쪽 +Z)**. 1m ≈ 16px, 고속정 ≈ 80px, 함선에서 화면 가장자리까지 약 42m(좌우 59m) | 가림은 늘 **물체의 북쪽**에 생긴다 → 규칙을 단순하게 만들 수 있다. 화면 위쪽 끝은 함선 앞 약 56m라 수평선 · 먼 배경은 안 보인다 → 밀도는 **가까운 곳**에서 올려야 한다 |
| 가림 대응 | 없음(가려진 유닛 표시 · 가리는 물체 투명화 모두 없음) | 새로 만든다(3장 V2 · V3) |
| 섬 배치(`IslandField` · `SeaRegion.Profile`) | 구역 110m, 5×5 유지. 군도 섬 수 평균 1.6/구역 · 간격 24m, 수로 = 양안 기슭(높이 4~14m) + 물길 바위섬, 개방해역 86% 빈 구역, 내해 = 플랫폼 30% · 모래톱 30% | 섬 수 · 간격은 **전술 값**이라 그대로 두고, 밀도는 섬 안 · 물가 · 물속에서 올린다 |
| 엄폐 규칙(`Islands`) | 포탄 · 어뢰 · 미사일이 섬에 막힘, 사선(갑판 1.5m)이 섬에 가리면 서로 못 쏘고 못 잡음 | 화면 가림과 전술 가림은 **다른 문제**다. 화면에서 보이게 해도 전술 가림(기습)은 남겨야 한다 → 실루엣은 **탐지된 적만** |
| 재질 | 섬 재질 이름(`MAT_Island*`)을 코드 여러 곳에서 바꿔 끼움, 지형은 `Naval/Coastal Terrain`(부드러운 높이 · 경사 섞기) | 재질 연결을 한곳으로 모으고 팔레트 칸으로 바꾼다 |
| 성능 기준선(`-perfOnly`, 2026-10-12) | 일반 전투 평균 191fps · 배치 672(최대 1,928) · 삼각형 5만 | 밀도를 올려도 배치 평균 1,000 · 삼각형 20만 안 |

---

## 2. 해역 테마 표현

원칙: **테마 = 팔레트 줄 + 상징 요소 2~3개 + 주변 움직임 + 대기(물색 · 안개 · 빛)**. 상징 요소는 그 해역의 전술(이미 `SeaRegion.Profile.Tactics`에 적힌 성격)을 강화하는 쪽으로 고른다.

| | 1 군도 · 열대 | 2 좁은 수로 · 온대 피오르 | 3 개방해역 · 환초 | 4 내해 · 공업 지대 |
|---|---|---|---|---|
| 한 줄 | 옥색 얕은 물에 작은 섬이 빽빽 | 안개 낀 절벽 사이 좁은 물길 | 깊은 청색, 숨을 곳 없음 | 탁하고 잔잔한 얕은 바다, 유전 |
| 전술과의 연결 | 섬 뒤 기습 → 섬은 낮고 넓게, 물가가 잘 보이게 | 피할 곳 좁음 → 물길 경계가 또렷하게(항로 표지 줄) | 숨을 곳 없음 → 높은 물체 거의 없음, 밀도는 수면 · 물속만 | 모래톱 속력 감소 → 모래톱이 반드시 읽히게(경고 부표 · 얕은 물색) |
| 상징 요소 | 산호 선반 · 야자수 · 수상 어촌 | 절벽 면 · 침엽수 · 옛 요새 · 항로 표지 | 고리 환초 · 사주 · 표류물 | 매립 정유섬 · 플레어 불꽃 · 정박 유조선 · 해저 파이프 |
| 지형 띠 sRGB(젖은 모래 / 모래 / 풀 / 풀2 / 절벽) | (0.80,0.66,0.45) / (0.95,0.84,0.60) / (0.47,0.70,0.31) / (0.34,0.58,0.27) / (0.66,0.58,0.48) | (0.42,0.40,0.34) / (0.66,0.62,0.52) / (0.36,0.52,0.30) / (0.27,0.42,0.26) / (0.50,0.50,0.48) | (0.86,0.80,0.66) / (0.99,0.95,0.82) / (0.56,0.74,0.36) / (0.45,0.66,0.32) / (0.80,0.74,0.62) | (0.34,0.32,0.30) / (0.55,0.52,0.46) / (0.42,0.45,0.30) / (0.36,0.38,0.28) / (0.44,0.42,0.40) |
| 물(깊음 / 중간 / 얕음) | (0.10,0.45,0.58) / (0.16,0.60,0.66) / (0.38,0.82,0.76) | (0.12,0.30,0.34) / (0.18,0.40,0.42) / (0.32,0.55,0.52) | (0.05,0.28,0.55) / (0.10,0.48,0.70) / (0.42,0.88,0.84) | (0.10,0.22,0.25) / (0.15,0.30,0.31) / (0.26,0.40,0.38) |
| 안개(지금 값 유지) | 0.0025 | 0.0055 + 물가 낮은 안개 판 | 0.0008 | 0.004, 색은 노을빛 |
| 빛 | 따뜻한 해 · 파란 그늘 | 흰 해 · 회색 하늘 | 강한 해 · 짙은 구름 그림자(`CloudShadows` 그늘 ↑) | 주황빛 해 · 플레어 점광 |
| 주변 움직임 | 갈매기(지금) · 섬 사이 어선 · 돌고래 ↑ | 안개 흐름 · 갈매기 적게 · 표지등 깜박임 | 고래 ↑ · 구름 그림자 · 표류물 흔들림 | 플레어 불꽃 · 유조선 등 · 오일 펜스 출렁임 |
| 시안 | `02_region_themes.png` 1번 | 2번 | 3번 | 4번 |

- 시안의 해역 4종은 같은 섬에 팔레트와 식생만 바꾼 것이다. 실제로는 상징 요소(Codex B · D · E · F)가 들어가야 테마가 완성된다.
- 밤(`DayNight`)은 팔레트를 따로 두지 않고 빛으로 처리한다(해역별 달빛 색 · `ENV_Lamp` · `LampPoint` 등불). 수로는 표지등, 내해는 플레어가 밤의 상징이 된다.
- 시작 화면 아군 군항(`NavalBaseMenu`)은 군도 팔레트로 통일만(구조 변경 없음).

---

## 3. 밀도를 올리면서 가시성을 지키는 규칙

### V1. 밀도는 "가리지 않는 층"부터 채운다
| 층 | 높이 | 가림 | 밀도 방침 |
|---|---|---|---|
| L0 평면 · 물속 | 0.3m 이하 | 없음 | **가장 많이**: 산호 · 해초 · 모래 물결 · 물빛 띠 · 포말선 · 표류물 · 해저 파이프 · 도로 (물속 것은 4-1 수중 투영으로 보인다) |
| L1 낮음 | 2.5m 이하 | 북쪽 2m 정도 | 섬 · 기슭 어디나, 물가에도 |
| L2 중간 | 6m 이하 | 북쪽 5~11m | 섬 안쪽, 높이 예산(V2) 지킴 |
| L3 상징물 | 14m 이하 | 북쪽 11~25m | 섬마다 1~2개, 섬 남쪽 절반만 |

구역(110m)당 목표 수(3×3 구역 안에서만 만든다 — V6):

| | L0 | L1 | L2 | L3 |
|---|---|---|---|---|
| 군도 | 산호 · 모래 물결 6~10, 어망 0~2 | 섬마다 지금의 2배 | 섬마다 지금 수 유지(배치만 높이 예산으로) | 섬당 ≤ 1(기지 섬 ≤ 2) |
| 수로 | 기슭 도로 · 철로 이어짐, 물가 안개 판 | 기슭 40m 구간마다 4~6, 항로 표지 40m마다 양안 번갈아 | 기슭 안쪽 10m 뒤로 구간마다 2~3(침엽수 묶음 · 절벽 면) | 구간 4개마다 1(옛 요새) |
| 개방해역 | 표류물 0~1, 사주 10%, 고리 환초 8%(빈 구역 일부를 바꿈) | 기상 부표 0~1 | 환초 야자 2~3 | 없음 |
| 내해 | 해저 파이프 1~2, 오일 펜스 0~1, 모래톱(지금) | 모래톱 경고 부표(모래톱마다 2~3) | 정박 유조선 10% | 매립 정유섬의 플레어 탑 |

### V2. 높이 예산(배치 규칙 — 섬 · 기슭 · 군항 모두)
- 카메라가 북쪽을 보고 52° 내려다보므로 높이 h인 물체는 북쪽 수면을 화면 가운데에서 0.78h, 화면 위쪽 끝에서 최대 1.77h 가린다.
- **규칙: L2 · L3는 "그 자리에서 북쪽(+Z) 해안선까지 거리 d ≥ 1.5h"인 곳에만**. 섬의 북쪽 해안 띠는 L0 · L1만.
- 수로 기슭은 물길 방향이 스테이지마다 달라서 **카메라 쪽(남쪽을 향한) 기슭**이 물길을 가린다 → 그 기슭은 물가 8m 안 L1까지, 기슭 지형 능선(지금 4~14m)도 물가 12m 안에서는 높이 상한을 둔다(D4 확정: 물가 12m 안 6m 상한).
- 적 군항: 안벽 가장자리 12m 안은 L1까지(보스전 시야).
- 배치 코드가 규칙을 어긴 자리를 버리고 다른 자리를 찾는다. 검사 `-visibilityOnly`가 어긴 수를 센다(0이어야 통과).

### V3. 가리는 물체 투명화(디더)
- 환경 셰이더(`Naval/LowPoly`)가 전역 배열 `_NavalReveal[8]`(위치 · 반경)을 읽어, **화면에서 그 점을 덮고 있으면서 카메라에 더 가까운 조각**을 디더(망점)로 지운다. 반투명 정렬 문제 없이 불투명 그대로 처리.
- 대상(최대 8): 기함 · 추적 중인 표적(`EnemyTracker`) · 탐지된 적 중 가까운 순 · 날아오는 미사일 중 가장 급한 것.
- 지우는 반경은 대상 크기 + 2m, 가장자리 1.5m에서 서서히. 섬 지형(L0 · 해안)은 지우지 않고 L2 · L3 소품과 절벽 면만(섬이 통째로 사라지면 엄폐가 읽히지 않는다).

### V4. 가려진 유닛 실루엣
- 섬 지형에 가려진 유닛을 단색 윤곽으로 그린다(URP 렌더러 기능 — `Assets/Settings/PC_Renderer.asset`에 덧붙일 사용자 정의 기능, 그릴 렌더러 목록을 코드가 넘김 → 레이어를 바꾸지 않아 판정에 영향 없음).
- **탐지된 적만**(`TargetingSystem.DetectedSurface` 등): 섬 그림자 속 미탐지 적은 그리지 않는다 → 군도의 "섬 뒤 기습"이 그대로 남는다. 아군 호위함 · 기함은 늘.
- 색은 적아 표식과 같은 문법(적 붉은색 · 아군 청록 · 기함 흰색), 모양 표식(▼ ◆)은 지금 `IdentityMarkersUI` 그대로.

### V5. 색 문법(환경이 유닛 · 위협 색을 빼앗지 않게)
- **예약 색**: 적 붉은색(`EnemyPaint` #CC2119 · `Emergency Red`) = 적 · 적 시설만, `Warning Yellow` = 상호작용 · 위험(부술 수 있는 것, 모래톱)만, 청록 = 아군. 민간 지붕 · 부표 · 산호에 쓰지 않는다 → 지금의 붉은 항로 부표(`ENV_ChannelBuoy_Red`)는 흰색으로 바꾼다(D5 확정).
- 환경 팔레트는 채도 상한(HSV S ≤ 0.65, 예약 색 제외), 유닛은 환경보다 명도 대비가 크게(시안 C에서 회색 함선이 녹색 · 청록 위에서 잘 보였다).
- **포말 고리 = 막힘**: 부딪히는 것만 수면에 흰 포말 고리. L0 장식은 고리 없음.
- 물속 장식은 밝은 색만, 어둡고 길쭉한 모양 금지(잠수함 · 기뢰 · 어뢰 자국과 혼동).

### V6. 전투 중 정숙
- 적이 80m 안에 있으면: 민간 어선은 섬 뒤로 빠지거나 흐려지고, 새 떼 수 절반, 폐허 연기 기둥은 높이 10m · 진하기 60%로 제한.
- 장식 연기 · 불은 폭발 표시와 겹치지 않게 진하기를 낮게(지금 `Explosions`의 `counted: false` 장식 규칙 유지).

### V7. 3×3 장식 고리
- 섬 본체 · 판정은 지금처럼 5×5 구역 유지(같은 판 같은 섬). L0 · L1 장식은 **함선 둘레 3×3 구역(330m)에서만 시드로 만들고** 멀어지면 치운다(화면은 약 120×84m라 충분). 되돌아오면 시드로 같은 모습.

---

## 4. 시스템 설계

### 4-1. 렌더 기반
- **`Naval/LowPoly` 셰이더**(새, `Art/Shaders/NavalLowPoly.shader`): 화면 미분 면 법선 · 재질 색 × 팔레트 · 면마다 ±5% 명도 흔들림 · 정점 색 R 바람 흔들림 · `_NavalReveal` 디더 · 구름 그림자 쿠키 · 안개(`multi_compile_fog` — 플레이어 빌드 변형 누락 주의) · 피격 번쩍임 · 밤 `ENV_Lamp` 발광.
- **지형 띠 모드**: `Naval/Coastal Terrain`을 같은 셰이더의 지형 모드로 바꾼다 — 높이 · 경사로 **딱 끊기는 띠**(젖은 모래 / 모래 / 풀 2톤 / 절벽) + 노이즈로 경계 흔들기. 면 색이 아니라 픽셀 띠라 부채꼴 삼각형에서도 톱니가 없다(시안에서 확인).
- **바다**(`NavalOcean.shader` · `ShoreWaterMask`): FFT 파도 · `ShipVisualSway` 높이 읽기는 그대로. 색만 깊이 · 해안 거리로 3단 띠 + 해안 포말선(실선 + 끊긴 두 번째 선, 밀려왔다 빠짐) + 깊은 물 얼룩.
- **수중 투영**(2026-12-04 A 검수에서 추가): 바다 셰이더는 불투명(`Queue Geometry-10`, `ZWrite On`)이라 물속 L0(산호 · 해초 · 모래 물결 · 해저 파이프)는 그대로 두면 **보이지 않는다**. 함선 둘레 약 256m를 위에서 직교 카메라로 물속 장식 층만 색 텍스처(1024²)에 찍고(`ShoreWaterMask`가 해안 거리 마스크를 만드는 것과 같은 방식, 함선이 일정 거리 움직일 때만 다시 찍음), 바다 셰이더가 깊이만큼 흐리게 물빛에 섞는다. 바다를 반투명으로 바꾸는 방식은 정렬 · 비용 · 지금 물빛이 바뀌는 문제가 있어 쓰지 않는다. 새 `View/SeabedProjection.cs`, 고침 `NavalOcean.shader`.
- **테마 데이터**(새, `World/SeaTheme.cs`): 프로젝트 방식대로 코드 표(에셋 손작업 없음). 해역마다 팔레트 칸 색 · 지형 띠 · 물 3색 · 빛 · 식생 종류 · 상징 요소 목록 · 밀도 목표. `SeaRegion.Profile`이 테마를 가리키고, 해역 밖(훈련 · 검사)은 군도 테마.
- **재질 연결 한곳**(새, `World/LowPolyMaterials.cs`): FBX 재질 이름 → 팔레트 칸 → 테마별 공유 재질. 지금 `IslandBuilder.Art` · `IslandBuilder.Kit` · `EnvironmentArt` · `HarborBuilder`에 흩어진 바꿔 끼우기를 여기로.
- 절차형 섬 · 기슭 메시(`IslandBuilder` · `IslandBuilder.Bank`): 꼭짓점 공유(11-22 부드러운 법선) 대신 삼각형 크기를 1.5~3m로 고르게.

### 4-2. 가시성
- `View/OcclusionReveal.cs`(새): 매 프레임 대상 8개를 골라 `_NavalReveal` 전역 값으로.
- 실루엣 렌더러 기능(새, `Art/Rendering/SilhouetteFeature.cs`) + `PC_Renderer` · `Mobile_Renderer`에 등록.
- 배치 높이 예산: `IslandBuilder.Decor` · `IslandBuilder.Kit` · `IslandBuilder.Bank` · `HarborBuilder`의 배치 함수가 공용 `PlacementRules.Allowed(위치, 높이, 섬)`을 거친다.

### 4-3. 밀도 · 테마 장식
- `World/ThemeDressing.cs`(새): 3×3 구역의 L0 · L1 장식을 테마 표대로 시드 배치 · 정리. `IslandField`의 구역 생성 · 제거에 걸어 둔다.
- 같은 모델이 많은 L0 · L1은 `View/DecorInstancer.cs`(새, `Graphics.RenderMeshInstanced`)로 한 번에 그린다. 섬 하나를 조립한 뒤 움직이지 않는 부분은 `StaticBatchingUtility.Combine`(움직이는 `Pivot_*` 아래는 뺀다).

### 4-4. 움직임
- `View/AmbientMotion.cs`(새): `EnvironmentArt`의 회전 · 흔들림 · 출렁임을 흡수하고, 크레인 붐 · 덮개 열림 · 표지등 · 플레어 · 어선 순회를 배열로 한 번에 갱신. 함선에서 170m 밖은 멈춤.
- 식생 · 깃발 · 그물: 셰이더 바람(정점 색 R), CPU 비용 없음.
- 기지 경보: 기함이 기지 섬 120m 안에 들면 탐조등이 기함을 따라가고(`BaseSearchlight` 확장) 경광등 · 미사일 덮개가 열린다.

### 4-5. 상호작용
**(가) 기지 역할 상징물 = 적 고정 시설**(`ObservationPost` · `CoastalBattery`와 같은 틀: 표적 등록 · 체력 · 잔해). 새 `Enemies/BaseRoleStructure.cs`. 효과는 아래 값으로 시작(D2 확정 — 플레이 확인 뒤 조정, M1은 연료 · 레이더만):

| 역할 | 살아 있는 동안 | 부수면 |
|---|---|---|
| 레이더 | 기지 250m 안 적 탐지 +20% | 이 스테이지 적 증원 간격 +15% |
| 미사일 | 섬의 해안 미사일 포대 발사 간격 −20% | 섬의 포대 전부 정지 |
| 헬기 | 기함이 150m 안이면 40초마다 자폭 드론 2기 | 출격 중지 |
| 보급 | 섬의 포대 · 시설 초당 1% 수리 | 선체 수리 8% + 경험치(구조 활동과 같은 보상 계열) |
| 연료 | — | 유폭: 반경 15m 적 · 시설에 60 피해(정박한 적 배 포함) |
| 잠수함 | 이 스테이지 잠수함 가중치 ×1.3 | 잠수함 가중치 ×0.6 |

**(나) 부술 수 있는 소품 = 표적 아님**: 자동 무장이 탄을 낭비하지 않게 표적 등록을 하지 않는다. 폭발 반경(`Explosions.Spawn`)과 섬에 막힌 탄의 착탄점이 닿으면 `_Ruin` · `_Debris`로 바뀐다(나무 쓰러짐 · 상자 흩어짐 · 흙먼지). 새 `World/DestructibleProp.cs`. 착탄점을 알리려면 `Projectile` · `Missile`에 한 줄씩 필요하다 → 7장 충돌 주의.

**(다) 반응 연출**: 포성 근처 새 떼 이륙 · 물개 입수 · 부표가 항적에 흔들림 · 빗나간 탄 물기둥(지금 있음).

**(라) 전장 이벤트**: `FieldEventDirector`에 "기지 습격"(시간 안에 역할 상징물 파괴 → 보상) 추가 검토(군도만).

### 4-6. 해역별 적 도색 · 표식 (2026-12-04 추가 — 시안 `ArtSource/LowPolyEnvMockup_v0/05·06`(색) · `07·08`(깃발 · 상부 구조물 옆벽 문장), 사용자 확정)

해역마다 적 세력이 다르게 보이게 한다. 단, **"적이다"는 판단은 해역과 상관없이 즉시** 되어야 하므로 고정 요소와 해역 요소를 나눈다.

**고정(모든 해역 같음)**: 테라코타 갑판(`EnemyPaint.Deck`) · 무장 · 붉은 포인트(`Emergency Red`) · 함형 실루엣. 잠수함 · 항공기 도색은 지금 그대로.

**해역 요소(바뀜)**: 선체 색 · 상부 구조물 색 · 무늬 · 문장. 문장은 **갑판에 그리지 않고**(시안에서 갑판 문장은 테라코타와 겹쳐 지저분했다) **상부 구조물 옆벽 + 마스트 깃발** 두 곳에 단다(사용자 결정 — 처음엔 선체 옆면 중간이었으나 전투 화면에서 너무 작아 옮김).

| 해역 | 세력 느낌 | 선체 기본 / 무늬 색 | 상부 기본 / 무늬 색 | 무늬 | 문장 |
|---|---|---|---|---|---|
| 군도 | 연안 매복 함대 | `#26403B` / `#576338` | `#4C5E52` / `#667347` | 띠 위장 | ★ 별 |
| 좁은 수로 | 수로 경비대 | `#8F968C` / `#292B2B` | `#A3A89E` / `#383B38` | 분할 위장 | ≫ 겹화살 |
| 개방해역 | 원양 정규 함대 | `#BDC7D1` / `#475466` | `#CCD4DB` / `#576375` | 대즐 | ⊕ 고리 |
| 내해 | 개조선 섞인 공업 세력 | `#AD9975` / `#804A2B` | `#9E998C` / `#6B6B66` | 덧댄 패치 | ⚙ 톱니 |

색은 시안 렌더 기준 sRGB(유니티 `Color`에 그대로 넣는 값). 게임 조명에서 다시 맞추되 아래 대비 기준을 지킨다. 문장 색은 모든 해역 크림 `#F2DBA8`.

**상부 구조물 옆벽 문장**(2026-12-04 사용자 결정 — 처음 안 "선체 옆면 중간"에서 옮김)
- 왜 옮겼나: **게임 함선은 실제보다 작다**(고속정 5.3m · 초계함 14m · 현대식 초계함 20m, 건현 0.3~0.8m). 카메라가 52° 내려다봐 옆면이 세로로 약 0.62배 눌려 보이므로, 선체 옆면 문장은 1080p 전투 화면에서 12×7px로 "크림색 점"이었다. 상부 구조물 옆벽은 갑판 위로 높이 서 있어 **16~17×10px**(면적 약 2배)로 모양이 읽힌다(시안 07 · 08 측정).
- 자리: 갑판 위 상부 구조물(함교 · 격납고 · 마스트 받침)의 **좌우 옆벽 중 가장 크고 평평한 면** 가운데, **좌우 양쪽**(카메라가 늘 북쪽을 보므로 남쪽을 향한 쪽이 보이고, 배가 돌면 반대쪽이 보인다). 창 · 무장 · 레이더 판을 피한다.
- 크기: 벽 높이의 78%, 벽 길이의 85% 중 작은 쪽(최대 1.6m). 시안 측정값: 고속정 0.41m · 어뢰정 0.53m · 초계함 0.87m · 방공 호위함 0.78m · 현대식 초계함 0.89m.
- **0.4m가 안 들어가면 빼고 깃발만**(시안에서는 미사일정 — 상부 옆벽이 짧고 낮다).

**마스트 깃발**
- 자리: 가장 높은 마스트 꼭대기 **위**에 짧은 깃대를 더 세우고 그 끝에 단다(`FlagPoint` = 마스트 꼭대기). 아래로 늘어뜨리면 마스트가 낮은 소형정은 깃발이 함교 속에 묻힌다(시안에서 확인). 마스트가 없는 소형정은 선미에 짧은 깃대(1.2m).
- 높이: 깃발 **아래 끝**을 깃발이 차지하는 자리(깃대 앞 0.5m ~ 깃발 끝, 좌우 ±0.9m) 안 모든 형상의 최고점 + 0.12m에 둔다. 회전 레이더는 도는 반경까지 넣는다. 깃대는 그 높이까지 늘린다(0.9~2.5m). Codex H 1차 납품은 마스트 꼭대기에서 아래로 늘어뜨려 15척 모두 함교 · 마스트에 4~42% 묻혔고, 이 규칙으로 다시 놓으면 0%가 된다(2026-12-04 검사, `ArtSource/LowPolyEnvMockup_v0/flag_overlap_check.png` · `check_flag_overlap.py`). 게임 코드도 `sockets.json`의 `flag.bottom`을 쓰되, 값이 없으면 같은 규칙으로 직접 잰다.
- 크기: 폭 = 배 길이의 13%(0.9~2.6m), 높이 = 폭의 0.62. 1080p 전투 화면에서 초계함급 48~50×22~32px(모양까지 읽힘), 소형정 16~19×10~12px(색 · 붉은 띠는 읽힘) — 시안 07 · 08 측정.
- 무늬: 바탕 = 해역 상부 무늬색(어두운 쪽), 가운데 크림 문장, 깃대 쪽 세로띠 = 적 붉은색(`#CC2119`). 붉은 띠 덕분에 회색 계열인 수로 · 개방해역 세력도 깃발만 보고 적인 줄 안다.
- 움직임: 정점 색 R(깃대 0 → 끝 1)로 셰이더 바람에 펄럭임(CPU 비용 없음). 방향은 배 진행의 반대(선미 쪽)로 고정 — 실제 바람 방향 계산은 하지 않는다.
  - 공식(정점 셰이더, 깃발 로컬 축): 위상 φ = 2π(1.6·시간 − 1.3·R + 배마다 다른 값), 옆으로 = 0.16·폭·R·sin φ, 위아래 = 0.04·폭·R·sin(2φ+1) − 0.05·폭·R². 깃대 쪽은 R=0이라 움직이지 않는다. 시안 `ArtSource/LowPolyEnvMockup_v0/09_flag_wave.gif`(2026-12-05, `build_flag_wave.py`).
  - 저폴리 칸(가로 6칸)이 접힌 면처럼 보여 스타일과 맞는다. 배 속도에 따라 진폭을 키우는 것은 선택(렌더러 속성 하나).
  - **셰이더 규칙(2026-12-05 확정)**: 흔들림 값을 정점마다 바로 sin으로 계산하지 말고, **고정된 세로 칸 경계 7곳**(깃대에서 0 · 0.2 · 0.3625 · 0.525 · 0.6875 · 0.84375 · 1, R 기준)에서 계산해 그 사이를 직선으로 잇는다(칸 찾기 비교 6번). 바탕 정점은 모두 경계 위라 값이 같고, 칸 안쪽에 있는 문장 정점은 바탕 판과 같은 평면에 남아 묻히지 않는다. FBX의 정점 색 R은 선형 값(깃대에서 거리 ÷ 1.6) 그대로 유니티에 들어간다(Blender로 다시 읽으면 sRGB로 바뀌어 보이니 검사할 때 주의). 납품본 렌더 `10_flag_wave_delivered.gif`.
  - **조건**: 깃발 문장이 바탕 위 0.005m에 떠 있는 따로 된 면이면, 바탕이 세로 칸 경계에서 접힐 때 문장 삼각형이 접는 선을 가로질러 바탕 속에 묻힌다(시안에서 확인). 문장 면을 세로 칸 경계선에서 잘라 두면 해결된다(시안 GIF는 이렇게 잘라 렌더함, 깃발 약 240삼각형) — Codex 요청 H 참고.

**가시성 · 성능 규칙**
- 선체와 물의 밝기 차이 ≥ 25%(시안: 군도 83% · 수로 62% · 개방 69% · 내해 81% — 모두 통과).
- 갑판과 물 대비가 낮은 해역(시안 수로 14%, 지금 도색 11%)은 색조 차이로 구분된다. 게임에서 부족하면 갑판 가장자리 띠를 밝게 한다(해역 공통 처리).
- 깃발 · 문장은 배 자식 렌더러로 붙여 **배가 숨으면 같이 숨는다**(미탐지 적의 위치를 깃발이 알려 주면 안 됨). 실루엣(V4)에서는 빼고 선체만.
- 깃발 · 문장 메시는 해역별 1개씩 공유(재질 4종), 배 50척에도 배치 +100 이하가 목표 — `-perfOnly`로 확인.

**구현(Claude)**
- `View/RegionLivery.cs`(새): 해역 → 선체 · 상부 두 색, 무늬 번호, 문장 번호, 깃발 메시. `SeaTheme`이 생기면 그 안으로 옮긴다.
- `View/EnemyPaint.cs`(고침): 지금은 갑판 · 항공기만 칠한다 → `enemy hull grey` · `naval blue grey` 등 선체 · 상부 재질도 해역 색으로. 재질 사본 캐시 키를 (원본 재질, 해역)으로. 호출부(`EnemyController` · `HybridBattleshipBoss` · `UI/CodexPreview`)는 지금 해역을 넘기기만 한다. 도감(`CodexPreview`)은 그 적이 처음 나오는 해역 도색으로.
- `View/EnemyInsignia.cs`(새): `FlagPoint` · `EmblemPoint_P/S` 자리에 깃발 · 문장 메시를 붙인다. 자리 정보는 Codex가 주는 `sockets.json`(적 FBX를 고치지 않으려고 표로 받는다), 없는 모델은 자동 추정(가장 높은 정점 = 마스트 꼭대기, 옆에서 수평 광선을 쏘아 갑판 위 가장 큰 평평한 옆벽 — 시안 스크립트 `build_enemy_insignia.py`의 `place_super_emblem`과 같은 방식).
- 무늬는 P1의 `NavalLowPoly` 셰이더에 "위치 기준 무늬 칸"을 더해서(시안처럼 월드가 아니라 **배 기준 좌표** — 배가 움직여도 무늬가 따라가게). 그래서 단계를 둘로 나눈다: **1단계 색 + 깃발 + 상부 문장**(셰이더 무관, P1 전에도 가능) → **2단계 무늬**(P1 뒤).
- 확인: 새 `-liveryOnly`(해역 4종 × 대표 적 6종 줄 세워 캡처 + 선체/물 대비 수치 + 깃발 · 문장 붙은 수 = 대상 수) · `-perfOnly`.

---

## 5. 단계

| 단계 | 내용 | Codex 필요 | 손대는 파일(예정) | 확인 |
|---|---|---|---|---|
| **P0 준비** | 다른 챗 작업이 들어간 뒤 새 브랜치. 기준 캡처 · 성능 | — | 없음 | `-envOnly` `-baseIslandsOnly` `-harborBossOnly` `-seaOnly` `-perfOnly` |
| **P1 렌더 기반** | 셰이더 · 지형 띠 · 바다 띠 · 테마 표 · 재질 연결 | 아니오(지금 모델로 됨) | 새: `NavalLowPoly.shader` `SeaTheme.cs` `LowPolyMaterials.cs` `SeabedProjection.cs` / 고침: `IslandBuilder(.Art/.Kit/.Bank)` `EnvironmentArt` `HarborBuilder` `NavalOcean.shader` `NavalCoastalTerrain.shader` `ShoreWaterMask` `SeaAtmosphere` `SeaRegion` | 같은 검사 + 해역 4종 캡처 |
| **P2 가시성** | 높이 예산 · 디더 · 실루엣 · 색 문법 | 아니오 | 새: `OcclusionReveal.cs` `SilhouetteFeature.cs` `PlacementRules.cs` / 고침: `PC_Renderer.asset` `Mobile_Renderer.asset` 배치 함수들 | 새 `-visibilityOnly` |
| **P3 밀도 · 테마** | 3×3 장식 고리 · 인스턴싱 · 해역별 상징 요소 · 주변 움직임 | 예(B · D · E · F) — 오기 전엔 지금 소품으로 | 새: `ThemeDressing.cs` `DecorInstancer.cs` / 고침: `IslandField` `SeaLife` | `-visibilityOnly` `-perfOnly` |
| **P4 움직임** | 움직임 관리자 · 바람 · 기지 경보 | 일부(Pivot 있는 모델) | 새: `AmbientMotion.cs` / 고침: `EnvironmentArt` `BaseSearchlight` | `-envOnly` 연속 캡처 |
| **P5 상호작용** | 기지 역할 · 부술 수 있는 소품 · 이벤트 | 예(C) — 오기 전엔 임시 상자 | 새: `BaseRoleStructure.cs` `DestructibleProp.cs` / 고침: `Projectile` `Missile` `Explosions` `CoastalBatteryField` `EnemySpawner` `TargetingSystem` `FieldEventDirector` | `-baseIslandsOnly` + 새 검사 |
| **P6 Codex 연결** | 납품마다 바꿔 끼우고 기록 — **A~H 납품 완료(2026-12-05), 연결 안내 9장** | — | `Resources/Environment/LowPoly/...`(새 폴더), `ARCHITECTURE.md` | 해당 검사 |
| **P7 적 해역 도색**(4-6) | 1단계 색 · 깃발 · 상부 문장 → 2단계 무늬(P1 뒤) | 예(요청서 H — 깃발 · 문장 메시 · `sockets.json`) | 새: `RegionLivery.cs` `EnemyInsignia.cs` / 고침: `EnemyPaint` `EnemyController`(호출 한 줄) `HybridBattleshipBoss`(한 줄) `UI/CodexPreview`(한 줄) | 새 `-liveryOnly` · `-perfOnly` |

**첫 마일스톤(M1, 사용자 플레이 확인)**: 군도 한 해역만 P1 + P2 + P3(지금 소품) + P5의 연료 · 레이더 2종(임시 모델). 느낌 · 가시성 · 성능을 본 뒤 나머지 해역으로.

---

## 6. 검증 · 성능 목표

- 새 `-visibilityOnly`(`CombatVerificationRunner.Visibility.cs` 새 partial):
  1. 높이 예산 위반 수 = 0(배치된 L2 · L3마다 북쪽 해안선 거리 ≥ 1.5h).
  2. 가림 표본: 섬 둘레 60m 안 수면 200곳에 고속정을 놓고 카메라에서 선체 상자 9점으로 광선 → 디더 · 실루엣이 없을 때 "통째로 가림" 비율, 디더 · 실루엣이 있을 때 탐지된 적의 "안 보임" 0%.
  3. 해역 4종 × 낮 · 밤 캡처, 기습 확인(미탐지 적은 실루엣 없음).
- `-perfOnly` 일반 전투: 평균 60fps 이상(이 PC 기준 지금 191), 배치 평균 ≤ 1,000, 삼각형 ≤ 20만, 프레임당 GC 증가 없음.
- 전체 회귀 검사는 사용자 요청 때만(관련 검사만 돌린다).

---

## 7. 충돌 점검(다른 챗 작업)

2026-12-03 `git status` 기준 다른 작업이 고치고 있는 파일 중 이 계획과 겹치는 것:

| 파일 | 겹치는 단계 | 대응 |
|---|---|---|
| `Combat/Projectile.cs` · `Combat/Missile.cs` · `Combat/ITargetable.cs` | P5 | 그 작업이 들어간 뒤에만. 착탄점 알림 한 줄씩 |
| `Enemies/ObservationPost.cs` · `Enemies/CoastalBattery.cs` | P5(같은 틀 참고 · 포대 효과) | 그 작업이 들어간 뒤 |
| `Dev/CombatVerificationRunner*.cs` | P2 이후 검사 | 새 partial 파일로 분리, 기존 파일은 등록 한 줄만 |
| `Resources/Environment/Military/MIL_Island_*.fbx` · `Nature/NAT_IsletBase.fbx`(수정됨) | P1(재질 연결) | 그 수정이 들어간 FBX 기준으로 작업 |
| `View/EnemyPaint.cs` · `Enemies/EnemyController.cs` · `Enemies/HybridBattleshipBoss.cs` · `UI/CodexPreview.cs` | P7 | 시작 전 `git status`로 확인. 호출부는 해역을 넘기는 한 줄씩만 |
| `ARCHITECTURE.md` · `AGENTS.md` | 문서 | 이 두 문서는 **지금 고치지 않았다**. 시작할 때 `AGENTS.md` 문서 표에 이 계획 · 요청서 한 줄 추가 |

P1 ~ P4는 위 전투 파일과 겹치지 않는다(월드 · 뷰 · 셰이더 쪽). 시작 전에 `git status`로 다시 확인한다.

---

## 8. 결정 사항 (2026-12-04 사용자 확정 — 추천안 그대로)

| # | 질문 | 결정 |
|---|---|---|
| D1 | 가려진 유닛 실루엣을 누구에게? | **확정** — 탐지된 적 + 아군만(기습 유지) |
| D2 | 기지 역할 6종 효과 · 수치(4-5 표) | **확정** — 표의 값으로 시작, M1에서는 연료 · 레이더만 |
| D3 | 부술 수 있는 소품을 표적에서 빼기 | **확정** — 뺀다(자동 무장 탄 낭비 방지) |
| D4 | 수로 카메라 쪽 기슭 물가 높이 상한(기슭 실루엣이 조금 낮아짐) | **확정** — 물가 12m 안 6m 상한 |
| D5 | 붉은 항로 부표 → 흰색(붉은색은 적 전용) | **확정** — 흰색으로 바꾼다 |
| D6 | 밤 팔레트 따로 둘지 | **확정** — 따로 두지 않고 빛으로 |
| D7 | 해역별 적 도색(2026-12-04 시안 05 · 06) | **확정** — 색 컨셉은 시안대로, 문장은 갑판이 아니라 **상부 구조물 옆벽 + 마스트 깃발**(4-6, 시안 07 · 08) |

---

## 9. 연결 작업 요청 — Codex 납품본을 게임에 넣기 (2026-12-05, Claude)

**Codex 요청 A~H 전부 납품 · 검수 완료**(검수 기록: `Docs/CODEX_MODEL_REQUESTS_LOWPOLY_ENV_2026-12-03.md` 끝 "검수 결과" 절들). 이제 남은 것은 게임 코드 쪽 연결이다. 이 장은 그 작업을 맡는 쪽(코드 작업 채팅)이 바로 시작할 수 있게 모델별 연결 대상 · 규칙 · 주의점을 모은 것이다. 시작 전 7장대로 `git status`로 겹치는 파일을 확인한다.

### 9-1. 납품 위치와 가져오기 규칙

| 묶음 | 위치 | 내용 |
|---|---|---|
| 환경 62종(B~G) | `ArtSource/LowPolyEnv_v1/` | FBX · blend · `build*.py` · `verify.py` · **`manifest.json`**(모델마다 `name` `file` `theme` `heightClass` `tris` `bounds` `materials` `points` `snaps` `pivots` `collision` `notes`) · 미리보기 PNG |
| 적 해역 표식(H) | `ArtSource/EnemyRegionLivery_v1/` | `FLAG_Enemy_<해역>` ×4 · `EMB_Side_<해역>` ×4 · `FLAG_Pole_Short` · **`sockets.json`**(적 15척) |

- **게임 폴더**: 새 폴더 `Assets/_Game/Resources/Environment/LowPoly/<테마 글자>/`로 복사한다(B · C · D · E · F · G, H는 `.../LowPoly/Livery/`). 기존 `Environment/Military` · `Nature` · `Islands`의 FBX와 `.meta`는 덮어쓰지 않는다 — 바꿔 끼우기는 코드에서(`LowPolyMaterials` · 배치 함수).
- **가져오기 설정**: 기존 환경 FBX와 같게(Scale Factor 1, Convert Units 끔). 법선은 Import(플랫으로 내보냄 — 셰이더도 화면 미분으로 면 법선을 다시 구한다). 정점 색은 **선형 값**이다(R = 바람 세기). 인스턴싱 · `StaticBatchingUtility`로 합칠 모델만 Read/Write.
- **축**: manifest 좌표는 유니티 축(m). 방향이 있는 모델은 **바다 = 모델 +Z**(Blender +Y), 육지에 붙는 점 = 빈 노드 `ShoreConnection`. `IslandBuilder.PlaceAnchored`로 해안에 맞춰 돌린다. 대상: `NAT_StiltVillage` · `MIL_SubPen`(+`_Ruin`) · `IND_MooredTanker` · `ENV_BankRoad/Rail` · `HBR_Layout_*`.
- **`collision`**: `solid` = 판정 있음(볼록 메시 또는 렌더러 범위 상자 — 지형은 Terrain 레이어 13), `none` = 판정 없음(장식), 상자 목록(G만) = 그 상자만 판정(유니티 축, 모델 기준).
- **메시 구성**: 정적 모델은 메시 1개(재질별 서브메시). 예외 — 섬 지형(`heightClass: Terrain`)은 `<이름>_Visual` + `Shelf`(물속 선반 — 판정 없음, 수중 투영 층), `_Debris`는 조각 6개(`Debris_01~06`), `Pivot_*` 아래 움직이는 부품은 따로.
- **빈 노드 이름**: 요청서 0-4 표 그대로(`Pivot_*` 축은 manifest `pivots[].axis`, `Snap_*`, `SmokePoint` · `FirePoint` · `LampPoint` · `SignalPoint` · `TargetPoint`, `ShoreConnection`).
- **재질**: 텍스처 없음, 재질 이름 = 팔레트 칸(요청서 0-3 표). 새 칸 `ENV_Roof` `ENV_Plaster` `ENV_Canvas` `ENV_Coral` `ENV_Seabed` `ENV_Kelp` `ENV_Asphalt` `ENV_PipeSteel` `ENV_Flare` `LIV_Field` `LIV_Emblem` `LIV_Trim`을 `LowPolyMaterials` 표에 넣는다. 발광은 `ENV_Lamp`(밤) · `ENV_Flare`(늘). 예약 색(`Emergency Red` = 적 시설, `Warning Yellow` = 위험 · 상호작용)은 해역이 바뀌어도 고정.

### 9-2. 묶음별 연결 대상

| 묶음 | 모델 | 연결할 곳 · 단계 | 규칙 · 주의 |
|---|---|---|---|
| **B 군도** | `NAT_Palm_LP`(L2) · `NAT_CoralPatch_A/B/C` · `NAT_SandRipple` · `ENV_FishTrap`(L0) · `NAT_Mangrove` · `ENV_FishingSkiff_LP`(L1) · `NAT_StiltVillage`(L2, `LampPoint` 3) · `NAT_AtollIsle_S/M`(지형) | `ThemeDressing`(L0 · L1, 3×3 구역) · `IslandBuilder.Decor/Kit`(L2) · 섬 모양 후보에 환초 섬 S/M 추가 — P1 · P3 | 물속 L0(산호 · 모래 물결)는 바다가 불투명이라 **수중 투영(`SeabedProjection`)이 있어야 보인다**. 야자 · 그물만 R 바람. 어선은 `AmbientMotion` 순회(V6 전투 중 정숙) |
| **C 기지 역할** | `MIL_RoleRadar/Missile/Heli/Supply/Fuel` · `MIL_SubPen` · `MIL_FuelTank_LP` 각각 본체 + `_Ruin` + `_Debris` · 장식 `MIL_Sandbags` · `MIL_AlarmPole` · `MIL_CamoNet` | `BaseRoleStructure`(P5 — 표적 등록 · 체력 · 파괴 시 `_Ruin`으로 바꾸고 `_Debris` 흩기) · 장식은 `IslandBuilder.Kit` | `Pivot_Radar`(Y축 회전) · `Pivot_HatchL/R`(X축, 기지 경보 때 열림 — P4). `_Ruin`에는 붉은 표시가 없다(부서지면 표적 아님이 바로 읽힘). `TargetPoint` = 조준점, `SignalPoint` = 경광등, `FirePoint` · `SmokePoint` = 파괴 뒤 불 · 연기(연료는 `FirePoint` 3개). `MIL_CamoNet`은 R 바람. **M1은 레이더 · 연료만** |
| **D 수로** | `NAT_CliffFace_A/B/C` · `NAT_PineCluster_S/M`(L2) · `NAT_FjordSpit`(지형) · `MIL_OldFort` + `_Ruin`(L2) · `ENV_ChannelMarker_Port/_Starboard`(L1, `LampPoint`) · `ENV_BankRoad/Rail`(L0) | `IslandBuilder.Bank` · `ThemeDressing` — P1 · P3 | 절벽 면은 **한 면짜리 판**(앞면 = 모델 +Z = 물 쪽): 카메라가 앞면을 보는 기슭(북쪽 · 동서 기슭)에만, 위 테두리는 기슭 지형 속에 묻는다. 카메라 쪽(남쪽) 기슭은 물가 12m 안 6m 상한(D4). 항로 표지는 40m마다 양안 번갈아(좌현 녹 · 우현 흰색). 도로 · 철로는 `Snap_Next`(+5m)에 다음 조각의 `ShoreConnection`(−5m)을 이어 붙인다 |
| **E 내해** | `IND_ReclaimPad_S/M`(지형) · `IND_RefineryShore`(L3, `FirePoint` = 플레어) · `IND_SeabedPipe`(L0, `Snap_Next`) · `IND_MooredTanker`(L2, solid) · `IND_SandbarBuoy`(L1, `LampPoint`) · `IND_Sandbar_LP` · `IND_OilBoom`(L0) | 4스테이지 배치(`Stage4` 쪽) · `ThemeDressing` — P3 | 모래톱 경고 부표는 모래톱마다 2~3개(`Warning Yellow` = 속력 감소 경고). 오일 펜스는 녹 주황(경고색 아님) — 판정 없음, 출렁임은 `AmbientMotion`. 플레어 불꽃 = `ENV_Flare` 발광 + 점광 |
| **F 개방해역** | `NAT_AtollRing_L`(지형, 지름 91m) · `NAT_Sandbank_Open`(L0) · `ENV_DebrisField`(L0) · `ENV_DriftingBuoy_Weather`(L1, `LampPoint`) | 3스테이지 빈 구역 일부를 바꿈(환초 8% · 사주 10%) — P3 | 환초는 **석호까지 막힌다**(안쪽으로 못 들어감 — 판정은 바깥 고리 반경 45.2m 원 전체). 야자 3그루는 모두 고리 남쪽 절반(V2 지킴). 표류물 · 부표는 흔들림만 |
| **G 적 군항 배치** | `HBR_Layout_Cargo`(크레인 `Pivot_Boom` · `Pivot_Boom_02`, X축) · `HBR_Layout_SubBase` · `HBR_Layout_Fuel`(`Snap_Tanker`) | `HarborBuilder` — 판 시드로 셋 중 하나 — P3 · P4 | ① 배치 FBX는 바다가 +Z라 군항 좌표(+z = 육지)에 세울 때 **180° 돌린다**(원점 = 안벽 가장자리 가운데). ② 잠수함 기지 · 연료항에서는 **기존 화물 돌제 · 화물선을 세우지 않는다**(그 자리를 새 도크 · 잔교가 쓴다). 군함 돌제 · `BossBerth` · `EscortBerths` · `BatterySpots`는 세 배치 모두 그대로(Codex `verify.py`가 4m 여유로 검사함). ③ 화물항은 기존 `CargoPort` 시설의 육지 쪽과 겹칠 수 있다 — 둘 중 하나만. ④ `Snap_Tanker`에 `IND_MooredTanker` 루트를 자리 · 회전 그대로 놓는다(`ShoreConnection`이 잔교 쪽). ⑤ 잠수함 기지 도크는 높이 1.5m 정적 메시라 부술 수 없다(`MIL_SubPen`은 안벽 12m 안 L1 규칙 때문에 안 씀). ⑥ 판정은 manifest 상자만. 확인 `-harborBossOnly` |
| **H 적 해역 표식** | `FLAG_Enemy_<해역>` · `EMB_Side_<해역>` · `FLAG_Pole_Short` · `sockets.json` | P7 — `RegionLivery` · `EnemyInsignia`(4-6) | `sockets.json` 값은 유니티 축(m): `length` · `freeboard` · `flag.pos`(깃대 밑동) · `flag.mast` · `flag.bottom`(깃발 아래 끝 높이) · `emblem`(`pos` · `normal` · `size`, **`null`이면 문장 없이 깃발만**). 깃발 폭 = 배 길이 13%(0.9~2.6m), 높이 = 폭 × 0.625, 아래 끝 = `bottom`, 선미 쪽으로 펼침. 깃대는 `bottom` + 깃발 높이까지 세로로 늘리고 **배 루트 아래**에 단다(회전 레이더 노드 아래 금지). 펄럭임은 4-6 셰이더 규칙(칸 경계 7곳에서만 계산 → 사이는 직선 보간). 깃발 · 문장은 배 자식이라 배가 숨으면 같이 숨고, 실루엣(V4)에서는 뺀다 |

### 9-3. 순서(M1부터)
1. **M1(군도)**: P1 렌더 기반 + `LowPolyMaterials`(9-1 재질 칸) → B 묶음 가져오기 · 수중 투영 → P2 높이 예산 · 디더 · 실루엣 → C의 레이더 · 연료 2종(`BaseRoleStructure`). 사용자 플레이 확인.
2. 나머지 해역: D(수로) → E(내해) → F(개방해역) 순으로 같은 방식.
3. G 군항 배치(P3 · P4 — 크레인 붐 움직임 포함).
4. H 적 도색 · 깃발(P7 1단계는 P1 전에도 가능 — 셰이더와 무관한 색 · 깃발 · 문장).

### 9-4. 확인
- 묶음마다: 관련 검사만(`-envOnly` · `-baseIslandsOnly` · `-harborBossOnly` · `-seaOnly`, 새 `-visibilityOnly` · `-liveryOnly`) + `-perfOnly`(6장 목표). 전체 회귀는 사용자 요청 때만.
- 미리보기 · 검사 도구(Claude 쪽, 다시 쓸 수 있음): `ArtSource/LowPolyEnvMockup_v0/` — 깃발 겹침 `check_flag_overlap.py`, 깃발 펄럭임 `build_flag_wave.py` · `10_flag_wave_delivered.gif`, 군항 고정 자리 겹침 `harbor_layout_clearance_v2.png`.
- 연결이 끝난 묶음은 `ARCHITECTURE.md`에 기록하고, `AGENTS.md` 문서 표의 이 계획 · 요청서 줄을 "납품 대기" → "납품 완료 · 연결 중"으로 고친다.

### 9-5. 진행 기록
| 날짜 | 단계 | 내용 | 확인 |
|---|---|---|---|
| 2026-12-05 | **M1 군도 — 연결 완료, 사용자 플레이 확인 대기** | 모델 복사(B~G 62종 · H 표식, `.meta` 유지) · P1(`Naval/LowPoly` · `SeaTheme` · `LowPolyMaterials`, 군도만 켬) · B(`ThemeDressing` 장식, `SeabedProjection` 수중 투영) · P2(`PlacementRules` V2, `OcclusionReveal` V3, `UnitSilhouette` V4 — 렌더러 자산 대신 코드로 패스를 넣음) · C 레이더 · 연료(`BaseRoleStructure` · `BaseRoleField`). 레이더의 "적 탐지 +20%"는 적 배에 탐지 수치가 없어 250m 안 해안포대 · 해안 미사일 포대 사거리 +20%로 읽었다(플레이 뒤 조정). 환초 섬 S/M(`NAT_AtollIsle_S/M`)은 아직 섬 모양 후보에 넣지 않음 | 새 `-lowPolyOnly`(6장의 `-visibilityOnly` 항목 1 · 2 일부를 겸함) · `-envOnly` · `-baseIslandsOnly` · `-perfOnly` |
| 2026-12-06 | **D 수로 — 연결 완료, 사용자 플레이 확인 대기** | `SeaTheme` 수로 켬(팔레트 시안 2번) · `IslandBuilder.BankTheme`(도로 단 · D4 카메라 쪽 물가 12m 안 6m 상한 · 앞면 기슭 오목 절벽 띠 · 군항 만 쪽은 서서히 예전 단면) · 장식(도로/철로 · 항로 표지 · 침엽수 · 절벽 면 · 옛 요새) · 바위 곶(물길 바위섬 45%) · D5 흰 항로 부표. **주의**: 가져온 FBX는 `NAT_CliffFace` 아래 줄 · `MIL_OldFort` 성가퀴가 유니티 −Z(9-1의 "바다 = +Z"와 반대) — 꼭짓점으로 재서 돌린다. 다른 방향 모델(E · F · G)도 연결 때 실제 축을 확인할 것. 물가 안개 판(`ENV_MistBank`, 선택)은 납품 없음 | 새 `-straitThemeOnly` · `-seaOnly` · `-straitOpOnly` · `-harborBossOnly` · `-lowPolyOnly` · `-envOnly` · `-perfOnly` 등 |
