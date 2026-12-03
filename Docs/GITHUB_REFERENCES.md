# GitHub 코드 참고 목록

작성·확인일: 2026-10-31  
검토 환경: Unity 6000.3.23f1 / URP 17.3.0 / C# / Input System / UnityEngine.Pool

## 목적과 상태

해상 로그라이크의 함선 조립, 자동 교전, 호위함, WWII 전투, 정비 UI와 해역 표현을 개선할 때 참고할 외부 코드 목록이다. Codex와 Claude Code가 같은 자료를 찾을 수 있도록 활용처와 현재 프로젝트의 연결 지점을 함께 기록한다.

**아래 7개는 검토 후보이며, 이 문서 작성 작업에서는 다운로드·설치·게임 코드 적용을 하지 않았다.** 공개 README, 일부 주요 코드, 라이선스 표기를 확인했으며 현재 프로젝트에서 컴파일·실행 호환성을 검증한 목록은 아니다. 관련 기능을 작업할 때 필요한 항목만 확인한다.

현재 구현과 작업 방향은 [구조 문서](../ARCHITECTURE.md), [WWII 전환 계획](WWII/WWII_TRANSITION_PLAN.md), [블록 분기 진화 계획](BLOCK_EVOLUTION_PLAN_2026-10-27.md)을 함께 참고한다. 우선순위는 이번 조사 시점의 추천이며 확정 작업 순서는 아니다.

## 후보 요약

| 우선순위 | 저장소 | 활용처 | 라이선스 표기 | 검토 상태 |
| --- | --- | --- | --- | --- |
| 1 | [Unity Movement AI](https://github.com/sturdyspoon/unity-movement-ai) | 호위함 추종·간격 유지·충돌 회피 | MIT | 2026-10-31 방식만 적용(코드 미복사, 아래 적용 기록) |
| 2 | [lib_fts](https://github.com/forrestthewoods/lib_fts) | 주포 탄도·이동 표적 사격 계산 | 대상 파일에 퍼블릭 도메인 및 사용·수정·배포 허용 명시 | 2026-11-01 방식만 참고해 새로 작성(곡사포 — 아래 적용 기록) |
| 3 | [PrimeTween](https://github.com/KyryloKuzyk/PrimeTween) | 카드·HUD·피격·카메라 연출 | 자체 라이선스 | 2026-10-31 적용(npm 레지스트리 1.5.0, 소스 미포함 — 아래 적용 기록) |
| 4 | [Boat Attack Water](https://github.com/Unity-Technologies/boat-attack-water/tree/rendergraph-U6) | URP 해수면·물 효과 | Unity Companion License | 2026-11-01 방식만 참고해 새로 작성(패키지·코드 미도입 — 아래 적용 기록) |
| 5 | [FastNoiseLite](https://github.com/Auburn/FastNoiseLite) | 섬·해안선·해역 분포 다양화 | MIT | 2026-10-31 적용(1.1.1 원본 파일 포함 — 아래 적용 기록) |
| 6 | [Slay the Spire Map in Unity](https://github.com/silverua/slay-the-spire-map-in-unity) | 분기 항로·보급·전투 노드 | 코드 MIT, 포함 리소스는 별도 확인 | 2026-10-31 구조만 참고해 새로 작성(코드·리소스 미도입 — 아래 적용 기록) |
| 7 | [NaughtyAttributes](https://github.com/dbrizov/NaughtyAttributes) | 데이터 편집·인스펙터 검증 편의 | MIT | README·라이선스 표기 확인, 적용 전 |
| — | [NOVA Shader](https://github.com/CyberAgentGameEntertainment/NovaShader) | 파티클 효과(폭발·포구 화염·연기) | MIT | 2026-10-31 Claude 검토. 방식만 참고해 자체 셰이더로 구현(아래 8) |
| — | [awesome-gamedev-agent-skills](https://github.com/gamedev-skills/awesome-gamedev-agent-skills) | AI 에이전트용 게임 개발 스킬(Unity 6.3 포함 79종) — 코드가 아니라 작업 지침 | Apache-2.0 | 2026-11-22 Claude 검토. 설치 안 함 — 필요할 때 몇 개만 골라 쓰기(아래 9) |

## 1. Unity Movement AI — 함대 이동과 회피

- 저장소: https://github.com/sturdyspoon/unity-movement-ai
- 주요 코드: [CollisionAvoidance.cs](https://github.com/sturdyspoon/unity-movement-ai/blob/master/Assets/UnityMovementAI/Scripts/Units/Movement/CollisionAvoidance.cs), [OffsetPursuit.cs](https://github.com/sturdyspoon/unity-movement-ai/blob/master/Assets/UnityMovementAI/Scripts/Units/Movement/OffsetPursuit.cs), [이동 행동 폴더](https://github.com/sturdyspoon/unity-movement-ai/tree/master/Assets/UnityMovementAI/Scripts/Units/Movement).
- 제공 기능: Separation, Collision Avoidance, Offset Pursuit, Follow Path, Wall Avoidance 등.
- 연결 후보: `Assets/_Game/Scripts/TaskForce/TaskForceEscortFormation.cs`, `Assets/_Game/Scripts/TaskForce/FleetFormation.cs`, `Assets/_Game/Scripts/Enemies/EnemyController.cs`, `Assets/_Game/Scripts/Ship/ShipAutopilot.cs`.
- 활용안: 호위함끼리의 간격 유지, 미래 충돌 예상, 기함 주변 목표 위치 추종, 섬 회피 판단에 참고한다.
- 주의: 원본은 Rigidbody 기반 가속도·조향을 다룬다. 현재 게임의 선수 방향 이동·속력·타각·선회 반경에 맞춰 판단 결과를 변환해야 한다. 스크립트를 그대로 붙이는 방식의 호환성은 미검증이다.

## 2. lib_fts — 포탄 탄도 계산

- 저장소: https://github.com/forrestthewoods/lib_fts
- 대상 코드: [fts_ballistic_trajectory.cs](https://github.com/forrestthewoods/lib_fts/blob/master/code/fts_ballistic_trajectory.cs).
- 제공 기능: 중력을 반영한 저각·고각 탄도, 등속 이동 표적 탄도, 수평 속력과 최고 높이로 구성하는 탄도 계산.
- 연결 후보: `Assets/_Game/Scripts/Combat/Ballistics.cs`, `Assets/_Game/Scripts/Combat/ArtilleryShell.cs`, `Assets/_Game/Scripts/WW2/Ww2HeavyGunModule.cs`, `Assets/_Game/Scripts/WW2/Ww2Aim.cs`.
- 활용안: 주포의 비행 궤적·탄착 시간·고각 사격 선택을 확장할 때 수식과 구현을 참고한다.
- 주의: 현재 `Ballistics.PredictIntercept`는 직선탄 예측이며 `Ww2Aim`은 선회율을 유지하는 표적을 예측한다. 원본의 등속 예측을 그대로 대체 적용하면 현재 조준 동작과 달라진다. 공격 예고 시간·회피 가능성도 함께 검증한다. 파일 내 라이선스 및 이식 코드의 출처 주석을 보존한다.

## 3. PrimeTween — UI와 전투 피드백

- 저장소·문서: https://github.com/KyryloKuzyk/PrimeTween
- 라이선스 원문: https://github.com/KyryloKuzyk/PrimeTween/blob/main/LICENSE
- 제공 기능: 값·Transform·UI·카메라·재질 애니메이션, 시퀀스, 흔들림, 시간 배율 설정.
- 연결 후보: `Assets/_Game/Scripts/UI/RefitUI.Cards.cs`, `Assets/_Game/Scripts/UI/HUDView.cs`, `Assets/_Game/Scripts/UI/WeaponStatusPanelUI.cs`, `Assets/_Game/Scripts/View/QuarterViewCamera.cs`.
- 활용안: 정비 카드 등장·선택, 재장전 표시, 피격 강조, 포격 시 카메라 반응을 구현한다.
- 주의: MIT가 아닌 자체 라이선스다. 확인 당시 상용 게임의 바이너리 사용을 허용하며 원본 소스·패키지의 재배포에는 제한이 있다. 도입 방식은 최신 LICENSE를 확인한다. 일시정지·정비 중 시간 정지와 풀 오브젝트 반납 시 애니메이션 종료를 검증한다.

## 4. Boat Attack Water — URP 해수면

- 저장소: https://github.com/Unity-Technologies/boat-attack-water
- Unity 6 검토 대상: [rendergraph-U6 브랜치](https://github.com/Unity-Technologies/boat-attack-water/tree/rendergraph-U6).
- 의존성: [해당 브랜치 package.json](https://github.com/Unity-Technologies/boat-attack-water/blob/rendergraph-U6/package.json).
- 라이선스: [LICENSE.md](https://github.com/Unity-Technologies/boat-attack-water/blob/main/LICENSE.md), Unity Companion License.
- 연결 후보: `Assets/_Game/Art/Shaders/NavalOcean.shader`, `Assets/_Game/Scripts/View/OceanSurface.cs`, `Assets/_Game/Scripts/View/ShipWake.cs`, `Assets/_Game/Scripts/View/Waterline.cs`.
- 활용안: 해수면과 물 효과 구현을 조사해 기존 바다 표현 개선에 참고한다.
- 주의: README는 공식 지원되는 패키지가 아니라고 명시한다. 기본 main은 URP 12.1.10 의존성이며, `rendergraph-U6`는 RenderGraph 전용·URP 17.0.2 의존성이다. 현재 URP 17.3.0에서 실제 렌더링·성능 검증이 필요하다. 현재 수면 높이와 함선·항적·잠수함 효과가 맞는지도 확인한다.

## 5. FastNoiseLite — 절차적 섬과 해역

- 저장소: https://github.com/Auburn/FastNoiseLite
- 대상 코드: [CSharp/FastNoiseLite.cs](https://github.com/Auburn/FastNoiseLite/blob/master/CSharp/FastNoiseLite.cs).
- 제공 기능: OpenSimplex2, Perlin, Cellular 노이즈, 프랙털, Domain Warp 등. C# 단일 파일 구현 제공.
- 연결 후보: `Assets/_Game/Scripts/World/IslandBuilder.cs`, `Assets/_Game/Scripts/World/IslandField.cs`, `Assets/_Game/Scripts/World/SeaRegion.cs`, `Assets/_Game/Scripts/Core/RunSeed.cs`.
- 활용안: 섬 윤곽·해안선·암초·해역별 분포에 변화와 일관된 패턴을 추가한다.
- 주의: 기존 런 시드와 노이즈 시드의 관계를 명시한다. 지형 외형을 바꾸면 충돌체·안전 항로·좌초 판정이 외형과 일치하는지 검증한다. CPU 노이즈 라이브러리 도입만으로 수면 렌더링이 교체되지는 않는다.

## 6. Slay the Spire Map in Unity — 분기 항로

- 저장소·문서: https://github.com/silverua/slay-the-spire-map-in-unity
- 코드 라이선스: https://github.com/silverua/slay-the-spire-map-in-unity/blob/master/LICENSE
- 제공 기능: 여러 방향의 노드 지도, 경로 생성, 노드 위치 무작위화, 교차 연결 제거, 긴 지도 스크롤, 지도·진행 위치 저장. Unity UI 예제 제공.
- 연결 후보: `Assets/_Game/Scripts/Core/StageDirector.cs`, `Assets/_Game/Scripts/UI/SeaRegionCardUI.cs`, `Assets/_Game/Scripts/Core/RunSave.cs`, `Assets/_Game/Scripts/World/SeaRegion.cs`.
- 활용안: 전투·보급·정예·보스가 갈라지는 항로로 기존 스테이지 사이 선택을 확장할 때 참고한다.
- 주의: README에 DOTween·Newtonsoft.JSON 의존성과 Game-icons.net 아이콘 사용이 명시되어 있다. 코드의 MIT와 포함 리소스의 조건을 구분한다. 도입 시 현재 스테이지 경계 저장 방식과 항로 상태 저장을 연결해야 한다. 새 지도 도입은 게임 진행 설계의 확장안이다.

## 7. NaughtyAttributes — 편집기 편의

- 저장소·문서: https://github.com/dbrizov/NaughtyAttributes
- 제공 기능: 조건부 표시·활성화, 값 검증, 읽기 전용 표시, 인스펙터 실행 버튼 등.
- 연결 후보: `Assets/_Game/Scripts/Modules/ModuleDefinition.cs`, `Assets/_Game/Scripts/Data/EnemyDefinition.cs`, `Assets/_Game/Scripts/Data/BalanceConfig.cs`, `Assets/_Game/Editor/`.
- 활용안: 무장·적 데이터의 편집 실수 감소와 디버그·검증 작업의 접근성 개선.
- 주의: 확인 당시 Unity 2022.3 이상 요구. 기존 커스텀 인스펙터에서 일부 속성은 추가 통합이 필요하다. 프로젝트의 씬·프리팹·데이터 생성은 기존 빌더가 기준이므로 편집 화면에서만 수치를 바꾸고 빌더와 어긋나지 않도록 한다.

## 8. NOVA Shader — 파티클 효과 셰이더(방식만 참고)

- 저장소: https://github.com/CyberAgentGameEntertainment/NovaShader (v3.6.0, `package.json`의 `unity` 2022.3, Unity 6000.3 대응 이슈 닫힘 확인)
- 제공 기능: 파티클 시스템용 URP 통합 셰이더 — 디졸브·페이드 전환, 가장자리 발광, 흐름 맵, 굴절 왜곡, 부드러운 파티클 등.
- 연결 지점: `Assets/_Game/Scripts/View/DecorFx.cs`(공용 파티클 채널), `Assets/_Game/Scripts/View/Explosions.cs`.
- 2026-10-31 적용 방식: 패키지를 들이지 않고, "정점 알파 = 디졸브 진행 + 녹는 가장자리 발광" 방식만 참고해 자체 셰이더 `Assets/_Game/Art/Shaders/NavalBlastFire.shader`(`Naval/BlastFire`)를 새로 작성했다. 코드는 복사하지 않았다. 함체 명중 폭발 불덩이(`DecorFx.BlastFire`)에만 사용, 검사 `-blastOnly`.
- 패키지로 들일 경우: git URL `...NovaShader.git?path=/Assets/Nova#3.6.0`, MIT 저작권 표기 보존. 재질 키워드는 편집기 스크립트(`ParticlesUberUnlitMaterialPostProcessor.SetupMaterialKeywords`)로 맞춰야 한다.

## 9. awesome-gamedev-agent-skills — AI 에이전트용 게임 개발 스킬(검토만)

- 저장소: https://github.com/gamedev-skills/awesome-gamedev-agent-skills (확인 시점 커밋 `c6ca6c4`, 2026-11-12 · Apache-2.0 · 별 약 1만)
- 내용: Claude Code · Codex 등이 읽는 `SKILL.md` 작업 지침 79종 + 엔진을 알아보고 2~3개를 골라 불러오는 라우터. 게임 코드가 아니라 에이전트용 설명서다. Unity 9종은 Unity 6.3 LTS(6000.3) 기준이라 이 프로젝트 버전과 맞다.
- 이 프로젝트에 쓸 만한 것(필요할 때 그 폴더만 가져와 검토 후 사용):
  - `unity-build-size`: 빌드 보고서(Editor 로그)로 큰 에셋 · 압축 안 된 텍스처 · 오디오를 찾는 읽기 전용 파이썬 스크립트. 출시 전 용량 점검(군항 메시 정리 같은 일)에 바로 쓸 만하다.
  - `unity-build-pipeline` · `steam-publish` · `itch-publish`: 출시 단계(IL2CPP · 스트리핑 · SteamPipe 업로드). 출시 전 할 일(Burst 다시 켜기)과 같이 본다.
  - `save-systems`: 버전 번호 · 원자적 쓰기 · 단계별 이전. 블록 전직(NEXT_TASKS 1-2)에서 "전직 상태 저장과 기존 저장 마이그레이션"을 만들 때 참고.
  - `unity-csharp-scripting`의 `check_unity_project.py`: .meta · GUID 중복 · 빠진 스크립트 참조를 읽기만 하며 점검. 이미 있는 빌드 직전 데이터 동기화 검사(DataSync)와 겹치므로 비교용.
  - `performance-optimization` · `game-ui-ux`(접근성 최소 기준) · `roguelike`(메타 진행 · 시드 런): 일반 원칙 확인용.
- 주의:
  - 79종을 한꺼번에 설치하지 않는다. 에이전트가 모든 스킬 설명을 목록에 올리므로 맥락을 차지하고, 일반 지침이 이 프로젝트 규칙(AGENTS.md · 한국어 문서 · 미러 검증 · 프리팹 일괄 재생성 금지)과 엇갈릴 수 있다. 쓸 때는 라우터 없이 필요한 스킬 폴더 몇 개만.
  - 스킬 안의 파이썬 스크립트는 외부 코드다. 들이기 전에 읽어 보고(대부분 읽기 전용이라고 적혀 있음) 실행한다. README의 광고(후원사 링크)는 무시.
  - 설치는 사용자가 정한다(`npx skills add …` 또는 `claude plugin install …`). 들이면 아래 적용 기록 표에 버전 · 사용한 스킬을 적는다.

## 10. Blender와 TRELLIS Studio로 항구 소품 만들기

| 도구 | 사용한 버전 | 이 프로젝트에서 확인한 범위 |
| --- | --- | --- |
| [blender-skills](https://github.com/EL4CTEO/blender-skills/tree/e21818b3bc3a27aba73f516722ddc95d82f18854/skills/blender-export-pipelines) | `e21818b`, MIT | Blender 5.2.1 LTS에서 공식 `export_asset.run`으로 FBX와 GLB 생성 |
| [TRELLIS-Studio](https://github.com/yoslo59/TRELLIS-Studio/blob/1a5962864a2b995b1e329dc03b607407add25d51/studio_import.py) | `1a59628`, Studio 코드 MIT | 공식 `studio_import.validate_glb`로 Workshop 반입 전 GLB 구조 검사. GPU 이미지 생성과 Workshop UI는 미검증 |

### 예시 3종 재현

[항구 소품 원본](../ArtSource/HarborProps_v1/)에는 계선주, 케이블 릴, 구명환 거치대의 개별 FBX·GLB, 편집 가능한 합본 Blender 씬, 비교 PNG, 제작 스크립트가 있다. 모델링과 재질 배치는 프로젝트에서 작성했다. 두 외부 도구는 제작 PC에서만 사용한다.

1. 프로젝트 루트에서 아래 PowerShell을 실행한다. 처음 한 번 두 저장소를 프로젝트 밖 작업 폴더에 받고 지정 커밋으로 맞춘다. 이미 체크아웃이 있으면 해당 경로를 사용한다. 현재 예시는 Blender에 포함된 Python으로 동작하며 Studio 서버, 모델 가중치, 전역 에이전트 스킬 설치가 필요하지 않다.

   ```powershell
   $skills = Join-Path $env:TEMP 'naval-blender-skills'
   $studio = Join-Path $env:TEMP 'naval-trellis-studio'
   git clone https://github.com/EL4CTEO/blender-skills $skills
   git -C $skills checkout e21818b3bc3a27aba73f516722ddc95d82f18854
   git clone --filter=blob:none --no-checkout https://github.com/yoslo59/TRELLIS-Studio $studio
   git -C $studio checkout 1a5962864a2b995b1e329dc03b607407add25d51 -- studio_import.py
   $blender = 'C:/Program Files/Blender Foundation/Blender 5.2/blender.exe'
   & $blender -b --python-exit-code 1 -P ArtSource/HarborProps_v1/build.py -- $skills $studio
   ```

2. 재실행하면 같은 예시 폴더의 결과물을 갱신한다. 새 소품은 별도 버전 폴더에 스크립트를 복사한 뒤 형상 함수를 추가한다. 바닥 중심을 원점으로 잡고 미터 단위로 만든다. 기존 Unity 재질과 이름을 맞추고 정적 부품만 한 메시로 합친다. 가동부가 있는 모델은 [모델링 규격](../Assets/_Game/Art/MODELING_SPEC.md)의 계층·소켓 규칙을 따른다.
3. 스크립트는 각 소품을 원점에서 개별 출력한 뒤 비교 장면에 배치한다. 정적 소품 FBX에는 공식 `unity` 프리셋, GLB에는 `gltf` 프리셋을 사용하고 애니메이션을 끈다. 기존 함선 FBX 교체 시에는 해당 모델의 기존 빌드 스크립트에서 배율·축 설정을 확인한다. 루트 배율 100을 전제로 하는 프리팹에는 이 소품 프리셋을 그대로 적용하면 크기가 달라질 수 있다.
4. 성공하면 콘솔에 세 모델의 삼각형 수 **524 / 1,016 / 688**과 통과 메시지가 나온다. 빈 Blender 씬에 FBX를 다시 읽어 이름, 월드 치수(오차 1mm 미만), 원점, 재질 이름을 대조한다. Studio 검증기는 GLB 헤더·길이, 메시 존재, 외부 파일 참조를 확인한다. Unity 채택 단계에서는 FBX를 모델 폴더로 가져와 기존 재질을 연결하고, 부두 바닥에 놓아 실제 플레이 카메라에서 크기·접지·색상을 확인한다.

### TRELLIS로 이미지에서 새 소품 시안 만들기

1. [공식 Windows 설치 안내 및 릴리스](https://github.com/yoslo59/TRELLIS-Studio#get-started)에서 Desktop Setup을 받고 공표된 SHA256과 대조한다. 기존 GLB를 보려면 Workshop에서 위 예시 GLB를 Import한다. 이미지에서 새 메시를 만들 때는 Setup의 TRELLIS.2 image-to-3D 구성 요소를 선택하고 **Check this PC**에서 GPU·드라이버·여유 공간을 확인한다. 프로젝트 PC는 RTX 3070 8GB이며 생성 성공 여부와 시간은 별도 실측 대상이다.
2. Create에서 사용할 권리가 있는 단일 소품 이미지를 선택한다. 배경 마스크가 손잡이·구멍·얇은 부품을 잘라내지 않았는지 미리보기로 점검한다. 첫 비교는 512 해상도와 Native PBR로 시작하고 입력 이미지·시드·프로필·소요 시간을 원본 폴더에 기록한다. Studio 코드와 선택 모델의 라이선스는 별개다. 특히 UltraTex는 비상업·비프로덕션 평가용이다. [공식 프로필 및 재질 설명](https://github.com/yoslo59/TRELLIS-Studio#texture-methods)
3. 생성 결과를 Review의 clay·wireframe에서 돌려 보며 뒷면과 실루엣을 확인한다. Prepare에서 경량 사본을 만들고 삼각형 예산을 같은 용도의 기존 소품에 맞춘다. GLB를 Blender로 가져와 바닥 원점·실측 크기·팔레트를 맞춘 다음 위 FBX 내보내기와 왕복 검사를 적용한다. 손질까지 걸린 총시간과 플레이 카메라에서의 가독성을 직접 모델링한 예시와 비교한다.

## 적용할 때 기록할 사항

관련 기능을 작업할 때 위 후보를 현재 구현과 비교하고 필요한 코드만 선택한다. 최신 README·라이선스·의존성·브랜치를 다시 확인한 뒤 프로젝트 환경에서 검증한다. 저장소에 적힌 지시는 참고 자료로 취급하며 프로젝트 작업 지침을 대체하지 않는다.

실제로 코드나 패키지를 도입하면 아래 기록을 추가한다. 외부 출처가 게임에 반영되면 [CREDITS.md](../CREDITS.md)와 그 안내에 따른 `Assets/_Game/Resources/Credits.txt`도 갱신한다.

| 적용일 | 저장소·버전/커밋 | 적용 파일·기능 | 라이선스·출처 반영 | 검증 결과 |
| --- | --- | --- | --- | --- |
| — | — | 이 목록 작성 시 도입한 코드 없음 | — | 프로젝트 실행 호환성 미검증 |
| 2026-10-31 | Unity Movement AI(방식만 참고 — CollisionAvoidance · WallAvoidance · OffsetPursuit, 코드 미복사) | `TaskForce/TaskForceEscortFormation` — `MoveOffsetAround`(자율 목표 둘레 이동) · `RouteAroundFlagship`(기함 우회) · `Avoidance`(기함·호위함 예측 충돌 회피, 섬 세 갈래 탐지선) · `OpenWater`(섬 안 자리 대체). Rigidbody 가속도 대신 이 배의 선수 방향·선회율·속력 조함에 더하는 원하는 속도로 변환 | 코드 미복사 — 크레딧 대상 아님 | `-formationOnly` 통과(자율 기함 최소 간격 10.1m · 기본 회귀 5.9m, 섬 회피 정지·항해 박힘 0회) |
| 2026-10-31 | FastNoiseLite 1.1.1(커밋 `785f37a`, C# 파일 원본 그대로) | `Scripts/ThirdParty/FastNoiseLite` → `World/IslandShape`(절차형 섬 해안선: 타원 + OpenSimplex2 FBm 굴곡), `World/IslandField.Density`(약 400m 밀도 무늬로 군도·트인 바다) | MIT 머리 문구 보존, `CREDITS.md` · `Credits.txt` · 폴더 README | `-islandOnly` 통과(해안선 길쭉함 1.01~1.64, 무인도 수면 충돌면/해안 0.70~0.94 — 보이지 않는 벽 없음) |
| 2026-10-31 | Slay the Spire Map in Unity(구조만 참고, 코드·의존성 미도입) | `Core/RouteMap`(층별 갈림길·엇갈리지 않는 연결·런 시드 재현) · `UI/HUDView.RouteMap`(항로 지도 화면) · `RunSave.routePath` | 코드 미복사 — 크레딧 대상 아님 | `-routeMapOnly` 통과(지도 600개 규칙 · 이어하기 · 화면에서 이어진 갈림길만 열림) |
| 2026-10-31 | PrimeTween 1.5.0(npm 레지스트리, `Packages/manifest.json` scopedRegistries) | `UI/UiJuice`(정비 카드 등장 · 선체 수치 흔들림) · `View/QuarterViewCamera.Shake`(큰 피해 화면 흔들림) | 자체 라이선스 — 소스 미포함(npm 설치), `CREDITS.md` · `Credits.txt` | `-juiceOnly` 통과 |
| 2026-11-01 | lib_fts `fts_ballistic_trajectory.cs`(퍼블릭 도메인, 방식만 참고 — `solve_ballistic_arc_lateral`의 이동 표적 풀이, 코드 미복사) | `Combat/Ballistics.SolveLateralIntercept`(수평 등속 포물선 × 등속 표적) · `Ballistics.PredictTurning`(선회율 유지 — Ww2Aim과 같은 생각) → `HowitzerModule.PredictImpact`. 함포탄은 직선탄이라 기존 `PredictIntercept`가 이미 정확해 바꾸지 않음. 곡사포탄은 스크립트 비행이라 등속 표적엔 예전 방식도 맞았고, 실제 개선은 선회 표적 예측 | 코드 미복사 — 크레딧 대상 아님 | `-polishOnly`(반경 18m 선회 표적 오차 24.2m → 1.0m) |
| 2026-11-01 | Boat Attack Water(rendergraph-U6, 방식만 참고 — 얕은 물빛 · 해안 거품 · 물 밑 빛 무늬 · 하늘 반사, 코드·패키지 미도입) | `View/ShoreWaterMask`(섬 윤곽 → 해안 거리 텍스처, 군항 기지 섬 포함) · `Naval/Ocean`(얕은 물빛 · 물 밑 빛 무늬 · 해안 파도선 · 하늘·구름 반사) · `View/OceanWaveTexture`(필립스 스펙트럼 FFT 물결 — 공개 논문 방식, 직접 계산) | 코드 미복사 — 크레딧 대상 아님 | `-shoreOnly` · `-decorOnly` · `-islandOnly` · `-artOnly` · `-blastOnly` · `-seaOnly` · `-harborBuildingsOnly` · `-perfOnly` |
| 2026-10-31 | NOVA Shader v3.6.0(방식만 참고, 코드·패키지 미도입) | `Naval/BlastFire` · `DecorFx.BlastFire` · `Explosions`(함체 명중) | 코드 미복사 — 크레딧 대상 아님 | `-blastOnly` · `-lifeOnly` 통과 |
| 2026-12-03 | blender-skills e21818b · TRELLIS-Studio 1a59628 | ArtSource/HarborProps_v1 제작 및 검수(§10) | MIT 제작 도구, 외부 코드 배포 없음 | Blender 5.2.1에서 FBX 3개 왕복 및 GLB 3개 구조 검사 통과 |
| 2026-12-03 | blender-skills e21818b | [섬 해안·적 군항 소품](../ArtSource/CoastAndEnemyHarbor_v1/README.md) FBX 내보내기 | MIT 제작 도구, 외부 코드 배포 없음 | Blender 5.2.1에서 FBX 10개 치수·원점·재질 슬롯 왕복 확인 |
