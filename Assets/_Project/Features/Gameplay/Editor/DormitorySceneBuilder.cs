using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>Собирает спокойный этаж по согласованной схеме из существующих модулей.</summary>
public static class DormitorySceneBuilder
{
    private const string Modules = "Assets/_Project/Levels/Level01/Prefabs/";
    private const string ScenePath = "Assets/_Project/Levels/Dormitory01.unity";
    private static Material wall;
    private static Material floor;
    private static Material ceiling;

    /// <summary>Точка входа для проверочной сборки сцены в Unity batch mode.</summary>
    public static void BuildAndValidate()
    {
        Build();
        Validate();
        Debug.Log("DORMITORY_BUILD_OK");
    }

    [MenuItem("Pervachok/Dormitory/Rebuild Dormitory01")]
    private static void BuildFromMenu()
    {
        if (
            !EditorUtility.DisplayDialog(
                "Пересобрать Dormitory01?",
                "Существующее содержимое Dormitory01 будет заменено. Префабы комнат сохранятся.",
                "Пересобрать",
                "Отмена"
            )
        )
            return;
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            BuildAndValidate();
    }

    private static void Build()
    {
        GameObject straight = AssetDatabase.LoadAssetAtPath<GameObject>(
            Modules + "CorridorStraightWithoutDoors.prefab"
        );
        wall = straight.transform.Find("West Wall").GetComponent<Renderer>().sharedMaterial;
        floor = straight.transform.Find("Floor").GetComponent<Renderer>().sharedMaterial;
        ceiling = straight.transform.Find("Ceiling").GetComponent<Renderer>().sharedMaterial;
        CreateDeadEnd();
        CreateRoomOpening();
        CreateElevator();

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.42f, 0.4f, 0.37f);
        RenderSettings.fog = false;
        Transform environment = Group("Environment");
        Transform hall = Group("Central Hall", environment);
        GameObject hallModule = Instance("CentralRoomWide", hall, Vector3.zero, 0f, "Hall Shell");
        // Холл оставляем свободным: лифт и подходы требуют места с обеих сторон.
        Transform hallFurniture = hallModule.transform.Find("Furniture");
        if (hallFurniture != null)
            Object.DestroyImmediate(hallFurniture.gameObject);

        Transform corridors = Group("Corridors - 7 x 4 m per wing", environment);
        BuildWing("North - Kitchen", corridors, Vector3.forward, 0f, 4);
        BuildWing("East - Kitten Room", corridors, Vector3.right, 90f, 5);
        BuildWing("South - Lounge", corridors, Vector3.back, 180f, -1);
        BuildWing("West - Hide Pocket", corridors, Vector3.left, -90f, 1);

        Transform rooms = Group("Rooms", environment);
        GameObject kitchen = Instance(
            "KitchenRoom",
            rooms,
            new Vector3(6.5f, 0f, 25f),
            90f,
            "Kitchen"
        );
        GameObject kitten = Instance(
            "KittenRoom",
            rooms,
            new Vector3(29f, 0f, -5.5f),
            180f,
            "Kitten Room"
        );
        GameObject lounge = Instance(
            "LoungeRoom",
            rooms,
            new Vector3(0f, 0f, -39.5f),
            180f,
            "Common Lounge"
        );
        GameObject toilet = Instance(
            "HidePocket",
            rooms,
            new Vector3(-13f, 0f, 5.5f),
            0f,
            "Hide Pocket"
        );
        // В авторском префабе котёнка стены были сдвинуты. Исправление только экземпляра:
        // согласуем проём с коридором, не меняя мебель или исходный ассет комнаты.
        SetGeometry(
            kitten.transform,
            "South Wall A",
            new Vector3(-2.05f, 1.5f, -3.25f),
            new Vector3(1.9f, 3f, 0.5f)
        );
        SetGeometry(
            kitten.transform,
            "South Wall B",
            new Vector3(2.05f, 1.5f, -3.25f),
            new Vector3(1.9f, 3f, 0.5f)
        );

        Transform ends = Group("Dead Ends", environment);
        Instance("CorridorDeadEnd", ends, new Vector3(0f, 0f, 35f), 180f, "North End Wall");
        Instance("CorridorDeadEnd", ends, new Vector3(35f, 0f, 0f), -90f, "East End Wall");
        Instance("CorridorDeadEnd", ends, new Vector3(-35f, 0f, 0f), 90f, "West End Wall");
        ElevatorDoors elevator = Instance(
                "Elevator",
                hall,
                new Vector3(3f, 0f, -1f),
                0f,
                "Elevator"
            )
            .GetComponent<ElevatorDoors>();

        Transform lighting = Group("Lighting");
        AddLight(lighting, new Vector3(-3f, 2.8f, 1f), 11f, 3f);
        AddLight(lighting, new Vector3(3f, 2.8f, 4f), 10f, 2.5f);
        foreach (
            Vector3 direction in new[]
            {
                Vector3.forward,
                Vector3.right,
                Vector3.back,
                Vector3.left,
            }
        )
            for (int i = 0; i < 7; i += 2)
                AddLight(lighting, direction * (9f + i * 4f) + Vector3.up * 2.8f, 8f, 2f);
        AddLight(lighting, kitchen.transform.position + Vector3.up * 2.8f, 9f, 3f);
        AddLight(lighting, kitten.transform.position + Vector3.up * 2.8f, 7f, 2f);
        AddLight(lighting, lounge.transform.position + Vector3.up * 2.8f, 10f, 3f);
        AddLight(lighting, toilet.transform.position + Vector3.up * 2.8f, 6f, 2f);

        Transform gameplay = Group("Player and Camera");
        GameObject player = (GameObject)
            PrefabUtility.InstantiatePrefab(
                AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/_Project/Features/Player/Prefabs/Player.prefab"
                )
            );
        player.transform.SetParent(gameplay, false);
        player.transform.SetPositionAndRotation(new Vector3(29f, 0f, -3.5f), Quaternion.identity);
        PlayerElevatorInteraction interaction = player.AddComponent<PlayerElevatorInteraction>();
        SerializedObject interactionData = new(interaction);
        SerializedProperty elevatorList = interactionData.FindProperty("elevators");
        elevatorList.arraySize = 1;
        elevatorList.GetArrayElementAtIndex(0).objectReferenceValue = elevator;
        interactionData.ApplyModifiedPropertiesWithoutUndo();

        GameObject cameraObject = new(
            "Main Camera",
            typeof(Camera),
            typeof(AudioListener),
            typeof(UniversalAdditionalCameraData),
            typeof(ThirdPersonCamera)
        );
        cameraObject.tag = "MainCamera";
        cameraObject.transform.SetParent(gameplay, false);
        Camera camera = cameraObject.GetComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.16f, 0.17f, 0.18f);
        camera.nearClipPlane = 0.05f;
        camera.farClipPlane = 150f;
        camera.fieldOfView = 60f;
        cameraObject.GetComponent<UniversalAdditionalCameraData>().SetRenderer(0);
        Assign(
            cameraObject.GetComponent<ThirdPersonCamera>(),
            "target",
            player.GetComponent<PlayerInputReader>()
        );
        cameraObject.transform.SetPositionAndRotation(
            new Vector3(29f, 1.8f, -5.5f),
            Quaternion.Euler(12f, 0f, 0f)
        );
        CreatePrompt(interaction);

        Transform markers = Group("Route Markers");
        Marker(markers, "Player Spawn", player.transform.position);
        Marker(markers, "Elevator Approach", new Vector3(3f, 0f, -4f));
        Marker(markers, "Kitchen Entrance", new Vector3(2f, 0f, 25f));
        Marker(markers, "Kitten Room Entrance", new Vector3(29f, 0f, -2f));
        Marker(markers, "Common Lounge Entrance", new Vector3(0f, 0f, -35f));
        Marker(markers, "Hide Pocket Entrance", new Vector3(-13f, 0f, 2f));
        AddFurnitureColliders(environment);
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
    }

    /// <summary>Исправляет текущую сцену без пересборки и потери ручных изменений.</summary>
    [MenuItem("Pervachok/Dormitory/Repair Hide Pocket and Furniture")]
    public static void RepairHidePocketAndFurniture()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Stop Play Mode before repairing Dormitory01.");
        if (SceneManager.GetActiveScene().path != ScenePath)
            throw new InvalidOperationException("Open Dormitory01 before repairing it.");

        Transform rooms = GameObject.Find("Environment/Rooms").transform;
        Transform previous = rooms.Find("Toilet");
        if (previous != null)
        {
            // Сначала создаём замену, чтобы отсутствие ассета не удалило существующую комнату.
            GameObject replacement = Instance(
                "HidePocket",
                rooms,
                new Vector3(-13f, 0f, 5.5f),
                0f,
                "Hide Pocket"
            );
            Undo.RegisterCreatedObjectUndo(replacement, "Replace toilet with HidePocket");
            Undo.DestroyObjectImmediate(previous.gameObject);
        }

        Transform corridors = GameObject.Find("Environment/Corridors - 7 x 4 m per wing").transform;
        Transform west = corridors.Find("West - Toilet");
        if (west != null)
        {
            Undo.RecordObject(west.gameObject, "Rename west wing");
            west.name = "West - Hide Pocket";
        }

        GameObject marker = GameObject.Find("Route Markers/Toilet Entrance");
        if (marker != null)
        {
            Undo.RecordObject(marker, "Rename entrance marker");
            marker.name = "Hide Pocket Entrance";
        }

        int added = AddFurnitureColliders(GameObject.Find("Environment").transform);
        Physics.SyncTransforms();
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        Debug.Log($"DORMITORY_REPAIR_OK: HidePocket connected; {added} furniture colliders added.");
    }

    private static int AddFurnitureColliders(Transform environment)
    {
        int added = 0;
        foreach (Transform group in environment.GetComponentsInChildren<Transform>(true))
        {
            if (group.name != "Furniture" && group.name != "Forniture")
                continue;
            foreach (MeshFilter mesh in group.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mesh.sharedMesh == null)
                    continue;
                // Существующие физические коллайдеры сохраняем; триггеры проход не блокируют.
                if (
                    mesh.GetComponents<Collider>()
                        .Any(collider => collider.enabled && !collider.isTrigger)
                )
                    continue;

                // Точная форма сохраняет промежутки между ножками столов и стульев.
                MeshCollider collider = Undo.AddComponent<MeshCollider>(mesh.gameObject);
                collider.sharedMesh = mesh.sharedMesh;
                collider.isTrigger = false;
                collider.convex = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(collider);
                added++;
            }
        }
        return added;
    }

    private static void BuildWing(
        string name,
        Transform parent,
        Vector3 direction,
        float yaw,
        int openingIndex
    )
    {
        Transform wing = Group(name, parent);
        for (int i = 0; i < 7; i++)
        {
            string prefab =
                i == openingIndex ? "CorridorRoomOpening"
                : i % 2 == 0 ? "CorridorStraightWithoutDoors"
                : "CorridorStraight";
            Instance(
                prefab,
                wing,
                direction * (9f + i * 4f),
                yaw,
                $"Section {i + 1:00} - {prefab}"
            );
        }
    }

    private static void CreateDeadEnd()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(Modules + "CorridorCap.prefab");
        try
        {
            root.name = "CorridorDeadEnd";
            root.transform.Find("Wall").GetComponent<Renderer>().sharedMaterial = wall;
            PrefabUtility.SaveAsPrefabAsset(root, Modules + "CorridorDeadEnd.prefab");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void CreateRoomOpening()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(Modules + "CorridorSideOpening.prefab");
        try
        {
            root.name = "CorridorRoomOpening";
            SetGeometry(
                root.transform,
                "East Wall North",
                new Vector3(1.75f, 1.5f, 1.55f),
                new Vector3(0.5f, 3f, 0.9f)
            );
            SetGeometry(
                root.transform,
                "East Wall South",
                new Vector3(1.75f, 1.5f, -1.55f),
                new Vector3(0.5f, 3f, 0.9f)
            );
            SetGeometry(
                root.transform,
                "East Lintel",
                new Vector3(1.75f, 2.65f, 0f),
                new Vector3(0.5f, 0.7f, 2.2f)
            );
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>())
                renderer.sharedMaterial =
                    renderer.name == "Floor" ? floor
                    : renderer.name == "Ceiling" ? ceiling
                    : wall;
            PrefabUtility.SaveAsPrefabAsset(root, Modules + "CorridorRoomOpening.prefab");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void CreateElevator()
    {
        Material steel = LoadOrCreateMaterial(
            "ElevatorSteel",
            new Color(0.39f, 0.41f, 0.43f),
            0.65f
        );
        Material trim = LoadOrCreateMaterial("ElevatorFrame", new Color(0.12f, 0.13f, 0.14f), 0.3f);
        GameObject root = new("Elevator");
        try
        {
            Cube(
                root.transform,
                "Floor",
                new Vector3(0f, -0.1f, 0f),
                new Vector3(3.6f, 0.2f, 3.6f),
                floor
            );
            Cube(
                root.transform,
                "Ceiling",
                new Vector3(0f, 3.1f, 0f),
                new Vector3(3.6f, 0.2f, 3.6f),
                ceiling
            );
            Cube(
                root.transform,
                "Back Wall",
                new Vector3(0f, 1.5f, 1.65f),
                new Vector3(3.6f, 3f, 0.3f),
                steel
            );
            Cube(
                root.transform,
                "Left Wall",
                new Vector3(-1.65f, 1.5f, 0f),
                new Vector3(0.3f, 3f, 3f),
                steel
            );
            Cube(
                root.transform,
                "Right Wall",
                new Vector3(1.65f, 1.5f, 0f),
                new Vector3(0.3f, 3f, 3f),
                steel
            );
            Cube(
                root.transform,
                "Left Jamb",
                new Vector3(-1.45f, 1.15f, -1.65f),
                new Vector3(0.7f, 2.3f, 0.3f),
                trim
            );
            Cube(
                root.transform,
                "Right Jamb",
                new Vector3(1.45f, 1.15f, -1.65f),
                new Vector3(0.7f, 2.3f, 0.3f),
                trim
            );
            Cube(
                root.transform,
                "Lintel",
                new Vector3(0f, 2.65f, -1.65f),
                new Vector3(3.6f, 0.7f, 0.3f),
                trim
            );
            Transform left = Cube(
                root.transform,
                "Left Sliding Door",
                new Vector3(-0.55f, 1.15f, -1.64f),
                new Vector3(1.1f, 2.3f, 0.12f),
                steel
            ).transform;
            Transform right = Cube(
                root.transform,
                "Right Sliding Door",
                new Vector3(0.55f, 1.15f, -1.64f),
                new Vector3(1.1f, 2.3f, 0.12f),
                steel
            ).transform;
            Cube(
                root.transform,
                "Call Panel",
                new Vector3(1.44f, 1.15f, -1.84f),
                new Vector3(0.16f, 0.3f, 0.08f),
                steel
            );
            Transform point = Marker(
                root.transform,
                "Interaction Point",
                new Vector3(0f, 0.95f, -2.05f)
            );
            Marker(root.transform, "Port South", new Vector3(0f, 0f, -1.8f));
            ElevatorDoors doors = root.AddComponent<ElevatorDoors>();
            Assign(doors, "leftDoor", left);
            Assign(doors, "rightDoor", right);
            Assign(doors, "interactionPoint", point);
            PrefabUtility.SaveAsPrefabAsset(root, Modules + "Elevator.prefab");
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    private static void CreatePrompt(PlayerElevatorInteraction interaction)
    {
        GameObject canvasObject = new(
            "Elevator Prompt",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(ElevatorInteractionPrompt)
        );
        canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        canvasObject.GetComponent<Canvas>().sortingOrder = 10;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        GameObject panel = new("Prompt Panel", typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(canvasObject.transform, false);
        RectTransform rect = panel.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, 55f);
        rect.sizeDelta = new Vector2(440f, 62f);
        panel.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.8f);
        panel.GetComponent<Image>().raycastTarget = false;
        GameObject textObject = new(
            "E - Open Elevator",
            typeof(RectTransform),
            typeof(TextMeshProUGUI)
        );
        textObject.transform.SetParent(panel.transform, false);
        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = textRect.offsetMax = Vector2.zero;
        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
            AssetDatabase.GUIDToAssetPath("2e498d1c8094910479dc3e1b768306a4")
        );
        text.text = "E — открыть лифт";
        text.fontSize = 30f;
        text.color = Color.white;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        Assign(canvasObject.GetComponent<ElevatorInteractionPrompt>(), "interaction", interaction);
        Assign(canvasObject.GetComponent<ElevatorInteractionPrompt>(), "prompt", panel);
        panel.SetActive(false);
    }

    /// <summary>Проверяет полноту сцены и свободный проход по основным маршрутам.</summary>
    public static void Validate()
    {
        if (SceneManager.GetActiveScene().path != ScenePath)
            EditorSceneManager.OpenScene(ScenePath);
        Physics.SyncTransforms();
        Transform corridors = GameObject.Find("Environment/Corridors - 7 x 4 m per wing").transform;
        if (
            corridors.childCount != 4
            || corridors.Cast<Transform>().Any(wing => wing.childCount != 7)
        )
            throw new InvalidOperationException("Expected four wings of seven corridor modules.");
        if (Object.FindObjectsByType<ElevatorDoors>().Length != 1)
            throw new InvalidOperationException("Expected one elevator.");
        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(child.gameObject) > 0)
                throw new InvalidOperationException("Missing script: " + child.name);
        foreach (
            Vector3 direction in new[]
            {
                Vector3.forward,
                Vector3.right,
                Vector3.back,
                Vector3.left,
            }
        )
            CheckSegment(direction * 7f, direction * 34f);
        CheckSegment(new Vector3(0f, 0f, 25f), new Vector3(5f, 0f, 25f));
        CheckSegment(new Vector3(29f, 0f, 0f), new Vector3(29f, 0f, -3.5f));
        CheckSegment(new Vector3(0f, 0f, -34f), new Vector3(0f, 0f, -38f));
        CheckSegment(new Vector3(-13f, 0f, 0f), new Vector3(-13f, 0f, 4f));
        Debug.Log(
            "DORMITORY_VALIDATION_OK: four 28 m wings; room entrances clear; scripts resolved."
        );
    }

    private static void CheckSegment(Vector3 start, Vector3 end)
    {
        RaycastHit[] hits = Physics.SphereCastAll(
            start + Vector3.up * 0.95f,
            0.3f,
            (end - start).normalized,
            (end - start).magnitude,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore
        );
        foreach (RaycastHit hit in hits)
            if (hit.collider.GetComponentInParent<PlayerInputReader>() == null)
                throw new InvalidOperationException(
                    $"Blocked route {start} -> {end}: {hit.collider.name} at {hit.point}"
                );
    }

    private static Material LoadOrCreateMaterial(string name, Color color, float metallic)
    {
        string path = "Assets/_Project/Levels/Level01/Materials/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, path);
        }
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Metallic", metallic);
        material.SetFloat("_Smoothness", 0.3f);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static GameObject Cube(
        Transform parent,
        string name,
        Vector3 position,
        Vector3 scale,
        Material material
    )
    {
        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = name;
        cube.transform.SetParent(parent, false);
        cube.transform.localPosition = position;
        cube.transform.localScale = scale;
        cube.GetComponent<Renderer>().sharedMaterial = material;
        return cube;
    }

    private static void SetGeometry(Transform root, string name, Vector3 position, Vector3 scale)
    {
        Transform child = root.Find(name);
        if (child == null)
            throw new InvalidOperationException("Missing module part: " + name);
        child.localPosition = position;
        child.localScale = scale;
    }

    private static GameObject Instance(
        string prefab,
        Transform parent,
        Vector3 position,
        float yaw,
        string name
    )
    {
        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(Modules + prefab + ".prefab");
        if (asset == null)
            throw new InvalidOperationException("Missing prefab: " + prefab);
        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(asset);
        instance.name = name;
        instance.transform.SetParent(parent, false);
        instance.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        return instance;
    }

    private static Transform Group(string name, Transform parent = null)
    {
        Transform group = new GameObject(name).transform;
        group.SetParent(parent, false);
        return group;
    }

    private static Transform Marker(Transform parent, string name, Vector3 position)
    {
        Transform marker = Group(name, parent);
        marker.localPosition = position;
        return marker;
    }

    private static void AddLight(Transform parent, Vector3 position, float range, float intensity)
    {
        GameObject source = new("Ceiling Light", typeof(Light));
        source.transform.SetParent(parent, false);
        source.transform.position = position;
        Light light = source.GetComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, 0.94f, 0.83f);
        light.range = range;
        light.intensity = intensity;
        light.shadows = LightShadows.None;
    }

    private static void Assign(Object component, string field, Object value)
    {
        SerializedObject data = new(component);
        data.FindProperty(field).objectReferenceValue = value;
        data.ApplyModifiedPropertiesWithoutUndo();
    }
}
