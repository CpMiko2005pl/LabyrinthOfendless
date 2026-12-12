using LabyrinthOfEndless.Combat;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Player;
using UnityEngine;
using UnityEngine.AI;

namespace LabyrinthOfEndless.Barriers
{
    public sealed class BarrierCollapse : MonoBehaviour
    {
        private BarrierKit _kit;
        private GameObject _pile;
        private Transform _post;
        private Transform[] _blocks;
        private Vector3[] _origins;
        private AudioSource _sound;
        private float _elapsed;
        private BoxCollider _postCollider;
        private NavMeshObstacle _obstacle;
        public bool Fallen { get; private set; }

        public void Setup(BarrierKit kit, bool fallen)
        {
            _kit = kit;
            kit.Dress(gameObject);
            _pile = transform.Find("Pile").gameObject;
            _pile.SetActive(false);
            _post = transform.Find("Prop");
            _blocks = new Transform[6];
            _origins = new Vector3[6];
            for (int i = 0; i < _blocks.Length; i++)
            {
                _blocks[i] = transform.Find("Hang_" + i);
                _origins[i] = _blocks[i].localPosition;
            }

            gameObject.layer = GameLayers.Prop;
            _postCollider = gameObject.AddComponent<BoxCollider>();
            // Measure the imported mesh in passage space, including FBX axis conversion.
            var bounds = _post.GetComponent<Renderer>().bounds;
            var center = transform.InverseTransformPoint(bounds.center);
            _postCollider.center = new Vector3(center.x + Mathf.Sign(center.x) * .075f, 1.7f, center.z);
            _postCollider.size = new Vector3(.3f, 3.4f, .29f);
            _obstacle = gameObject.AddComponent<NavMeshObstacle>();
            _obstacle.shape = NavMeshObstacleShape.Box;
            _obstacle.center = _postCollider.center;
            _obstacle.size = _postCollider.size;
            _sound = gameObject.AddComponent<AudioSource>();
            _sound.spatialBlend = 1;
            _sound.minDistance = 4;
            _sound.maxDistance = 55;
            _sound.rolloffMode = AudioRolloffMode.Linear;
            enabled = false;
            if (fallen) Restore();
        }

        public bool IsSupport(Collider hit) => !Fallen && hit == _postCollider;

        public void Restore()
        {
            if (Fallen) return;
            Fallen = true;
            _postCollider.enabled = false;
            Settle();
        }

        public bool Strike()
        {
            if (Fallen) return false;
            Fallen = true;
            enabled = true;
            _postCollider.enabled = false;
            _sound.PlayOneShot(_kit.Sound("beam_crack_01"));
            _sound.PlayOneShot(_kit.Sound("collapse_01"));
            Noise.Emit(transform.position, 62, gameObject);
            return true;
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;
            _post.RotateAround(transform.position, transform.right, 165 * Time.deltaTime);
            for (int i = 0; i < _blocks.Length; i++)
            {
                float t = Mathf.Max(0, _elapsed - .025f * i);
                var block = _blocks[i];
                block.localPosition = _origins[i] + Vector3.down * (4.905f * t * t);
                block.Rotate(Vector3.forward, (i % 2 == 0 ? 1 : -1) * 55 * Time.deltaTime, Space.Self);
            }
            if (_elapsed < .77f) return;
            // A player can sprint under the slabs during the fall. Move them clear
            // of the new collision faces on the side they reached.
            var player = PlayerCharacter.Instance;
            if (player)
            {
                var feet = transform.InverseTransformPoint(player.transform.position);
                if (Mathf.Abs(feet.x) < 2 && Mathf.Abs(feet.z) < 2.15f)
                    player.Motor.Shift(transform.forward * (Mathf.Sign(feet.z) * 2.15f - feet.z));
            }
            Settle();
            _sound.PlayOneShot(_kit.Sound("collapse_settle_01"));
            Dust();
        }

        private void Settle()
        {
            enabled = false;
            _post.gameObject.SetActive(false);
            foreach (var block in _blocks) block.gameObject.SetActive(false);
            _pile.SetActive(true);
            // Two steep faces follow the mound. The high centre blocks mantling.
            foreach (int side in new[] { -1, 1 })
            {
                var face = new GameObject("Slope") { layer = GameLayers.Prop };
                face.transform.SetParent(transform, false);
                face.transform.localPosition = new Vector3(0, 1.36f, side * .76f);
                face.transform.localRotation = Quaternion.Euler(-side * 28, 0, 0);
                face.AddComponent<BoxCollider>().size = new Vector3(4.05f, 3.55f, .4f);
            }
            _obstacle.center = Vector3.up * 1.5f;
            _obstacle.size = new Vector3(4.2f, 3, 3.4f);
            _obstacle.carving = true;
            _obstacle.carveOnlyStationary = false;
        }

        private void Dust()
        {
            var cloud = new GameObject("Stone dust");
            cloud.transform.SetParent(transform, false);
            cloud.transform.localPosition = Vector3.up * .8f;
            var particles = cloud.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.3f, 3.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.25f, 1.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.2f, 2.7f);
            var emission = particles.emission;
            emission.enabled = false;
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(3.5f, 1.3f, 3);
            shape.randomDirectionAmount = 1;
            var sheet = particles.textureSheetAnimation;
            sheet.enabled = true;
            sheet.numTilesX = sheet.numTilesY = 2;
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0, .999f);
            var fade = particles.colorOverLifetime;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(.65f, 0), new GradientAlphaKey(0, 1) });
            fade.enabled = true;
            fade.color = gradient;
            particles.GetComponent<ParticleSystemRenderer>().sharedMaterial = _kit.Dust;
            particles.Play();
            particles.Emit(45);
            Destroy(cloud, 4);
        }
    }
}
