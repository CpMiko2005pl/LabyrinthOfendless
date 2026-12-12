using UnityEngine;

namespace LabyrinthOfEndless.Maze.Decoration.Props
{
    /// <summary>
    /// Hands every fragment to the <see cref="PropSystem"/> of its world, which plans the
    /// dressing of the whole region at once and builds the props after the world is ready.
    /// </summary>
    public sealed class PropDecorator : IFragmentDecorator
    {
        private static PropDecorator s_instance;

        public void Decorate(in FragmentContext context)
        {
            if (!Application.isPlaying || context.Root == null || context.Root.parent == null)
            {
                return;
            }

            PropSystem system = PropSystem.GetOrCreate(context.Root.parent.gameObject);
            if (system != null)
            {
                system.Enqueue(context.Region, context.Coordinates, context.Root);
            }
        }

        // Runs after FragmentDecorators has cleared its list (SubsystemRegistration) and before
        // the world starts building.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            if (s_instance == null)
            {
                s_instance = new PropDecorator();
            }

            FragmentDecorators.Register(s_instance);
        }
    }
}
