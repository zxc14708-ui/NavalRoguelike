using System.IO;
using NUnit.Framework;
using UnityEngine;
using Game.Core;
using Game.Data;

namespace Game.Tests
{
    /// <summary>
    /// 이어하기 저장 파일 읽기 검사(2026-12-05 단위 테스트). 실제 저장 경로(RunSave.FilePath)는 건드리지 않고
    /// 임시 폴더 파일로 `RunSave.TryRead`만 부른다 — 사용자의 이어하기 기록을 지우면 안 된다.
    /// </summary>
    public sealed class RunSaveTests
    {
        private string _dir;

        [SetUp] public void SetUp() { _dir = Path.Combine(Path.GetTempPath(), "naval_runsave_test_" + System.Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_dir); }
        [TearDown] public void TearDown() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

        private static RunSave.Data Valid()
        {
            var d = new RunSave.Data
            {
                version = RunSave.Version, savedAt = "12-05 13:00", concept = StartingShipCatalog.All[0].Id, stage = 1,
                level = 6, xp = 3, hull = 812.5f, kills = 40, rerolls = 2, seed = 12345, formation = "Line", hasStats = true,
            };
            d.routePath.AddRange(new[] { 0, 2, 5 });
            d.modules.Add(new RunSave.ModuleData { id = "mod_navalgun", x = 1, z = 2, rot = 90, upgrade = 2, raised = true, spec = "Gun76Rapid" });
            d.modules.Add(new RunSave.ModuleData { id = "mod_vls", x = -1, z = 0, rot = 0, upgrade = 0, spec = "" });
            d.growth.Add(new RunSave.GrowthData { stat = "Damage", tier = "Rare" });
            d.escorts.Add(new RunSave.EscortData { slot = 0, role = "AirDefense", tier = 2 });
            d.report.Add(new RunSave.ReportData { key = "NavalGun", damage = 1234.5f, kills = 7 });
            d.threats.Add(new RunSave.ThreatData { outcome = "Intercepted", count = 3, seen = 4, sum = 9f, min = 1f, max = 5f });
            return d;
        }

        private string Write(string text) { var p = Path.Combine(_dir, "run.json"); File.WriteAllText(p, text); return p; }

        [Test]
        public void RoundTrip_KeepsEveryField()
        {
            var src = Valid();
            var r = RunSave.TryRead(Write(JsonUtility.ToJson(src, true)), out var d, out var why);
            Assert.That(r, Is.EqualTo(RunSave.ReadResult.Ok), why);
            Assert.That(d.concept, Is.EqualTo(src.concept));
            Assert.That(d.stage, Is.EqualTo(1));
            Assert.That(d.level, Is.EqualTo(6));
            Assert.That(d.hull, Is.EqualTo(812.5f));
            Assert.That(d.routePath, Is.EqualTo(new[] { 0, 2, 5 }));
            Assert.That(d.modules.Count, Is.EqualTo(2));
            Assert.That(d.modules[0].spec, Is.EqualTo("Gun76Rapid"));
            Assert.That(d.modules[0].raised, Is.True);
            Assert.That(d.modules[0].rot, Is.EqualTo(90));
            Assert.That(d.growth[0].tier, Is.EqualTo("Rare"));
            Assert.That(d.escorts[0].tier, Is.EqualTo(2));
            Assert.That(d.report[0].damage, Is.EqualTo(1234.5f));
            Assert.That(d.threats[0].seen, Is.EqualTo(4));
        }

        [Test]
        public void OldSaveWithoutNewFields_StillLoads()
        {
            // 2026-10월 저장: routePath · hasStats · spec · dangerStart · mission이 없다
            string id = StartingShipCatalog.All[0].Id;
            string old = "{\"version\":1,\"savedAt\":\"10-11 21:40\",\"concept\":\"" + id + "\",\"stage\":0,\"level\":2,\"xp\":1,\"hull\":500," +
                         "\"modules\":[{\"id\":\"mod_autocannon\",\"x\":0,\"z\":0,\"rot\":0,\"upgrade\":1}]}";
            var r = RunSave.TryRead(Write(old), out var d, out var why);
            Assert.That(r, Is.EqualTo(RunSave.ReadResult.Ok), why);
            Assert.That(d.hasStats, Is.False);
            Assert.That(d.dangerStart, Is.False);
            Assert.That(d.routePath, Is.Not.Null.And.Empty);
            Assert.That(string.IsNullOrEmpty(d.modules[0].spec), Is.True);
        }

        [Test]
        public void NewerVersion_IsIncompatible_NotCorrupt()
        {
            var d0 = Valid(); d0.version = RunSave.Version + 1;
            Assert.That(RunSave.TryRead(Write(JsonUtility.ToJson(d0)), out var d, out _), Is.EqualTo(RunSave.ReadResult.Incompatible), "다른 빌드 저장은 지우지 않는다");
            Assert.That(d, Is.Null);
        }

        [Test]
        public void UnknownShip_IsIncompatible()
        {
            var d0 = Valid(); d0.concept = "no_such_ship_for_test";
            Assert.That(RunSave.TryRead(Write(JsonUtility.ToJson(d0)), out _, out _), Is.EqualTo(RunSave.ReadResult.Incompatible));
        }

        [TestCase("")]
        [TestCase("{ not json")]
        [TestCase("null")]
        public void Garbage_IsCorrupt(string text)
        {
            Assert.That(RunSave.TryRead(Write(text), out var d, out _), Is.EqualTo(RunSave.ReadResult.Corrupt));
            Assert.That(d, Is.Null);
        }

        [Test]
        public void MissingModulesOrBadNumbers_AreCorrupt()
        {
            var noModules = Valid(); noModules.modules.Clear();
            Assert.That(RunSave.TryRead(Write(JsonUtility.ToJson(noModules)), out _, out _), Is.EqualTo(RunSave.ReadResult.Corrupt), "블록 없음");
            var badStage = Valid(); badStage.stage = -1;
            Assert.That(RunSave.TryRead(Write(JsonUtility.ToJson(badStage)), out _, out _), Is.EqualTo(RunSave.ReadResult.Corrupt), "스테이지 음수");
            var badVersion = Valid(); badVersion.version = 0;
            Assert.That(RunSave.TryRead(Write(JsonUtility.ToJson(badVersion)), out _, out _), Is.EqualTo(RunSave.ReadResult.Corrupt), "버전 0");
        }

        [Test]
        public void MissingFile_IsMissing()
        {
            Assert.That(RunSave.TryRead(Path.Combine(_dir, "none.json"), out _, out _), Is.EqualTo(RunSave.ReadResult.Missing));
        }
    }
}
