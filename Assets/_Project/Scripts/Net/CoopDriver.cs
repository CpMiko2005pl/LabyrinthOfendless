using UnityEngine;

namespace LabyrinthOfEndless.Net
{
    /// <summary>
    /// Gives the shared game its turn every frame, before anything else moves. It exists only
    /// between hosting or joining and leaving, and its end (a quit, the end of Play Mode) ends
    /// the shared game and the tunnel with it.
    /// </summary>
    [DefaultExecutionOrder(-900)]
    internal sealed class CoopDriver : MonoBehaviour
    {
        private CoopService _service;

        public static CoopDriver Create(CoopService service)
        {
            var driver = new GameObject("Coop").AddComponent<CoopDriver>();
            driver._service = service;
            DontDestroyOnLoad(driver.gameObject);
            return driver;
        }

        public void Retire()
        {
            _service = null;
            Destroy(gameObject);
        }

        private void Update() => _service?.Tick();

        private void LateUpdate() => _service?.Game?.LateTick();

        private void OnApplicationQuit() => _service?.Leave();

        private void OnDestroy() => _service?.Leave();
    }
}
