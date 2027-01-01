using BepInEx;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NeuroWardrobe;

[BepInPlugin("dev.koryaga.neurowardrobe","Neuro Wardrobe by Koryaga x Mrogurchik515","1.4.0")]
[BepInDependency("evaisa.lethallib","1.2.0")]
[BepInDependency("x753.More_Suits","1.5.4")]
[BepInDependency("meow.ModelReplacementAPI","2.4.20")]
[BepInDependency("koryaga.NeuroDuo","1.2.0")]
[BepInProcess("Lethal Company.exe")]
public sealed class Plugin : BaseUnityPlugin
{
    private HemDriver driver;

    private void Awake()
    {
        SceneManager.sceneLoaded += Attach;
        Plush.Register(System.IO.Path.GetDirectoryName(Info.Location));
    }

    private void Attach(Scene scene, LoadSceneMode mode)
    {
        if (driver) return;
        var host = new GameObject("Neuro Wardrobe");
        DontDestroyOnLoad(host);
        driver = host.AddComponent<HemDriver>();
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= Attach;
        if (driver) Destroy(driver.gameObject);
    }
}
