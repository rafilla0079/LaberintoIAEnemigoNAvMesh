using System.Collections.Generic;
using UnityEngine;
using Unity.AI.Navigation;

public class MazeGenerator : MonoBehaviour
{
    [Header("Dimensiones del Laberinto")]
    public int width = 8;
    public int height = 8;
    public float cellSize = 4f;
    public float wallHeight = 3.5f;

    [Header("Prefabs / Materiales")]
    public Material wallMaterial;
    public Material floorMaterial;
    public Material ceilingMaterial;
    public bool generateCeiling = true;

    [Header("Colisiones y Rendimiento")]
    public PhysicsMaterial wallPhysicsMaterial;
    public bool markAsStatic = true;

    [Header("Navegación (NavMesh)")]
    public NavMeshSurface navMeshSurface;

    [Header("Iluminación Ambiental")]
    [Range(0f, 1f)] public float lightSpawnChance = 0.25f;
    public Color lightColor = new Color(1f, 0.92f, 0.75f);
    public float lightIntensity = 2.5f;
    public float lightRange = 8f;

    [Header("Activación por Jugador")]
    public string playerTag = "Player";
    public float triggerRadius = 5.5f;
    public bool turnOffWhenLeaving = false;

    private const string MazeHolderName = "Generated_Maze";
    private Cell[,] grid;

    private class Cell
    {
        public bool visited = false;
        public bool wallNorth = true;
        public bool wallSouth = true;
        public bool wallEast = true;
        public bool wallWest = true;
    }

    void Start()
    {
        GenerateMaze();
    }

    [ContextMenu("Generar Laberinto")]
    public void GenerateMaze()
    {
        ClearMaze();
        GenerateMazeData();
        BuildMazeGeometry();
        BakeMazeNavMesh();
    }

    [ContextMenu("Limpiar Laberinto")]
    public void ClearMaze()
    {
        Transform existing = transform.Find(MazeHolderName);
        if (existing != null)
        {
            if (Application.isPlaying)
                Destroy(existing.gameObject);
            else
                DestroyImmediate(existing.gameObject);
        }

        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            Transform child = transform.GetChild(i);
            if (child.name == MazeHolderName)
            {
                if (Application.isPlaying)
                    Destroy(child.gameObject);
                else
                    DestroyImmediate(child.gameObject);
            }
        }
    }

    // 1. Algoritmo Recursive Backtracker para generar los caminos
    void GenerateMazeData()
    {
        grid = new Cell[width, height];
        for (int x = 0; x < width; x++)
            for (int y = 0; y < height; y++)
                grid[x, y] = new Cell();

        Stack<Vector2Int> stack = new Stack<Vector2Int>();
        Vector2Int current = new Vector2Int(0, 0);
        grid[0, 0].visited = true;
        stack.Push(current);

        while (stack.Count > 0)
        {
            current = stack.Pop();
            List<Vector2Int> unvisitedNeighbors = GetUnvisitedNeighbors(current);

            if (unvisitedNeighbors.Count > 0)
            {
                stack.Push(current);
                Vector2Int chosen = unvisitedNeighbors[Random.Range(0, unvisitedNeighbors.Count)];
                RemoveWallBetween(current, chosen);
                grid[chosen.x, chosen.y].visited = true;
                stack.Push(chosen);
            }
        }
    }

    List<Vector2Int> GetUnvisitedNeighbors(Vector2Int pos)
    {
        List<Vector2Int> list = new List<Vector2Int>();
        if (pos.y + 1 < height && !grid[pos.x, pos.y + 1].visited) list.Add(new Vector2Int(pos.x, pos.y + 1)); // Norte
        if (pos.y - 1 >= 0 && !grid[pos.x, pos.y - 1].visited) list.Add(new Vector2Int(pos.x, pos.y - 1));     // Sur
        if (pos.x + 1 < width && !grid[pos.x + 1, pos.y].visited) list.Add(new Vector2Int(pos.x + 1, pos.y));  // Este
        if (pos.x - 1 >= 0 && !grid[pos.x - 1, pos.y].visited) list.Add(new Vector2Int(pos.x - 1, pos.y));     // Oeste
        return list;
    }

    void RemoveWallBetween(Vector2Int a, Vector2Int b)
    {
        if (a.x == b.x)
        {
            if (a.y < b.y) { grid[a.x, a.y].wallNorth = false; grid[b.x, b.y].wallSouth = false; }
            else { grid[a.x, a.y].wallSouth = false; grid[b.x, b.y].wallNorth = false; }
        }
        else
        {
            if (a.x < b.x) { grid[a.x, a.y].wallEast = false; grid[b.x, b.y].wallWest = false; }
            else { grid[a.x, a.y].wallWest = false; grid[b.x, b.y].wallEast = false; }
        }
    }

    // 2. Construcción física del mundo 3D
    void BuildMazeGeometry()
    {
        GameObject mazeHolder = new GameObject(MazeHolderName);
        mazeHolder.transform.parent = transform;

        float halfCell = cellSize / 2f;
        float wallThickness = 0.25f;

        // Suelo
        CreateBox(
            "Floor",
            new Vector3((width * cellSize) / 2f - halfCell, -0.1f, (height * cellSize) / 2f - halfCell),
            new Vector3(width * cellSize, 0.2f, height * cellSize),
            floorMaterial,
            mazeHolder.transform,
            isWall: false
        );

        // Techo opcional
        if (generateCeiling)
        {
            CreateBox(
                "Ceiling",
                new Vector3((width * cellSize) / 2f - halfCell, wallHeight + 0.1f, (height * cellSize) / 2f - halfCell),
                new Vector3(width * cellSize, 0.2f, height * cellSize),
                ceilingMaterial,
                mazeHolder.transform,
                isWall: false
            );
        }

        // Generar paredes y luces celda por celda
        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                Vector3 cellCenter = new Vector3(x * cellSize, 0, y * cellSize);
                Cell c = grid[x, y];

                if (c.wallNorth)
                    CreateBox($"Wall_N_{x}_{y}", cellCenter + new Vector3(0, wallHeight / 2f, halfCell),
                              new Vector3(cellSize + wallThickness, wallHeight, wallThickness), wallMaterial, mazeHolder.transform, isWall: true);

                if (c.wallEast)
                    CreateBox($"Wall_E_{x}_{y}", cellCenter + new Vector3(halfCell, wallHeight / 2f, 0),
                              new Vector3(wallThickness, wallHeight, cellSize + wallThickness), wallMaterial, mazeHolder.transform, isWall: true);

                // Paredes exteriores Sur y Oeste
                if (y == 0 && c.wallSouth)
                    CreateBox($"Wall_S_{x}_{y}", cellCenter + new Vector3(0, wallHeight / 2f, -halfCell),
                              new Vector3(cellSize + wallThickness, wallHeight, wallThickness), wallMaterial, mazeHolder.transform, isWall: true);

                if (x == 0 && c.wallWest)
                    CreateBox($"Wall_W_{x}_{y}", cellCenter + new Vector3(-halfCell, wallHeight / 2f, 0),
                              new Vector3(wallThickness, wallHeight, cellSize + wallThickness), wallMaterial, mazeHolder.transform, isWall: true);

                // Instanciar luces apagadas a la espera del jugador
                if (Random.value < lightSpawnChance)
                {
                    SpawnFlickeringLight(cellCenter + new Vector3(0, wallHeight - 0.3f, 0), mazeHolder.transform);
                }
            }
        }
    }

    // 3. Hornear el NavMesh sobre el laberinto generado
    void BakeMazeNavMesh()
    {
        if (navMeshSurface == null)
        {
            navMeshSurface = GetComponent<NavMeshSurface>();
            if (navMeshSurface == null)
                navMeshSurface = gameObject.AddComponent<NavMeshSurface>();
        }

        navMeshSurface.collectObjects = CollectObjects.Children;
        navMeshSurface.BuildNavMesh();
    }

    void CreateBox(string name, Vector3 pos, Vector3 scale, Material mat, Transform parent, bool isWall, bool isTrigger = false)
    {
        GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obj.name = name;
        obj.transform.position = pos;
        obj.transform.localScale = scale;
        obj.transform.parent = parent;

        if (mat != null)
            obj.GetComponent<Renderer>().material = mat;

        // Asegurar y configurar explícitamente el BoxCollider
        BoxCollider box = obj.GetComponent<BoxCollider>();
        if (box == null)
            box = obj.AddComponent<BoxCollider>();

        box.isTrigger = isTrigger;

        if (isWall && wallPhysicsMaterial != null)
            box.sharedMaterial = wallPhysicsMaterial;

        if (markAsStatic)
            obj.isStatic = true;
    }

    void SpawnFlickeringLight(Vector3 pos, Transform parent)
    {
        GameObject lightObj = new GameObject("Maze_FlickerLight");
        lightObj.transform.position = pos;
        lightObj.transform.parent = parent;
        if (markAsStatic) lightObj.isStatic = false;

        Light l = lightObj.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = lightColor;
        l.intensity = lightIntensity;
        l.range = lightRange;
        l.shadows = LightShadows.Soft;
        l.enabled = false;

        SphereCollider trigger = lightObj.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.radius = triggerRadius;

        FlickeringLight flicker = lightObj.AddComponent<FlickeringLight>();
        flicker.baseIntensity = lightIntensity;
        flicker.isBroken = (Random.value < 0.4f);
        flicker.playerTag = playerTag;
        flicker.turnOffWhenLeaving = turnOffWhenLeaving;
        flicker.enabled = false;
    }
}

[RequireComponent(typeof(Light))]
public class FlickeringLight : MonoBehaviour
{
    public float baseIntensity = 2.5f;
    public bool isBroken = true;
    public string playerTag = "Player";
    public bool turnOffWhenLeaving = false;

    [Header("Ajustes de Parpadeo")]
    public float minIntensity = 0.1f;
    public float flickerSpeed = 15f;
    [Range(0f, 1f)] public float blackoutChance = 0.05f;

    private Light targetLight;
    private float randomOffset;
    private bool isActivated = false;

    void Awake()
    {
        targetLight = GetComponent<Light>();
        randomOffset = Random.Range(0f, 100f);
    }

    void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag(playerTag)) return;

        isActivated = true;
        if (targetLight != null)
            targetLight.enabled = true;
        enabled = true;
    }

    void OnTriggerExit(Collider other)
    {
        if (!turnOffWhenLeaving || !other.CompareTag(playerTag)) return;

        isActivated = false;
        if (targetLight != null)
            targetLight.enabled = false;
        enabled = false;
    }

    void Update()
    {
        if (!isActivated || targetLight == null || !targetLight.enabled) return;

        if (!isBroken)
        {
            float hum = Mathf.PerlinNoise(Time.time * 2f, randomOffset);
            targetLight.intensity = baseIntensity * Mathf.Lerp(0.92f, 1.05f, hum);
            return;
        }

        if (Random.value < blackoutChance)
        {
            targetLight.intensity = minIntensity;
        }
        else
        {
            float noise = Mathf.PerlinNoise(Time.time * flickerSpeed, randomOffset);
            targetLight.intensity = Mathf.Lerp(minIntensity, baseIntensity, noise);
        }
    }
}