using UnityEngine;

namespace LabyrinthOfEndless.Maze.Decoration
{
    /// <summary>
    /// The decorator that plants every fragment. It only hands the fragment to the
    /// <see cref="VegetationSystem"/> of the world, which plans and builds the plants in the
    /// background, so decorating costs the world's start-up next to nothing.
    /// </summary>
    public sealed class VegetationDecorator : IFragmentDecorator
    {
        private static VegetationDecorator s_instance;

        public void Decorate(in FragmentContext context)
        {
            if (!Application.isPlaying || context.Root == null || context.Root.parent == null)
            {
                return;
            }

            VegetationSystem system = VegetationSystem.GetOrCreate(context.Root.parent.gameObject);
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
                s_instance = new VegetationDecorator();
            }

            FragmentDecorators.Register(s_instance);
        }
    }
}
