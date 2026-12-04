using Unity.VisualScripting.FullSerializer;
using UnityEngine;

public class Wall_spawner_scratch : MonoBehaviour
{
    [Header("Spawner preferences")]
    public float spawn_range = 10f;

    [Header("Wall preferences")]
    public Material material;
    public float base_thickness = 1f;
    public float base_speed = 8f;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        pattern_random_gates();
    }

    // Update is called once per frame
    void Update()
    {
        
    }

    void pattern_random_gates()
    {
        int repeats = Random.Range(2, 6);
        float gates_space = 5f;
        for (int r = 0; r < repeats; r++)
        {
            int freeSector = Random.Range(0, 6);
            for (int w = 0; w < 6; w++)
            {
                if (w == freeSector) continue;
                spawnSignleWall(w, spawn_range + r * gates_space, base_thickness, base_speed);
            }
        }
    }

    void pattern_contradicting_gates()
    {
        int repeats = Random.Range(2, 6);
        int freeSector = Random.Range(0, 6);
        float gates_space = 5f;
        for (int r = 0; r < repeats; r++)
        {
            freeSector = (freeSector + 3) % 6;
            for (int w = 0; w < 6; w++)
            {
                if (w == freeSector) continue;
                spawnSignleWall(w, spawn_range + r * gates_space, base_thickness, base_speed);
            }
        }
    }

    void pattern_alternating()
    {
        int sector = Random.Range(0, 6);
        int sector_2 = sector + 1;
        for (int s = 0; s < 6; s++)
        {
            if (s == sector || s == sector_2) continue;
            spawnSignleWall(s, spawn_range, 30, base_speed);
        }
        float space = base_thickness * 4;
        for (int i = 0; i < 5; i++)
        {
            // if (i % 2 == 0)
            // spawnSignleWall(sector)
        }
    }


    void spawnSignleWall(int sector_index, float spawn_radius, float thickness, float speed)
    {
        GameObject wallObj = new GameObject("wall");
        Wall_scratch wall = wallObj.AddComponent<Wall_scratch>();
        wall.InitWall(sector_index, spawn_radius, spawn_radius + thickness, speed, material);
    }
}
