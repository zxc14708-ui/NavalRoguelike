# 섬 해안 · 적 군항 소품 리메이크

Unity 전투 해역에 연결한 저폴리 소품 10종이다. Blender 원본에는 해안 소품과 군항 소품의 비교 장면이 들어 있다. 원본에서의 배치는 미리보기용이며 개별 FBX는 각자 원점에서 내보낸다.

| 소품 | FBX | 삼각형 |
| --- | --- | ---: |
| 해식 층암 | `NAT_TidalLedges` | 320 |
| 파식 둥근 바위 군락 | `NAT_WaveBoulders` | 208 |
| 바람에 눕는 사구 풀 | `NAT_DuneGrass` | 1,120 |
| 유목과 자갈 | `NAT_TangledDriftwood` | 416 |
| 안벽 고무 방현재 | `MIL_QuayFender` | 288 |
| 안벽 물가 사다리 | `MIL_QuayLadder` | 616 |
| T자 계선주 | `MIL_MooringBitt` | 244 |
| 측면 보강재와 잠금봉이 있는 컨테이너 | `MIL_RibbedContainer` | 1,556 |
| 점검 사다리와 배관이 있는 유류탱크 | `MIL_PipedTank` | 1,064 |
| 케이블 릴·보급 상자 | `MIL_DockStores` | 456 |

섬에서는 해안 반경과 지면의 높이·경사를 재서 바위를 가까운 물가에 묻고, 풀은 더 안쪽에 둔다. 바위 종류와 크기, 유목 위치는 섬마다 달라진다. 군항에서는 안벽과 군함 돌제에 계류 설비를 배치한다. 적치장은 포장과 구획선으로, 유류 저장 구역은 낮은 방유턱으로 둘러 작업 구역이 바다 쪽에서도 구분되게 했다. 런타임에 `MAT_Island…`과 `HB_…` 슬롯을 각각 기존 섬·군항 재질에 연결한다. 소품은 외형용이며 항로 판정은 기존 섬 지형과 안벽·돌제 콜라이더를 사용한다.

## 재생성

프로젝트 루트에서 Blender 5.2 LTS와 [blender-skills e21818b](https://github.com/EL4CTEO/blender-skills/tree/e21818b3bc3a27aba73f516722ddc95d82f18854)를 사용한다. 기존 모델 교체 시 축과 축척을 고르는 설명은 [GitHub 참고 문서 §10](../../Docs/GITHUB_REFERENCES.md)에 있다.

```powershell
$blender = 'C:/Program Files/Blender Foundation/Blender 5.2/blender.exe'
$skills = Join-Path $env:TEMP 'naval-blender-skills'
& $blender -b --python-exit-code 1 -P ArtSource/CoastAndEnemyHarbor_v1/build.py -- $skills
```

이 명령은 `Resources/Environment/Nature`와 `Military`의 위 10개 FBX, 이 폴더의 Blend·PNG를 갱신한다. Unity 재임포트 시 기존 GUID를 사용한다. 제작 스크립트는 삼각형 수를 출력하고 FBX를 다시 불러와 치수, 원점, 재질 슬롯 수를 대조한다. `CoastalProps.png`와 `EnemyHarborProps.png`는 Blender에서 형상과 팔레트를 검토하는 이미지다.

사구 풀 FBX만 다시 내보낼 때는 명령 끝에 `NAT_DuneGrass`를 붙인다. 각 잎은 밑동에서 끝으로 갈수록 가늘어지고, 서로 다른 길이와 굽힘이 겹쳐 군락을 만든다. 섬 지형의 모래·풀 색 전환은 Unity의 `NavalCoastalTerrain.shader`에서 높이, 경사, 낮은 주파수의 무늬를 바탕으로 계산한다.

## Unity 검증

Unity 6000.3.23f1 개발 빌드에서 `-envOnly`, `-baseIslandsOnly`, `-harborBossOnly`가 통과했다. 군항 최종 화면은 로컬 검증 폴더 `Logs/CoastHarborRemakeVerify/harborFinal`의 `harbor_quay.png`와 `harbor_from_basin.png`에 있다. 환경 검증은 시드 4개에서 자동 생성 섬 82개와 어항 고정 시드 12개를 확인했다.
