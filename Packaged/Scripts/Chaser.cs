using UnityEngine;

namespace SoulDungeon
{
    [RequireComponent(typeof(Rigidbody2D))]
    public class Chaser : MonoBehaviour, IShotTarget
    {
        public DungeonRoom room;
        public SoulPickup soulPrefab;
        public int health = 6;
        public float speed = 1.6f;
        public SpriteRenderer visual;
        private Rigidbody2D body;
        private bool dead;
        private float flashUntil;
        private Color baseColor;

        void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            baseColor = visual.color;
        }

        void FixedUpdate()
        {
            Vector2 delta = (Vector2)room.run.hero.transform.position - body.position;
            body.linearVelocity = room.run.State == DungeonRun.Outcome.Playing && !dead
                ? delta.normalized * speed : Vector2.zero;
            visual.color = Time.time < flashUntil ? Color.white : baseColor;
        }

        public void TakeHit(int amount)
        {
            if (dead) return;
            health -= amount;
            flashUntil = Time.time + .08f;
            if (health > 0) return;
            dead = true;
            SoulPickup soul = Instantiate(soulPrefab, body.position, Quaternion.identity, room.transform);
            soul.room = room;
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        void OnCollisionStay2D(Collision2D hit) => Touch(hit);
        void OnCollisionEnter2D(Collision2D hit) => Touch(hit);
        void Touch(Collision2D hit)
        {
            if (hit.gameObject == room.run.hero.gameObject) room.run.hero.Hurt();
        }
    }
}
