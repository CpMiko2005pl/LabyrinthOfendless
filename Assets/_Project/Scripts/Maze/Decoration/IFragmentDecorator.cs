namespace LabyrinthOfEndless.Maze.Decoration
{
    /// <summary>
    /// Adds vegetation, rocks, props or anything else to a freshly built fragment.
    /// Register an implementation with <see cref="FragmentDecorators.Register"/>.
    /// </summary>
    public interface IFragmentDecorator
    {
        /// <summary>
        /// Called once per fragment on the main thread, after the fragment's wall and ground
        /// meshes and colliders exist and before the NavMesh is built. Solid objects on the
        /// Prop layer that are parented to the fragment root are carved out of the NavMesh.
        /// </summary>
        void Decorate(in FragmentContext context);
    }
}
