using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace SoulDungeon
{
    public class DungeonRun : MonoBehaviour
    {
        public Hero hero;
        public Camera roomCamera;
        public DungeonRoom[] rooms;
        [Header("HUD")]
        [SerializeField, Range(0.75f, 2f)] private float hudScale = 1.25f;
        private GUIStyle hudBox;

        public enum Outcome { Playing, Defeat, Victory }
        public Outcome State { get; private set; }
        public int Souls { get; private set; }
        public int CurrentIndex { get; private set; }
        public DungeonRoom Current => rooms[CurrentIndex];

        void Start()
        {
            foreach (DungeonRoom room in rooms) room.gameObject.SetActive(false);
            Enter(0);
        }

        void Enter(int index)
        {
            CurrentIndex = index;
            DungeonRoom room = Current;
            hero.Warp(room.spawn.position);
            Vector3 center = room.transform.position;
            roomCamera.transform.position = new Vector3(center.x, center.y, -10f);
            room.gameObject.SetActive(true);
            room.Refresh(Souls);
        }

        public void Collect()
        {
            if (State != Outcome.Playing) return;
            Souls++;
            Current.Refresh(Souls);
        }

        public void Cross(DungeonRoom source)
        {
            if (State != Outcome.Playing || source != Current || Souls < source.cost ||
                CurrentIndex + 1 >= rooms.Length) return;

            Souls -= source.cost;
            source.gameObject.SetActive(false);
            Enter(CurrentIndex + 1);
        }

        public void Finish(Outcome result)
        {
            if (State != Outcome.Playing) return;
            State = result;
            hero.StopMoving();
            if (Current.boss != null) Current.boss.StopAttacks();
        }

        void Update()
        {
            if (State == Outcome.Playing || Keyboard.current == null ||
                !Keyboard.current.rKey.wasPressedThisFrame) return;
            Scene scene = gameObject.scene;
#if UNITY_EDITOR
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                scene.path, new LoadSceneParameters(LoadSceneMode.Single));
#else
            SceneManager.LoadScene(scene.buildIndex);
#endif
        }

        void OnGUI()
        {
            if (hero == null || rooms == null || rooms.Length == 0) return;

            if (hudBox == null)
            {
                hudBox = new GUIStyle(GUI.skin.box)
                {
                    alignment = TextAnchor.MiddleCenter,
                    wordWrap = true
                };
            }

            float resolutionScale = Mathf.Min(Screen.width / 1920f, Screen.height / 1080f);
            int font = Mathf.Max(14, Mathf.RoundToInt(20f * resolutionScale * hudScale));
            hudBox.fontSize = font;
            int pad = Mathf.CeilToInt(font * 0.5f);
            hudBox.padding.left = hudBox.padding.right = pad;
            hudBox.padding.top = hudBox.padding.bottom = pad / 2;

            DungeonRoom room = Current;
            string objective = room.boss == null
                ? $"Souls {Souls}/{room.cost}   |   " + (Souls >= room.cost ? "Enter the green gate" : "Collect the gold souls")
                : $"Boss HP {room.boss.HP}/{room.boss.maxHP}   |   Hit the exposed cyan target";
            var info = new GUIContent($"{room.title}   |   HP {hero.HP}/{hero.maxHP}   |   {hero.WeaponName}\n{objective}");
            float available = Mathf.Max(1f, Screen.width - 2f * pad);
            float width = Mathf.Min(available, Mathf.Ceil(hudBox.CalcSize(info).x) + 2f);
            float height = Mathf.Ceil(hudBox.CalcHeight(info, width));
            GUI.Box(new Rect(pad, pad, width, height), info, hudBox);

            if (State == Outcome.Playing) return;
            string title = State == Outcome.Victory ? "Dungeon cleared" : "Game over";
            var end = new GUIContent(title + "\nPress R to restart");
            width = Mathf.Min(available, Mathf.Ceil(hudBox.CalcSize(end).x) + 2f);
            height = Mathf.Ceil(hudBox.CalcHeight(end, width));
            GUI.Box(new Rect((Screen.width - width) / 2f, (Screen.height - height) / 2f,
                width, height), end, hudBox);
        }
    }
}
