using UnityEngine;

namespace SoulDungeon
{
    public class SoulGate : MonoBehaviour
    {
        public DungeonRoom room;
        public BoxCollider2D blocker;
        public SpriteRenderer visual;

        public void SetOpen(bool open)
        {
            blocker.enabled = !open;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other.GetComponent<Hero>() == room.run.hero)
                room.run.Cross(room);
        }
    }
}