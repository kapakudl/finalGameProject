using UnityEngine;

namespace SoulDungeon
{
    public class SoulPickup : MonoBehaviour
    {
        [System.NonSerialized] public DungeonRoom room;
        private bool collected;
        void OnTriggerEnter2D(Collider2D other)
        {
            if (collected || room == null || room.run.State != DungeonRun.Outcome.Playing ||
                other.GetComponent<Hero>() != room.run.hero) return;
            collected = true;
            room.run.Collect();
            Destroy(gameObject);
        }
    }
}
