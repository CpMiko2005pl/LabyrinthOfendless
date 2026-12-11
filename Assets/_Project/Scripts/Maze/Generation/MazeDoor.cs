using System;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Generation
{
    /// <summary>An opening between a chamber and the corridor node next to it.</summary>
    public readonly struct MazeDoor : IEquatable<MazeDoor>
    {
        public MazeDoor(Vector2Int insideNode, MazeDirection direction)
        {
            InsideNode = insideNode;
            Direction = direction;
        }

        /// <summary>The chamber node the door belongs to.</summary>
        public Vector2Int InsideNode { get; }

        /// <summary>Direction from the chamber out into the corridor.</summary>
        public MazeDirection Direction { get; }

        /// <summary>The corridor node on the other side.</summary>
        public Vector2Int OutsideNode => MazeDirections.Step(InsideNode, Direction);

        /// <summary>The wall-slab tile that the door opens.</summary>
        public Vector2Int Tile => new Vector2Int(
            MazeMetrics.NodeToTile(InsideNode.x) + MazeDirections.Dx(Direction),
            MazeMetrics.NodeToTile(InsideNode.y) + MazeDirections.Dy(Direction));

        public bool Equals(MazeDoor other)
        {
            return InsideNode == other.InsideNode && Direction == other.Direction;
        }

        public override bool Equals(object obj)
        {
            return obj is MazeDoor other && Equals(other);
        }

        public override int GetHashCode()
        {
            return (InsideNode.x * 73856093) ^ (InsideNode.y * 19349663) ^ (int)Direction;
        }
    }
}
