using NUnit.Framework;
using Game.Data;
using Game.Modules;
using Game.Ship;

namespace Game.Tests
{
    /// <summary>
    /// 함급 고정 배율 · 주력/비주력 카드 확률(2026-12-05 단위 테스트 — `Docs/BLOCK_SPEC_SHIP_CLASS_PLAN_2026-12-03.md` S01).
    /// 정적 상태를 바꾸므로 끝나면 Clear로 되돌린다.
    /// </summary>
    public sealed class ShipClassTraitsTests
    {
        [TearDown] public void TearDown() => ShipClassTraits.Clear();

        private static float Half(float design) => 1f + (System.Math.Max(0.01f, design) - 1f) * ShipClassTraits.Strength;

        [Test]
        public void Catalog_HasFourModernShips()
        {
            Assert.That(StartingShipCatalog.All.Count, Is.GreaterThanOrEqualTo(4), "Resources/StartingShips/Catalog의 시작 함정");
            foreach (var kind in new[] { StartShipKind.Patrol, StartShipKind.Command, StartShipKind.Assault, StartShipKind.MissileDestroyer })
                Assert.That(StartingShipCatalog.Get(kind), Is.Not.Null, kind.ToString());
        }

        [Test]
        public void Set_AppliesDesignMultipliersAtHalfStrength()
        {
            foreach (var c in StartingShipCatalog.All)
            {
                if (c == null || c.HullProfile != null) continue;
                ShipClassTraits.Set(c);
                Assert.That(ShipClassTraits.Active, Is.True, c.Id);
                Assert.That(ShipClassTraits.Hull, Is.EqualTo(Half(c.HpMultiplier)).Within(1e-5f), $"{c.Id} 선체");
                Assert.That(ShipClassTraits.IncomingDamage, Is.EqualTo(1f / Half(c.ArmorMultiplier)).Within(1e-5f), $"{c.Id} 받는 피해");
                Assert.That(ShipClassTraits.GunDamage, Is.EqualTo(Half(c.ProjectileDamageMultiplier)).Within(1e-5f), $"{c.Id} 실탄 피해");
                Assert.That(ShipClassTraits.MissileDamage, Is.EqualTo(Half(c.MissileDamageMultiplier)).Within(1e-5f), $"{c.Id} 미사일 피해");
            }
        }

        [Test]
        public void SetNull_And_Clear_LeaveEverythingAtOne()
        {
            ShipClassTraits.Set(StartingShipCatalog.Get(StartShipKind.Assault));
            ShipClassTraits.Set(null);
            Assert.That(ShipClassTraits.Active, Is.False);
            Assert.That(ShipClassTraits.Hull, Is.EqualTo(1f));
            Assert.That(ShipClassTraits.GunDamage, Is.EqualTo(1f));
            Assert.That(ShipClassTraits.MissileReload, Is.EqualTo(1f));
        }

        [Test]
        public void ApplyToModule_GunsAndMissilesUseTheirOwnMultipliers()
        {
            ShipClassTraits.Set(StartingShipCatalog.Get(StartShipKind.Assault));
            var gun = new ModuleStats { Damage = 10f, Range = 100f, ReloadTime = 2f };
            ShipClassTraits.ApplyToModule(ModuleType.NavalGun, ref gun);
            Assert.That(gun.Damage, Is.EqualTo(10f * ShipClassTraits.GunDamage).Within(1e-4f));
            Assert.That(gun.Range, Is.EqualTo(100f * ShipClassTraits.GunRange).Within(1e-4f));
            Assert.That(gun.ReloadTime, Is.EqualTo(2f / ShipClassTraits.GunFireRate).Within(1e-4f), "연사 배율은 발사 간격에 역수로");

            var missile = new ModuleStats { Damage = 50f, ReloadTime = 4f, AmmoReloadTime = 8f };
            ShipClassTraits.ApplyToModule(ModuleType.Vls, ref missile);
            Assert.That(missile.Damage, Is.EqualTo(50f * ShipClassTraits.MissileDamage).Within(1e-4f));
            Assert.That(missile.AmmoReloadTime, Is.EqualTo(8f * ShipClassTraits.MissileReload).Within(1e-4f));

            var sonar = new ModuleStats { Damage = 3f, Range = 60f };
            ShipClassTraits.ApplyToModule(ModuleType.Sonar, ref sonar);
            Assert.That(sonar.Damage, Is.EqualTo(3f), "무장이 아닌 블록은 그대로");
            Assert.That(sonar.Range, Is.EqualTo(60f));
        }

        [Test]
        public void ApplyToModule_DoesNothingWithoutAShip()
        {
            var s = new ModuleStats { Damage = 10f, ReloadTime = 2f };
            ShipClassTraits.ApplyToModule(ModuleType.NavalGun, ref s);
            Assert.That(s.Damage, Is.EqualTo(10f));
            Assert.That(s.ReloadTime, Is.EqualTo(2f));
        }

        [Test]
        public void RoleOf_MatchesPlan()
        {
            Assert.That(ShipClassTraits.RoleOf(StartShipKind.Assault, ModuleType.NavalGun), Is.EqualTo(ShipClassTraits.Role.Main));
            Assert.That(ShipClassTraits.RoleOf(StartShipKind.Assault, ModuleType.Vls), Is.EqualTo(ShipClassTraits.Role.Off));
            Assert.That(ShipClassTraits.RoleOf(StartShipKind.MissileDestroyer, ModuleType.Vls), Is.EqualTo(ShipClassTraits.Role.Main));
            Assert.That(ShipClassTraits.RoleOf(StartShipKind.MissileDestroyer, ModuleType.RamBow), Is.EqualTo(ShipClassTraits.Role.Off));
            Assert.That(ShipClassTraits.RoleOf(StartShipKind.Command, ModuleType.HelicopterDeck), Is.EqualTo(ShipClassTraits.Role.Main));
            Assert.That(ShipClassTraits.RoleOf(StartShipKind.Patrol, ModuleType.Sonar), Is.EqualTo(ShipClassTraits.Role.Main));
            Assert.That(ShipClassTraits.RoleOf(StartShipKind.Patrol, ModuleType.Vls), Is.EqualTo(ShipClassTraits.Role.Neutral), "초계함은 비주력 없음");
            Assert.That(ShipClassTraits.RoleOf(StartShipKind.Ww2Battleship, ModuleType.Vls), Is.EqualTo(ShipClassTraits.Role.Neutral), "WWII는 확률 조정 없음");
        }

        [Test]
        public void CurrentRole_IsNeutralWhenNoShipChosen()
        {
            Assert.That(ShipClassTraits.CurrentRole(ModuleType.NavalGun), Is.EqualTo(ShipClassTraits.Role.Neutral));
            ShipClassTraits.Set(StartingShipCatalog.Get(StartShipKind.Assault));
            Assert.That(ShipClassTraits.CurrentRole(ModuleType.NavalGun), Is.EqualTo(ShipClassTraits.Role.Main));
        }
    }
}
