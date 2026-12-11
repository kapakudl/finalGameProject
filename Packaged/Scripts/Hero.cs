using UnityEngine;
using UnityEngine.InputSystem;

namespace SoulDungeon
{
    [DefaultExecutionOrder(100)]
    [RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D))]
    public class Hero : MonoBehaviour
    {
        [Header("Scene References")]
        public DungeonRun run;
        public GameShot shotPrefab;
        public Transform aimMarker;
        public SpriteRenderer visual;

        [Header("Weapon Audio")]
        [SerializeField] private AudioSource weaponAudio;

        [Header("Directional Sprites")]
        [SerializeField] private Sprite faceUp;
        [SerializeField] private Sprite faceDown;
        [SerializeField] private Sprite faceLeft;
        [SerializeField] private Sprite faceRight;

        [Header("Firing Animation")]
        [Tooltip("Seconds for all three firing poses. Faster weapons shorten this to fit between shots.")]
        [Range(0.06f, 0.35f)]
        [SerializeField] private float firingAnimationTime = 0.15f;

        [Header("Barrel Point on Sprite")]
        [Tooltip("Coordinates run from (0, 0) at bottom-left to (1, 1) at top-right.")]
        [SerializeField] private Vector2 muzzleRight = new Vector2(0.975f, 0.35f);
        [SerializeField] private Vector2 muzzleLeft = new Vector2(0.025f, 0.35f);
        [SerializeField] private Vector2 muzzleDown = new Vector2(0.435f, 0.13f);
        [SerializeField] private Vector2 muzzleUp = new Vector2(0.50f, 0.93f);

        [Header("Player Settings")]
        public float moveSpeed = 5f;
        public int maxHP = 3;
        public float hitGrace = 1f;

        public int HP { get; private set; }

        [System.Serializable]
        public class Weapon
        {
            public string label;
            [Min(0.01f)] public float interval;
            [Min(1)] public int pellets;
            [Min(1)] public int damage;
            [Range(0f, 90f)] public float spread;
            [Min(0.1f)] public float speed;
            public AudioClip shotSound;
            [Range(0f, 1f)] public float shotVolume = 0.8f;

            public Weapon(string label, float interval, int pellets,
                int damage, float spread, float speed)
            {
                this.label = label;
                this.interval = interval;
                this.pellets = pellets;
                this.damage = damage;
                this.spread = spread;
                this.speed = speed;
            }
        }

        [Header("Weapons")]
        public Weapon r870 = new Weapon("R870", 0.80f, 7, 3, 32f, 9f);
        public Weapon aa12 = new Weapon("AA12", 0.28f, 6, 1, 16f, 10f);
        public Weapon minigun = new Weapon("Minigun", 0.07f, 1, 1, 8f, 14f);

        public string WeaponName => equipped == null ? r870.label : equipped.label;

        private Rigidbody2D body;
        private Weapon equipped;
        private Transform visibleDot;
        private Vector2 movement;
        private Vector2 facing = Vector2.right;
        private Vector2 aim = Vector2.right;
        private bool fireHeld;
        private float readyAt;
        private float vulnerableAt;

        private Sprite[] fireUp;
        private Sprite[] fireDown;
        private Sprite[] fireLeft;
        private Sprite[] fireRight;

        private Vector2 shotDirection;
        private float shotStartedAt;
        private float shotPoseDuration;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            HP = maxHP;
            equipped = r870;

            if (weaponAudio == null)
            {
                weaponAudio = gameObject.AddComponent<AudioSource>();
                weaponAudio.playOnAwake = false;
                weaponAudio.spatialBlend = 0f;
            }

            // The walk animation reads this marker for cardinal aim.
            // The visible cyan dot follows the barrel independently.
            visibleDot = aimMarker;
            aimMarker = new GameObject("Aim Direction").transform;
            aimMarker.SetParent(transform, false);
            aimMarker.localPosition = aim;

            fireUp = DungeonFrames.Load("Protag_1_Fire_Up", 2, 0, 3);
            fireDown = DungeonFrames.Load("Protag_1_Fire_Down", 2, 0, 3);
            fireLeft = DungeonFrames.Load("Protag_1_Fire_Left", 2, 0, 3);
            fireRight = DungeonFrames.Load("Protag_1_Fire_Right", 2, 0, 3);

            UpdateFacingSprite();
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (run.State != DungeonRun.Outcome.Playing || keyboard == null)
            {
                StopMoving();
                return;
            }

            float x = keyboard.dKey.ReadValue() - keyboard.aKey.ReadValue();
            float y = keyboard.wKey.ReadValue() - keyboard.sKey.ReadValue();
            movement = Vector2.ClampMagnitude(new Vector2(x, y), 1f);

            if (x != 0f && (y == 0f || keyboard.aKey.wasPressedThisFrame ||
                            keyboard.dKey.wasPressedThisFrame))
            {
                facing = new Vector2(x, 0f);
            }
            else if (y != 0f && (x == 0f || keyboard.wKey.wasPressedThisFrame ||
                                 keyboard.sKey.wasPressedThisFrame))
            {
                facing = new Vector2(0f, y);
            }

            aim = facing;
            if (keyboard.upArrowKey.isPressed) aim = Vector2.up;
            else if (keyboard.downArrowKey.isPressed) aim = Vector2.down;
            else if (keyboard.leftArrowKey.isPressed) aim = Vector2.left;
            else if (keyboard.rightArrowKey.isPressed) aim = Vector2.right;

            aimMarker.localPosition = aim;
            UpdateFacingSprite();

            if (keyboard.digit1Key.wasPressedThisFrame) equipped = r870;
            if (keyboard.digit2Key.wasPressedThisFrame) equipped = aa12;
            if (keyboard.digit3Key.wasPressedThisFrame) equipped = minigun;

            fireHeld = keyboard.spaceKey.isPressed;
            visual.color = Time.time < vulnerableAt ? Color.gray : Color.white;
        }

        private void LateUpdate()
        {
            bool shootNow = fireHeld &&
                            run.State == DungeonRun.Outcome.Playing &&
                            Time.time >= readyAt;

            if (shootNow)
            {
                shotDirection = aim;
                shotStartedAt = Time.time;
                shotPoseDuration = Mathf.Min(firingAnimationTime, equipped.interval);
            }

            // The walk component has already chosen this frame's idle or walk pose.
            // Temporarily override it while a firing animation is active.
            ApplyFiringPose();

            Vector3 barrel = GetBarrelPosition();
            if (visibleDot != null)
                visibleDot.position = barrel;

            if (shootNow)
                Fire(barrel);
        }

        private void ApplyFiringPose()
        {
            if (shotPoseDuration <= 0f) return;

            float elapsed = Time.time - shotStartedAt;
            if (elapsed >= shotPoseDuration || aim != shotDirection)
            {
                shotPoseDuration = 0f;
                return;
            }

            Sprite[] frames = fireRight;
            if (shotDirection == Vector2.left) frames = fireLeft;
            else if (shotDirection == Vector2.down) frames = fireDown;
            else if (shotDirection == Vector2.up) frames = fireUp;

            if (frames == null || frames.Length == 0) return;

            int frame = Mathf.Min(frames.Length - 1,
                Mathf.FloorToInt(elapsed / shotPoseDuration * frames.Length));
            visual.sprite = frames[frame];
        }

        private void UpdateFacingSprite()
        {
            Sprite pose = faceRight;
            if (aim == Vector2.left) pose = faceLeft;
            else if (aim == Vector2.down) pose = faceDown;
            else if (aim == Vector2.up) pose = faceUp;

            if (pose != null)
                visual.sprite = pose;
        }

        private Vector3 GetBarrelPosition()
        {
            Sprite sprite = visual.sprite;
            if (sprite == null)
                return visual.transform.position;

            Vector2 point = muzzleRight;
            if (aim == Vector2.left) point = muzzleLeft;
            else if (aim == Vector2.down) point = muzzleDown;
            else if (aim == Vector2.up) point = muzzleUp;

            Vector2 pixel = Vector2.Scale(point, sprite.rect.size);
            Vector2 local = (pixel - sprite.pivot) / sprite.pixelsPerUnit;

            if (visual.flipX) local.x = -local.x;
            if (visual.flipY) local.y = -local.y;

            return visual.transform.TransformPoint(local);
        }

        private void FixedUpdate()
        {
            body.linearVelocity = movement * moveSpeed;
        }

        private void Fire(Vector2 barrel)
        {
            Vector2 origin = barrel;

            foreach (var hit in Physics2D.LinecastAll(body.position, barrel))
            {
                if (hit.collider.isTrigger || hit.rigidbody == body) continue;
                origin = body.position;
                break;
            }

            float halfSpread = equipped.spread * 0.5f;

            for (int i = 0; i < equipped.pellets; i++)
            {
                float angle = equipped.pellets == 1
                    ? Random.Range(-halfSpread, halfSpread)
                    : Mathf.Lerp(-halfSpread, halfSpread, i / (equipped.pellets - 1f));

                Vector2 direction = Quaternion.Euler(0f, 0f, angle) * aim;

                GameShot shot = Instantiate(
                    shotPrefab, origin, Quaternion.identity, run.Current.transform);

                shot.Launch(run, direction, equipped.speed, equipped.damage);
            }

            if (equipped.shotSound != null)
                weaponAudio.PlayOneShot(equipped.shotSound, equipped.shotVolume);

            readyAt = Time.time + equipped.interval;
        }

        public void Warp(Vector2 position)
        {
            body.position = position;
            transform.position = position;
            StopMoving();
        }

        public void StopMoving()
        {
            movement = Vector2.zero;
            fireHeld = false;
            shotPoseDuration = 0f;
            body.linearVelocity = Vector2.zero;
        }

        public void Hurt()
        {
            if (run.State != DungeonRun.Outcome.Playing || Time.time < vulnerableAt)
                return;

            HP--;
            vulnerableAt = Time.time + hitGrace;

            if (HP <= 0)
                run.Finish(DungeonRun.Outcome.Defeat);
        }

        private void OnDestroy()
        {
            DungeonFrames.Release(fireUp);
            DungeonFrames.Release(fireDown);
            DungeonFrames.Release(fireLeft);
            DungeonFrames.Release(fireRight);
        }
    }
}