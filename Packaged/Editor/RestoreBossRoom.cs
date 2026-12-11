using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SoulDungeon.EditorTools
{
    public static class RestoreBossRoom
    {
        [MenuItem("Tools/Soul Dungeon/Restore Boss in Selected Room")]
        public static void Restore()
        {
            var selected = Selection.activeGameObject;
            var room = selected != null ? selected.GetComponent<DungeonRoom>() : null;
            if (Application.isPlaying || room == null || EditorUtility.IsPersistent(selected))
            {
                Debug.LogWarning("Stop Play mode and select the Room 3 scene object.");
                return;
            }

            var floor = room.transform.Find("Floor");
            var source = floor != null ? floor.GetComponent<SpriteRenderer>() : null;
            if (source == null || source.sprite == null)
            {
                Debug.LogWarning("The room needs the starter Floor child with its square sprite assigned. Its renderer can be disabled.", room);
                return;
            }
            var misplaced = room.GetComponent<ArmBoss>();
            ArmBoss boss = room.boss != misplaced ? room.boss : null;
            if (boss != null && !boss.transform.IsChildOf(room.transform))
            {
                Debug.LogWarning("The room points to a boss in a different hierarchy. Check the Boss field.", room);
                return;
            }

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Restore room boss");
            try
            {
                Transform rig = boss != null ? boss.transform :
                    Part(room.transform, "Arm Boss", Vector2.zero, Vector2.one);
                if (boss == null) boss = rig.GetComponent<ArmBoss>();
                if (boss == null)
                {
                    boss = Undo.AddComponent<ArmBoss>(rig.gameObject);
                    if (misplaced != null) EditorUtility.CopySerialized(misplaced, boss);
                }

                Undo.RegisterCompleteObjectUndo(new Object[] { room, boss }, "Connect room boss");
                room.boss = boss;
                boss.room = room;
                boss.enabled = true;
                rig.gameObject.SetActive(true);

                Art(rig, "Torso", new Vector2(0, 3.35f), new Vector2(4.9f, 1.4f),
                    new Color(.39f, .25f, .46f), 2, source);
                boss.shoulders = new Transform[2];
                boss.arms = new Transform[2];
                boss.fists = new SpriteRenderer[2];
                boss.weakSpots = new BoxCollider2D[2];
                for (int i = 0; i < 2; i++)
                {
                    int side = i == 0 ? -1 : 1;
                    Vector2 shoulder = new Vector2(side * 2, 3.3f);
                    Vector2 fist = new Vector2(side * 3, 1.8f);
                    boss.shoulders[i] = Part(rig, "Shoulder " + i, shoulder, Vector2.one);
                    Vector2 delta = fist - shoulder;
                    Transform arm = Art(rig, "Arm " + i, (fist + shoulder) * .5f,
                        new Vector2(delta.magnitude, .48f), new Color(.4f, .3f, .5f), 3, source).transform;
                    Undo.RecordObject(arm, "Align arm");
                    arm.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
                    boss.arms[i] = arm;
                    var hand = Art(rig, "Fist " + i, fist, Vector2.one * 1.35f,
                        new Color(.63f, .42f, .72f), 4, source);
                    boss.fists[i] = hand;
                    var hitbox = hand.GetComponent<BoxCollider2D>();
                    if (hitbox == null) hitbox = Undo.AddComponent<BoxCollider2D>(hand.gameObject);
                    Undo.RecordObject(hitbox, "Set weak spot");
                    hitbox.enabled = false;
                    boss.weakSpots[i] = hitbox;
                }
                boss.zones = new SpriteRenderer[3];
                for (int i = 0; i < 3; i++)
                {
                    var zone = Art(rig, "Warning " + i, Vector2.zero, Vector2.one, Color.yellow, 1, source);
                    Undo.RecordObject(zone, "Hide inactive warning");
                    zone.enabled = false;
                    boss.zones[i] = zone;
                }
                if (misplaced != null) Undo.DestroyObjectImmediate(misplaced);
                PrefabUtility.RecordPrefabInstancePropertyModifications(room);
                PrefabUtility.RecordPrefabInstancePropertyModifications(boss);
                EditorSceneManager.MarkSceneDirty(room.gameObject.scene);
                Selection.activeGameObject = boss.gameObject;
                Undo.CollapseUndoOperations(group);
                Debug.Log("Restored Arm Boss. Save the scene, then play through the boss gate.", boss);
            }
            catch
            {
                Undo.RevertAllDownToGroup(group);
                throw;
            }
        }

        static Transform Part(Transform parent, string name, Vector2 position, Vector2 size)
        {
            var existing = parent.Find(name);
            if (existing != null) return existing;
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = position;
            obj.transform.localScale = new Vector3(size.x, size.y, 1);
            Undo.RegisterCreatedObjectUndo(obj, "Create " + name);
            return obj.transform;
        }

        static SpriteRenderer Art(Transform parent, string name, Vector2 position,
            Vector2 size, Color color, int order, SpriteRenderer source)
        {
            var part = Part(parent, name, position, size);
            var renderer = part.GetComponent<SpriteRenderer>();
            if (renderer != null && renderer.sprite != null) return renderer;
            if (renderer == null) renderer = Undo.AddComponent<SpriteRenderer>(part.gameObject);
            Undo.RecordObject(renderer, "Set placeholder art");
            renderer.sprite = source.sprite;
            renderer.sharedMaterial = source.sharedMaterial;
            renderer.sortingLayerID = source.sortingLayerID;
            renderer.sortingOrder = order;
            renderer.color = color;
            return renderer;
        }
    }
}
