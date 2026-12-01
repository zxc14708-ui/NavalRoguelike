# 지원 함정 · 지원 블록 모델 팩

지원 모델 요청서 `Docs/CODEX_MODEL_REQUESTS_SUPPORT_2026-11-22.md`의 A–C 납품본. `SupportPack.blend`에 편집용 메시와 소켓이 들어 있고, `Models/`에 FBX 9종, `Preview/`에 모델별 비스듬한 뷰와 전투 시점 비교 이미지가 있다. `manifest.json`에는 메시 규모, 재질 슬롯, 노드와 부모 계층을 기록했다.

| FBX | 크기와 주요 요소 |
| --- | --- |
| `SUP_SupplyShip_L1` | 11 × 3.2m. 전방 화물 갑판, 소형 기중기, 낮은 함교 |
| `SUP_SupplyShip_L2` | 15 × 4m. 보급 기둥 1쌍, 연료 탱크, 화물창 |
| `SUP_SupplyShip_L3` | 19 × 4.8m. 보급 기둥 2쌍, 헬기 갑판, 굴뚝, 높은 함교 |
| `SUP_FastBoat` | 6.2 × 1.9m. 청록 띠, 흰 조타실, 함수 포탑 |
| `BLK_FireSupport` | 쌍안 거리측정기, 단계별 안테나와 광학 장치 |
| `BLK_ReconDrone` | 셔터 격납고, 데이터링크 돔, 레일 위 고정익 드론 1–3기 |
| `BLK_EmergencyShield` | 유리 방사기 돔, 단계별 코어와 축전기 4장 |
| `BLK_FleetRelay` | 접시 안테나, 단계별 신호기와 마스트, 대빗과 소형 연락정 |
| `SUP_ReconDrone` | 날개 폭 2m, 쌍꼬리 붐, 하부 센서 볼과 독립 추진 프로펠러. 기존 1.5배 적용 시 폭 3m |

## Unity 연결

- Blender의 +Y 함수와 +Z 위를 기존 FBX 옵션으로 내보냈다. Unity 임포트 루트 배율 100을 유지하고 모델 상위에서 Y축을 180° 돌리면 함수가 게임의 +Z를 향한다. 함정 원점은 수면 높이의 중앙이고 흘수는 0.37m다.
- 보급선의 `TransferPoint`는 요청서대로 좌현(−X) 붐 끝이다. 현재 `SupportCallFleet`은 보급선을 기함 좌현에 배치하므로, 그 위치를 유지할 때에는 기함을 향하는 `TransferPoint_Starboard`(+X)를 사용하면 된다. 두 소켓 모두 갑판 위 1.60m다. `LampPoint_Port`, `LampPoint_Starboard`, `LampPoint_Mast`와 L3의 `SmokePoint`도 포함했다.
- 고속정 빈 노드 `TurretPivot/Muzzle`의 포구는 게임 +Z를 향한다. `WakePoint`는 선미 수면선에 있다. 드론의 `PropPivot` 로컬 Z는 게임 +Z를 향하며 `LampPoint`는 동체 상단에 있다.
- 블록은 `DeckBase` 1.78 × 1.78m와 +X 아랫면의 `RoleMark`를 공유한다. FBX에는 세 단계 작업물이 함께 들어 있으므로 연결 시 `ModuleUpgradeVisuals`에서 현재 단계 `Visual_Level1`~`Visual_Level3` 하나만 켠다. 중계기 `SpinPivot`과 하위 `Dish`는 전 단계가 공유한다. 접시를 게임 공간에서 상하 축으로 회전할 때 소켓의 로컬 Z를 사용한다.
- 재질 슬롯의 실제 재질은 `Assets/_Game/Art/Models/Materials`, `Assets/_Game/Art/StartingShips/Materials`, `Assets/_Game/Art/MAT_art_*`에서 같은 이름으로 매핑한다. Blender 원본에는 미리보기용 색이 들어 있다.

## 원본과 검증

- Blender 원본은 보급선 L1 컬렉션으로 열린다. 다른 모델은 아웃라이너에서 컬렉션을 바꾼다. 블록의 기본 편집 표시 단계는 L1이고 다른 단계를 편집하려면 해당 단계 노드와 메시의 뷰포트 표시를 켠다.
- Blender 5.2에서 `blender --background --python build_support.py`로 다시 만든다. 빌드와 FBX 재가져오기 스크립트는 옆 폴더 `Stage4Ekranoplan_v1`의 공용 모델링 코드를 사용한다.
- `BlenderValidation.txt`와 `UnityValidation.txt`에 결과를 남겼다. `VerifySupportPack.cs`는 별도 Unity 프로젝트에서 사용하는 검증 스크립트다. 검증은 FBX, 재질 매핑, 크기, 소켓 방향과 단계 선택을 다룬다. 실제 프리팹과 지원 로직 연결은 요청서에 따라 후속 작업이다.
