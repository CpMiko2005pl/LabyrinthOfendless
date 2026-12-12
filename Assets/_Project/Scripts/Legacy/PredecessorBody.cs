using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Enemies;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;

namespace LabyrinthOfEndless.Legacy
{
    internal static class PredecessorBody
    {
        public static GameObject Place(Vector3 position, int seed)
        {
            var root = new GameObject("Predecessor");
            root.transform.position = position;
            var animator = EnemyAppearance.Build(root.transform, EnemyBootstrap.LoadConfig(),
                new System.Random(seed), out _);
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.Play(EnemyAnimatorStates.DeathHash, 0, 0.99f);
            animator.Update(0f);
            animator.enabled = false;

            // Centre the final pose on the selected floor instead of the standing feet.
            var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            Vector3 centre = hips.position;
            animator.transform.position += new Vector3(position.x - centre.x, 0, position.z - centre.z);
            var paper = new GameObject("Last page", typeof(RectTransform), typeof(Canvas));
            paper.transform.SetParent(root.transform, false);
            paper.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            paper.transform.localPosition = new Vector3(0.52f, 0.018f, 0.2f);
            paper.transform.localRotation = Quaternion.Euler(90f, -23f, 0f);
            paper.transform.localScale = Vector3.one * 0.001f;
            var image = new GameObject("Sketch", typeof(RawImage)).GetComponent<RawImage>();
            image.transform.SetParent(paper.transform, false);
            image.texture = Resources.Load<Texture2D>("UI/LastPage");
            image.rectTransform.sizeDelta = new Vector2(220, 298);
            image.raycastTarget = false;
            return root;
        }

        public static bool TryFloor(Vector3 player, float depthDelta, NavMeshPath path, out Vector3 position)
        {
            // Search along the line of equal depth, away from walls, props and deep water.
            position = default;
            if (!NavMesh.SamplePosition(player, out var from, 2f, NavMesh.AllAreas))
                return false;

            Vector3 line = player + Vector3.forward * depthDelta;
            for (int i = 0; i < 49; i++)
            {
                float x = ((i + 1) / 2) * (i % 2 == 0 ? 1f : -1f);
                Vector3 test = line + Vector3.right * x;
                if ((test - player).sqrMagnitude < 4f ||
                    !NavMesh.SamplePosition(test, out var hit, 1f, NavMesh.AllAreas) ||
                    Mathf.Abs(hit.position.z - line.z) > 0.35f || WorldWater.IsInWater(hit.position) ||
                    Physics.CheckSphere(hit.position + Vector3.up * 0.3f, 1.12f,
                        GameLayers.WallMask | GameLayers.PropMask, QueryTriggerInteraction.Ignore))
                    continue;

                if (!NavMesh.CalculatePath(from.position, hit.position, NavMesh.AllAreas, path) ||
                    path.status != NavMeshPathStatus.PathComplete)
                    continue;

                position = hit.position;
                if (!Physics.Raycast(position + Vector3.up, Vector3.down, out var floor, 2f, GameLayers.GroundMask))
                    continue;

                position = floor.point;
                return true;
            }
            return false;
        }
    }
}
