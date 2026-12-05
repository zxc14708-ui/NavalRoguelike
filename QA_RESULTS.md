# QA 결과표

자동 전투 검증(`CombatVerificationRunner`)을 `-qaTable <이 파일>`로 돌릴 때마다 고쳐 쓴다(점검 O03). 손으로 고치지 않는다.
- **기준**: 가장 최근 실행과 같은 커밋이면 `최신`, 아니면 `예전 커밋` — 지금 코드로 다시 확인하지 않은 결과다.
- **미커밋**: 빌드할 때 커밋 안 한 변경 파일 수(0이면 그 커밋 그대로). 커밋·미커밋은 빌드 옆 `build_stamp.txt`에서 읽는다.
- 자세한 내용은 각 실행의 `report.md`(출력 폴더).

## 검사별 최신 결과

| 검사 | 결과 | 기준 | 실행 시각 | 커밋 | 미커밋 | 시드(끝) | 소요 | 환경 | 첫 실패 |
|---|---|---|---|---|---|---|---|---|---|
| -ammoOnly | 통과 | 최신 | 2026-12-05 13:20 | 012b943 | 0 | 281140 | 0:51 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -artOnly | 통과 | 최신 | 2026-12-05 13:21 | 012b943 | 0 | 335828 | 0:06 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -aviationOnly | 통과 | 최신 | 2026-12-05 13:21 | 012b943 | 0 | 345890 | 0:04 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -balanceSimOnly | 통과 | 최신 | 2026-12-05 13:21 | 012b943 | 0 | 354468 | 2:19 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -baseIslandsOnly | 통과 | 최신 | 2026-12-05 13:23 | 012b943 | 0 | 498421 | 0:11 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -blastOnly | 통과 | 최신 | 2026-12-05 13:24 | 012b943 | 0 | 514109 | 0:23 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -blockHitOnly | 통과 | 최신 | 2026-12-05 13:24 | 012b943 | 0 | 547828 | 0:28 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -blockSpecOnly | 통과 | 최신 | 2026-12-05 13:25 | 012b943 | 0 | 586906 | 0:11 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -boss1BalanceOnly | 통과 | 최신 | 2026-12-05 13:25 | 012b943 | 0 | 602593 | 4:32 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -broadsideOnly | 통과 | 최신 | 2026-12-05 13:30 | 012b943 | 0 | 878843 | 0:15 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -bundleBOnly | 통과 | 최신 | 2026-12-05 13:30 | 012b943 | 0 | 898515 | 0:16 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -bundleCOnly | 통과 | 최신 | 2026-12-05 13:31 | 012b943 | 0 | 928968 | 0:15 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -bundleDOnly | 통과 | 최신 | 2026-12-05 14:34 | 012b943 | 5 | 424242 | 0:40 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -burstOnly | 통과 | 최신 | 2026-12-05 13:32 | 012b943 | 0 | 997906 | 0:21 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -cardsNumbersOnly | 통과 | 최신 | 2026-12-05 13:32 | 012b943 | 0 | 23515 | 0:05 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -carrierBossOnly | 통과 | 최신 | 2026-12-05 13:32 | 012b943 | 0 | 40250 | 0:35 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -carrierLaunchOnly | 통과 | 최신 | 2026-12-05 13:33 | 012b943 | 0 | 79671 | 0:15 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -carrierSortieOnly | 통과 | 최신 | 2026-12-05 13:33 | 012b943 | 0 | 99421 | 0:13 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -classTraitsOnly | 통과 | 최신 | 2026-12-05 13:34 | 012b943 | 0 | 117296 | 0:02 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -codexOnly | 통과 | 최신 | 2026-12-05 13:34 | 012b943 | 0 | 130937 | 0:12 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -combatFxOnly | 통과 | 최신 | 2026-12-05 14:34 | 012b943 | 5 | 705828 | 0:17 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -dayNightOnly | 통과 | 최신 | 2026-12-05 13:35 | 012b943 | 0 | 175359 | 0:10 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -decorOnly | 통과 | 최신 | 2026-12-05 13:35 | 012b943 | 0 | 190109 | 0:24 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -defenseOnly | 통과 | 최신 | 2026-12-05 13:35 | 012b943 | 0 | 218250 | 0:42 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -enemyOnly | 통과 | 최신 | 2026-12-05 13:36 | 012b943 | 0 | 264750 | 0:28 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -envOnly | 통과 | 최신 | 2026-12-05 13:37 | 012b943 | 0 | 297578 | 0:24 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -escortArmsOnly | 통과 | 최신 | 2026-12-05 13:37 | 012b943 | 0 | 332406 | 0:27 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -escortOnly | 통과 | 최신 | 2026-12-05 13:38 | 012b943 | 0 | 363593 | 0:23 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -factionOnly | 통과 | 최신 | 2026-12-05 13:38 | 012b943 | 0 | 390906 | 0:05 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -fieldEventsOnly | 통과 | 최신 | 2026-12-05 13:39 | 012b943 | 0 | 400515 | 0:40 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -fireOnly | 통과 | 최신 | 2026-12-05 13:39 | 012b943 | 0 | 444765 | 0:23 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -floodOnly | 통과 | 최신 | 2026-12-05 13:40 | 012b943 | 0 | 472609 | 0:19 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -formationOnly | 통과 | 최신 | 2026-12-05 13:40 | 012b943 | 0 | 496156 | 1:11 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -growthOnly | 통과 | 최신 | 2026-12-05 13:41 | 012b943 | 0 | 572031 | 0:10 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -harborAAOnly | 통과 | 최신 | 2026-12-05 13:42 | 012b943 | 0 | 593265 | 0:20 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -harborBossOnly | 통과 | 최신 | 2026-12-05 13:42 | 012b943 | 0 | 624265 | 1:06 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -harborBuildingsOnly | 통과 | 최신 | 2026-12-05 13:43 | 012b943 | 0 | — | 0:29 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -harborOpsOnly | 통과 | 최신 | 2026-12-05 13:44 | 012b943 | 0 | 734406 | 0:03 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -helmGuideOnly | 통과 | 최신 | 2026-12-05 13:44 | 012b943 | 0 | 748328 | 0:13 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -helmOnly | 통과 | 최신 | 2026-12-05 13:45 | 012b943 | 0 | 766609 | 0:34 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -hitFeelOnly | 통과 | 최신 | 2026-12-05 13:45 | 012b943 | 0 | 813156 | 0:04 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -hitMapOnly | 통과 | 최신 | 2026-12-05 13:46 | 012b943 | 0 | 821765 | 1:35 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -howitzerOnly | 통과 | 최신 | 2026-12-05 13:47 | 012b943 | 0 | 928671 | 0:13 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -hudOnly | 통과 | 최신 | 2026-12-05 13:48 | 012b943 | 0 | 946078 | 0:04 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -islandOnly | 통과 | 최신 | 2026-12-05 13:48 | 012b943 | 0 | 961359 | 0:37 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -islandStuckOnly | 통과 | 최신 | 2026-12-05 13:49 | 012b943 | 0 | 2281 | 1:43 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -juiceOnly | 통과 | 최신 | 2026-12-05 13:50 | 012b943 | 0 | 109625 | 0:05 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -lifeOnly | 통과 | 최신 | 2026-12-05 13:50 | 012b943 | 0 | 119546 | 0:25 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -logisticsOnly | 통과 | 최신 | 2026-12-05 13:51 | 012b943 | 0 | 149078 | 0:03 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -lowPolyOnly | 통과 | 최신 | 2026-12-05 13:51 | 012b943 | 0 | 156468 | 0:05 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -lunCounterOnly | 통과 | 최신 | 2026-12-05 13:51 | 012b943 | 0 | 166156 | 0:15 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -lunPatternOnly | 통과 | 최신 | 2026-12-05 13:52 | 012b943 | 0 | 192265 | 0:27 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -markersOnly | 통과 | 최신 | 2026-12-05 13:52 | 012b943 | 0 | 223296 | 0:04 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -nobongOnly | 통과 | 최신 | 2026-12-05 13:52 | 012b943 | 0 | 238906 | 0:08 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -perfOnly (배치 모드) | 통과 | 최신 | 2026-12-05 13:53 | 012b943 | 0 | 268250 | 4:03 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -perfOnly (창 모드) | 통과 | 예전 커밋 | 2026-11-22 02:12 | f38a35f | 23 | 157359 | 4:03 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -perfOnly -perfMinutes 30 (배치 모드) | 통과 | 예전 커밋 | 2026-10-12 22:38 | 6356259 | 6 | 322156 | 31:04 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -polishOnly | 통과 | 최신 | 2026-12-05 13:57 | 012b943 | 0 | 498890 | 0:18 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -radarOnly | 통과 | 최신 | 2026-12-05 13:57 | 012b943 | 0 | 521671 | 0:18 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -ramMineOnly | 통과 | 최신 | 2026-12-05 13:58 | 012b943 | 0 | 544078 | 0:11 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -routeMapOnly | 통과 | 최신 | 2026-12-05 13:58 | 012b943 | 0 | 559859 | 0:02 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -routeOnly | 통과 | 최신 | 2026-12-05 13:58 | 012b943 | 0 | 566937 | 0:17 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -runFlowOnly | 통과 | 최신 | 2026-12-05 13:58 | 012b943 | 0 | 597968 | 0:13 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -seaOnly | 통과 | 최신 | 2026-12-05 13:59 | 012b943 | 0 | 606281 | 0:37 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -sfxOnly | 통과 | 최신 | 2026-12-05 13:59 | 012b943 | 0 | 647890 | 0:04 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -shoreOnly | 통과 | 최신 | 2026-12-05 13:59 | 012b943 | 0 | 656734 | 0:18 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -signatureOnly | 통과 | 최신 | 2026-12-05 14:00 | 012b943 | 0 | 680140 | 0:52 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -specOnly | 통과 | 최신 | 2026-12-05 14:01 | 012b943 | 0 | 736890 | 3:18 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -stage4Only | 통과 | 최신 | 2026-12-05 14:04 | 012b943 | 0 | 939531 | 0:41 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -straitOpOnly | 통과 | 최신 | 2026-12-05 14:05 | 012b943 | 0 | 984843 | 0:13 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -suicideOnly | 통과 | 최신 | 2026-12-05 14:05 | 012b943 | 0 | 10109 | 0:14 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -supportOnly | 통과 | 최신 | 2026-12-05 14:06 | 012b943 | 0 | 28609 | 0:28 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -tabOnly | 통과 | 최신 | 2026-12-05 14:06 | 012b943 | 0 | 61031 | 0:03 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -threatOnly | 통과 | 최신 | 2026-12-05 14:06 | 012b943 | 0 | 75343 | 0:23 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -torpedoOnly | 통과 | 최신 | 2026-12-05 14:07 | 012b943 | 0 | 103000 | 2:13 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -tubeOnly | 통과 | 최신 | 2026-12-05 14:09 | 012b943 | 0 | 240562 | 0:08 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -upgradeOnly | 통과 | 최신 | 2026-12-05 14:09 | 012b943 | 0 | 253000 | 0:04 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -variantOnly | 통과 | 최신 | 2026-12-05 14:10 | 012b943 | 0 | 268609 | 0:21 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -vlsOnly | 통과 | 최신 | 2026-12-05 14:10 | 012b943 | 0 | 294328 | 0:39 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -waterOnly | 통과 | 최신 | 2026-12-05 14:11 | 012b943 | 0 | 337937 | 0:10 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -weaponPackOnly | 통과 | 최신 | 2026-12-05 14:11 | 012b943 | 0 | 352656 | 0:07 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -ww2BattleOnly | 통과 | 최신 | 2026-12-05 14:11 | 012b943 | 0 | 364640 | 6:19 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -ww2HeavyOnly | 통과 | 최신 | 2026-12-05 14:18 | 012b943 | 0 | 748296 | 0:36 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| -ww2Only | 통과 | 최신 | 2026-12-05 14:18 | 012b943 | 0 | 797359 | 2:41 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |
| 전체 | 통과 | 최신 | 2026-12-05 13:05 | 012b943 | 0 | 386812 | 14:43 | Windows 11  (10.0.26300) · NVIDIA GeForce RTX 3070 · 1920×1080 · Unity 6000.3.23f1 | — |

## 최근 실행 기록

| 실행 시각 | 검사 | 결과 | 커밋 | 소요 |
|---|---|---|---|---|
| 2026-12-05 14:34 | -bundleDOnly | 통과 | 012b943 +5 | 0:40 |
| 2026-12-05 14:34 | -combatFxOnly | 통과 | 012b943 +5 | 0:17 |
| 2026-12-05 14:18 | -ww2Only | 통과 | 012b943 | 2:41 |
| 2026-12-05 14:18 | -ww2HeavyOnly | 통과 | 012b943 | 0:36 |
| 2026-12-05 14:11 | -ww2BattleOnly | 통과 | 012b943 | 6:19 |
| 2026-12-05 14:11 | -weaponPackOnly | 통과 | 012b943 | 0:07 |
| 2026-12-05 14:11 | -waterOnly | 통과 | 012b943 | 0:10 |
| 2026-12-05 14:10 | -vlsOnly | 통과 | 012b943 | 0:39 |
| 2026-12-05 14:10 | -variantOnly | 통과 | 012b943 | 0:21 |
| 2026-12-05 14:09 | -upgradeOnly | 통과 | 012b943 | 0:04 |
| 2026-12-05 14:09 | -tubeOnly | 통과 | 012b943 | 0:08 |
| 2026-12-05 14:07 | -torpedoOnly | 통과 | 012b943 | 2:13 |
| 2026-12-05 14:06 | -threatOnly | 통과 | 012b943 | 0:23 |
| 2026-12-05 14:06 | -tabOnly | 통과 | 012b943 | 0:03 |
| 2026-12-05 14:06 | -supportOnly | 통과 | 012b943 | 0:28 |
| 2026-12-05 14:05 | -suicideOnly | 통과 | 012b943 | 0:14 |
| 2026-12-05 14:05 | -straitOpOnly | 통과 | 012b943 | 0:13 |
| 2026-12-05 14:04 | -stage4Only | 통과 | 012b943 | 0:41 |
| 2026-12-05 14:01 | -specOnly | 통과 | 012b943 | 3:18 |
| 2026-12-05 14:00 | -signatureOnly | 통과 | 012b943 | 0:52 |
| 2026-12-05 13:59 | -shoreOnly | 통과 | 012b943 | 0:18 |
| 2026-12-05 13:59 | -sfxOnly | 통과 | 012b943 | 0:04 |
| 2026-12-05 13:59 | -seaOnly | 통과 | 012b943 | 0:37 |
| 2026-12-05 13:58 | -runFlowOnly | 통과 | 012b943 | 0:13 |
| 2026-12-05 13:58 | -routeOnly | 통과 | 012b943 | 0:17 |
| 2026-12-05 13:58 | -routeMapOnly | 통과 | 012b943 | 0:02 |
| 2026-12-05 13:58 | -ramMineOnly | 통과 | 012b943 | 0:11 |
| 2026-12-05 13:57 | -radarOnly | 통과 | 012b943 | 0:18 |
| 2026-12-05 13:57 | -polishOnly | 통과 | 012b943 | 0:18 |
| 2026-12-05 13:53 | -perfOnly (배치 모드) | 통과 | 012b943 | 4:03 |
| 2026-12-05 13:52 | -nobongOnly | 통과 | 012b943 | 0:08 |
| 2026-12-05 13:52 | -markersOnly | 통과 | 012b943 | 0:04 |
| 2026-12-05 13:52 | -lunPatternOnly | 통과 | 012b943 | 0:27 |
| 2026-12-05 13:51 | -lunCounterOnly | 통과 | 012b943 | 0:15 |
| 2026-12-05 13:51 | -lowPolyOnly | 통과 | 012b943 | 0:05 |
| 2026-12-05 13:51 | -logisticsOnly | 통과 | 012b943 | 0:03 |
| 2026-12-05 13:50 | -lifeOnly | 통과 | 012b943 | 0:25 |
| 2026-12-05 13:50 | -juiceOnly | 통과 | 012b943 | 0:05 |
| 2026-12-05 13:49 | -islandStuckOnly | 통과 | 012b943 | 1:43 |
| 2026-12-05 13:48 | -islandOnly | 통과 | 012b943 | 0:37 |
