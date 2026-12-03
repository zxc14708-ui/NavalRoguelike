# 로우폴리 환경 시안 v0 (2026-12-03)

게임 FBX(`Resources/Environment`, `Art/Models`)를 Blender 5.2에서 읽어 플레이 카메라(피치 52°, FOV 45°)로 렌더한 **방향 확인용 시안**. 게임 코드·에셋은 바꾸지 않았다. 실제 게임 화면이 아니라 Blender EEVEE 렌더다.

| 파일 | 내용 |
|---|---|
| `01_style_compare.png` | A 지금 그대로 / B 면 단위 명암만 / C 면 단위 명암 + 팔레트(추천) |
| `02_region_themes.png` | C 방식으로 팔레트 줄·식생만 바꾼 해역 4종 |
| `03_interaction.png` | 기지 섬 공격 뒤 상호작용 6가지(전투 효과 3 · 반응 연출 3) |
| `04_motion.gif` | 판정 없는 주변 움직임 루프 36프레임 |

재생성(프로젝트 루트):

```powershell
$b = 'C:/Program Files/Blender Foundation/Blender 5.2/blender.exe'
& $b -b --factory-startup -P ArtSource/LowPolyEnvMockup_v0/build_mockup.py -- (Get-Location).Path "$((Get-Location).Path)/ArtSource/LowPolyEnvMockup_v0/renders" current flat palette themes impact
& $b -b --factory-startup -P ArtSource/LowPolyEnvMockup_v0/build_mockup.py -- (Get-Location).Path "$((Get-Location).Path)/ArtSource/LowPolyEnvMockup_v0/renders" motion
python ArtSource/LowPolyEnvMockup_v0/compose.py ArtSource/LowPolyEnvMockup_v0/renders ArtSource/LowPolyEnvMockup_v0
```

메모: C의 지형 띠는 면 색이 아니라 픽셀마다 높이·경사로 끊는 셰이더다(섬 FBX 삼각형이 중심에서 퍼지는 부채꼴이라 면 색으로 칠하면 톱니가 생김). Unity `Naval/LowPoly` 셰이더로 옮길 때도 같은 방식.
