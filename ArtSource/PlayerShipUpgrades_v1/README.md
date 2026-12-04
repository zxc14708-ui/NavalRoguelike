# 현대 플레이어 함정 2·3단계 외형 시안

2026-12-04. 출항 화면의 현대 함정 네 척을 기준으로 한 번씩 두 단계의 외형을 제안했다. 비교 이미지의 위에서부터 현재 기본형, 2단계, 3단계 순서다. 기준 장비와 전용 함교는 기존 `SHIP_*_Start` 조립 프리팹의 활성 메시를 사용했다.

| 함급 | 2단계 | 3단계 | 비교 |
| --- | --- | --- | --- |
| 범용 초계함 | 기존 기관포와 CIWS를 유지하고 선미 관리 공간과 탐색 레이더 보강 | 더 넓은 선미 작업갑판, 견인 소나 릴 두 대, 넓은 탐색 배열 | [PNG](COMPARE_Patrol.png) |
| 지휘함 | 항공 정비 셸터와 확장 착함 구역, 통신 돔 | 전폭 격납고, 더 긴 비행갑판, 쌍 통신 돔과 좌우 근접방어 장비 | [PNG](COMPARE_Command.png) |
| 고속 강습함 | 길고 낮은 선체, 측면 흡기와 철갑탄형 기관포 | 넓어진 흡기·냉각부와 76mm 고속 연사형 함포, 전방 탄약 구획 | [PNG](COMPARE_Assault.png) |
| 미사일 구축함 | 세로로 확장한 선수 VLS와 보조 탐색 배열 | 선수 좌우 중탄두·분산형 셀 뱅크, 후방 사격통제 마스트 | [PNG](COMPARE_Missile.png) |

[3단계 함대 비교](FLEET_T3.png) · [FBX 8개](Models/) · [치수 및 삼각형 수](manifest.json)

선체의 길이와 폭을 단계별로 늘리는 방향을 선택했다. 이 비율과 장비 배치는 외형 검토용이다. 실제 전투의 선체는 모듈 격자에서 조립되므로 새 선체 비율과 갑판 배치의 적용 범위는 채택 시 별도로 정한다.

## 원본과 재생성

- 이 폴더의 `SHIP_*_T2.blend`와 `SHIP_*_T3.blend`는 각각 원점에 놓인 독립 함정이다. 새 선체, 기존 함교, 개장 설비와 무장 메시를 개별 오브젝트로 유지했다.
- `References`는 [ExportStartingShips.cs](ExportStartingShips.cs)로 별도 Unity 검증 프로젝트에서 추출한 원본 형상이다. 추출기는 검증 프로젝트의 `Assets/.../Editor`에 두고 `-executeMethod ExportStartingShips.Run -startingShipExport <References 폴더>`로 실행한다.
- 새 무장 외형은 [BlockSpec_v1](../BlockSpec_v1/README.md)의 기존 납품 FBX를 사용한다. Blender에서 선수는 +Y, 위는 +Z, 수면은 −0.9m이다. 내보내기 방식은 기존 모델과 같은 `FBX_SCALE_NONE`이다.

```powershell
$blender = 'C:/Program Files/Blender Foundation/Blender 5.2/blender.exe'
& $blender -b --python-exit-code 1 -P ArtSource/PlayerShipUpgrades_v1/build.py
& $blender -b --python-exit-code 1 -P ArtSource/PlayerShipUpgrades_v1/verify.py
```

함급 하나만 다시 만들려면 첫 명령 끝에 `-- Patrol`, `-- Command`, `-- Assault`, `-- Missile` 중 하나를 붙인다. 렌더만 갱신하려면 `-- --preview-only`를 붙인다. Blender 5.2.1에서 FBX 8개를 다시 열어 원점, 축척, 선체 치수와 단계별 비율을 확인했다.
