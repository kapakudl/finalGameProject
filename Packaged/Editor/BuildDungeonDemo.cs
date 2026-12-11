using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SoulDungeon.EditorTools
{
    public static class BuildDungeonDemo
    {
        private const string Parent = "Assets/SoulDungeon";
        private static Sprite square;
        private static Material material;

        [MenuItem("Tools/Soul Dungeon/Create Playable Demo")]
        public static void Build()
        {
            if (Application.isPlaying || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string dir = AssetDatabase.GenerateUniqueAssetPath(Parent + "/Demo");
            AssetDatabase.CreateFolder(Parent, Path.GetFileName(dir));
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            square = MakeSprite(dir);
            material = new Material(Shader.Find("Sprites/Default"));
            AssetDatabase.CreateAsset(material, dir + "/Placeholder.mat");

            var shotObj = Box("Shot", null, Vector2.zero, new Vector2(.17f, .17f), Color.yellow, 6);
            var shotPrefab = Prefab(shotObj.gameObject.AddComponent<GameShot>(), dir + "/Shot.prefab");
            var pickup = Box("Soul", null, Vector2.zero, Vector2.one * .36f, new Color(1, .78f, .15f), 5);
            pickup.transform.rotation = Quaternion.Euler(0, 0, 45);
            pickup.gameObject.AddComponent<CircleCollider2D>().isTrigger = true;
            var soulPrefab = Prefab(pickup.gameObject.AddComponent<SoulPickup>(), dir + "/Soul.prefab");

            var run = Obj("Dungeon Run", null, Vector2.zero).AddComponent<DungeonRun>();
            var cam = Obj("Main Camera", null, Vector2.zero).AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.transform.position = new Vector3(0, 0, -10);
            cam.orthographic = true;
            cam.orthographicSize = 5.3f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(.045f, .05f, .075f);
            cam.gameObject.AddComponent<AudioListener>();
            run.roomCamera = cam;

            Hero hero = Obj("Player", null, new Vector2(-5, 0)).AddComponent<Hero>();
            Body(hero.GetComponent<Rigidbody2D>());
            hero.GetComponent<CircleCollider2D>().radius = .35f;
            hero.visual = Box("Visual", hero.transform, Vector2.zero, Vector2.one * .7f, Color.white, 6);
            hero.aimMarker = Box("Aim", hero.transform, new Vector2(.46f, 0), Vector2.one * .18f, Color.cyan, 7).transform;
            hero.shotPrefab = shotPrefab;
            hero.run = run;
            run.hero = hero;

            run.rooms = new DungeonRoom[3];
            for (int i = 0; i < 3; i++)
            {
                var room = Obj("Room " + (i + 1), null, new Vector2(i * 16, 0)).AddComponent<DungeonRoom>();
                run.rooms[i] = room;
                room.title = i == 2 ? "Boss arena" : "Dungeon " + (i + 1);
                room.run = run;
                room.spawn = Obj("Entry", room.transform, new Vector2(-5, i == 2 ? -2 : 0)).transform;
                BuildRoomShell(room.transform);
                if (i == 2) room.boss = BuildBoss(room);
                else
                {
                    room.cost = i + 3;
                    room.gate = BuildGate(room);
                    Vector2[] points = { new Vector2(1,-2), new Vector2(3,2), new Vector2(5,0), new Vector2(-1,2.6f) };
                    for (int n = 0; n < room.cost; n++) Enemy(room, soulPrefab, points[n], n + 1);
                }
                room.gameObject.SetActive(i == 0);
            }
            string path = dir + "/SoulDungeonDemo.unity";
            EditorSceneManager.SaveScene(scene, path);
            AssetDatabase.SaveAssets();
            Selection.activeObject = hero.gameObject;
            Debug.Log("Soul Dungeon demo ready at " + path + ". Select 16:9 in Game view and press Play.");
        }

        static Sprite MakeSprite(string dir)
        {
            var tex = new Texture2D(8, 8);
            for (int x = 0; x < 8; x++)
                for (int y = 0; y < 8; y++) tex.SetPixel(x, y, Color.white);
            tex.Apply();
            string path = dir + "/Square.png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 8;
            importer.filterMode = FilterMode.Point;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static T Prefab<T>(T component, string path) where T : Component
        {
            var asset = PrefabUtility.SaveAsPrefabAsset(component.gameObject, path);
            Object.DestroyImmediate(component.gameObject);
            return asset.GetComponent<T>();
        }

        static GameObject Obj(string name, Transform parent, Vector2 local)
        {
            var obj = new GameObject(name);
            if (parent != null) obj.transform.SetParent(parent, false);
            obj.transform.localPosition = local;
            return obj;
        }

        static SpriteRenderer Box(string name, Transform parent, Vector2 local, Vector2 size, Color color, int order)
        {
            var obj = Obj(name, parent, local);
            obj.transform.localScale = new Vector3(size.x, size.y, 1);
            var visual = obj.AddComponent<SpriteRenderer>();
            visual.sprite = square;
            visual.sharedMaterial = material;
            visual.color = color;
            visual.sortingOrder = order;
            return visual;
        }

        static void Body(Rigidbody2D body)
        {
            body.gravityScale = 0;
            body.freezeRotation = true;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        }

        static void BuildRoomShell(Transform root)
        {
            Box("Floor", root, Vector2.zero, new Vector2(16, 9), new Color(.15f,.17f,.21f), -8);
            Wall("North", root, new Vector2(0, 4.25f), new Vector2(16,.5f));
            Wall("South", root, new Vector2(0,-4.25f), new Vector2(16,.5f));
            Wall("West", root, new Vector2(-7.75f,0), new Vector2(.5f,8));
            Wall("East", root, new Vector2(7.75f,0), new Vector2(.5f,8));
        }

        static void Wall(string name, Transform root, Vector2 point, Vector2 size)
        {
            var wall = Box(name, root, point, size, new Color(.33f,.38f,.45f), 0);
            wall.gameObject.AddComponent<BoxCollider2D>();
        }

        static SoulGate BuildGate(DungeonRoom room)
        {
            var gate = Obj("Soul Gate", room.transform, new Vector2(6.7f, 0)).AddComponent<SoulGate>();
            gate.room = room;
            gate.visual = Box("Portal", gate.transform, Vector2.zero, new Vector2(.65f, 1.9f), Color.magenta, 2);
            gate.blocker = gate.gameObject.AddComponent<BoxCollider2D>();
            gate.blocker.size = new Vector2(.9f, 2.1f);
            var crossing = gate.gameObject.AddComponent<BoxCollider2D>();
            crossing.size = new Vector2(.55f, 1.7f);
            crossing.isTrigger = true;
            gate.SetOpen(false);
            return gate;
        }

        static void Enemy(DungeonRoom room, SoulPickup prefab, Vector2 point, int number)
        {
            var obj = Obj("Chaser " + number, room.transform, point);
            var chaser = obj.AddComponent<Chaser>();
            Body(obj.GetComponent<Rigidbody2D>());
            obj.AddComponent<CircleCollider2D>().radius = .38f;
            chaser.room = room;
            chaser.soulPrefab = prefab;
            chaser.visual = Box("Visual", obj.transform, Vector2.zero, Vector2.one * .76f,
                new Color(.88f,.26f,.24f), 4);
        }

        static ArmBoss BuildBoss(DungeonRoom room)
        {
            var boss = Obj("Arm Boss", room.transform, Vector2.zero).AddComponent<ArmBoss>();
            boss.room = room;
            var root = boss.transform;
            Box("Torso", root, new Vector2(0, 3.35f), new Vector2(4.9f,1.4f), new Color(.39f,.25f,.46f), 2);
            boss.shoulders = new Transform[2];
            boss.arms = new Transform[2];
            boss.fists = new SpriteRenderer[2];
            boss.weakSpots = new BoxCollider2D[2];
            for (int i = 0; i < 2; i++)
            {
                int sign = i == 0 ? -1 : 1;
                boss.shoulders[i] = Obj("Shoulder " + i, root, new Vector2(sign * 2,3.3f)).transform;
                boss.arms[i] = Box("Arm " + i, root, Vector2.zero, Vector2.one, new Color(.4f,.3f,.5f), 3).transform;
                boss.fists[i] = Box("Fist " + i, root, new Vector2(sign * 3,1.8f),
                    Vector2.one * 1.35f, new Color(.63f,.42f,.72f), 4);
                boss.weakSpots[i] = boss.fists[i].gameObject.AddComponent<BoxCollider2D>();
                boss.weakSpots[i].enabled = false;
            }
            boss.zones = new SpriteRenderer[3];
            for (int i = 0; i < 3; i++)
            {
                boss.zones[i] = Box("Warning " + i, root, Vector2.zero, Vector2.one, Color.yellow, 1);
                boss.zones[i].enabled = false;
            }
            return boss;
        }
    }
}
