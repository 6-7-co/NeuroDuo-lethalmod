using System;
using System.IO;
using System.Collections;
using BepInEx;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using NeuroWardrobe;

[BepInPlugin("dev.koryaga.neurowardrobe.check","Local suit test","0.1.0")]
[BepInDependency("dev.koryaga.neurowardrobe")]
public sealed class SuitTest : BaseUnityPlugin
{
    private static string storage;
    private static void Redirect(ref string __result)
    {
        if(!string.IsNullOrEmpty(__result))__result=Path.Combine(storage,Path.GetFileName(__result));
    }
    void Awake()
    {
        if(File.Exists(Path.Combine(Paths.GameRootPath,".neuro-loopback")) &&
            Array.IndexOf(Environment.GetCommandLineArgs(),"-crew-hem-check")>=0)
        {
            try{ClothProbe.Run();}
            catch(Exception e){Debug.LogError("HEM_CHECK FAIL "+e);}
            finally{Application.Quit();}
            return;
        }
        if(!File.Exists(Path.Combine(Paths.GameRootPath,".neuro-loopback")) ||
            Array.IndexOf(Environment.GetCommandLineArgs(),"-neuro-test")<0)return;
        storage=Path.Combine(Paths.GameRootPath,"test-saves",Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(storage);
        var defaults=Path.Combine(Application.persistentDataPath,"LCGeneralSaveData");
        if(File.Exists(defaults))File.Copy(defaults,Path.Combine(storage,"LCGeneralSaveData"));
        new Harmony("dev.koryaga.neurowardrobe.tests.storage").Patch(AccessTools.PropertyGetter(AccessTools.TypeByName("ES3Settings"),"FullPath"),
            postfix:new HarmonyMethod(typeof(SuitTest),nameof(Redirect)));
        SceneManager.sceneLoaded+=Attach;
    }
    void Attach(Scene scene,LoadSceneMode mode)
    {
        SceneManager.sceneLoaded-=Attach;
        var o=new GameObject("Local wardrobe test");DontDestroyOnLoad(o);o.AddComponent<SuitCheck>();
    }
}
public sealed class SuitCheck:MonoBehaviour
{
    private bool host;
    private float started;
    void Log(string message)=>Debug.Log("NEURO_TEST "+(host?"HOST ":"CLIENT ")+message);
    void Update(){if(Time.realtimeSinceStartup-started>115){Log("FAIL timeout");enabled=false;Application.Quit();}}
    IEnumerator Start()
    {
        started=Time.realtimeSinceStartup;
        host=Array.IndexOf(Environment.GetCommandLineArgs(),"-neuro-host")>=0;
        var run=Run();
        for(;;)
        {
            bool next;
            try{next=run.MoveNext();}
            catch(Exception e){Log("FAIL "+e);break;}
            if(!next)break;
            yield return run.Current;
        }
        yield return new WaitForSecondsRealtime(host?3:.8f);
        Application.Quit();
    }
    IEnumerator Run()
    {
        yield return new WaitForSecondsRealtime(3);
        SceneManager.LoadScene("InitSceneLANMode");
        while(!FindObjectOfType<MenuManager>()||!GameNetworkManager.Instance)yield return null;
        yield return new WaitForSecondsRealtime(1.5f);
        if(SceneManager.GetActiveScene().name!="MainMenu")
        {
            SceneManager.LoadScene("MainMenu");
            yield return new WaitForSecondsRealtime(2);
        }
        var game=GameNetworkManager.Instance;
        IngamePlayerSettings.Instance.settings.micEnabled=false;
        if(!game.disableSteam)throw new InvalidOperationException("LAN only");
        game.currentSaveFileName="SuitTest_"+Guid.NewGuid().ToString("N");
        var net=NetworkManager.Singleton;
        net.GetComponent<UnityTransport>().SetConnectionData("127.0.0.1",37947,"127.0.0.1");
        if(host)game.StartHost();else FindObjectOfType<MenuManager>().StartAClient();
        while(!StartOfRound.Instance || !game.localPlayerController || !net.IsConnectedClient)yield return null;
        Log("PASS loopback in ship");
        var round=StartOfRound.Instance;
        while(!Array.Exists(round.allPlayerScripts,p=>p && p.isPlayerControlled && !p.IsOwner))yield return null;
        var peer=Array.Find(round.allPlayerScripts,p=>p && p.isPlayerControlled && !p.IsOwner);
        yield return new WaitForSecondsRealtime(4);
        var rack=FindObjectsOfType<UnlockableSuit>();
        var me=game.localPlayerController;
        var normal=Array.Find(rack,x=>x.suitID==me.currentSuitID);
        if(!normal || Array.Exists(rack,x=>round.unlockablesList.unlockables[x.suitID].unlockableName=="Chestnut"))
            throw new InvalidOperationException("Unexpected rack");
        Log("PASS rack without Chestnut");
        var hem=FindObjectOfType<HemDriver>();
        foreach(var name in new[]{"Neuro Fz3D","Evil Neuro Fz3D"})
        {
            var hanger=Array.Find(rack,x=>round.unlockablesList.unlockables[x.suitID].unlockableName==name);
            if(!hanger)throw new InvalidOperationException("Missing "+name);
            hanger.SwitchSuitToThis(me);
            // Neither peer may start the next pose while the other still samples idle.
            while(peer.currentSuitID!=hanger.suitID || hem.Count!=2)yield return null;
            yield return new WaitForSecondsRealtime(.65f);
            hem.Peak=0;
            yield return new WaitForSecondsRealtime(.65f);
            var idle=hem.Peak;hem.Peak=0;
            me.Crouch(true);
            while(!peer.isCrouching)yield return null;
            yield return new WaitForSecondsRealtime(1.1f);
            var bend=hem.Peak;
            me.Crouch(false);
            while(peer.isCrouching)yield return null;
            yield return new WaitForSecondsRealtime(.9f);
            Log("hem "+name+" active="+hem.Count+" idle="+idle+" crouch="+bend);
            if(me.currentSuitID!=hanger.suitID || hem.Count!=2 || bend<=idle || hem.Peak>126)
                throw new InvalidOperationException("No cloth response");
        }
        normal.SwitchSuitToThis(me);
        while(peer.currentSuitID!=normal.suitID)yield return null;
        yield return new WaitForSecondsRealtime(2);
        if(hem.Count!=0)throw new InvalidOperationException("Hem still attached");
        Log("SUCCESS both suits restored");
    }
}
