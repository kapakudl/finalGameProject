using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SoulDungeon
{
    public class ArmBoss : MonoBehaviour, IShotTarget
    {
        public DungeonRoom room;
        public int maxHP = 65;
        public int HP { get; private set; }

        [Min(.1f)] public float warningTime = .95f;
        [Min(.1f)] public float recoveryTime = 1.55f;

        public Transform[] shoulders, arms;
        public SpriteRenderer[] fists, zones;
        public BoxCollider2D[] weakSpots;

        [Header("Boss Audio")]
        [Tooltip("Plays when a floor explosion wave detonates. Also used for the slam if Slam Sound is empty.")]
        [SerializeField] private AudioClip explosionSound;

        [Tooltip("Optional sound for the fist hitting the ground.")]
        [SerializeField] private AudioClip slamSound;

        [Range(0f, 1f)] [SerializeField] private float slamVolume = .8f;
        [Range(0f, 1f)] [SerializeField] private float explosionVolume = .8f;

        [Header("Floor Explosions")]
        [Min(1.25f)] public float blastWarning = 1.9f;
        [Range(.45f, 1.15f)] public float blastRadius = .85f;
        [Range(.12f, .4f)] public float blastDamageTime = .24f;
        [Min(.3f)] public float pauseAfterBlasts = .85f;

        private readonly Vector2[] rest = new Vector2[2];
        private readonly Color idle = new Color(.63f, .42f, .72f);
        private int hand;
        private bool exposed;
        private AudioSource impactAudio;

        private int patternIndex;
        private Sprite[] blastFrames;
        private Sprite markerSprite;
        private Texture2D markerTexture;
        private Transform effectRoot;
        private SpriteRenderer[] markers, bursts;
        private CircleCollider2D playerShape;

        private static readonly Vector2[][] Patterns =
        {
            new[]
            {
                new Vector2(-5, 2), new Vector2(4, 1.5f),
                new Vector2(-4, -2), new Vector2(5, -1.8f)
            },
            new[]
            {
                new Vector2(-5.5f, -.5f), new Vector2(-1, 2.2f),
                new Vector2(4.5f, .5f), new Vector2(1, -2.4f)
            },
            new[]
            {
                new Vector2(-5.4f, 1), new Vector2(-2.4f, -2.2f),
                new Vector2(.5f, .9f), new Vector2(3.1f, -2),
                new Vector2(5.5f, 1.6f)
            }
        };

        private void PlayImpact(AudioClip clip, float volume)
        {
            if (clip == null || volume <= 0f) return;

            if (impactAudio == null)
            {
                impactAudio = gameObject.AddComponent<AudioSource>();
                impactAudio.playOnAwake = false;
                impactAudio.spatialBlend = 0f;
            }

            impactAudio.PlayOneShot(clip, volume);
        }

        private bool ResolveRig(out string missing)
        {
            if (room == null) room = GetComponentInParent<DungeonRoom>(true);

            var gaps = new List<string>();
            if (room == null) gaps.Add("parent DungeonRoom");

            BindSlots(ref shoulders, "Shoulder", 2, gaps);
            BindSlots(ref arms, "Arm", 2, gaps);
            BindSlots(ref fists, "Fist", 2, gaps);
            BindSlots(ref weakSpots, "Fist", 2, gaps);
            BindSlots(ref zones, "Warning", 3, gaps);

            if (room != null && room.boss != null && room.boss != this)
                gaps.Add("room already points to another ArmBoss");

            missing = string.Join(", ", gaps);
            if (gaps.Count > 0) return false;

            room.boss = this;
            return true;
        }

        private void BindSlots<T>(ref T[] slots, string prefix, int count,
            List<string> gaps) where T : Component
        {
            if (slots == null || slots.Length < count)
                System.Array.Resize(ref slots, count);

            for (int i = 0; i < count; i++)
            {
                if (slots[i] != null) continue;

                string childName = prefix + " " + i;
                Transform part = transform.Find(childName);
                if (part != null) slots[i] = part.GetComponent<T>();

                if (slots[i] == null)
                    gaps.Add(childName + " (" + typeof(T).Name + ")");
            }
        }

#if UNITY_EDITOR
        [ContextMenu("Reconnect Boss Parts")]
        private void ReconnectInEditor()
        {
            if (Application.isPlaying) return;

            UnityEditor.Undo.RecordObject(this, "Reconnect boss parts");
            DungeonRoom owner = room != null ? room : GetComponentInParent<DungeonRoom>(true);
            if (owner != null) UnityEditor.Undo.RecordObject(owner, "Reconnect room boss");

            bool ready = ResolveRig(out string missing);
            UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(this);
            UnityEditor.EditorUtility.SetDirty(this);

            if (owner != null)
            {
                UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(owner);
                UnityEditor.EditorUtility.SetDirty(owner);
            }

            if (gameObject.scene.IsValid())
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);

            if (ready) Debug.Log("Boss parts connected. Save the scene.", this);
            else Debug.LogWarning("Boss setup needs: " + missing, this);
        }
#endif

        private void OnEnable()
        {
            if (!ResolveRig(out string missing))
            {
                Debug.LogWarning("Boss setup on " + name + " needs: " + missing, this);
                enabled = false;
                return;
            }

            if (room.run == null || room.run.hero == null)
            {
                Debug.LogWarning("Assign the room's DungeonRun and its Hero.", this);
                enabled = false;
                return;
            }

            HP = maxHP;
            for (int i = 0; i < 2; i++)
                rest[i] = fists[i].transform.position;

            HideZones();
            StartCoroutine(Fight());
        }

        private void LateUpdate()
        {
            for (int i = 0; i < 2; i++)
            {
                Vector2 start = shoulders[i].position;
                Vector2 end = fists[i].transform.position;
                Vector2 offset = end - start;

                arms[i].position = (start + end) * .5f;
                arms[i].rotation = Quaternion.Euler(
                    0, 0, Mathf.Atan2(offset.y, offset.x) * Mathf.Rad2Deg);
                arms[i].localScale = new Vector3(offset.magnitude, .48f, 1);
            }
        }

        private IEnumerator Fight()
        {
            yield return new WaitForSeconds(1f);

            while (room.run.State == DungeonRun.Outcome.Playing)
            {
                yield return Slam();
                yield return Eruption();
                yield return Sweep();
                yield return Eruption();
            }
        }

        private Vector2 LocalHero =>
            room.run.hero.transform.position - room.transform.position;

        private Vector2 World(float x, float y) =>
            (Vector2)room.transform.position + new Vector2(x, y);

        private IEnumerator Slam()
        {
            Vector2 player = LocalHero;
            Vector2 target = World(
                Mathf.Clamp(player.x, -6.5f, 6.5f),
                Mathf.Clamp(player.y, -3f, 2f));

            Vector2 size = new Vector2(2.1f, 2.1f);
            Zone(0, target, size, false);

            yield return Travel(hand, rest[hand] + Vector2.up * .65f, warningTime);
            yield return Travel(hand, target, .15f);

            // The fist has landed. Play once, even if the player dodged.
            PlayImpact(slamSound != null ? slamSound : explosionSound, slamVolume);

            yield return ActiveZone(target, size, .25f);
            yield return Recover();
        }

        private IEnumerator Sweep()
        {
            float y = Mathf.Clamp(LocalHero.y, -2.7f, 1.8f);
            float side = hand == 0 ? -1f : 1f;
            Vector2 start = World(6.4f * side, y);
            Vector2 end = World(-6.4f * side, y);
            Vector2 size = Vector2.one * 1.35f;

            Zone(0, World(0, y), new Vector2(14f, 1.35f), false);
            yield return Travel(hand, start, warningTime);
            HideZones();

            fists[hand].color = new Color(1, .2f, .15f);
            float elapsed = 0f;

            while (elapsed < 1.05f)
            {
                elapsed += Time.deltaTime;
                Vector2 point = Vector2.Lerp(start, end, elapsed / 1.05f);
                fists[hand].transform.position = point;
                Zone(0, point, size, true);
                DamageInside(point, size);
                yield return null;
            }

            yield return Recover();
        }

        private void PrepareBlasts()
        {
            if (effectRoot != null) return;

            playerShape = room.run.hero.GetComponent<CircleCollider2D>();
            blastFrames = DungeonFrames.Load("Explosion", 4, 1, 13);

            const int pixels = 96;
            markerTexture = new Texture2D(pixels, pixels, TextureFormat.RGBA32, false);
            markerTexture.filterMode = FilterMode.Bilinear;
            markerTexture.wrapMode = TextureWrapMode.Clamp;

            var colors = new Color32[pixels * pixels];
            for (int y = 0; y < pixels; y++)
            {
                for (int x = 0; x < pixels; x++)
                {
                    Vector2 offset = new Vector2(
                        x + .5f - pixels / 2f, y + .5f - pixels / 2f);
                    float distance = offset.magnitude;
                    float edge = Mathf.Clamp01(pixels / 2f - distance);
                    float alpha = distance >= pixels / 2f - 3 ? edge : .33f;
                    colors[y * pixels + x] = new Color(1, 1, 1, alpha);
                }
            }

            markerTexture.SetPixels32(colors);
            markerTexture.Apply(false, true);
            markerSprite = Sprite.Create(markerTexture, new Rect(0, 0, pixels, pixels),
                Vector2.one * .5f, pixels, 0, SpriteMeshType.FullRect);

            effectRoot = new GameObject("Floor explosion effects").transform;
            effectRoot.SetParent(room.transform, false);

            int count = 0;
            foreach (Vector2[] pattern in Patterns)
                count = Mathf.Max(count, pattern.Length);

            markers = new SpriteRenderer[count];
            bursts = new SpriteRenderer[count];

            for (int i = 0; i < count; i++)
            {
                markers[i] = Effect("Danger circle", zones[0].sortingOrder + 1);
                markers[i].sprite = markerSprite;
                bursts[i] = Effect("Explosion", room.run.hero.visual.sortingOrder - 1);
            }
        }

        private SpriteRenderer Effect(string label, int order)
        {
            var obj = new GameObject(label);
            obj.transform.SetParent(effectRoot, false);

            var renderer = obj.AddComponent<SpriteRenderer>();
            renderer.sharedMaterial = zones[0].sharedMaterial;
            renderer.sortingLayerID = zones[0].sortingLayerID;
            renderer.sortingOrder = order;
            renderer.enabled = false;
            return renderer;
        }

        private IEnumerator Eruption()
        {
            PrepareBlasts();

            Vector2[] points = Patterns[patternIndex];
            patternIndex = (patternIndex + 1) % Patterns.Length;

            float radius = Mathf.Clamp(blastRadius, .45f, 1.15f);
            float lead = Mathf.Max(1.25f, blastWarning);

            for (int i = 0; i < points.Length; i++)
            {
                markers[i].transform.localPosition = points[i];
                markers[i].transform.localScale = Vector3.one * (2f * radius);
                markers[i].enabled = true;

                bursts[i].transform.localPosition = points[i];
                bursts[i].transform.localScale = Vector3.one * (2.35f * radius);
            }

            float start = Time.time;
            do
            {
                float progress = Mathf.Clamp01((Time.time - start) / lead);
                Color tint = Color.Lerp(
                    new Color(1, .84f, .23f), new Color(1, .34f, .05f), progress);

                for (int i = 0; i < points.Length; i++)
                    markers[i].color = tint;

                yield return null;
            } while (Time.time - start < lead);

            // All circles detonate together. Play one sound for the entire wave.
            PlayImpact(explosionSound, explosionVolume);

            start = Time.time;
            const float playback = 1.05f;
            bool waveHit = false;

            do
            {
                float elapsed = Time.time - start;
                bool damaging = elapsed < Mathf.Clamp(blastDamageTime, .12f, .4f);

                for (int i = 0; i < points.Length; i++)
                {
                    markers[i].enabled = damaging;
                    markers[i].color = new Color(1, .18f, .05f);

                    if (blastFrames.Length > 0)
                    {
                        int frame = Mathf.Min(blastFrames.Length - 1,
                            (int)(elapsed / playback * blastFrames.Length));
                        bursts[i].sprite = blastFrames[frame];
                        bursts[i].enabled = true;
                    }

                    if (!damaging || waveHit) continue;

                    Vector2 center = markers[i].transform.position;
                    Vector2 nearest = playerShape.ClosestPoint(center);
                    if ((nearest - center).sqrMagnitude <= radius * radius)
                    {
                        waveHit = true;
                        room.run.hero.Hurt();
                        if (room.run.State != DungeonRun.Outcome.Playing)
                            yield break;
                    }
                }

                yield return null;
            } while (Time.time - start < playback);

            ClearBlasts();
            yield return new WaitForSeconds(pauseAfterBlasts);
        }

        private void ClearBlasts()
        {
            if (markers == null) return;

            foreach (var marker in markers)
                if (marker != null) marker.enabled = false;

            foreach (var burst in bursts)
                if (burst != null) burst.enabled = false;
        }

        private void OnDisable()
        {
            ClearBlasts();
        }

        private void OnDestroy()
        {
            if (effectRoot != null) Destroy(effectRoot.gameObject);
            DungeonFrames.Release(blastFrames);
            if (markerSprite != null) Destroy(markerSprite);
            if (markerTexture != null) Destroy(markerTexture);
        }

        private IEnumerator ActiveZone(Vector2 point, Vector2 size, float duration)
        {
            Zone(0, point, size, true);
            float ends = Time.time + duration;

            while (Time.time < ends)
            {
                DamageInside(point, size);
                yield return null;
            }
        }

        private void DamageInside(Vector2 point, Vector2 size)
        {
            Vector2 player = room.run.hero.transform.position;
            Rect area = new Rect(point - size * .5f, size);

            Vector2 closest = new Vector2(
                Mathf.Clamp(player.x, area.xMin, area.xMax),
                Mathf.Clamp(player.y, area.yMin, area.yMax));

            var circle = room.run.hero.GetComponent<CircleCollider2D>();
            float radius = circle.bounds.extents.x;

            if ((player - closest).sqrMagnitude <= radius * radius)
                room.run.hero.Hurt();
        }

        private IEnumerator Recover()
        {
            HideZones();
            exposed = true;
            fists[hand].color = Color.cyan;
            weakSpots[hand].enabled = true;

            yield return new WaitForSeconds(recoveryTime);

            exposed = false;
            weakSpots[hand].enabled = false;
            fists[hand].color = idle;

            yield return Travel(hand, rest[hand], .4f);
            hand = 1 - hand;
            yield return new WaitForSeconds(.35f);
        }

        private IEnumerator Travel(int index, Vector2 end, float duration)
        {
            Vector2 start = fists[index].transform.position;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                fists[index].transform.position =
                    Vector2.Lerp(start, end, elapsed / duration);
                yield return null;
            }
        }

        private void Zone(int i, Vector2 point, Vector2 size, bool active)
        {
            if (room.run.State != DungeonRun.Outcome.Playing) return;

            var zone = zones[i];
            zone.enabled = true;
            zone.transform.position = point;
            zone.transform.localScale = new Vector3(size.x, size.y, 1);

            zone.color = active
                ? new Color(1, .15f, .1f, .8f)
                : new Color(1, .7f, .12f, .45f);
        }

        private void HideZones()
        {
            foreach (var zone in zones)
                if (zone != null) zone.enabled = false;
        }

        public void TakeHit(int amount)
        {
            if (!exposed || room.run.State != DungeonRun.Outcome.Playing) return;

            HP = Mathf.Max(0, HP - amount);
            if (HP == 0)
                room.run.Finish(DungeonRun.Outcome.Victory);
        }

        public void StopAttacks()
        {
            StopAllCoroutines();
            ClearBlasts();
            if (!isActiveAndEnabled) return;

            exposed = false;
            HideZones();

            foreach (var spot in weakSpots)
                if (spot != null) spot.enabled = false;

            foreach (var fist in fists)
                if (fist != null) fist.color = idle;
        }
    }

    // The existing player animation reads Hero's movement and aiming direction.
    [DisallowMultipleComponent]
    internal sealed class DungeonHeroWalkVisual : MonoBehaviour
    {
        private static readonly string[] Directions = { "Down", "Left", "Right", "Up" };
        private readonly Sprite[][] walks = new Sprite[4][];
        private readonly Sprite[][] idles = new Sprite[4][];

        private Hero hero;
        private Rigidbody2D body;
        private float step;
        private bool walking;
        private const float FramesPerSecond = 9f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ListenForScenes()
        {
            SceneManager.sceneLoaded -= BindScene;
            SceneManager.sceneLoaded += BindScene;
        }

        private static void BindScene(Scene scene, LoadSceneMode mode)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var player in root.GetComponentsInChildren<Hero>(true))
                {
                    if (player.GetComponent<DungeonHeroWalkVisual>() == null)
                        player.gameObject.AddComponent<DungeonHeroWalkVisual>();
                }
            }
        }

        private void Awake()
        {
            hero = GetComponent<Hero>();
            body = GetComponent<Rigidbody2D>();

            for (int i = 0; i < Directions.Length; i++)
            {
                walks[i] = DungeonFrames.Load("Walk_" + Directions[i], 3, 0, 8);
                if (i < 3)
                    idles[i] = DungeonFrames.Load("Idle_" + Directions[i], 1, 0, 1);
            }
        }

        private void LateUpdate()
        {
            if (hero.run == null || hero.visual == null || hero.aimMarker == null) return;

            Vector2 aim = hero.aimMarker.localPosition;
            int direction;

            if (Mathf.Abs(aim.x) > Mathf.Abs(aim.y))
                direction = aim.x < 0 ? 1 : 2;
            else
                direction = aim.y > 0 ? 3 : 0;

            bool moving = hero.run.State == DungeonRun.Outcome.Playing &&
                          body.linearVelocity.sqrMagnitude > .01f;

            if (moving && walking)
                step = (step + Time.deltaTime * FramesPerSecond) % 8f;
            else
                step = 0f;

            walking = moving;

            Sprite[] poses = moving || direction == 3 ? walks[direction] : idles[direction];
            if (poses != null && poses.Length > 0)
                hero.visual.sprite = poses[moving ? (int)step % poses.Length : 0];
        }

        private void OnDestroy()
        {
            foreach (var frames in walks) DungeonFrames.Release(frames);
            foreach (var frames in idles) DungeonFrames.Release(frames);
        }
    }

    internal static class DungeonFrames
    {
        public static Sprite[] Load(string name, int grid, int first, int count)
        {
            Texture2D texture = Resources.Load<Texture2D>("DungeonBattleArt/" + name);
            if (texture == null)
            {
                Debug.LogError("Missing DungeonBattleArt texture: " + name);
                return System.Array.Empty<Sprite>();
            }

            var result = new Sprite[count];

            for (int i = 0; i < count; i++)
            {
                int cell = first + i;
                int col = cell % grid;
                int row = cell / grid;

                int x0 = Mathf.RoundToInt((float)col * texture.width / grid);
                int x1 = Mathf.RoundToInt((float)(col + 1) * texture.width / grid);
                int y1 = texture.height - Mathf.RoundToInt((float)row * texture.height / grid);
                int y0 = texture.height - Mathf.RoundToInt((float)(row + 1) * texture.height / grid);

                var rect = new Rect(x0, y0, x1 - x0, y1 - y0);
                result[i] = Sprite.Create(texture, rect, Vector2.one * .5f,
                    rect.height, 0, SpriteMeshType.FullRect);
                result[i].name = name + "_" + (i + 1);
            }

            return result;
        }

        public static void Release(Sprite[] frames)
        {
            if (frames == null) return;

            foreach (var frame in frames)
                if (frame != null) Object.Destroy(frame);
        }
    }
}