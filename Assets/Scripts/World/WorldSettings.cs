using UnityEngine;
using UnityEngine.SceneManagement;

// Carries the menu's choices into the world scene
public class WorldSettings : MonoBehaviour
{
    public static WorldSettings Instance;

    private const int _WorldSceneIndex = 1;

    public WorldOptions Options = new WorldOptions();

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Options = new WorldOptions();
        }

        DontDestroyOnLoad(gameObject);
    }

    public WorldData CreateWorldData()
    {
        return CreateWorldData(Options);
    }

    public static WorldData CreateWorldData(WorldOptions options)
    {
        options.Clamp();

        return new WorldData(options.EnableThreading, options.Seed, options.Terrain.Clone(), options.LoadDistance, options.ViewDistance);
    }

    public void GenerateWorld()
    {
        Options.Clamp();

        Time.timeScale = 1.0f;
        SceneManager.LoadScene(_WorldSceneIndex);
    }

    public void Quit()
    {
        Application.Quit();
    }
}
