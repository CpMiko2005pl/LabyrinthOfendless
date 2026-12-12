using UnityEngine;

namespace LabyrinthOfEndless.Vignettes
{
    /// <summary>Destroys a mesh made at run time together with the object that shows it.</summary>
    public sealed class OwnedMesh : MonoBehaviour
    {
        public Mesh Mesh { get; set; }

        private void OnDestroy()
        {
            if (Mesh != null)
            {
                Destroy(Mesh);
            }
        }
    }
}
