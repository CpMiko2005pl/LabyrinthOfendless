using System.Collections.Generic;
using LabyrinthOfEndless.Combat;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Player;
using LabyrinthOfEndless.Weapons;
using UnityEngine;

namespace LabyrinthOfEndless.UI
{
    /// <summary>
    /// The almost empty screen of DESIGN.md 4.5: a small dot that fades while aiming, the rounds
    /// only while reloading or looking at the magazine, wounds as a red vignette, the depth in a
    /// corner, and a fade from and to black at waking up and at death. Built from code by
    /// <see cref="HudBootstrap"/>; each Set method shows one state, so tests can drive it unbound.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Hud : MonoBehaviour
    {
        public const string ObjectName = "HUD";

        private static readonly Vector2 ReferenceResolution = new Vector2(1920f, 1080f);
        private static readonly Color TextColor = new Color(0.86f, 0.84f, 0.8f, 0.8f);
        private static readonly Color BulletColor = new Color(0.94f, 0.81f, 0.55f, 0.95f);
        private static readonly Color WoundColor = new Color(0.4f, 0.02f, 0.02f, 0f);
        private static readonly Color ShadowColor = new Color(0f, 0f, 0f, 0.6f);
        private static readonly Vector2 Margin = new Vector2(56f, 52f);

        private const float BulletWidth = 12f;
        private const float BulletHeight = 32f;
        private const float BulletSpacing = 7f;
        private const float EmptyBulletAlpha = 0.18f;
        private const float AmmoLinger = 1.2f;
        private const float WakeDuration = 2.5f;
        private const float DeathFadeDuration = 1.5f;

        private readonly List<Object> _generated = new List<Object>();
        private readonly List<UnityEngine.UI.Image> _bullets = new List<UnityEngine.UI.Image>();
        private readonly DepthRecord _depth = new DepthRecord();
        private readonly HealthFeedback _wounds = new HealthFeedback();

        private CanvasGroup _crosshair;
        private CanvasGroup _ammo;
        private RectTransform _bulletRow;
        private UnityEngine.UI.Text _reserve;
        private RectTransform _depthGroup;
        private UnityEngine.UI.Text _depthText;
        private UnityEngine.UI.Image _woundImage;
        private UnityEngine.UI.Image _fade;
        private Sprite _bulletSprite;
        private Font _font;

        private PlayerCharacter _player;
        private float _ammoTimer;
        private float _sinceSpawn;
        private int _depthShown;

        public static Hud Instance { get; private set; }

        public float CrosshairVisibility => _crosshair.alpha;

        public float AmmoVisibility => _ammo.alpha;

        public float WoundAlpha => _woundImage.color.a;

        public float FadeAlpha => _fade.color.a;

        public float BestDepth => _depth.Best;

        public string DepthText => _depthText.text;

        public int LoadedShown { get; private set; }

        public int ReserveShown { get; private set; }

        public static Hud Create()
        {
            var root = new GameObject(ObjectName);
            var hud = root.AddComponent<Hud>();
            hud.Build();
            return hud;
        }

        /// <summary>Follows <paramref name="player"/> from now on: a new run, so the depth starts at zero and the screen wakes from black.</summary>
        public void Bind(PlayerCharacter player)
        {
            Unbind();
            _player = player;
            _player.Health.Damaged += OnDamaged;
            _depth.Reset();
            SetDepth(0f);
            _sinceSpawn = 0f;
            _ammoTimer = 0f;
            SetFade(1f);
        }

        /// <summary>Stops following the player; the HUD then keeps whatever state was set last.</summary>
        public void Unbind()
        {
            if (_player != null)
            {
                _player.Health.Damaged -= OnDamaged;
            }

            _player = null;
        }

        public void SetCrosshairVisibility(float visibility) => _crosshair.alpha = Mathf.Clamp01(visibility);

        public void SetAmmoVisibility(float visibility) => _ammo.alpha = Mathf.Clamp01(visibility);

        public void SetAmmo(int loaded, int magazineSize, int reserve)
        {
            EnsureBullets(magazineSize);
            for (int i = 0; i < _bullets.Count; i++)
            {
                Color color = BulletColor;
                color.a = i < loaded ? BulletColor.a : EmptyBulletAlpha;
                _bullets[i].color = color;
            }

            if (ReserveShown != reserve || _reserve.text.Length == 0)
            {
                _reserve.text = "+" + reserve;
            }

            LoadedShown = loaded;
            ReserveShown = reserve;
        }

        public void SetWounds(float alpha)
        {
            Color color = WoundColor;
            color.a = Mathf.Clamp01(alpha);
            _woundImage.color = color;
        }

        // The text is rebuilt only when the whole metres change, so a steady HUD allocates nothing.
        public void SetDepth(float metres)
        {
            string changed = DepthRecord.ChangedText(metres, ref _depthShown);
            if (changed == null) return;
            _depthText.text = changed;
            DailyMaze.Record(metres);
        }

        public void SetFade(float alpha)
        {
            _fade.color = new Color(0f, 0f, 0f, Mathf.Clamp01(alpha));
        }

        private void Awake()
        {
            Instance = this;
        }

        private void LateUpdate()
        {
            if (_player == null)
            {
                return;
            }

            float deltaTime = Time.deltaTime;
            _sinceSpawn += deltaTime;
            bool dead = _player.Death.IsDead;
            PistolController pistol = PistolController.Instance;

            float aim = pistol != null ? Mathf.SmoothStep(0f, 1f, pistol.AimAmount) : 0f;
            SetCrosshairVisibility(dead ? 0f : 1f - aim);

            if (pistol != null)
            {
                _ammoTimer = pistol.IsCheckingAmmo || pistol.IsReloading ? AmmoLinger : _ammoTimer - deltaTime;
                SetAmmo(pistol.Ammo.Loaded, pistol.Ammo.MagazineSize, pistol.Ammo.Reserve);
                SetAmmoVisibility(Mathf.MoveTowards(_ammo.alpha, _ammoTimer > 0f && !dead ? 1f : 0f, deltaTime * 5f));
            }

            _wounds.Tick(deltaTime, _player.Health.Normalized);
            SetWounds(_wounds.Alpha);

            IWorld world = WorldEvents.Current;
            if (_depthGroup.gameObject.activeSelf != (world != null)) _depthGroup.gameObject.SetActive(world != null);
            if (world != null)
            {
                if (!dead) SetDepth(_depth.Record(world.GetDepth(_player.transform.position)));
            }

            float fade = Mathf.Clamp01(1f - _sinceSpawn / WakeDuration);
            if (dead)
            {
                float summaryAt = _player.HealthSettings.SummaryDelay;
                fade = Mathf.Max(fade, Mathf.InverseLerp(summaryAt - DeathFadeDuration, summaryAt, _player.Death.SecondsSinceDeath));
            }

            SetFade(fade);
        }

        private void OnDamaged(DamageInfo damage)
        {
            _wounds.OnDamage(damage.Amount, _player.Health.Max);
        }

        // Back to front: wounds, crosshair, rounds, depth, fade.
        private void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = gameObject.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = ReferenceResolution;
            scaler.matchWidthOrHeight = 0.5f;

            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Sprite dot = Keep(HudSprites.Dot(32));
            _bulletSprite = Keep(HudSprites.Bullet(16, 40));

            _woundImage = CreateImage("Wounds", transform, Keep(HudSprites.Vignette(256)), WoundColor);
            Stretch(_woundImage.rectTransform);

            RectTransform crosshair = CreateRect("Crosshair", transform);
            Place(crosshair, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(12f, 12f));
            _crosshair = crosshair.gameObject.AddComponent<CanvasGroup>();
            Place(CreateImage("Shadow", crosshair, dot, ShadowColor).rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10f, 10f));
            Place(CreateImage("Dot", crosshair, dot, new Color(1f, 1f, 1f, 0.85f)).rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(5f, 5f));

            RectTransform ammo = CreateRect("Ammo", transform);
            Place(ammo, new Vector2(1f, 0f), new Vector2(-Margin.x, Margin.y), new Vector2(320f, BulletHeight));
            _ammo = ammo.gameObject.AddComponent<CanvasGroup>();
            _ammo.alpha = 0f;
            _reserve = CreateText("Reserve", ammo, 30, TextAnchor.LowerRight);
            Place(_reserve.rectTransform, new Vector2(1f, 0f), Vector2.zero, new Vector2(70f, BulletHeight + 8f));
            _bulletRow = CreateRect("Bullets", ammo);
            Place(_bulletRow, new Vector2(1f, 0f), new Vector2(-80f, 0f), new Vector2(240f, BulletHeight));

            _depthGroup = CreateRect("Depth indicator", transform);
            Place(_depthGroup, Vector2.zero, Vector2.zero, new Vector2(420f, 210f));
            var shade = CreateImage("Shade", _depthGroup, Keep(HudSprites.CornerShade()), new Color(0, 0, 0, 0.72f));
            Stretch(shade.rectTransform);
            var compass = BeaconMark.Create(_depthGroup, new Color(0.94f, 0.81f, 0.55f, 0.94f));
            Place(compass, Vector2.zero, Margin, new Vector2(48, 64));
            compass.localScale = Vector3.one * 0.72f;
            _depthText = CreateText("Depth", _depthGroup, 32, TextAnchor.MiddleLeft);
            _depthText.color = new Color(0.97f, 0.94f, 0.84f, 0.94f);
            Place(_depthText.rectTransform, Vector2.zero, Margin + Vector2.right * 50f, new Vector2(300f, 46f));
            _depthText.text = DepthRecord.Format(0f);

            _fade = CreateImage("Fade", transform, null, Color.clear);
            Stretch(_fade.rectTransform);
        }

        // Cartridges laid out right to left from the reserve count, so the last one fired is the leftmost.
        private void EnsureBullets(int count)
        {
            if (_bullets.Count == count)
            {
                return;
            }

            foreach (UnityEngine.UI.Image bullet in _bullets)
            {
                Destroy(bullet.gameObject);
            }

            _bullets.Clear();
            for (int i = 0; i < count; i++)
            {
                UnityEngine.UI.Image bullet = CreateImage("Bullet " + (i + 1), _bulletRow, _bulletSprite, BulletColor);
                float x = -(count - 1 - i) * (BulletWidth + BulletSpacing);
                Place(bullet.rectTransform, new Vector2(1f, 0f), new Vector2(x, 0f), new Vector2(BulletWidth, BulletHeight));
                _bullets.Add(bullet);
            }
        }

        private T Keep<T>(T generated) where T : Object
        {
            _generated.Add(generated);
            if (generated is Sprite sprite)
            {
                _generated.Add(sprite.texture);
            }

            return generated;
        }

        private static RectTransform CreateRect(string rectName, Transform parent)
        {
            var child = new GameObject(rectName, typeof(RectTransform));
            child.transform.SetParent(parent, false);
            return (RectTransform)child.transform;
        }

        private static UnityEngine.UI.Image CreateImage(string imageName, Transform parent, Sprite sprite, Color color)
        {
            var image = CreateRect(imageName, parent).gameObject.AddComponent<UnityEngine.UI.Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private UnityEngine.UI.Text CreateText(string textName, Transform parent, int size, TextAnchor alignment)
        {
            var text = CreateRect(textName, parent).gameObject.AddComponent<UnityEngine.UI.Text>();
            text.font = _font;
            text.fontSize = size;
            text.color = TextColor;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            var shadow = text.gameObject.AddComponent<UnityEngine.UI.Shadow>();
            shadow.effectColor = ShadowColor;
            shadow.effectDistance = new Vector2(2f, -2f);
            return text;
        }

        // Anchors and pivot at the same point, then the offset from it and the size.
        private static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private void OnDestroy()
        {
            Unbind();
            if (Instance == this)
            {
                Instance = null;
            }

            foreach (Object generated in _generated)
            {
                if (generated != null)
                {
                    Destroy(generated);
                }
            }
        }

        // Statics survive between Play sessions when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }
    }
}
