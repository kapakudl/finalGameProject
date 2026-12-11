using UnityEngine;

namespace SoulDungeon
{
    public interface IShotTarget { void TakeHit(int amount); }

    public class GameShot : MonoBehaviour
    {
        public float lifetime = 1.2f;
        private DungeonRun run;
        private Vector2 direction;
        private float speed;
        private int damage;

        public void Launch(DungeonRun owner, Vector2 aim, float moveSpeed, int power)
        {
            run = owner;
            direction = aim;
            speed = moveSpeed;
            damage = power;
            Destroy(gameObject, lifetime);
        }

        void FixedUpdate()
        {
            if (run.State != DungeonRun.Outcome.Playing) { Destroy(gameObject); return; }
            float distance = speed * Time.fixedDeltaTime;
            Vector2 start = transform.position;
            foreach (RaycastHit2D hit in Physics2D.RaycastAll(start, direction, distance))
            {
                Collider2D shape = hit.collider;
                if (shape.isTrigger || shape.attachedRigidbody == run.hero.GetComponent<Rigidbody2D>()) continue;
                enabled = false;
                shape.GetComponentInParent<IShotTarget>()?.TakeHit(damage);
                Destroy(gameObject);
                return;
            }
            transform.position = start + direction * distance;
        }
    }
}
