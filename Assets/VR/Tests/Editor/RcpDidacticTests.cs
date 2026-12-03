using System;
using System.Linq;
using NUnit.Framework;

namespace HospitalVR.Tests
{
    /// <summary>Aviso de profundidad, cierre del caso y movimiento visual del pecho (lógica pura).</summary>
    public class RcpDidacticTests
    {
        static Type T(string n) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("HospitalVR.RCP." + n)).First(t => t != null);
        static object Call(object o, string n, params object[] args) => o.GetType().GetMethod(n).Invoke(o, args);
        static object Static(string type, string n, params object[] args) => T(type).GetMethod(n).Invoke(null, args);
        static object NewHint() => Activator.CreateInstance(T("RcpPushHint"), new object[] { 5, .045f, .004f, 3 });
        static bool Active(object hint) => (bool)hint.GetType().GetProperty("Active").GetValue(hint);
        static void Add(object hint, params float[] travels) { foreach (var v in travels) Call(hint, "Add", v); }

        [Test] public void HintStaysOffWithoutEnoughCompressions()
        {
            var hint = NewHint();
            Add(hint, .02f, .02f);
            Assert.IsFalse(Active(hint));
        }

        [Test] public void ShallowCompressionsShowTheHint()
        {
            var hint = NewHint();
            Add(hint, .038f, .040f, .041f);
            Assert.IsTrue(Active(hint));
        }

        [Test] public void DeepCompressionsNeverShowTheHint()
        {
            var hint = NewHint();
            Add(hint, .06f, .055f, .058f, .062f, .05f, .06f);
            Assert.IsFalse(Active(hint));
        }

        [Test] public void MedianIgnoresOneOddCompression()
        {
            var hint = NewHint();
            Add(hint, .06f, .06f, .01f, .06f, .06f);
            Assert.IsFalse(Active(hint));
        }

        [Test] public void HintHidesWhenCompressionsGetDeeperAgain()
        {
            var hint = NewHint();
            Add(hint, .038f, .040f, .041f, .039f, .040f);
            Assert.IsTrue(Active(hint));
            Add(hint, .06f, .06f, .06f);
            Assert.IsFalse(Active(hint));
        }

        [Test] public void HysteresisAvoidsFlickerNearTheThreshold()
        {
            var hint = NewHint();
            Add(hint, .040f, .040f, .040f);
            Assert.IsTrue(Active(hint));
            Add(hint, .046f, .046f, .046f, .046f, .046f); // por encima del umbral pero dentro del margen
            Assert.IsTrue(Active(hint));
            Add(hint, .052f, .052f, .052f, .052f, .052f);
            Assert.IsFalse(Active(hint));
        }

        [Test] public void ClearResetsHintAndIgnoresInvalidSamples()
        {
            var hint = NewHint();
            Add(hint, .03f, .03f, .03f);
            Assert.IsTrue(Active(hint));
            Call(hint, "Clear");
            Assert.IsFalse(Active(hint));
            Add(hint, float.NaN, -1f, 0f);
            Assert.AreEqual(0, (int)hint.GetType().GetProperty("Count").GetValue(hint));
        }

        static object Results(bool challenge, string stop, int compressions)
        {
            var r = Activator.CreateInstance(T("RcpResults"));
            T("RcpResults").GetField("challenge").SetValue(r, challenge);
            T("RcpResults").GetField("stopReason").SetValue(r, stop);
            T("RcpResults").GetField("compressions").SetValue(r, compressions);
            return r;
        }

        [Test] public void ClosureAppearsOnlyForNormalPractice()
        {
            Assert.IsTrue((bool)Static("RcpFeedback", "ShowsClosure", Results(false, null, 30)));
            Assert.IsFalse((bool)Static("RcpFeedback", "ShowsClosure", Results(true, null, 30)), "el reto no tiene cierre");
            Assert.IsFalse((bool)Static("RcpFeedback", "ShowsClosure", Results(false, "Intento cancelado", 30)), "interrumpido");
            Assert.IsFalse((bool)Static("RcpFeedback", "ShowsClosure", Results(false, null, 0)), "sin compresiones");
        }

        [Test] public void ChestDepthIsClampedAndReturnsToRest()
        {
            Assert.AreEqual(0f, (float)Static("ChestCompressionVisual", "VisualDepth", -.02f, .045f));
            Assert.AreEqual(.03f, (float)Static("ChestCompressionVisual", "VisualDepth", .03f, .045f), 1e-6);
            Assert.AreEqual(.045f, (float)Static("ChestCompressionVisual", "VisualDepth", .20f, .045f), 1e-6);
            Assert.AreEqual(0f, (float)Static("ChestCompressionVisual", "VisualDepth", float.NaN, .045f));

            float depth = .045f;
            for (int i = 0; i < 120; i++) depth = (float)Static("ChestCompressionVisual", "Follow", depth, 0f, .016f, 30f, 14f);
            Assert.Less(depth, .0005f, "vuelve suavemente al reposo");
            float down = (float)Static("ChestCompressionVisual", "Follow", 0f, .045f, .016f, 30f, 14f);
            Assert.That(down, Is.GreaterThan(0f).And.LessThan(.045f), "no salta de golpe");
        }
    }
}
