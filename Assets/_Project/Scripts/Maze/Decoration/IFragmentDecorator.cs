namespace LabyrinthOfEndless.Maze.Decoration
{
    /// <summary>
    /// Adds vegetation, rocks, props or anything else to a freshly built fragment.
    /// Register an implementation with <see cref="FragmentDecorators.Register"/>.
    /// </summary>
    public interface IFragmentDecorator
    {
        /// <summary>
        /// Called on the main thread each time a fragment is loaded, after its wall and ground
        /// meshes and colliders exist. Solid objects must carve themselves out of the NavMesh
        /// with a <c>NavMeshObstacle</c>; the NavMesh itself is made of walls and ground only.
        /// </summary>
        void Decorate(in FragmentContext context);

        /// <summary>
        /// Called on the main thread when the world lets a fragment go, before its root object
        /// is reused for another fragment. The decorator must take away (and should keep for
        /// reuse) everything it put under the root, finished or not.
        /// </summary>
        void Release(in FragmentContext context);
    }
}
