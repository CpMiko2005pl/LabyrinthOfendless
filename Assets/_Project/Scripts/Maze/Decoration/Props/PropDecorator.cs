using UnityEngine;

namespace LabyrinthOfEndless.Maze.Decoration.Props
{
    /// <summary>
    /// Hands every loaded fragment to the <see cref="PropSystem"/> of its world, which builds
    /// the chamber dressing a little each frame, and takes the dressing back when the fragment
    /// is let go.
    /// </summary>
    public sealed class PropDecorator : IFragmentDecorator
    {
        private static PropDecorator s_instance;

        public void Decorate(in FragmentContext context)
        {
            if (context.Root == null || context.Root.parent == null)
            {
                return;
            }

            PropSystem system = PropSystem.GetOrCreate(context.Root.parent.gameObject);
            if (system == null)
            {
                return;
            }

            RegionDressing dressing = context.Dressing ?? system.PlanFor(context.Region);
            if (context.Immediate)
            {
                system.BuildNow(dressing, context.Coordinates, context.Root);
            }
            else
            {
                system.Enqueue(dressing, context.Coordinates, context.Root);
            }
        }

        public void Release(in FragmentContext context)
        {
            PropSystem system = PropSystem.Instance;
            if (system != null)
            {
                system.Release(context.Root);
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
