# 무장 블록 Lv3 특화 모델

[2026-12-03 요청서 A–D](../../Docs/CODEX_MODEL_REQUESTS_BLOCK_SPEC_2026-12-03.md)의 8종이다. 각 행의 비교 이미지는 왼쪽부터 Lv3 원본, 첫 번째 갈래, 두 번째 갈래 순서다. 윗줄은 사선 뷰, 아랫줄은 높이 35m의 카메라로 본 뷰다. 바닥 테두리는 2m 한 칸을 표시한다.

| 블록 | 첫 번째 갈래 | 두 번째 갈래 | 비교 이미지 |
| --- | --- | --- | --- |
| 기관포 | `MOD_Autocannon_S_AP` — 경사 장갑 방패, 25% 긴 포구 거리, 대형 제퇴기 | `MOD_Autocannon_S_PD` — 회전하는 짧은 4총열과 사격통제 센서 | [PNG](COMPARE_Autocannon_Spec.png) |
| 76mm 함포 | `MOD_Gun76_S_Rapid` — 냉각 리브, 급탄 드럼, 탄피 배출구 | `MOD_Gun76_S_Precision` — 각진 포탑, 길고 가는 포신, 고각과 함께 움직이는 광학 상자 | [PNG](COMPARE_Gun76_Spec.png) |
| 40mm 쌍열포 | `MOD_Nobong_S_AA` — 높은 호퍼, 회전하는 레이더 접시 | `MOD_Nobong_S_HE` — 낮은 전면 방패, 양옆 고폭탄 상자 | [PNG](COMPARE_Nobong_Spec.png) |
| VLS | `MOD_Vls_S_Heavy` — 보강 리브와 장갑 테두리, 흰색 경고 띠 | `MOD_Vls_S_Cluster` — 셀마다 배기구 무늬 세 점과 낮은 데이터링크 안테나 | [PNG](COMPARE_Vls_Spec.png) |

FBX는 [Models](Models/)에 있고 편집용 Blend는 이 폴더에 있다. 모델별 원본 경로, 삼각형 수, 발자국, 재질, 노드 위치는 [manifest.json](manifest.json)에 있다. Blender는 +Y 전방·+Z 상향, Unity 게임 좌표는 모델 정렬 뒤 +Z 전방·+Y 상향이다. `FBX_SCALE_NONE`으로 내보낸 모델의 Unity 루트 배율은 기존 모델과 같은 100이다. 프리팹을 조립할 때 FBX 루트의 임포트 트랜스폼은 유지하고 부모에 보정한다.

기관포와 76mm는 `TurretPivot → ElevationPivot → Muzzle`을 유지한다. 근접 방어형의 `BarrelSpin`은 `ElevationPivot` 아래에서 Unity 로컬 +Z로 회전한다. 40mm의 `Muzzle`, `Muzzle_01`, `Muzzle_02`는 원본과 같은 위치에 있고, 대공형의 `RadarPivot`은 `TurretPivot` 아래에서 Unity 로컬 +Y로 회전한다. VLS는 해치, 경고 띠, 발사점이 각각 8개다. 분산형의 배기구 무늬는 해당 해치 메시 안에 들어 있어 덮개와 함께 움직인다.

## 재생성 및 검증

프로젝트 루트에서 실행한다. 무장 하나만 다시 만들 때는 `build.py` 명령 끝에 `-- Autocannon`, `-- Gun76`, `-- Nobong`, `-- Vls` 중 하나를 붙인다. 비교 이미지만 다시 만들 때는 `-- --preview-only Gun76`처럼 실행한다.

```powershell
$blender = 'C:/Program Files/Blender Foundation/Blender 5.2/blender.exe'
& $blender -b --python-exit-code 1 -P ArtSource/BlockSpec_v1/build.py
& $blender -b --python-exit-code 1 -P ArtSource/BlockSpec_v1/verify.py
```

Unity 검증용 복사본의 `Assets/BlockSpecVerification`에 특화 FBX 8개와 기준 모델 4개를 둔다. 기준 파일은 요청서의 원본에서 복사하고 `Reference_Autocannon.fbx`, `Reference_Gun76.fbx`, `Reference_Nobong.fbx`, `Reference_Vls.fbx`로 이름을 붙인다. [VerifyBlockSpec.cs](VerifyBlockSpec.cs)를 복사본의 `Assets/BlockSpecVerification/Editor`에 둔 뒤 Unity를 `-batchmode -nographics -quit -projectPath <검증 프로젝트> -executeMethod VerifyBlockSpec.Run`으로 실행한다. 기존 팔레트의 재질을 연결하고, 기준 모델 대비 루트 배율과 조준 피벗, 회전 노드의 축, VLS 해치 렌더러 경계를 검사한다.

Blender 5.2.1에서 FBX 8종의 왕복 검증을 통과했다. Unity 6000.3.23f1의 별도 복사본에서도 8종을 모두 임포트해 검증했다. 프리팹 연결과 전투 중 사격·해치 연출 검증은 요청서의 게임 적용 단계에서 진행한다.
