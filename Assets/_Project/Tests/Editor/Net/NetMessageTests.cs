using LabyrinthOfEndless.Net;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Net
{
    public sealed class NetMessageTests
    {
        [Test]
        public void EverythingWritten_ReadsBackTheSame()
        {
            byte[] data = new NetWriter().Byte(7).Bool(true).UShort(65535).Short(-5).Int(int.MinValue).Long(long.MinValue + 3)
                .Float(1.5f).Double(-2.25).Vector(new Vector3(1f, -2f, 3f)).Cell(new Vector2Int(-4, 9)).Text("Zażółć").Angle(271f).Unit(-0.5f).ToArray();
            var reader = new NetReader(data);
            Assert.AreEqual(7, reader.Byte());
            Assert.IsTrue(reader.Bool());
            Assert.AreEqual(65535, reader.UShort());
            Assert.AreEqual(-5, reader.Short());
            Assert.AreEqual(int.MinValue, reader.Int());
            Assert.AreEqual(long.MinValue + 3, reader.Long());
            Assert.AreEqual(1.5f, reader.Float());
            Assert.AreEqual(-2.25, reader.Double());
            Assert.AreEqual(new Vector3(1f, -2f, 3f), reader.Vector());
            Assert.AreEqual(new Vector2Int(-4, 9), reader.Cell());
            Assert.AreEqual("Zażółć", reader.Text());
            Assert.AreEqual(271f, reader.Angle(), 0.01f);
            Assert.AreEqual(-0.5f, reader.Unit(), 0.001f);
            Assert.AreEqual(0, reader.Left);
        }

        [Test]
        public void BrokenNumbersAndCutMessages_AreRefused()
        {
            Assert.Throws<NetFormatException>(() => new NetReader(new NetWriter().Float(float.NaN).ToArray()).Float());
            Assert.Throws<NetFormatException>(() => new NetReader(new NetWriter().Double(double.PositiveInfinity).ToArray()).Double());
            Assert.Throws<NetFormatException>(() => new NetReader(new byte[] { 1, 2 }).Int());
            // A length that promises more than the message holds.
            Assert.Throws<NetFormatException>(() => new NetReader(new byte[] { 200, 0, 65 }).Text());
        }
    }
}
