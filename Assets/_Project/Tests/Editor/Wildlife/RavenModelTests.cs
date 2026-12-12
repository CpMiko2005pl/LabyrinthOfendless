using LabyrinthOfEndless.Wildlife;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Wildlife
{
    /// <summary>The raven models as the shader expects them: size, orientation and the vertex-colour masks.</summary>
    public sealed class RavenModelTests
    {
        private static RavenLook Look()
        {
            RavenLook look = Resources.Load<RavenLook>(RavenLook.ResourcePath);
            Assert.That(look, Is.Not.Null, "Resources/Wildlife/RavenLook is missing: run Tools/Labyrinth/Wildlife/Build Raven Assets");
            Assert.That(look.IsComplete, Is.True, "RavenLook lacks a model or a material");
            return look;
        }

        [Test]
        public void ModelsHaveTheirTriangleBudgets()
        {
            RavenLook look = Look();
            Assert.That(look.Perched.GetIndexCount(0) / 3, Is.InRange(450, 900));
            Assert.That(look.Flying.GetIndexCount(0) / 3, Is.InRange(450, 900));
            Assert.That(look.PerchedFar.GetIndexCount(0) / 3, Is.InRange(120, 300));
            Assert.That(look.FlyingFar.GetIndexCount(0) / 3, Is.InRange(120, 300));
        }

        [Test]
        public void PerchedBirdStandsOnItsFeetAndLooksForward()
        {
            Mesh mesh = Look().Perched;
            Vector3[] vertices = mesh.vertices;
            Color[] colors = mesh.colors;
            Assert.That(colors.Length, Is.EqualTo(vertices.Length), "the masks live in the vertex colour");

            float minY = float.MaxValue;
            float maxZ = float.MinValue;
            int front = -1;
            for (int i = 0; i < vertices.Length; i++)
            {
                minY = Mathf.Min(minY, vertices[i].y);
                if (vertices[i].z > maxZ)
                {
                    maxZ = vertices[i].z;
                    front = i;
                }
            }

            Assert.That(minY, Is.InRange(-0.03f, 0.01f), "feet at the origin");
            Assert.That(mesh.bounds.size.z, Is.InRange(0.45f, 0.7f), "about 0.55 m from beak to tail");
            Assert.That(mesh.bounds.size.y, Is.InRange(0.28f, 0.45f));
            Assert.That(maxZ, Is.GreaterThan(0.15f), "the beak points along +Z");
            Assert.That(colors[front].g, Is.GreaterThan(0.9f), "the beak tip turns with the head");
        }

        [Test]
        public void FlyingBirdSpreadsItsWingsAcrossX()
        {
            Mesh mesh = Look().Flying;
            Vector3[] vertices = mesh.vertices;
            Color[] colors = mesh.colors;
            float wingTip = 0f;
            int wingVertices = 0;
            for (int i = 0; i < vertices.Length; i++)
            {
                if (colors[i].r > 0.5f)
                {
                    wingVertices++;
                    wingTip = Mathf.Max(wingTip, Mathf.Abs(vertices[i].x));
                }
                else
                {
                    Assert.That(Mathf.Abs(vertices[i].x), Is.LessThan(0.1f), "only wing vertices reach out to the side");
                }
            }

            Assert.That(wingVertices, Is.GreaterThan(60));
            Assert.That(wingTip, Is.InRange(0.45f, 0.62f), "a wingspan of about 1.05 m");
            Assert.That(mesh.bounds.center.y, Is.InRange(-0.08f, 0.08f), "the flying model is centred on the body");
        }
    }
}
