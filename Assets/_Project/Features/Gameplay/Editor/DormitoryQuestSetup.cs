using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>Собирает редактируемые префабы и обе сцены вступления, не запуская Play Mode.</summary>
public static class DormitoryQuestSetup
{
    private const string QuestArt = "Assets/_Project/Art/Prefabs/Quests/";
    private const string Output = "Assets/_Project/Features/Interaction/Prefabs/Quests/";
    private const string Dormitory = "Assets/_Project/Levels/Dormitory01.unity";
    private const string Maze = "Assets/_Project/Levels/Level01.unity";
    private static TMP_FontAsset font;
    private static Material cloudMaterial;
    private static Vector3 stovePosition;
    private static Quaternion stoveRotation;
    private static Vector3 sinkPosition;
    private static Quaternion sinkRotation;

    [MenuItem("Pervachok/Собрать вступление с готовкой")]
    public static void Build()
    {
        if (EditorApplication.isPlaying)
            throw new InvalidOperationException("Остановите Play Mode.");
        // Сохраняем сделанную пользователем расстановку перед открытием другой сцены.
        if (!EditorSceneManager.SaveOpenScenes())
            throw new InvalidOperationException("Не удалось сохранить открытые сцены.");
        System.IO.Directory.CreateDirectory(Output);
        System.IO.Directory.CreateDirectory("Assets/_Project/Features/UI/Fonts");
        AssetDatabase.Refresh();
        CreateFont();
        CreateCloudMaterial();
        CreatePickup("QuestPot", "CookingPot", true, 0.44f);
        CreatePickup("QuestSausage", "Sausage_Raw", false, 0.3f);
        CreateSink();
        CreateWaterDispenser();
        CreateStove();
        ConfigureScene(Dormitory, false);
        ConfigureScene(Maze, true);
        foreach (
            string path in new[]
            {
                "Assets/_Project/Levels/MainMenu.unity",
                "Assets/_Project/Levels/MainMenuStyled.unity",
            }
        )
        {
            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            foreach (MainMenu menu in Components<MainMenu>(scene))
                Set(menu, "levelScenePath", Dormitory);
            EditorSceneManager.SaveScene(scene);
        }
        List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes.ToList();
        if (!scenes.Any(s => s.path == Dormitory))
            scenes.Insert(1, new EditorBuildSettingsScene(Dormitory, true));
        EditorBuildSettings.scenes = scenes.ToArray();
        AssetDatabase.SaveAssets();
        EditorSceneManager.OpenScene(Dormitory, OpenSceneMode.Single);
        Debug.Log(
            "Вступление собрано: предметы, готовка, блокнот, переход и меню. Play Mode не запускался."
        );
    }

    private static void CreateFont()
    {
        string path = "Assets/_Project/Features/UI/Fonts/StoryCyrillic.asset";
        font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
        if (font != null)
            return;
        Font source = AssetDatabase.LoadAssetAtPath<Font>(
            "Assets/ThirdParty/TextMesh Pro/Fonts/LiberationSans.ttf"
        );
        font = TMP_FontAsset.CreateFontAsset(
            source,
            64,
            9,
            UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA,
            1024,
            1024,
            AtlasPopulationMode.Dynamic
        );
        font.name = "StoryCyrillic";
        string characters = "";
        for (int c = 32; c <= 126; c++)
            characters += (char)c;
        for (int c = 0x400; c <= 0x45F; c++)
            characters += (char)c;
        characters += "—–…«»№";
        font.TryAddCharacters(characters, out string missing);
        AssetDatabase.CreateAsset(font, path);
        foreach (Texture2D atlas in font.atlasTextures)
            AssetDatabase.AddObjectToAsset(atlas, font);
        AssetDatabase.AddObjectToAsset(font.material, font);
        EditorUtility.SetDirty(font);
    }

    private static void CreateCloudMaterial()
    {
        string path = Output + "CookingCloud.mat";
        cloudMaterial = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (cloudMaterial != null)
            return;
        Texture2D texture = new(32, 32, TextureFormat.RGBA32, false);
        texture.name = "SoftCloud";
        Color[] pixels = new Color[1024];
        for (int y = 0; y < 32; y++)
        for (int x = 0; x < 32; x++)
        {
            float radius = Vector2.Distance(new Vector2(x, y), new Vector2(15.5f, 15.5f)) / 15.5f;
            pixels[y * 32 + x] = new Color(1, 1, 1, Mathf.Pow(Mathf.Clamp01(1f - radius), 2f));
        }
        texture.SetPixels(pixels);
        texture.Apply();
        AssetDatabase.CreateAsset(texture, Output + "SoftCloud.asset");
        cloudMaterial = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
        cloudMaterial.SetTexture("_BaseMap", texture);
        cloudMaterial.SetFloat("_Surface", 1f);
        cloudMaterial.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        cloudMaterial.SetFloat(
            "_DstBlend",
            (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha
        );
        cloudMaterial.SetFloat("_ZWrite", 0);
        cloudMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        cloudMaterial.renderQueue = 3000;
        AssetDatabase.CreateAsset(cloudMaterial, path);
    }

    private static GameObject Art(string name, Transform parent, float size)
    {
        GameObject model = (GameObject)
            PrefabUtility.InstantiatePrefab(
                AssetDatabase.LoadAssetAtPath<GameObject>(QuestArt + name + ".prefab")
            );
        model.transform.SetParent(parent, false);
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;
        model.transform.localScale = Vector3.one;
        foreach (Collider collider in model.GetComponentsInChildren<Collider>(true))
            collider.enabled = false;
        Bounds bounds = BoundsOf(model);
        if (size > 0)
            model.transform.localScale *=
                size / Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z, 0.001f);
        bounds = BoundsOf(model);
        model.transform.position += new Vector3(-bounds.center.x, -bounds.min.y, -bounds.center.z);
        return model;
    }

    private static Bounds BoundsOf(GameObject go)
    {
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
        Bounds bounds =
            renderers.Length > 0
                ? renderers[0].bounds
                : new Bounds(go.transform.position, Vector3.one);
        foreach (Renderer renderer in renderers)
            bounds.Encapsulate(renderer.bounds);
        return bounds;
    }

    private static Transform Point(Transform parent, string name, Vector3 position)
    {
        Transform point = new GameObject(name).transform;
        point.SetParent(parent, false);
        point.localPosition = position;
        return point;
    }

    private static void ColliderFor(GameObject root, GameObject model, bool trigger)
    {
        Bounds bounds = BoundsOf(model);
        BoxCollider collider = root.AddComponent<BoxCollider>();
        collider.center = bounds.center;
        collider.size = bounds.size;
        collider.isTrigger = trigger;
    }

    private static void Save(GameObject root, string name)
    {
        PrefabUtility.SaveAsPrefabAsset(root, Output + name + ".prefab");
        Object.DestroyImmediate(root);
    }

    private static void CreatePickup(string name, string art, bool pot, float size)
    {
        GameObject root = new(name);
        GameObject model = Art(art, root.transform, size);
        ColliderFor(root, model, true);
        CookingPickup pickup = root.AddComponent<CookingPickup>();
        Set(pickup, "isPot", pot);
        Set(
            pickup,
            "interactionPoint",
            Point(root.transform, "InteractionPoint", new Vector3(0, 0.18f, 0))
        );
        Save(root, name);
    }

    private static void CreateSink()
    {
        GameObject root = new("QuestSink");
        GameObject model = Art("Prop_KitchenSink", root.transform, 1.4f);
        ColliderFor(root, model, false);
        SinkInteraction sink = root.AddComponent<SinkInteraction>();
        Set(
            sink,
            "interactionPoint",
            Point(root.transform, "InteractionPoint", new Vector3(0, 0.45f, 0.85f))
        );
        Save(root, "QuestSink");
    }

    private static void CreateStove()
    {
        GameObject root = new("QuestStove");
        GameObject model = Art("Prop_SurfaceStove_01", root.transform, 1.2f);
        ColliderFor(root, model, false);
        CookingStation station = root.AddComponent<CookingStation>();
        Set(
            station,
            "interactionPoint",
            Point(root.transform, "InteractionPoint", new Vector3(0, 0.45f, 0.85f))
        );
        Transform meal = Point(root.transform, "MealVisuals", Vector3.zero);
        GameObject pot = Art("CookingPot", meal, 0.44f);
        GameObject soup = Art("CookingPot_Soup", meal, 0.44f);
        GameObject raw = Art("Sausage_Raw", meal, 0.28f);
        GameObject cooked = Art("Sausage_Cooked", meal, 0.28f);
        raw.transform.localPosition += Vector3.up * 0.14f;
        cooked.transform.localPosition += Vector3.up * 0.14f;
        meal.localPosition = new Vector3(0, BoundsOf(model).max.y + 0.015f, 0);
        Set(station, "mealVisuals", meal.gameObject);
        Set(station, "dryPot", pot);
        Set(station, "filledPot", soup);
        Set(station, "rawSausage", raw);
        Set(station, "cookedSausage", cooked);
        Set(station, "effectPoint", Point(meal, "SteamPoint", new Vector3(0, 0.25f, 0)));
        Set(station, "cloudMaterial", cloudMaterial);
        Set(
            station,
            "boilingLoop",
            AssetDatabase.LoadAssetAtPath<AudioClip>(
                "Assets/_Project/Audio/Clips/Sausage Boiling.ogg"
            )
        );
        meal.gameObject.SetActive(false);
        Save(root, "QuestStove");
    }

    private static void CreateWaterDispenser()
    {
        GameObject root = new("QuestWaterDispenser");
        GameObject model = Art("Prop_WaterDispenser", root.transform, 1.5f);
        ColliderFor(root, model, false);
        SinkInteraction sink = root.AddComponent<SinkInteraction>();
        Set(
            sink,
            "interactionPoint",
            Point(root.transform, "InteractionPoint", new Vector3(0, 0.4f, 0.7f))
        );
        Save(root, "QuestWaterDispenser");
    }

    private static IEnumerable<T> Components<T>(Scene scene)
        where T : Component =>
        scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true));

    private static void ConfigureScene(string path, bool anomalous)
    {
        Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        GameObject old = scene
            .GetRootGameObjects()
            .FirstOrDefault(go => go.name == "Dormitory Story");
        if (old != null)
            Object.DestroyImmediate(old);
        GameObject oldMenu = scene
            .GetRootGameObjects()
            .FirstOrDefault(go => go.name == "Intro Attempt Menu");
        if (oldMenu != null)
            Object.DestroyImmediate(oldMenu);
        PlayerInputReader player = Components<PlayerInputReader>(scene).First();
        ThirdPersonCamera camera = Components<ThirdPersonCamera>(scene).First();
        Transform kitchen = Components<Transform>(scene)
            .First(t => t.name == (anomalous ? "Start Kitchen" : "Kitchen"));
        if (!anomalous)
        {
            CaptureFurniture(
                kitchen,
                "SurfaceStove",
                out stovePosition,
                out stoveRotation,
                new Vector3(-2, 0, 2)
            );
            CaptureFurniture(
                kitchen,
                "KitchenSink",
                out sinkPosition,
                out sinkRotation,
                new Vector3(2, 0, 2)
            );
        }
        foreach (Transform child in kitchen.GetComponentsInChildren<Transform>(true).ToArray())
        {
            if (child == null || child == kitchen)
                continue;
            if (
                child.name.StartsWith("QuestStove")
                || child.name.StartsWith("QuestSink")
                || child.name.StartsWith("QuestWaterDispenser")
            )
                Object.DestroyImmediate(child.gameObject);
            else if (child.name.Contains("SurfaceStove") || child.name.Contains("KitchenSink"))
            {
                child.gameObject.SetActive(false);
                PrefabUtility.RecordPrefabInstancePropertyModifications(child.gameObject);
            }
        }
        GameObject stove = Place("QuestStove", kitchen, stovePosition, stoveRotation);
        GameObject sink = Place("QuestSink", kitchen, sinkPosition, sinkRotation);
        GameObject dispenser = Place(
            "QuestWaterDispenser",
            kitchen,
            new Vector3(-3.1f, 0, -1.5f),
            Quaternion.identity
        );
        FaceInteraction(stove, kitchen);
        FaceInteraction(sink, kitchen);
        FaceInteraction(dispenser, kitchen);
        // В аномалии кухня остаётся той же, но еда уже исчезла и повторная готовка недоступна.
        if (anomalous)
        {
            stove.GetComponent<CookingStation>().enabled = false;
            sink.GetComponent<SinkInteraction>().enabled = false;
            dispenser.GetComponent<SinkInteraction>().enabled = false;
        }
        if (player.GetComponent<CookingInventory>() == null)
            player.gameObject.AddComponent<CookingInventory>();
        if (player.GetComponent<PlayerInteraction>() == null)
            player.gameObject.AddComponent<PlayerInteraction>();
        GameObject system = new("Dormitory Story");
        ObjectiveNotebook notebook = system.AddComponent<ObjectiveNotebook>();
        Set(notebook, "font", font);
        Set(
            notebook,
            "background",
            AssetDatabase.LoadAssetAtPath<Sprite>(
                "Assets/_Project/Features/UI/Textures/NotebookBackground.png"
            )
        );
        LevelEntryBootstrap bootstrap = system.AddComponent<LevelEntryBootstrap>();
        Set(bootstrap, "anomalous", anomalous);
        Set(bootstrap, "player", player);
        Set(bootstrap, "playerCamera", camera);
        Set(bootstrap, "kitchenAnchor", kitchen);
        Set(bootstrap, "notebook", notebook);
        if (!anomalous)
        {
            DormitoryIntroScenario scenario = system.AddComponent<DormitoryIntroScenario>();
            Set(scenario, "player", player);
            Set(scenario, "playerCamera", camera);
            Set(scenario, "kitchenAnchor", kitchen);
            Set(scenario, "notebook", notebook);
            Set(
                scenario,
                "corridorNoise",
                AssetDatabase.LoadAssetAtPath<AudioClip>(
                    "Assets/_Project/Audio/Clips/Monster Chase Pipe.wav"
                )
            );
            SerializedObject so = new(scenario);
            Light[] lamps = Components<Light>(scene)
                .Where(l => Vector3.Distance(l.transform.position, kitchen.position) < 20f)
                .ToArray();
            SerializedProperty array = so.FindProperty("flickerLights");
            array.arraySize = lamps.Length;
            for (int i = 0; i < lamps.Length; i++)
                array.GetArrayElementAtIndex(i).objectReferenceValue = lamps[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            Set(bootstrap, "scenario", scenario);
            LevelAttempt attempt = system.AddComponent<LevelAttempt>();
            Set(attempt, "playerInput", player);
            GameObject menu = (GameObject)
                PrefabUtility.InstantiatePrefab(
                    AssetDatabase.LoadAssetAtPath<GameObject>(
                        "Assets/_Project/Features/UI/Prefabs/LevelAttemptMenu.prefab"
                    )
                );
            Set(menu.GetComponentInChildren<LevelAttemptMenu>(true), "attempt", attempt);
            menu.name = "Intro Attempt Menu";
            Transform room = Components<Transform>(scene).First(t => t.name == "Kitten Room");
            player.transform.position = room.TransformPoint(new Vector3(0, 0.05f, -0.5f));
            player.transform.rotation = room.rotation;
            PrefabUtility.RecordPrefabInstancePropertyModifications(player.transform);
            Transform spawn = Components<Transform>(scene)
                .FirstOrDefault(t => t.name == "Player Spawn");
            if (spawn != null)
                spawn.SetPositionAndRotation(player.transform.position, player.transform.rotation);
            Transform lounge = Components<Transform>(scene).First(t => t.name == "Common Lounge");
            Transform pocket = Components<Transform>(scene).First(t => t.name == "Hide Pocket");
            Place(
                "QuestPot",
                system.transform,
                FreeSpot(lounge, new Vector3(-2, 0.05f, 0)),
                Quaternion.identity,
                true
            );
            Place(
                "QuestSausage",
                system.transform,
                FreeSpot(pocket, new Vector3(1.7f, 0.05f, 1.4f)),
                Quaternion.identity,
                true
            );
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    private static Vector3 FreeSpot(Transform room, Vector3 preferred)
    {
        Physics.SyncTransforms();
        foreach (
            Vector3 offset in new[]
            {
                preferred,
                Vector3.zero,
                new Vector3(-1, 0, 1),
                new Vector3(1, 0, -1),
            }
        )
        {
            Vector3 position = room.TransformPoint(new Vector3(offset.x, 0.05f, offset.z));
            if (
                !Physics.CheckSphere(
                    position + Vector3.up * 0.3f,
                    0.24f,
                    Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore
                )
            )
                return position;
        }
        return room.position + Vector3.up * 0.05f;
    }

    private static void CaptureFurniture(
        Transform kitchen,
        string fragment,
        out Vector3 position,
        out Quaternion rotation,
        Vector3 fallback
    )
    {
        Transform model = kitchen
            .GetComponentsInChildren<Transform>(true)
            .FirstOrDefault(t => t.name.Contains(fragment) && !t.name.StartsWith("Quest"));
        if (model == null)
        {
            position = fallback;
            rotation = Quaternion.identity;
            return;
        }
        Bounds bounds = BoundsOf(model.gameObject);
        position = kitchen.InverseTransformPoint(
            new Vector3(bounds.center.x, bounds.min.y, bounds.center.z)
        );
        rotation = Quaternion.Inverse(kitchen.rotation) * model.rotation;
    }

    private static GameObject Place(
        string name,
        Transform parent,
        Vector3 position,
        Quaternion rotation,
        bool world = false
    )
    {
        GameObject go = (GameObject)
            PrefabUtility.InstantiatePrefab(
                AssetDatabase.LoadAssetAtPath<GameObject>(Output + name + ".prefab")
            );
        go.transform.SetParent(parent, false);
        if (world)
            go.transform.position = position;
        else
            go.transform.localPosition = position;
        go.transform.localRotation = rotation;
        PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
        return go;
    }

    private static void FaceInteraction(GameObject go, Transform kitchen)
    {
        Transform point = go.transform.Find("InteractionPoint");
        Vector3 inward = kitchen.position - go.transform.position;
        inward.y = 0f;
        if (inward.sqrMagnitude < 0.01f)
            inward = go.transform.forward;
        point.position = go.transform.position + inward.normalized * 0.9f + Vector3.up * 0.4f;
        PrefabUtility.RecordPrefabInstancePropertyModifications(point);
    }

    private static void Set(Object target, string field, Object value)
    {
        SerializedObject so = new(target);
        so.FindProperty(field).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(target);
    }

    private static void Set(Object target, string field, bool value)
    {
        SerializedObject so = new(target);
        so.FindProperty(field).boolValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(target);
    }

    private static void Set(Object target, string field, string value)
    {
        SerializedObject so = new(target);
        so.FindProperty(field).stringValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(target);
    }
}
