using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using ReScriptum.Combat;
using ReScriptum.Enemies;
using ReScriptum.Items;
using ReScriptum.Levels;
using ReScriptum.Menus;
using ReScriptum.Player;
using ReScriptum.Verdict;

namespace ReScriptum.EditorTools
{
    /// <summary>
    /// Builds the test level "Level_01" in the open scene with one menu click:
    /// ReScriptum > Build mini level 01.
    ///
    /// The level is made of plain coloured squares (placeholders, like everything else for now). It is built far
    /// to the right of the old test arena (starting at x = 100), so nothing in the old arena is touched.
    /// Eleanor is moved to the start of the new level.
    ///
    /// Layout (x from the level start; ground top is y = 0):
    ///   0-42     ground: start, a potion, the first enemy, a low tunnel (crouch or slide through it), the second enemy
    ///   42-56    a pit with two floating platforms (jump across); falling in kills and sends her to the last checkpoint
    ///   56-86    higher ground: checkpoint, a high platform with a potion, the third enemy, the exit at the end
    ///
    /// Running the tool again replaces the old Level_01 object after asking.
    /// It needs the layers Ground, Enemy and Player (they exist if the earlier steps were done) and Eleanor in the scene.
    /// </summary>
    public static class Level01Builder
    {
        private const float BaseX = 100f;

        private static readonly Color GroundColor = new Color(0.78f, 0.80f, 0.86f, 1f);
        private static readonly Color CeilingColor = new Color(0.45f, 0.48f, 0.58f, 1f);
        private static readonly Color WallColor = new Color(0.30f, 0.33f, 0.42f, 1f);
        // Кожен ворог отримує власний вирок (asset). Якщо його ще немає, білдер створює його сам
        // зі стандартними варіантами. Існуючі assets не перезаписуються, тож ваші правки лишаються.
        private const string VerdictFolder = "Assets/_Project/Data/Verdicts";

        private static readonly Color EnemyColor = new Color(0.65f, 0.12f, 0.12f, 1f);

        [MenuItem("ReScriptum/Build mini level 01")]
        public static void Build()
        {
            int groundLayer = LayerMask.NameToLayer("Ground");
            int enemyLayer = LayerMask.NameToLayer("Enemy");
            int playerLayer = LayerMask.NameToLayer("Player");
            if (groundLayer < 0 || enemyLayer < 0 || playerLayer < 0)
            {
                EditorUtility.DisplayDialog("Mini level 01",
                    "One of the layers Ground, Enemy or Player does not exist.\n" +
                    "Add it in Edit > Project Settings > Tags and Layers and try again.", "OK");
                return;
            }

            PlayerController player = Object.FindFirstObjectByType<PlayerController>();
            if (player == null)
            {
                EditorUtility.DisplayDialog("Mini level 01",
                    "Eleanor (an object with PlayerController) was not found in the open scene.\n" +
                    "Open the scene with Eleanor and try again.", "OK");
                return;
            }

            Sprite sprite = null;
            foreach (SpriteRenderer renderer in player.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (renderer.sprite != null)
                {
                    sprite = renderer.sprite;
                    break;
                }
            }
            if (sprite == null)
            {
                EditorUtility.DisplayDialog("Mini level 01",
                    "No square sprite was found on Eleanor to copy. Give her Visual object a sprite and try again.", "OK");
                return;
            }

            GameObject existing = GameObject.Find("Level_01");
            if (existing != null)
            {
                if (!EditorUtility.DisplayDialog("Mini level 01",
                        "Level_01 already exists in the scene. Replace it?", "Replace", "Cancel"))
                {
                    return;
                }
                Undo.DestroyObjectImmediate(existing);
            }

            var root = new GameObject("Level_01");
            Undo.RegisterCreatedObjectUndo(root, "Build mini level 01");
            Transform parent = root.transform;

            root.AddComponent<LevelManager>();

            // ---------- Terrain ----------
            Solid("Wall_Left", parent, sprite, WallColor, -1f, 0f, -6f, 12f, groundLayer);
            Solid("Ground_1", parent, sprite, GroundColor, 0f, 42f, -6f, 0f, groundLayer);
            Solid("Tunnel_Ceiling", parent, sprite, CeilingColor, 30f, 36f, 1.2f, 4f, groundLayer);   // gap of 1.2 under it
            Solid("Platform_1", parent, sprite, GroundColor, 45f, 49f, -1f, 0f, groundLayer);
            Solid("Platform_2", parent, sprite, GroundColor, 52f, 56f, -0.2f, 0.8f, groundLayer);
            Solid("Ground_2", parent, sprite, GroundColor, 56f, 86f, -6f, 0.8f, groundLayer);
            Solid("Platform_High", parent, sprite, GroundColor, 59f, 64f, 2.2f, 2.6f, groundLayer);
            Solid("Wall_Right", parent, sprite, WallColor, 86f, 87f, -6f, 12f, groundLayer);

            // ---------- Pit ----------
            GameObject kill = Marker("KillZone", parent, 49f, -12f);
            kill.transform.localScale = new Vector3(34f, 4f, 1f);
            var killCollider = kill.AddComponent<BoxCollider2D>();
            killCollider.isTrigger = true;
            kill.AddComponent<KillZone>();

            // ---------- Enemies (they stay defeated, so the level can be finished) ----------
            EnsureVerdictManager();
            Enemy("Enemy_1", parent, sprite, 24f, 0f, enemyLayer, groundLayer, playerLayer, GetOrCreateVerdict(1));
            Enemy("Enemy_2", parent, sprite, 39f, 0f, enemyLayer, groundLayer, playerLayer, GetOrCreateVerdict(2));
            Enemy("Enemy_3", parent, sprite, 71f, 0.8f, enemyLayer, groundLayer, playerLayer, GetOrCreateVerdict(3));

            // ---------- Items ----------
            Potion("Potion_Start", parent, sprite, 12f, 0.3f);
            Potion("Potion_High", parent, sprite, 61.5f, 2.9f);

            // ---------- Checkpoint (a translucent blue zone; she respawns on the ground next to it) ----------
            GameObject checkpoint = Solid("Checkpoint", parent, sprite, new Color(0.4f, 0.7f, 1f, 0.45f),
                56.2f, 58.4f, 0.8f, 3.8f, 0);
            Object.DestroyImmediate(checkpoint.GetComponent<BoxCollider2D>());
            var checkpointCollider = checkpoint.AddComponent<BoxCollider2D>();
            checkpointCollider.isTrigger = true;
            GameObject respawn = Marker("RespawnPoint", checkpoint.transform, 57.3f, 0.8f + 0.95f);
            var checkpointComponent = checkpoint.AddComponent<Checkpoint>();
            var checkpointObject = new SerializedObject(checkpointComponent);
            SetObject(checkpointObject, "respawnPoint", respawn.transform);
            SetObject(checkpointObject, "sprite", checkpoint.GetComponent<SpriteRenderer>());
            checkpointObject.ApplyModifiedProperties();

            // ---------- Exit (a translucent gold gate) ----------
            GameObject exit = Solid("Exit", parent, sprite, new Color(0.95f, 0.8f, 0.35f, 0.6f),
                82f, 84.5f, 0.8f, 4.3f, 0);
            Object.DestroyImmediate(exit.GetComponent<BoxCollider2D>());
            var exitCollider = exit.AddComponent<BoxCollider2D>();
            exitCollider.isTrigger = true;
            exit.AddComponent<LevelGoal>();

            // ---------- Result screen ----------
            var screen = new GameObject("LevelCompleteScreen");
            screen.transform.SetParent(parent, false);
            screen.AddComponent<LevelCompleteScreen>();

            // ---------- Eleanor to the start ----------
            Undo.RecordObject(player.transform, "Move player to level start");
            player.transform.position = new Vector3(BaseX + 3f, 0.95f, 0f);

            Selection.activeGameObject = root;
            EditorSceneManager.MarkSceneDirty(root.scene);

            EditorUtility.DisplayDialog("Mini level 01",
                "Level_01 was built. Eleanor is at its start (x = 100).\n\n" +
                "Save the scene (Ctrl+S) and press Play.\n" +
                "To see the old test arena again, move Eleanor back to x = 0.", "OK");
        }

        // ---------- Building blocks ----------

        /// <summary>A solid coloured box from (xMin, yMin) to (xMax, yMax), relative to the level start.</summary>
        private static GameObject Solid(string name, Transform parent, Sprite sprite, Color color,
            float xMin, float xMax, float yMin, float yMax, int layer)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.layer = layer;
            go.transform.position = new Vector3(BaseX + (xMin + xMax) * 0.5f, (yMin + yMax) * 0.5f, 0f);
            go.transform.localScale = new Vector3(xMax - xMin, yMax - yMin, 1f);

            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = color;

            go.AddComponent<BoxCollider2D>();
            return go;
        }

        /// <summary>An empty object at a position relative to the level start.</summary>
        private static GameObject Marker(string name, Transform parent, float x, float y)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(BaseX + x, y, 0f);
            return go;
        }

        private static void Potion(string name, Transform parent, Sprite sprite, float x, float y)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(BaseX + x, y, 0f);
            go.transform.localScale = new Vector3(0.5f, 0.5f, 1f);

            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = new Color(0.9f, 0.2f, 0.3f, 1f);

            var collider = go.AddComponent<BoxCollider2D>();
            collider.isTrigger = true;
            go.AddComponent<ItemPickup>();   // item id defaults to the healing potion
        }

        private static void Enemy(string name, Transform parent, Sprite sprite, float x, float groundTop,
            int enemyLayer, int groundLayer, int playerLayer, VerdictData verdict)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.layer = enemyLayer;
            root.transform.position = new Vector3(BaseX + x, groundTop + 0.9f, 0f);

            root.AddComponent<Rigidbody2D>();
            var capsule = root.AddComponent<CapsuleCollider2D>();
            capsule.size = new Vector2(0.9f, 1.7f);
            capsule.direction = CapsuleDirection2D.Vertical;
            root.AddComponent<Health>();

            var visual = new GameObject("Visual");
            visual.transform.SetParent(root.transform, false);
            visual.transform.localScale = new Vector3(0.9f, 1.7f, 1f);
            var renderer = visual.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = EnemyColor;

            var controller = root.AddComponent<EnemyController>();
            var serialized = new SerializedObject(controller);
            SetLayerMask(serialized, "groundLayers", 1 << groundLayer);
            SetLayerMask(serialized, "targetLayers", 1 << playerLayer);
            SetObject(serialized, "visual", visual.transform);
            SetObject(serialized, "sprite", renderer);

            SerializedProperty respawn = serialized.FindProperty("respawnAfterDeath");
            if (respawn != null)
            {
                respawn.boolValue = false;
            }
            serialized.ApplyModifiedProperties();

            if (verdict != null)
            {
                var target = root.AddComponent<VerdictTarget>();
                var targetSerialized = new SerializedObject(target);
                SetObject(targetSerialized, "verdict", verdict);
                targetSerialized.ApplyModifiedProperties();
            }
        }

        // ---------- Verdict ----------

        /// <summary>Менеджер Вироку має бути кореневим об'єктом сцени, а не частиною Level_01.</summary>
        private static void EnsureVerdictManager()
        {
            if (Object.FindAnyObjectByType<VerdictManager>() != null)
            {
                return;
            }

            var managerObject = new GameObject("VerdictManager");
            managerObject.AddComponent<VerdictManager>();
            managerObject.AddComponent<VerdictUI>();
        }

        /// <summary>Завантажує вирок ворога за номером або створює його зі стандартними варіантами.</summary>
        private static VerdictData GetOrCreateVerdict(int number)
        {
            string id = "level01_enemy_" + number;
            string path = VerdictFolder + "/Verdict_Level01_Enemy_" + number + ".asset";

            var existing = AssetDatabase.LoadAssetAtPath<VerdictData>(path);
            if (existing != null)
            {
                return existing;
            }

            EnsureFolder(VerdictFolder);

            var data = ScriptableObject.CreateInstance<VerdictData>();
            data.verdictId = id;
            data.targetId = id;
            data.targetName = "Переможений ворог";
            data.situationText = "Ворог вирублений і лежить перед вами. Що ви зробите?";
            data.options.Add(new VerdictOption
            {
                type = VerdictType.Execute, label = "Добити",
                description = "Жорстоке вбивство.", fate = TargetFate.Dead
            });
            data.options.Add(new VerdictOption
            {
                type = VerdictType.Judge, label = "Судити",
                description = "Винести вирок.", fate = TargetFate.Dead
            });
            data.options.Add(new VerdictOption
            {
                type = VerdictType.Interrogate, label = "Допитати",
                description = "Дізнатися інформацію.", fate = TargetFate.Unresolved
            });
            data.options.Add(new VerdictOption
            {
                type = VerdictType.Spare, label = "Пощадити",
                description = "Залишити живим. Він може повернутися.", fate = TargetFate.Returns
            });

            AssetDatabase.CreateAsset(data, path);
            AssetDatabase.SaveAssets();
            return data;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            string folderName = System.IO.Path.GetFileName(path);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, folderName);
        }

        // ---------- Setting private [SerializeField] fields ----------

        private static void SetObject(SerializedObject serialized, string field, Object value)
        {
            SerializedProperty property = serialized.FindProperty(field);
            if (property == null)
            {
                Debug.LogWarning($"[Level01Builder] field '{field}' was not found, set it by hand.");
                return;
            }
            property.objectReferenceValue = value;
        }

        /// <summary>A LayerMask is stored as a bit field. Try the mask itself first, then its inner field.</summary>
        private static void SetLayerMask(SerializedObject serialized, string field, int mask)
        {
            SerializedProperty bits = serialized.FindProperty(field + ".m_Bits");
            if (bits != null)
            {
                bits.intValue = mask;
                return;
            }

            SerializedProperty whole = serialized.FindProperty(field);
            if (whole != null)
            {
                whole.intValue = mask;
                return;
            }

            Debug.LogWarning($"[Level01Builder] field '{field}' was not found, set it by hand.");
        }
    }
}
