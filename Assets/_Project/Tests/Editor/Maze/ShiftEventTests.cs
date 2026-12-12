using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using LabyrinthOfEndless.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LabyrinthOfEndless.Tests.Editor.Maze
{
    /// <summary>A listener of <see cref="WorldEvents.Shifted"/> that throws does not keep the others from hearing it.</summary>
    public sealed class ShiftEventTests
    {
        private static void Throwing(IReadOnlyList<Vector2Int> regions)
        {
            throw new InvalidOperationException("chalk broke on purpose");
        }

        [Test]
        public void AListenerThatThrows_DoesNotSilenceTheOthers()
        {
            var heard = new List<Vector2Int>();
            Action<IReadOnlyList<Vector2Int>> before = regions => heard.Add(new Vector2Int(-1, regions.Count));
            Action<IReadOnlyList<Vector2Int>> after = regions => heard.AddRange(regions);
            WorldEvents.Shifted += before;
            WorldEvents.Shifted += Throwing;
            WorldEvents.Shifted += after;
            try
            {
                LogAssert.Expect(LogType.Exception, new Regex("chalk broke on purpose"));
                WorldEvents.RaiseShifted(new[] { new Vector2Int(3, 4) });
            }
            finally
            {
                WorldEvents.Shifted -= before;
                WorldEvents.Shifted -= Throwing;
                WorldEvents.Shifted -= after;
            }

            Assert.That(heard, Is.EqualTo(new[] { new Vector2Int(-1, 1), new Vector2Int(3, 4) }), "the one before and the one after both heard it");
        }
    }
}
