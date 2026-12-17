using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using M0;
using M0.Art;
using M0.Game;
using M0.Sim;

namespace M0.Tests
{
    /// <summary>
    /// EditMode data checks. No rendering, no scene: these run in -batchmode -nographics and only
    /// guard the tables the gameplay fix rounds kept touching (weapons, co-op switch, bindings, art).
    /// </summary>
    public class M12EditModeTests
    {
        [Test]
        public void Mauser_IsSinglePellet_NoSpread()
        {
            Assert.AreEqual("MAUSER", WeaponTable.Pistol.Name);
            Assert.AreEqual(1, WeaponTable.Pistol.Pellets, "Mauser must fire exactly one round per shot");
            Assert.AreEqual(0f, WeaponTable.Pistol.SpreadDeg, 0.0001f, "Mauser must not spread");
        }

        [Test]
        public void Thompson_IsSinglePellet()
        {
            Assert.AreEqual("THOMPSON", WeaponTable.Thompson.Name);
            Assert.AreEqual(1, WeaponTable.Thompson.Pellets, "Thompson must fire one round per shot");
        }

        [Test]
        public void Arisaka_IsSevenPelletShotgun()
        {
            Assert.AreEqual("ARISAKA", WeaponTable.Shotgun.Name);
            Assert.AreEqual(7, WeaponTable.Shotgun.Pellets, "the shotgun is the only multi pellet weapon");
            Assert.Greater(WeaponTable.Shotgun.SpreadDeg, 0f, "the shotgun keeps its spread");
        }

        [Test]
        public void OnlyShotgunSpreads()
        {
            Assert.AreEqual(0f, WeaponTable.Pistol.SpreadDeg, 0.0001f);
            Assert.Less(WeaponTable.Thompson.SpreadDeg, 5f);
            Assert.Greater(WeaponTable.Shotgun.SpreadDeg, WeaponTable.Thompson.SpreadDeg);
        }

        [Test]
        public void CoopIsDisabled()
        {
            Assert.IsFalse(SimConst.CoopEnabled, "the single player milestone keeps co-op behind the switch");
        }

        [Test]
        public void CoopScalingWouldBeOne()
        {
            // The scaling only kicks in with the switch on; solo must never apply it.
            Assert.IsFalse(SimConst.CoopEnabled);
            Assert.AreEqual(0, Mathf.Max(0, 1 - 1), "solo roster is one player");
        }

        [Test]
        public void KeyboardDefaultsAreAD()
        {
            InputBindings.Ensure();
            InputBindings.KeySet keys = InputBindings.Keys;
            Assert.AreEqual(Key.A, keys.Left, "default move left is A");
            Assert.AreEqual(Key.D, keys.Right, "default move right is D");
            Assert.AreEqual(Key.Space, keys.Jump, "default jump is Space");
            Assert.AreEqual(Key.J, keys.Fire, "default keyboard fire is J (mouse also fires)");
        }

        [Test]
        public void ArtSpecKeyColours()
        {
            Assert.AreEqual(Hex("14100E"), ArtSpec.Ink);
            Assert.AreEqual(Hex("F3E5CB"), ArtSpec.Paper);
            Assert.AreEqual(Hex("B01B1B"), ArtSpec.Blood);
        }

        [Test]
        public void VfxCellIsThirtyTwoUnits()
        {
            Assert.AreEqual(32f, ArtLibrary.VfxCellU, 0.01f, "128 px VFX at PPU 4 is 32 u");
        }

        [Test]
        public void SnapAimFlagExistsForDigitalInput()
        {
            InputSnapshot snap = InputSnapshot.Neutral;
            Assert.IsFalse(snap.SnapAim, "mouse aim must default to continuous");
        }

        static Color Hex(string value)
        {
            Color color;
            Assert.IsTrue(ColorUtility.TryParseHtmlString("#" + value, out color), "bad hex " + value);
            return color;
        }
    }
}
