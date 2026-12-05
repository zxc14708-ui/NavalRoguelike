# QA 결과표

자동 전투 검증(`CombatVerificationRunner`)을 `-qaTable <이 파일>`로 돌릴 때마다 고쳐 쓴다(점검 O03). 손으로 고치지 않는다.
- **기준**: 가장 최근 실행과 같은 커밋이면 `최신`, 아니면 `예전 커밋` — 지금 코드로 다시 확인하지 않은 결과다.
- **미커밋**: 빌드할 때 커밋 안 한 변경 파일 수(0이면 그 커밋 그대로). 커밋·미커밋은 빌드 옆 `build_stamp.txt`에서 읽는다.
- 자세한 내용은 각 실행의 `report.md`(출력 폴더).

## 검사별 최신 결과

| 검사 | 결과 | 기준 | 실행 시각 | 커밋 | 미커밋 | 시드(끝) | 소요 | 환경 | 첫 실패 |
|---|---|---|---|---|---|---|---|---|---|
| -artOnly | 통과 | 예전 커밋 | 2026-11-22 01:44 | f38a35f | 23 | 472656 | 0:06 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -aviationOnly | 통과 | 예전 커밋 | 2026-11-22 01:49 | f38a35f | 23 | 742671 | 0:04 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -balanceSimOnly | 통과 | 예전 커밋 | 2026-11-22 02:09 | f38a35f | 23 | 973421 | 2:19 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -baseIslandsOnly | 통과 | 최신 | 2026-12-05 04:51 | f3f284a | 393 | 745312 | 0:11 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -blastOnly | 통과 | 예전 커밋 | 2026-11-22 01:55 | f38a35f | 23 | 134140 | 0:23 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -blockHitOnly | 통과 | 예전 커밋 | 2026-11-22 01:53 | f38a35f | 23 | 39890 | 0:28 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -blockSpecOnly | 통과 | 예전 커밋 | 2026-12-04 00:06 | 15dd3c3 | 139 | 212718 | 0:11 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -boss1BalanceOnly | 통과 | 예전 커밋 | 2026-12-01 18:37 | 17107b2 | 36 | 796484 | 5:23 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -broadsideOnly | 통과 | 예전 커밋 | 2026-12-01 21:55 | 15dd3c3 | 49 | 637359 | 0:16 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -bundleBOnly | 통과 | 예전 커밋 | 2026-11-22 15:08 | 0f8fbcb | 10 | 931875 | 0:16 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -bundleCOnly | 통과 | 예전 커밋 | 2026-12-01 17:30 | 5a453f2 | 72 | 755984 | 0:14 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -bundleDOnly | 통과 | 예전 커밋 | 2026-12-01 21:56 | 15dd3c3 | 49 | 424242 | 0:41 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -burstOnly | 통과 | 예전 커밋 | 2026-11-22 02:00 | f38a35f | 23 | 448046 | 0:20 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -cardsNumbersOnly | 통과 | 예전 커밋 | 2026-11-22 01:49 | f38a35f | 23 | 774937 | 0:05 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -carrierBossOnly | 통과 | 예전 커밋 | 2026-11-27 00:22 | 5a453f2 | 51 | 728234 | 0:34 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -carrierLaunchOnly | 통과 | 예전 커밋 | 2026-11-27 00:22 | 5a453f2 | 51 | 766484 | 0:15 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -carrierSortieOnly | 통과 | 예전 커밋 | 2026-11-27 00:21 | 5a453f2 | 51 | 702421 | 0:14 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -classTraitsOnly | 통과 | 예전 커밋 | 2026-12-03 23:38 | 15dd3c3 | 120 | 517578 | 0:02 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -codexOnly | 통과 | 예전 커밋 | 2026-12-04 00:04 | 15dd3c3 | 139 | 97281 | 0:12 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -combatFxOnly | 통과 | 예전 커밋 | 2026-11-22 20:37 | 9a1ffd7 | 50 | 638750 | 0:17 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -dayNightOnly | 통과 | 최신 | 2026-12-05 12:04 | f3f284a | 402 | 707921 | 0:10 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -decorOnly | 통과 | 예전 커밋 | 2026-11-03 23:31 | ce3a323 | 30 | 755578 | 0:25 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -defenseOnly | 통과 | 예전 커밋 | 2026-11-21 23:45 | 3543688 | 116 | 339109 | 0:42 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -enemyOnly | 통과 | 예전 커밋 | 2026-10-13 01:01 | 565a99e | 11 | 884671 | 0:28 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -envOnly | 통과 | 최신 | 2026-12-05 04:50 | f3f284a | 393 | 710953 | 0:24 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -escortArmsOnly | 통과 | 예전 커밋 | 2026-11-22 01:47 | f38a35f | 23 | 669078 | 0:27 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -escortOnly | 통과 | 예전 커밋 | 2026-11-17 17:26 | 12be3eb | 10 | 167062 | 0:24 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -fieldEventsOnly | 통과 | 예전 커밋 | 2026-11-22 01:49 | f38a35f | 23 | 784453 | 0:40 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -fireOnly | 통과 | 예전 커밋 | 2026-11-22 02:08 | f38a35f | 23 | 942640 | 0:24 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -floodOnly | 통과 | 예전 커밋 | 2026-11-22 02:08 | f38a35f | 23 | 915859 | 0:19 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -formationOnly | 통과 | 예전 커밋 | 2026-11-17 17:14 | 8db6dae | 12 | 409375 | 1:11 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -growthOnly | 통과 | 예전 커밋 | 2026-11-22 18:54 | 0f8fbcb | 174 | 496218 | 0:08 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -harborAAOnly | 통과 | 예전 커밋 | 2026-11-22 01:53 | f38a35f | 23 | 2765 | 0:20 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -harborBossOnly | 통과 | 예전 커밋 | 2026-12-01 21:32 | 17107b2 | 54 | 253171 | 1:07 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -harborBuildingsOnly | 통과 | 예전 커밋 | 2026-11-22 02:11 | f38a35f | 23 | — | 0:13 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -harborOpsOnly | 통과 | 예전 커밋 | 2026-11-22 01:53 | f38a35f | 23 | 994343 | 0:04 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -helmGuideOnly | 통과 | 예전 커밋 | 2026-11-22 15:01 | 0f8fbcb | 5 | 524156 | 0:13 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -helmOnly | 통과 | 예전 커밋 | 2026-11-22 02:24 | f38a35f | 25 | 873453 | 0:25 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -hitFeelOnly | 통과 | 예전 커밋 | 2026-11-22 01:49 | f38a35f | 23 | 766531 | 0:04 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -hitMapOnly | 통과 | 예전 커밋 | 2026-11-22 02:28 | f38a35f | 25 | 101000 | 1:34 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -howitzerOnly | 통과 | 예전 커밋 | 2026-11-01 12:32 | c5376ef | 53 | 512328 | 0:13 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -hudOnly | 통과 | 예전 커밋 | 2026-11-22 02:00 | f38a35f | 23 | 409859 | 0:04 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -islandOnly | 통과 | 예전 커밋 | 2026-11-03 23:32 | ce3a323 | 30 | 785171 | 0:37 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -islandStuckOnly | 통과 | 예전 커밋 | 2026-11-26 19:29 | c5d7863 | 44 | 151921 | 1:42 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -juiceOnly | 통과 | 예전 커밋 | 2026-11-22 01:55 | f38a35f | 23 | 116203 | 0:06 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -lifeOnly | 통과 | 예전 커밋 | 2026-10-31 13:39 | 594a21c | 23 | 407187 | 0:25 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -lowPolyOnly | 통과 | 최신 | 2026-12-05 04:50 | f3f284a | 393 | 701437 | 0:05 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -lunCounterOnly | 통과 | 예전 커밋 | 2026-12-01 22:01 | 15dd3c3 | 52 | 6484 | 0:18 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -lunPatternOnly | 통과 | 예전 커밋 | 2026-12-01 21:53 | 15dd3c3 | 49 | 559625 | 0:27 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -markersOnly | 통과 | 예전 커밋 | 2026-11-22 01:52 | f38a35f | 23 | 953203 | 0:05 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -perfOnly (배치 모드) | 통과 | 최신 | 2026-12-05 04:51 | f3f284a | 393 | 777421 | 4:03 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -perfOnly (창 모드) | 통과 | 예전 커밋 | 2026-11-22 02:12 | f38a35f | 23 | 157359 | 4:03 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -perfOnly -perfMinutes 30 (배치 모드) | 통과 | 예전 커밋 | 2026-10-12 22:38 | 6356259 | 6 | 322156 | 31:04 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -polishOnly | 통과 | 예전 커밋 | 2026-11-26 21:53 | c5d7863 | 57 | 826703 | 0:18 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -radarOnly | 통과 | 예전 커밋 | 2026-11-22 13:41 | f38a35f | 27 | 670687 | 0:18 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -routeMapOnly | 통과 | 예전 커밋 | 2026-11-22 01:55 | f38a35f | 23 | 126609 | 0:03 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -routeOnly | 통과 | 예전 커밋 | 2026-11-22 01:59 | f38a35f | 23 | 388156 | 0:17 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -runFlowOnly | 통과 | 예전 커밋 | 2026-11-22 01:44 | f38a35f | 23 | 464750 | 0:13 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -seaOnly | 통과 | 예전 커밋 | 2026-11-22 01:48 | f38a35f | 23 | 700968 | 0:37 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -sfxOnly | 통과 | 예전 커밋 | 2026-11-22 01:58 | f38a35f | 23 | 307578 | 0:04 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -shoreOnly | 통과 | 예전 커밋 | 2026-11-22 01:55 | f38a35f | 23 | 161750 | 0:19 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -signatureOnly | 통과 | 예전 커밋 | 2026-12-01 18:44 | 17107b2 | 39 | 193218 | 0:52 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -specOnly | 통과 | 예전 커밋 | 2026-11-22 01:44 | f38a35f | 23 | 483328 | 3:01 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -stage4Only | 통과 | 예전 커밋 | 2026-12-01 21:53 | 15dd3c3 | 49 | 513828 | 0:41 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -straitOpOnly | 통과 | 예전 커밋 | 2026-12-01 22:04 | 15dd3c3 | 52 | 222812 | 0:14 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -supportOnly | 통과 | 예전 커밋 | 2026-12-01 18:13 | 5a453f2 | 81 | 320156 | 0:28 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -threatOnly | 통과 | 예전 커밋 | 2026-10-13 01:02 | 565a99e | 11 | 916125 | 0:23 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -upgradeOnly | 통과 | 예전 커밋 | 2026-12-03 23:38 | 15dd3c3 | 120 | 523859 | 0:04 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -variantOnly | 통과 | 예전 커밋 | 2026-11-22 15:26 | 0f8fbcb | 27 | 13109 | 0:21 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -vlsOnly | 통과 | 예전 커밋 | 2026-12-03 23:54 | 15dd3c3 | 134 | 473578 | 0:39 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -weaponPackOnly | 통과 | 예전 커밋 | 2026-11-22 01:53 | f38a35f | 23 | 27656 | 0:08 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -ww2BattleOnly | 통과 | 예전 커밋 | 2026-11-22 02:03 | f38a35f | 23 | 635578 | 1:59 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -ww2HeavyOnly | 통과 | 예전 커밋 | 2026-11-22 02:05 | f38a35f | 23 | 759500 | 0:36 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -ww2Only | 통과 | 예전 커밋 | 2026-11-22 02:01 | f38a35f | 23 | 481203 | 2:38 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| 전체 | 통과 | 예전 커밋 | 2026-11-22 01:30 | f38a35f | 23 | 608375 | 13:42 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |

## 최근 실행 기록

| 실행 시각 | 검사 | 결과 | 커밋 | 소요 |
|---|---|---|---|---|
| 2026-12-05 12:04 | -dayNightOnly | 통과 | f3f284a +402 | 0:10 |
| 2026-12-05 12:01 | -dayNightOnly | 통과 | f3f284a +402 | 0:10 |
| 2026-12-05 11:58 | -dayNightOnly | 통과 | f3f284a +402 | 0:10 |
| 2026-12-05 11:57 | -dayNightOnly | 통과 | f3f284a +402 | 0:10 |
| 2026-12-05 11:55 | -dayNightOnly | 통과 | f3f284a +402 | 0:10 |
| 2026-12-05 11:52 | -dayNightOnly | 통과 | f3f284a +402 | 0:10 |
| 2026-12-05 11:48 | -dayNightOnly | 실패 1 | f3f284a +398 | 0:10 |
| 2026-12-05 04:51 | -perfOnly (배치 모드) | 통과 | f3f284a +393 | 4:03 |
| 2026-12-05 04:51 | -baseIslandsOnly | 통과 | f3f284a +393 | 0:11 |
| 2026-12-05 04:50 | -envOnly | 통과 | f3f284a +393 | 0:24 |
| 2026-12-05 04:50 | -lowPolyOnly | 통과 | f3f284a +393 | 0:05 |
| 2026-12-05 04:49 | -lowPolyOnly | 통과 | f3f284a +391 | 0:05 |
| 2026-12-05 04:47 | -lowPolyOnly | 통과 | f3f284a +391 | 0:05 |
| 2026-12-05 04:42 | -lowPolyOnly | 통과 | f3f284a +385 | 0:05 |
| 2026-12-05 04:39 | -lowPolyOnly | 통과 | f3f284a +385 | 0:04 |
| 2026-12-05 04:37 | -lowPolyOnly | 통과 | f3f284a +385 | 0:04 |
| 2026-12-05 04:33 | -lowPolyOnly | 통과 | f3f284a +382 | 0:03 |
| 2026-12-05 04:30 | -lowPolyOnly | 실패 1 | f3f284a +382 | 0:03 |
| 2026-12-05 04:28 | -lowPolyOnly | 실패 1 | f3f284a +382 | 0:03 |
| 2026-12-05 04:25 | -envOnly | 통과 | f3f284a +373 | 0:24 |
| 2026-12-05 04:17 | -envOnly | 통과 | f3f284a +364 | 0:24 |
| 2026-12-04 00:06 | -blockSpecOnly | 통과 | 15dd3c3 +139 | 0:11 |
| 2026-12-04 00:04 | -codexOnly | 통과 | 15dd3c3 +139 | 0:12 |
| 2026-12-03 23:54 | -vlsOnly | 통과 | 15dd3c3 +134 | 0:39 |
| 2026-12-03 23:54 | -blockSpecOnly | 통과 | 15dd3c3 +134 | 0:11 |
| 2026-12-03 23:52 | -blockSpecOnly | 통과 | 15dd3c3 +134 | 0:11 |
| 2026-12-03 23:39 | -blockSpecOnly | 통과 | 15dd3c3 +122 | 0:10 |
| 2026-12-03 23:38 | -upgradeOnly | 통과 | 15dd3c3 +120 | 0:04 |
| 2026-12-03 23:38 | -classTraitsOnly | 통과 | 15dd3c3 +120 | 0:02 |
| 2026-12-03 23:38 | -blockSpecOnly | 통과 | 15dd3c3 +120 | 0:10 |
| 2026-12-03 23:35 | -blockSpecOnly | 실패 3 | 15dd3c3 +120 | 0:14 |
| 2026-12-03 23:34 | -classTraitsOnly | 실패 1 | 15dd3c3 +120 | 0:02 |
| 2026-12-01 22:05 | -baseIslandsOnly | 통과 | 15dd3c3 +52 | 0:12 |
| 2026-12-01 22:04 | -straitOpOnly | 통과 | 15dd3c3 +52 | 0:14 |
| 2026-12-01 22:03 | -straitOpOnly | 통과 | 15dd3c3 +52 | 0:14 |
| 2026-12-01 22:01 | -lunCounterOnly | 통과 | 15dd3c3 +52 | 0:18 |
| 2026-12-01 22:01 | -straitOpOnly | 통과 | 15dd3c3 +52 | 0:14 |
| 2026-12-01 21:56 | -bundleDOnly | 통과 | 15dd3c3 +49 | 0:41 |
| 2026-12-01 21:55 | -bundleDOnly | 통과 | 15dd3c3 +49 | 0:41 |
| 2026-12-01 21:55 | -broadsideOnly | 통과 | 15dd3c3 +49 | 0:16 |
