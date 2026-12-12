using System;
using System.Collections.Generic;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Decoration
{
    /// <summary>
    /// The list of decorators the world runs on every fragment it loads, in the order in
    /// which they were registered, and again when it lets the fragment go. Register before the world starts building, for example
    /// from a method marked <c>[RuntimeInitializeOnLoadMethod(BeforeSceneLoad)]</c>
    /// (<c>AfterSceneLoad</c> is still early enough).
    /// </summary>
    public static class FragmentDecorators
    {
        private static readonly List<IFragmentDecorator> s_decorators = new List<IFragmentDecorator>();

        public static int Count => s_decorators.Count;

        public static void Register(IFragmentDecorator decorator)
        {
            if (decorator == null)
            {
                throw new ArgumentNullException(nameof(decorator));
            }

            if (!s_decorators.Contains(decorator))
            {
                s_decorators.Add(decorator);
            }
        }

        public static bool Unregister(IFragmentDecorator decorator)
        {
            return s_decorators.Remove(decorator);
        }

        /// <summary>
        /// Runs every registered decorator on a fragment. A decorator that throws is logged
        /// and skipped, so one broken decorator cannot stop the world from loading.
        /// </summary>
        public static void Decorate(in FragmentContext context)
        {
            for (int i = 0; i < s_decorators.Count; i++)
            {
                try
                {
                    s_decorators[i].Decorate(in context);
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                }
            }
        }

        /// <summary>Tells every registered decorator that a fragment is being let go.</summary>
        public static void Release(in FragmentContext context)
        {
            for (int i = 0; i < s_decorators.Count; i++)
            {
                try
                {
                    s_decorators[i].Release(in context);
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                }
            }
        }

        // Statics survive between Play sessions when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_decorators.Clear();
        }
    }
}
