using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using Game.Data;
using Game.Modules;

namespace Game.Tests
{
    /// <summary>
    /// 성장 카드 · 강화 탄창 반올림 · 블록 전직 갈래 · 경험치 곡선(2026-12-05 단위 테스트).
    /// RunUpgrades는 메타 연구 보너스가 더해지므로 절대값 대신 카드 전후 차이로 본다. 끝나면 Reset.
    /// </summary>
    public sealed class UpgradeMathTests
    {
        [TearDown] public void TearDown() => RunUpgrades.Reset();

        // ------------------------------------------------------------ 경험치

        [Test]
        public void XpRequired_GrowsLinearlyFromLevelOne()
        {
            var cfg = AssetDatabase.LoadAssetAtPath<ProgressionConfig>("Assets/_Game/Data/Config/ProgressionConfig.asset");
            Assert.That(cfg, Is.Not.Null, "ProgressionConfig 에셋");
            int l1 = cfg.XpRequired(1), l2 = cfg.XpRequired(2), l3 = cfg.XpRequired(3);
            Assert.That(l1, Is.GreaterThan(0));
            Assert.That(l2 - l1, Is.EqualTo(l3 - l2), "레벨마다 같은 만큼 늘어난다");
            Assert.That(cfg.XpRequired(0), Is.EqualTo(l1), "0 이하 레벨은 1레벨로");
            Assert.That(cfg.XpRequired(20), Is.GreaterThanOrEqualTo(l1));
        }

        // ------------------------------------------------------------ 탄창 반올림

        [TestCase(10, 1.5f, 1, 15)]
        [TestCase(10, 1.25f, 1, 13)]   // 12.5 → 0.5는 올림
        [TestCase(3, 0.1f, 1, 1)]      // 최소 1발
        [TestCase(0, 2f, 1, 0)]        // 0 = 무한 탄약은 그대로
        [TestCase(-1, 2f, 1, -1)]
        [TestCase(100, 1.08f, 10, 110)] // 한 번에 10발(CIWS) — 10의 배수로
        [TestCase(20, 0.2f, 10, 10)]    // 최소 한 번 쏘는 양
        public void ScaleCapacity_RoundsToWholeShots(int capacity, float mult, int perShot, int expected)
        {
            Assert.That(ModuleUpgrades.ScaleCapacity(capacity, mult, perShot), Is.EqualTo(expected));
        }

        // ------------------------------------------------------------ 성장 카드

        [Test]
        public void EveryCard_HasThreeIncreasingTierValues()
        {
            foreach (var d in RunUpgrades.Catalog)
            {
                Assert.That(d.Values, Has.Length.EqualTo(3), d.Name);
                Assert.That(d.Values[0], Is.GreaterThan(0f), d.Name);
                Assert.That(d.Values[1], Is.GreaterThan(d.Values[0]), d.Name);
                Assert.That(d.Values[2], Is.GreaterThan(d.Values[1]), d.Name);
                Assert.That(RunUpgrades.Definition(d.Stat), Is.SameAs(d), $"{d.Name}: 같은 능력이 두 번");
            }
        }

        [Test]
        public void DamageCard_RaisesWeaponsOnly()
        {
            float gun0 = RunUpgrades.DamageMultiplier(ModuleType.NavalGun), sonar0 = RunUpgrades.DamageMultiplier(ModuleType.Sonar);
            RunUpgrades.Add(RunStat.Damage, CardTier.Rare);
            float add = RunUpgrades.Definition(RunStat.Damage).ValueOf(CardTier.Rare);
            Assert.That(RunUpgrades.DamageMultiplier(ModuleType.NavalGun) - gun0, Is.EqualTo(add).Within(1e-5f));
            Assert.That(RunUpgrades.DamageMultiplier(ModuleType.Sonar), Is.EqualTo(sonar0), "무장이 아니면 1");
            Assert.That(sonar0, Is.EqualTo(1f));
        }

        [Test]
        public void GunAndMissileDamageCards_StayInTheirFamily()
        {
            float gun0 = RunUpgrades.DamageMultiplier(ModuleType.Autocannon), vls0 = RunUpgrades.DamageMultiplier(ModuleType.Vls);
            RunUpgrades.Add(RunStat.GunDamage, CardTier.Common);
            Assert.That(RunUpgrades.DamageMultiplier(ModuleType.Autocannon), Is.GreaterThan(gun0));
            Assert.That(RunUpgrades.DamageMultiplier(ModuleType.Vls), Is.EqualTo(vls0).Within(1e-6f), "함포계 카드는 미사일에 안 붙는다");
            RunUpgrades.Add(RunStat.MissileDamage, CardTier.Common);
            Assert.That(RunUpgrades.DamageMultiplier(ModuleType.Vls), Is.GreaterThan(vls0));
        }

        [Test]
        public void TorpedoTubeCount_IgnoresMagazineCard()
        {
            RunUpgrades.Add(RunStat.Magazine, CardTier.Epic);
            Assert.That(RunUpgrades.MagazineMultiplier(ModuleType.Ww2BroadsideTorpedo), Is.EqualTo(1f), "WWII 패치 A 6장");
            Assert.That(RunUpgrades.MagazineMultiplier(ModuleType.Vls), Is.GreaterThan(1f));
        }

        [Test]
        public void DefenseCard_ShrinksIncomingDamage()
        {
            float before = RunUpgrades.IncomingDamageMultiplier;
            RunUpgrades.Add(RunStat.Defense, CardTier.Epic);
            Assert.That(RunUpgrades.IncomingDamageMultiplier, Is.LessThan(before));
            Assert.That(RunUpgrades.IncomingDamageMultiplier, Is.GreaterThan(0f));
        }

        [Test]
        public void Reset_ClearsCards()
        {
            RunUpgrades.Add(RunStat.FireRate, CardTier.Epic);
            Assert.That(RunUpgrades.Cards.Count, Is.EqualTo(1));
            RunUpgrades.Reset();
            Assert.That(RunUpgrades.Cards.Count, Is.EqualTo(0));
            Assert.That(RunUpgrades.CardBonus(RunStat.FireRate), Is.EqualTo(0f));
        }

        // ------------------------------------------------------------ 블록 전직(Lv3 특화)

        [Test]
        public void EverySpecWeapon_HasExactlyTwoBranches()
        {
            var count = new Dictionary<ModuleType, int>();
            foreach (var s in ModuleSpecs.All)
            {
                Assert.That(s.Spec, Is.Not.EqualTo(ModuleSpec.None));
                Assert.That(ModuleSpecs.Get(s.Spec), Is.SameAs(s), $"{s.Spec}: 중복");
                Assert.That(string.IsNullOrEmpty(s.Name), Is.False, $"{s.Spec}: 이름");
                count[s.Weapon] = count.TryGetValue(s.Weapon, out var n) ? n + 1 : 1;
            }
            foreach (var kv in count) Assert.That(kv.Value, Is.EqualTo(2), $"{kv.Key}: 갈래 수");
            foreach (ModuleSpec spec in System.Enum.GetValues(typeof(ModuleSpec)))
                if (spec != ModuleSpec.None) Assert.That(ModuleSpecs.Get(spec), Is.Not.Null, $"{spec}: 표에 없음");
            Assert.That(ModuleSpecs.Get(ModuleSpec.None), Is.Null);
        }

        [Test]
        public void SpecApply_MultipliesStats()
        {
            var info = ModuleSpecs.Get(ModuleSpec.Gun76Rapid);
            var s = new ModuleStats { Damage = 20f, Range = 200f, ReloadTime = 1f, MagazineCapacity = 40, AmmoPerShot = 1 };
            ModuleSpecs.Apply(ModuleSpec.Gun76Rapid, ref s);
            Assert.That(s.Damage, Is.EqualTo(20f * info.Damage).Within(1e-4f));
            Assert.That(s.ReloadTime, Is.EqualTo(1f * info.Reload).Within(1e-4f));
            Assert.That(s.MagazineCapacity, Is.EqualTo(ModuleUpgrades.ScaleCapacity(40, info.Magazine, 1)));

            var none = new ModuleStats { Damage = 20f };
            ModuleSpecs.Apply(ModuleSpec.None, ref none);
            Assert.That(none.Damage, Is.EqualTo(20f), "갈래 없음은 그대로");
        }
    }
}
