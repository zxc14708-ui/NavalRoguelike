using System.Collections.Generic;
using UnityEngine;

namespace Game.World
{
    /// <summary>
    /// 개방해역 · 내해 구역 꾸미기(2026-12-07, LOWPOLY 계획 3장 V1 표 · 9-2 E · F). 테마가 켜졌을 때만, 난수는 구역 해시에서 따로(기존 섬 배치를 건드리지 않음).
    ///   개방해역: 빈 구역의 8% → 고리 환초, 다음 10% → 사주(물속). 구역마다 표류물 35% · 기상 부표 25%.
    ///   내해: 매립 정유섬 14%(대 60% — 정유 시설 · 플레어, 소 — 저장 탱크) · 정박 유조선 10% · 해저 파이프 줄 60%(1~2줄) ·
    ///         유전 플랫폼 · 정유섬 곁 오일 펜스 50%. 모래톱 꾸미기는 BuildSandbar가 한다.
    /// </summary>
    public partial class IslandField
    {
        public const double OpenAtollChance = 0.08, OpenSandbankChance = 0.10, OpenDebrisChance = 0.35, OpenBuoyChance = 0.25;
        public const double RefineryChance = 0.14, TankerChance = 0.10, PipeChance = 0.6, BoomChance = 0.5;

        private static bool RegionThemeOn(SeaKind kind) => SeaTheme.Current?.Kind == kind && !IslandBuilder.ArtDisabled && !ThemeDressing.Disabled;

        private void GenerateOpenSea(Vector2Int key, int hash, List<IslandInfo> list, SeaRegion.Profile sea)
        {
            if (!RegionThemeOn(SeaKind.Open)) return;
            var r = new System.Random(unchecked(hash ^ 0x0FE7A));
            double shape = r.NextDouble(), debris = r.NextDouble(), buoy = r.NextDouble();
            bool empty = list.Count == 0;
            if (empty && shape < OpenAtollChance && IslandBuilder.KitAvailable(IslandBuilder.Kit.AtollRing))
            {
                float radius = IslandBuilder.KitRadius(IslandBuilder.Kit.AtollRing);
                if (TryPlace(key, r, radius, sea.MinSpacing, out var c))
                {
                    var info = IslandBuilder.BuildAtollRing(c, new System.Random(r.Next()), transform);
                    if (info != null) list.Add(info);
                }
            }

            IslandInfo decor = null;
            IslandInfo Decor() => decor ??= IslandBuilder.SeaDecorGroup(ChunkCenter(key), transform, "Open sea decor");
            if (empty && shape >= OpenAtollChance && shape < OpenAtollChance + OpenSandbankChance && TryPlace(key, r, 12f, 10f, out var sb))
                if (IslandBuilder.PlaceSeabedDecor(Decor().Root.transform, IslandBuilder.OpenKit + "NAT_Sandbank_Open", sb, IslandBuilder.SeaY - 0.55f,
                                                   (float)r.NextDouble() * 360f, Mathf.Lerp(0.9f, 1.4f, (float)r.NextDouble())) != null) IslandBuilder.Sandbanks++;
            if (debris < OpenDebrisChance && TryFloat(key, r, 6f, out var d))
                if (IslandBuilder.PlaceFloatingDecor(Decor().Root.transform, IslandBuilder.OpenKit + "ENV_DebrisField", d, (float)r.NextDouble() * 360f,
                                                     Mathf.Lerp(0.85f, 1.15f, (float)r.NextDouble()), 0.06f, 2f) != null) IslandBuilder.Debris++;
            if (buoy < OpenBuoyChance && TryFloat(key, r, 3f, out var b))
            {
                var go = IslandBuilder.PlaceFloatingDecor(Decor().Root.transform, IslandBuilder.OpenKit + "ENV_DriftingBuoy_Weather", b, (float)r.NextDouble() * 360f, 1f, 0.14f, 7f);
                if (go != null)
                {
                    Game.View.DayNightProps.Lamp(go, new Color(1f, 0.92f, 0.7f), 0.4f, 4f, 0.25f, (float)r.NextDouble());
                    IslandBuilder.WeatherBuoys++;
                }
            }
            if (decor != null) list.Add(decor);
        }

        /// <summary>내해: GenerateInlandSea(플랫폼 · 모래톱) 다음에 부른다.</summary>
        private void GenerateInlandExtras(Vector2Int key, int hash, List<IslandInfo> list, SeaRegion.Profile sea)
        {
            if (!RegionThemeOn(SeaKind.InlandSea)) return;
            var r = new System.Random(unchecked(hash ^ 0x1D5EA));
            double refinery = r.NextDouble(), size = r.NextDouble(), tanker = r.NextDouble(), pipe = r.NextDouble(), pipes2 = r.NextDouble();
            bool platform = list.Exists(i => i.Platform);
            if (!platform && refinery < RefineryChance)
            {
                var kind = size < 0.6 ? IslandBuilder.Kit.ReclaimM : IslandBuilder.Kit.ReclaimS;
                if (IslandBuilder.KitAvailable(kind) && TryPlace(key, r, IslandBuilder.KitRadius(kind), sea.MinSpacing, out var c))
                {
                    var info = IslandBuilder.BuildRefinery(c, kind == IslandBuilder.Kit.ReclaimM, new System.Random(r.Next()), transform);
                    if (info != null) list.Add(info);
                }
            }
            if (tanker < TankerChance && TryPlace(key, r, 31f, 16f, out var t))
            {
                var info = IslandBuilder.BuildMooredTanker(t, new System.Random(r.Next()), transform);
                if (info != null) list.Add(info);
            }

            // 오일 펜스: 플랫폼 · 정유섬 남쪽 물 위(그 섬 루트 아래 — 같이 치워진다)
            foreach (var info in list.ToArray())
            {
                if (info.Root == null || !(info.Platform || (info.Art != null && info.Art.StartsWith("IND_ReclaimPad")))) continue;
                if (r.NextDouble() >= BoomChance) continue;
                float a = -Mathf.PI * 0.5f + ((float)r.NextDouble() - 0.5f) * 1.6f;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var p = info.Center + dir * (info.Radius + Mathf.Lerp(6f, 11f, (float)r.NextDouble()));
                if (!Islands.IsClear(p, 3f)) continue;
                float yaw = Quaternion.LookRotation(new Vector3(-dir.z, 0f, dir.x)).eulerAngles.y;
                if (IslandBuilder.PlaceFloatingDecor(info.Root.transform, IslandBuilder.InlandKit + "IND_OilBoom", p, yaw, 1f, 0.05f, 2f) != null) IslandBuilder.OilBooms++;
            }

            if (pipe < PipeChance)
            {
                var decor = IslandBuilder.SeaDecorGroup(ChunkCenter(key), transform, "Inland seabed pipes");
                int runs = pipes2 < 0.4 ? 2 : 1;
                for (int i = 0; i < runs; i++)
                {
                    var start = new Vector3((key.x + (float)r.NextDouble()) * ChunkSize, 0f, (key.y + (float)r.NextDouble()) * ChunkSize);
                    IslandBuilder.PlacePipeRun(decor.Root.transform, start, (float)r.NextDouble() * 360f, 3 + r.Next(4));
                }
                list.Add(decor);
            }
        }

        private static Vector3 ChunkCenter(Vector2Int key) => new((key.x + 0.5f) * ChunkSize, 0f, (key.y + 0.5f) * ChunkSize);

        /// <summary>물 위 장식 자리(섬 · 모래톱 밖).</summary>
        private bool TryFloat(Vector2Int key, System.Random r, float clear, out Vector3 p)
        {
            for (int tries = 0; tries < 5; tries++)
            {
                p = new Vector3((key.x + Mathf.Lerp(0.1f, 0.9f, (float)r.NextDouble())) * ChunkSize, 0f, (key.y + Mathf.Lerp(0.1f, 0.9f, (float)r.NextDouble())) * ChunkSize);
                if (Islands.IsClear(p, clear) && !Islands.InSandbar(p) && Horizontal(p - _origin) > ClearRadius) return true;
            }
            p = default;
            return false;
        }
    }
}
