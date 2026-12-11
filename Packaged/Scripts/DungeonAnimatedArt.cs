using System.Collections.Generic;
using UnityEngine;

namespace SoulDungeon
{
    [DisallowMultipleComponent]
    public class DungeonAnimatedArt : MonoBehaviour
    {
        public enum ArtType { Enemy, Soul, Warning }

        [SerializeField] private ArtType art = ArtType.Enemy;

        [Header("Warning Appearance")]
        [Tooltip("Seconds for one yellow-to-orange cycle.")]
        [Min(0.1f)]
        [SerializeField] private float warningPulseSeconds = 0.45f;

        [Tooltip("Vertical offset as a fraction of the blast diameter. Positive moves up.")]
        [Range(-0.15f, 0.15f)]
        [SerializeField] private float warningVerticalOffset = 0f;

        private Sprite[] frames;
        private SpriteRenderer target;
        private ArmBoss boss;
        private Transform effectsRoot;
        private float startedAt;

        private class WarningMarker
        {
            public SpriteRenderer circle;
            public SpriteRenderer symbol;
            public bool originalForceRenderingOff;
            public bool wasVisible;
            public float startedAt;
        }

        private readonly List<WarningMarker> markers = new List<WarningMarker>();

        private void Awake()
        {
            string path = "DungeonBattleArt/" + art;
            Texture2D sheet = Resources.Load<Texture2D>(path);

            if (sheet == null)
            {
                Debug.LogError("Missing texture in Resources/" + path, this);
                enabled = false;
                return;
            }

            bool isWarning = art == ArtType.Warning;
            int columns = isWarning ? 2 : 4;
            int rows = isWarning ? 2 : 3;
            int width = sheet.width / columns;
            int height = sheet.height / rows;

            // The painted sigil is centered near the bottom of each frame.
            Vector2 pivot = isWarning
                ? new Vector2(0.5f, 0.22f)
                : new Vector2(0.5f, 0.5f);

            frames = new Sprite[columns * rows];

            for (int i = 0; i < frames.Length; i++)
            {
                int x = (i % columns) * width;
                int y = (rows - 1 - i / columns) * height;

                frames[i] = Sprite.Create(
                    sheet, new Rect(x, y, width, height), pivot,
                    width, 0, SpriteMeshType.FullRect);
            }

            if (isWarning)
            {
                boss = GetComponent<ArmBoss>();

                if (boss == null)
                {
                    Debug.LogError("Put Warning art on the object with ArmBoss.", this);
                    enabled = false;
                }

                return;
            }

            target = GetComponent<SpriteRenderer>();

            if (target == null)
            {
                Debug.LogError("Enemy and Soul art need a SpriteRenderer on this object.", this);
                enabled = false;
                return;
            }

            target.sprite = frames[0];
        }

        private void OnEnable()
        {
            startedAt = Time.time;

            foreach (WarningMarker marker in markers)
            {
                if (marker.circle != null)
                    marker.circle.forceRenderingOff = true;
            }
        }

        private void LateUpdate()
        {
            if (art == ArtType.Warning)
            {
                UpdateWarnings();
                return;
            }

            float fps = art == ArtType.Enemy ? 18f : 12f;
            int index = Mathf.FloorToInt((Time.time - startedAt) * fps);
            target.sprite = frames[index % frames.Length];
        }

        private void BindWarningCircles()
        {
            if (boss.room == null) return;

            effectsRoot = boss.room.transform.Find("Floor explosion effects");
            if (effectsRoot == null) return;

            markers.Clear();

            foreach (Transform child in effectsRoot)
            {
                if (child.name != "Danger circle") continue;
                if (!child.TryGetComponent(out SpriteRenderer circle)) continue;

                GameObject symbolObject = new GameObject("Warning symbol");
                symbolObject.transform.SetParent(child, false);

                SpriteRenderer symbol = symbolObject.AddComponent<SpriteRenderer>();
                symbol.sharedMaterial = circle.sharedMaterial;
                symbol.sortingLayerID = circle.sortingLayerID;
                symbol.sortingOrder = circle.sortingOrder + 1;
                symbol.sprite = frames[0];
                symbol.enabled = false;

                markers.Add(new WarningMarker
                {
                    circle = circle,
                    symbol = symbol,
                    originalForceRenderingOff = circle.forceRenderingOff
                });

                // ArmBoss still toggles this renderer to signal each attack phase.
                // Hide its artwork while keeping that signal available.
                circle.forceRenderingOff = true;
            }
        }

        private void UpdateWarnings()
        {
            if (effectsRoot == null)
                BindWarningCircles();

            float cycle = Mathf.Max(0.1f, warningPulseSeconds);

            foreach (WarningMarker marker in markers)
            {
                SpriteRenderer circle = marker.circle;

                // ArmBoss uses amber during the countdown and solid red at impact.
                bool visible = boss.isActiveAndEnabled &&
                               circle.enabled &&
                               circle.gameObject.activeInHierarchy &&
                               circle.color.g > 0.25f;

                if (visible)
                {
                    if (!marker.wasVisible)
                        marker.startedAt = Time.time;

                    float elapsed = Time.time - marker.startedAt;
                    float phase = Mathf.Repeat(elapsed, cycle) / cycle;
                    int index = Mathf.Min((int)(phase * frames.Length), frames.Length - 1);

                    marker.symbol.sprite = frames[index];
                    marker.symbol.transform.localPosition =
                        new Vector3(0f, warningVerticalOffset, 0f);
                }

                marker.symbol.enabled = visible;
                marker.wasVisible = visible;
            }
        }

        private void OnDisable()
        {
            foreach (WarningMarker marker in markers)
            {
                if (marker.circle != null)
                    marker.circle.forceRenderingOff = marker.originalForceRenderingOff;

                if (marker.symbol != null)
                    marker.symbol.enabled = false;

                marker.wasVisible = false;
            }
        }

        private void OnDestroy()
        {
            foreach (WarningMarker marker in markers)
            {
                if (marker.symbol != null)
                    Destroy(marker.symbol.gameObject);
            }

            if (frames == null) return;

            foreach (Sprite frame in frames)
            {
                if (frame != null) Destroy(frame);
            }
        }
    }
}