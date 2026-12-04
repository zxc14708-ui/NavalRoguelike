# 플레이어 함교 2·3단계 시안

2026-12-04. 현대 출항 함정 네 종의 함교 블록 비교 시안이다. [전체 비교](BRIDGE_LINEUP.png)의 왼쪽부터 현재 함교, 2단계, 3단계 순서다. 바닥선 한 칸은 2m이다. 각 함급은 2·3단계에서 함교 지붕, 기관부, 주요 센서 위치를 공유한다. 3단계는 그 위에 역할별 장착물을 더한다.

| 함급 | 2단계 | 3단계 | 비교 |
| --- | --- | --- | --- |
| 범용 초계함 | 단층 항해 함교와 개방형 탐색 마스트 | 배열 양끝 연장 모듈과 쌍 수신기 | [PNG](COMPARE_Patrol.png) |
| 지휘함 | 2층 지휘실과 함교 지붕의 쌍 통신 돔 | 같은 자리에 돔을 두고 지붕 데이터링크, 측면 통신함과 휩 안테나 추가 | [PNG](COMPARE_Command.png) |
| 고속 강습함 | 낮은 경사 함교와 쌍 흡기 | 흡기 위 냉각 루버, 장갑 측판과 저상 광학 상자 추가 | [PNG](COMPARE_Assault.png) |
| 미사일 구축함 | 층을 나눈 하나의 상부구조에 모서리 고정 배열 4면과 후방 마스트 | 기존 고정 배열 위로 지평선 탐색 바와 후방 장비함 추가 | [PNG](COMPARE_Missile.png) |

8종 모두 3×1 칸에 들어가는 폭 1.82m × 길이 5.78m 받침을 쓴다. 가운데 칸 바닥이 원점이고 Blender의 선수는 +Y, 상향은 +Z이다. `RadarPivot`, `FunnelTop`, `DecoyLaunchPoint`, `ForwardMarker`를 따로 두었다. 이 폴더의 Blend는 오브젝트를 편집할 수 있는 시안 원본이고, [Models](Models/)의 FBX는 독립 모델이다. 게임 적용 규격은 [모델링 규격서](../../Assets/_Game/Art/MODELING_SPEC.md)를 따른다.

현재 함교 기준 형상은 [이전 제작에서 추출한 시작 함정 참조](../PlayerShipUpgrades_v1/References/)에서 함교 그룹만 읽었다. 각 시안의 재임포트 치수와 삼각형 수를 [manifest.json](manifest.json)에 기록했다.

미사일 구축함의 고정 패널과 층형 상부구조는 알레이버크급의 공개 자료를 참고해 3×1 칸용으로 다시 그렸다. 출처는 외형 참고에 사용했다. [미 해군 항공시스템사령부 SPY-1D](https://www.navair.navy.mil/nawctsd/SPY-1-Delta) · [미 해군 역사유산사령부 USS Arleigh Burke 사진](https://www.history.navy.mil/content/history/museums/nmusn/explore/photography/ships-us/ships-usn-a/uss-arleigh-burke-ddg-51.html) · [NAVSEA DDG 51 공개 자료](https://www.navsea.navy.mil/Portals/103/Documents/Exhibits/SNA2020/SNA2020-DDG51-CaptSethMiller.pdf?ver=2020-01-15-154402-527)

```powershell
$blender = 'C:/Program Files/Blender Foundation/Blender 5.2/blender.exe'
& $blender -b --python-exit-code 1 -P ArtSource/BridgeUpgrades_v1/build.py
& $blender -b --python-exit-code 1 -P ArtSource/BridgeUpgrades_v1/verify.py
```
