using UnityEngine;

namespace SoulDungeon
{
    public class DungeonRoom : MonoBehaviour
    {
        public DungeonRun run;
        public string title;
        public Transform spawn;
        [Min(0)] public int cost;
        public SoulGate gate;
        public ArmBoss boss;

        public void Refresh(int souls)
        {
            if (gate != null) gate.SetOpen(souls >= cost);
        }
    }
}
