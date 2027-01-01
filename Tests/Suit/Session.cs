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
        var plush=round.allItemsList.itemsList.Find(i=>i && i.itemName==Plush.Title);
        if(!plush || !plush.itemIcon || !plush.isScrap)throw new InvalidOperationException("Missing plush");
        var levels=Array.FindAll(round.levels,l=>l && l.spawnEnemiesAndScrap);
        int pools=Array.FindAll(levels,l=>l.spawnableScrap.Exists(s=>s.spawnableItem==plush && s.rarity>0)).Length;
        Log($"Vedal pools {pools}/{levels.Length}");
        if(pools==0 || pools!=levels.Length)throw new InvalidOperationException("Missing plush in scrap pools");
        if(host)
        {
            var spawned=Instantiate(plush.spawnPrefab,me.transform.position+Vector3.up,Quaternion.identity);
            spawned.SetActive(true);
            spawned.GetComponent<NetworkObject>().Spawn();
            Log("Plush spawned active="+spawned.activeInHierarchy+" flags="+spawned.hideFlags);
        }
        PhysicsProp toy=null;
        var deadline=Time.realtimeSinceStartup+9;
        while(!toy)
        {
            if(Time.realtimeSinceStartup>deadline)throw new InvalidOperationException("Cannot find spawned toy");
            yield return null;
            toy=Array.Find(FindObjectsOfType<PhysicsProp>(),p=>p.itemProperties==plush);
        }
        var scan=toy.GetComponentInChildren<ScanNodeProperties>();
        if(!toy.IsSpawned || !toy.grabbable || !toy.mainObjectRenderer || !toy.mainObjectRenderer.sharedMaterial ||
           !toy.GetComponent<MeshFilter>().sharedMesh || !scan || scan.headerText!=Plush.Title)
            throw new InvalidOperationException("Incomplete spawned plush");
        Log("PASS plush network id="+toy.NetworkObjectId);
        if(host)
        {
            yield return new WaitForSecondsRealtime(2);
            // Put the spawned prop in reach of the real grab ray for one frame.
            var view=me.gameplayCamera.transform;
            toy.transform.position=view.position+view.forward*.85f-toy.GetComponent<BoxCollider>().center;
            Physics.SyncTransforms();
            AccessTools.Method(me.GetType(),"BeginGrabObject").Invoke(me,null);
        }
        deadline=Time.realtimeSinceStartup+9;
        while(!toy.isHeld || toy.playerHeldBy!=(host?me:peer))
        {
            if(Time.realtimeSinceStartup>deadline)throw new InvalidOperationException("Pickup failed");
            yield return null;
        }
        Log("PASS plush held");
        if(host)
        {
            yield return new WaitForSecondsRealtime(2);
            me.DiscardHeldObject();
        }
        while(toy.isHeld)yield return null;
        yield return new WaitForSecondsRealtime(1.5f);
        if(!toy || !toy.IsSpawned || !toy.grabbable || !toy.GetComponent<BoxCollider>().enabled)
            throw new InvalidOperationException("Plush unavailable after drop");
        Log("SUCCESS plush dropped");
    }
}
